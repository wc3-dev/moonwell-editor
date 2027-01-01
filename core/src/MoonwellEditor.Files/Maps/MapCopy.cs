using War3Net.IO.Mpq;

namespace MoonwellEditor.Files;

/// <summary>Where a new map goes.</summary>
/// <param name="Path">The archive's or the folder's path.</param>
/// <param name="Folder">Whether the map is a folder of loose files, else an archive.</param>
public sealed record MapPlace(string Path, bool Folder)
{
    /// <summary>The place by a name that the game and the editor know: an archive without a map's extension gets one.</summary>
    /// <param name="extension">The one it gets; for a copy of a map see <see cref="MapOptions.ExtensionOf"/>.</param>
    public MapPlace Named(string extension = ".w3x") =>
        Folder || IsNamed(extension) ? this : this with { Path = Path + extension };

    private bool IsNamed(string extension) => extension == CampaignStore.Extension
        ? CampaignStore.IsAt(Path)
        : System.IO.Path.GetExtension(Path).ToLowerInvariant() is ".w3x" or ".w3m";
}

/// <summary>Makes a map's file or folder out of another map.</summary>
public static class MapCopy
{
    // The archive's own files: a folder has none of them.
    private static readonly IReadOnlyList<string> OfArchive = ["(listfile)", "(attributes)", "(signature)"];

    private const string BlackPicture = "war3mapMap.tga";

    // What a map can have for the minimap.
    private static readonly IReadOnlyList<string> Pictures = ["war3mapMap.blp", BlackPicture];

    /// <summary>
    /// Writes a changed copy of a map archive. It is made beside its place under another name, so what fails leaves nothing
    /// behind, and an archive that is there already as it was.
    /// </summary>
    /// <param name="archive">The archive to copy.</param>
    /// <param name="place">
    /// Where the copy goes. An archive there is replaced; a folder there has to be empty, as its files would mix with the map's.
    /// </param>
    /// <param name="change">Gives the files that are other ones in the copy.</param>
    /// <returns>What the user should know, as <see cref="IMapStore.LeftOut"/> has it.</returns>
    /// <exception cref="IOException">It cannot be written, or the folder there is not empty.</exception>
    /// <exception cref="UnauthorizedAccessException">It may not be written.</exception>
    /// <exception cref="MapArchiveException">The archive cannot be read or written.</exception>
    public static string Make(byte[] archive, MapPlace place, Func<IMapStore, IReadOnlyList<(string Name, byte[]? Bytes)>> change)
    {
        var path = FreePath(place);
        var making = path + ".making";
        try
        {
            File.WriteAllBytes(making, archive);
            var map = MapArchive.Open(making);
            var note = "";
            if (change(map) is { Count: > 0 } changed)
            {
                note = map.LeftOut(changed.Select(file => file.Name));
                map.Write(changed);
            }

            if (place.Folder)
            {
                WriteFolder(FilesOf(map), path);
            }
            else
            {
                File.Move(making, path, overwrite: true);
            }

            return note;
        }
        finally
        {
            File.Delete(making);
        }
    }

    /// <summary>
    /// Writes a map with changed files as another map, which can be of the other kind. What fails leaves nothing behind, as in
    /// <see cref="Make"/>.
    /// </summary>
    /// <param name="map">The map to copy, which is only read.</param>
    /// <param name="changed">The files that are other ones in the copy; those without bytes are not in it.</param>
    /// <param name="place">Where the copy goes, as in <see cref="Make"/>, and not in the map's own folder.</param>
    /// <returns>
    /// What the user should know: the files that an archive cannot have, or only listed, and so were left out. Empty for nothing.
    /// </returns>
    /// <exception cref="IOException">
    /// The map cannot be read, or the copy not written there. Or it goes into a folder, which cannot hold one of the archive's files.
    /// </exception>
    /// <exception cref="UnauthorizedAccessException">They may not be.</exception>
    /// <exception cref="MapArchiveException">The archive cannot be read, or not written with the changed files.</exception>
    public static string Write(IMapStore map, IReadOnlyList<(string Name, byte[]? Bytes)> changed, MapPlace place)
    {
        if (map.IsArchive)
        {
            return Make(File.ReadAllBytes(map.OnDisk), place, _ => map.InCopy(changed));
        }

        var path = FreePath(place);
        var own = System.IO.Path.TrimEndingDirectorySeparator(map.Path) + System.IO.Path.DirectorySeparatorChar;
        if (path.StartsWith(own, StringComparison.OrdinalIgnoreCase))
        {
            throw new IOException(Texts.Get("map.insideMap", ("path", path)));
        }

        if (place.Folder)
        {
            WriteFolder(FilesOf(map.Path, changed), path);
            return "";
        }

        return Pack(map.Path, changed, path) is { Count: > 0 } left
            ? Texts.Get("map.notInArchive", ("names", string.Join(", ", left)))
            : "";
    }

    /// <summary>
    /// Whether the game finds a file in an archive by the name that a folder has it by. A map that is packed goes without any other.
    /// </summary>
    public static bool CanPack(string name) => MissingFiles.CanArchiveHold(name);

