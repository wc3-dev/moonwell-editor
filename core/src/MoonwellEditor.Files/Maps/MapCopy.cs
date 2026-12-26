using War3Net.IO.Mpq;

namespace MoonwellEditor.Files;

/// <summary>Where a new map goes.</summary>
/// <param name="Path">The archive's or the folder's path.</param>
/// <param name="Folder">Whether the map is a folder of loose files, else an archive.</param>
public sealed record MapPlace(string Path, bool Folder);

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
    /// <exception cref="IOException">It cannot be written, or the folder there is not empty.</exception>
    /// <exception cref="UnauthorizedAccessException">It may not be written.</exception>
    /// <exception cref="MapArchiveException">The archive cannot be read or written.</exception>
    public static void Make(byte[] archive, MapPlace place, Func<IMapStore, IReadOnlyList<(string Name, byte[] Bytes)>> change)
    {
        var path = System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(place.Path));
        if (Directory.Exists(path) && (!place.Folder || Directory.EnumerateFileSystemEntries(path).Any()))
        {
            throw new IOException(Texts.Get("map.folderTaken", ("path", path)));
        }

        var making = path + ".making";
        try
        {
            File.WriteAllBytes(making, archive);
            var map = MapArchive.Open(making);
            map.Write([.. change(map).Select(file => (file.Name, (byte[]?)file.Bytes))]);
            if (place.Folder)
            {
                Unpack(map, path);
            }
            else
            {
                File.Move(making, path, overwrite: true);
            }
        }
        finally
        {
            File.Delete(making);
        }
    }

    /// <summary>
    /// Writes an archive with all the files of a map, which can be a folder, for the game to open. An archive that is there is
    /// replaced. The game ends as it opens a map with no picture for the minimap: such a copy gets a black one.
    /// </summary>
    /// <param name="map">The map to copy, which is only read.</param>
    /// <param name="changed">The files that are other ones in the copy.</param>
    /// <param name="path">Where the copy goes.</param>
    /// <exception cref="IOException">The map cannot be read, or the copy not written.</exception>
    /// <exception cref="UnauthorizedAccessException">They may not be.</exception>
    /// <exception cref="MapArchiveException">The archive cannot be read, or not written with the changed files.</exception>
    public static void Archive(IMapStore map, IReadOnlyList<(string Name, byte[] Bytes)> changed, string path)
    {
        if (!Pictures.Any(name => IsIn(changed, name) || map.Read(name) != null))
        {
            changed = [.. changed, (BlackPicture, BlackTarga())];
        }

        if (map.IsArchive && changed.Count > 0)
        {
            Make(File.ReadAllBytes(map.Path), new MapPlace(path, Folder: false), _ => changed);
            return;
        }

        var making = path + ".making";
        try
        {
            if (map.IsArchive)
            {
                File.Copy(map.Path, making, overwrite: true);
            }
            else
            {
                Pack(map.Path, changed, making);
            }

            File.Move(making, path, overwrite: true);
        }
        finally
        {
            File.Delete(making);
        }
    }

    private static bool IsIn(IReadOnlyList<(string Name, byte[] Bytes)> files, string name) =>
        files.Any(file => file.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    // Imports are in folders of the map's folder. What starts with a dot is no file of the map's.
    private static void Pack(string folder, IReadOnlyList<(string Name, byte[] Bytes)> changed, string path)
    {
        var files = new SortedDictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
        {
            var name = System.IO.Path.GetRelativePath(folder, file).Replace('/', '\\');
            if (!name.Split('\\').Any(part => part.StartsWith('.')) && !OfArchive.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                files[name] = File.ReadAllBytes(file);
            }
        }

        foreach (var (name, bytes) in changed)
        {
            files[name] = bytes;
        }

        var builder = new MpqArchiveBuilder();
        foreach (var (name, bytes) in files)
        {
            builder.AddFile(MpqFile.New(new MemoryStream(bytes), name));
        }

        builder.SaveTo(path, new MpqArchiveCreateOptions
        {
            ListFileCreateMode = MpqFileCreateMode.Overwrite,
            AttributesCreateMode = MpqFileCreateMode.Prune,
            BlockSize = 3,
        });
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

    private static void Unpack(MapArchive map, string folder)
    {
        var made = !Directory.Exists(folder);
        Directory.CreateDirectory(folder);
        var written = new List<string>();
        try
        {
            foreach (var name in map.Names.Except(OfArchive, StringComparer.OrdinalIgnoreCase))
            {
                var file = System.IO.Path.Combine(folder, name);
                written.Add(file);
                File.WriteAllBytes(file, map.Read(name)!);
            }
        }
        catch
        {
            written.ForEach(File.Delete);
            if (made)
            {
                Directory.Delete(folder);
            }

            throw;
        }
    }
}