    /// <summary>
    /// Writes an archive with all the files of a map, which can be a folder, for the game to open. An archive that is there is
    /// replaced. The game ends as it opens a map with no picture for the minimap: such a copy gets a black one.
    /// </summary>
    /// <param name="map">The map to copy, which is only read.</param>
    /// <param name="changed">The files that are other ones in the copy; those without bytes are not in it.</param>
    /// <param name="path">Where the copy goes.</param>
    /// <returns>What the user should know, as <see cref="Write"/> has it.</returns>
    /// <exception cref="IOException">The map cannot be read, or the copy not written.</exception>
    /// <exception cref="UnauthorizedAccessException">They may not be.</exception>
    /// <exception cref="MapArchiveException">The archive cannot be read, or not written with the changed files.</exception>
    public static string Archive(IMapStore map, IReadOnlyList<(string Name, byte[]? Bytes)> changed, string path)
    {
        if (!map.IsCampaign && !Pictures.Any(name => IsIn(changed, name) || map.Has(name)))
        {
            changed = [.. changed, (BlackPicture, BlackTarga())];
        }

        return Write(map, changed, new MapPlace(path, Folder: false));
    }

    // The full path of a place that is free: an archive there is replaced by another, but nothing else that has something in it.
    private static string FreePath(MapPlace place)
    {
        var path = System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(place.Path));
        return Directory.Exists(path) && (!place.Folder || Directory.EnumerateFileSystemEntries(path).Any())
            ? throw new IOException(Texts.Get("map.folderTaken", ("path", path)))
            : place.Folder && File.Exists(path)
            ? throw new IOException(Texts.Get("map.taken", ("path", path)))
            : path;
    }

    private static bool IsIn(IReadOnlyList<(string Name, byte[]? Bytes)> files, string name) =>
        files.Any(file => file.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    // What a folder is to have of an archive. A folder map keeps its script at the top, and an archive may have it in a folder.
    private static IReadOnlyDictionary<string, byte[]> FilesOf(MapArchive map)
    {
        const string scripts = @"scripts\war3map.";
        var names = map.Sizes().Keys.Except(OfArchive, StringComparer.OrdinalIgnoreCase).ToList();
        var lost = map.Unnamed + names.Count(name => !MapFolder.CanHold(name) || map.RemoveProblem(name) != null);
        if (lost > 0)
        {
            throw new IOException(Texts.Get("map.notInFolder", ("count", lost)));
        }

        var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, bytes) in map.ReadAll(names))
        {
            var top = name.StartsWith(scripts, StringComparison.OrdinalIgnoreCase) ? System.IO.Path.GetFileName(name) : name;
            files[names.Contains(top, StringComparer.OrdinalIgnoreCase) ? name : top] = bytes!;
        }

        return files;
    }

    // Imports are in folders of the map's folder. What starts with a dot is no file of the map's.
    private static IReadOnlyDictionary<string, byte[]> FilesOf(string folder, IReadOnlyList<(string Name, byte[]? Bytes)> changed)
    {
        var files = new SortedDictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var (file, name) in MissingFiles.FilesIn(folder))
        {
            if (!OfArchive.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                files[name] = File.ReadAllBytes(file.FullName);
            }
        }

        foreach (var (name, bytes) in changed)
        {
            files.Remove(name);
            if (bytes != null)
            {
                files[name] = bytes;
            }
        }

        return files;
    }

    // Gives the names of the files that it left out.
    private static IReadOnlyList<string> Pack(string folder, IReadOnlyList<(string Name, byte[]? Bytes)> changed, string path)
    {
        var files = FilesOf(folder, changed);
        Create(files.Where(file => CanPack(file.Key)), path);
        return [.. files.Keys.Where(name => !CanPack(name))];
    }

    /// <summary>Writes an archive with some files, over one that is there. What fails leaves nothing behind.</summary>
    internal static void Create(IEnumerable<KeyValuePair<string, byte[]>> files, string path)
    {
        var builder = new MpqArchiveBuilder();
        foreach (var (name, bytes) in files)
        {
            builder.AddFile(MpqFile.New(new MemoryStream(bytes), name));
        }

        var making = path + ".making";
        try
        {
            // War3Net would make a folder that is not there.
            using (var stream = File.Create(making))
            {
                builder.SaveTo(stream, new MpqArchiveCreateOptions
                {
                    ListFileCreateMode = MpqFileCreateMode.Overwrite,
                    AttributesCreateMode = MpqFileCreateMode.Prune,
                    BlockSize = 3,
                });
            }

            File.Move(making, path, overwrite: true);
        }
        finally
        {
            File.Delete(making);
        }
    }

    // 256 by 256 pixels with 32 bits each and nothing in them, from the top left.
    private static byte[] BlackTarga()
    {
        const int size = 256;
        var file = new byte[18 + (size * size * 4)];
        file[2] = 2;
        file[13] = size >> 8;
        file[15] = size >> 8;
        file[16] = 32;
        file[17] = 0x28;
        return file;
    }

    // It is made beside its place, where a folder of that name is not this one's to take.
    private static void WriteFolder(IReadOnlyDictionary<string, byte[]> files, string path)
    {
        var making = path + ".unpacking";
        if (System.IO.Path.Exists(making))
        {
            throw new IOException(Texts.Get("map.taken", ("path", making)));
        }

        Directory.CreateDirectory(making);
        try
        {
            MapFolder.Open(making).Write([.. files.Select(file => (file.Key, (byte[]?)file.Value))]);
            if (Directory.Exists(path))
            {
                Directory.Delete(path);
            }

            Directory.Move(making, path);
        }
        catch
        {
            Directory.Delete(making, recursive: true);
            throw;
        }
    }
}
