namespace MoonwellEditor.Files;

/// <summary>
/// Where a map's files are kept: a folder of loose files (<see cref="MapFolder"/>) or an MPQ archive, a <c>.w3x</c>
/// or <c>.w3m</c> (<see cref="MapArchive"/>). Files are named as the map names them, such as <c>war3map.w3u</c>, and those in
/// a folder of the map's by their path with backslashes (<c>war3mapImported\BTNSword.blp</c>). A name that no file of such a map can
/// have is that of a file it does not have (<see cref="MissingFiles"/>).
/// </summary>
public interface IMapStore : IMapImports
{
    /// <summary>The full path of the folder or of the archive file.</summary>
    string Path { get; }

    /// <summary>True for an archive, false for a folder.</summary>
    bool IsArchive { get; }

    /// <summary>Whether it is a campaign, which has some of a map's files, and maps of its own (<see cref="CampaignStore"/>).</summary>
    bool IsCampaign => false;

    /// <summary>The campaign that the map is in, whose data and files count for it too; null for a map of its own.</summary>
    IMapStore? Campaign => null;

    /// <summary>The objects of that campaign, which the map's object files are read with; null for a map of its own.</summary>
    CampaignObjects? CampaignObjects => null;

    /// <summary>Whether the campaign has other objects by now: a map keeps those that it was opened with, by which it is saved.</summary>
    bool HasOlderObjects => false;

    /// <summary>The folder or the archive that has the files on disk: for a map in a campaign a copy of it.</summary>
    string OnDisk => Path;

    /// <summary>Whether it is on disk still.</summary>
    bool IsThere => IsArchive ? File.Exists(Path) : Directory.Exists(Path);

    /// <summary>The folder World Editor puts an imported file in, unless the user says otherwise.</summary>
    string ImportFolder => ImportList.Folder;

    /// <summary>
    /// The files of a copy that are other ones than on disk (<see cref="OnDisk"/>), by the names there: those that were changed, and what
    /// the map has from elsewhere.
    /// </summary>
    /// <param name="changed">The files that were changed; those without bytes are not in the copy.</param>
    IReadOnlyList<(string Name, byte[]? Bytes)> InCopy(IReadOnlyList<(string Name, byte[]? Bytes)> changed) => changed;

    /// <summary>Whether a file is a map of a campaign's, which its files are not listed with.</summary>
    bool IsMap(string name) => false;

    /// <summary>A file's bytes, or null when the map has no such file.</summary>
    byte[]? Read(string name);

    /// <summary>Several files' bytes at once, by their names: an archive is opened for them only once.</summary>
    IReadOnlyDictionary<string, byte[]?> ReadAll(IReadOnlyCollection<string> names) =>
        names.Distinct(StringComparer.OrdinalIgnoreCase).ToDictionary(name => name, Read, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The same as <see cref="ReadAll"/>, but without the files that cannot be read, as a damaged one of an archive: one such file
    /// does not keep the others from being read.
    /// </summary>
    IReadOnlyDictionary<string, byte[]?> ReadReadable(IReadOnlyCollection<string> names)
    {
        var files = new Dictionary<string, byte[]?>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in names)
        {
            if (MissingFiles.TryRead(() => Read(name), out var bytes))
            {
                files[name] = bytes;
            }
        }

        return files;
    }

    /// <summary>Whether the map has a file by a name, be it one that <see cref="Sizes"/> leaves out as nobody knew its name.</summary>
    bool Has(string name) => Sizes().ContainsKey(name);

    /// <summary>
    /// The size of every file the map has, by its name. An archive's files with no known name are not in it, nor what starts
    /// with a dot in a folder: that is no file of the map's.
    /// </summary>
    IReadOnlyDictionary<string, long> Sizes() => new Dictionary<string, long>();

    /// <inheritdoc cref="IMapImports.ReadImport"/>
    byte[]? IMapImports.ReadImport(string path) => null;

    /// <summary>
    /// Why the map's file <paramref name="name"/> may not be written, or null when it may (an
    /// archive that holds it under another locale than the neutral one; a folder has no such reason).
    /// </summary>
    string? WriteProblem(string name);

    /// <summary>
    /// Why the map's file <paramref name="name"/> may not be taken from it, or null when it may: an archive can hold it more than once,
    /// each for another language, and all of them would go. A folder has no such reason.
    /// </summary>
    string? RemoveProblem(string name) => null;

    /// <summary>
    /// What the user should know of a save: the files that an archive only lists, with nothing of what is in them, which cannot be in the
    /// new one. Empty for nothing, as always for a folder.
    /// </summary>
    /// <param name="written">The names of the files that the save writes or takes away.</param>
    string LeftOut(IEnumerable<string> written) => "";

    /// <summary>
    /// Writes files, all of them or none; null bytes delete a file. With <paramref name="stamp"/>, the stamp
    /// the caller checked, an archive refuses the save (<see cref="MapArchiveException.ChangedOnDisk"/>) when it has
    /// another one once the save holds it; a folder, whose files are not held, ignores it.
    /// </summary>
    void Write(IReadOnlyList<(string Name, byte[]? Bytes)> files, string? stamp = null);

    /// <summary>
    /// A fingerprint of the file <paramref name="name"/> on disk, compared for equality: another stamp means the file
    /// changed since. A folder looks at that file alone; an archive has one stamp for all its files.
    /// </summary>
    string Stamp(string name);
}

/// <summary>The files a map has besides its own, for whoever shows what it uses, on any thread.</summary>
public interface IMapImports
{
    /// <summary>
    /// A file the map holds by a path that may be in a folder (an import: <c>war3mapImported\BTNSword.blp</c>), either
    /// slash; null when it has none, or the path leaves the map.
    /// </summary>
    byte[]? ReadImport(string path);

    /// <summary>The paths of its imported files with an extension (<c>.ai</c>); none where nobody keeps a list of them.</summary>
    IReadOnlyList<string> ImportsWith(string extension) => [];

    /// <summary>
    /// Whether the map has what is in one of its imported files on disk still, by that path or another: no edit took it out or put
    /// something else in its place.
    /// </summary>
    /// <param name="path">What the map on disk calls it.</param>
    bool Uses(string path) => true;
}

/// <summary>Opens a map, whichever way it is stored.</summary>
public static class MapStore
{
    /// <summary>
    /// The files every open map is read from: each kind's object files, main and skin (<c>war3map.w3u</c>,
    /// <c>war3mapSkin.w3u</c> ...), then the strings file <c>war3map.wts</c>.
    /// </summary>
    internal static readonly IReadOnlyList<string> ObjectAndStringFiles = MakeObjectAndStringFiles();

    /// <summary>
    /// Opens the map at <paramref name="path"/>: a folder as a <see cref="MapFolder"/> (a Moonwell project's folder as
    /// the map in its <c>map.w3x/</c>, else its <c>map/</c>), a <c>.w3x</c> or <c>.w3m</c> file (letter case ignored)
    /// as a <see cref="MapArchive"/>, a <c>.w3n</c> as a <see cref="CampaignStore"/>, and a path that goes on from that of one as a map in
    /// it (<see cref="MapInCampaign"/>). Throws <see cref="FileNotFoundException"/> when there is neither a folder nor a file,
    /// <see cref="InvalidDataException"/> ("Not a map: ...") for any other file, and <see cref="MapArchiveException"/>
    /// when the file is not an archive that can be read.
    /// </summary>
    public static IMapStore Open(string path)
    {
        if (Directory.Exists(path))
        {
            return MapFolder.Open(ProjectMap(path) ?? path);
        }

        var full = System.IO.Path.GetFullPath(path);
        if (File.Exists(full))
        {
            if (CampaignStore.IsAt(full))
            {
                return new CampaignStore(MapArchive.Open(full));
            }

            var extension = System.IO.Path.GetExtension(full);
            if (!extension.Equals(".w3x", StringComparison.OrdinalIgnoreCase)
                && !extension.Equals(".w3m", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidDataException(Texts.Get("map.notArchive", ("path", full)));
            }

            return MapArchive.Open(full);
        }

        if (MapInCampaign.Parted(full) is var (campaign, map))
        {
            return MapInCampaign.Open(campaign, map);
        }

        throw new FileNotFoundException(CutOffSave.NothingAt(full), full);
    }

    // A folder that is no map itself but holds one where a Moonwell project keeps it: map.w3x/ (Moonwell 0.20.1 on),
    // else map/, the first that is a map, as Moonwell's build looks; null for any other.
    private static string? ProjectMap(string folder)
    {
        const string MapFile = "war3map.w3i";
        if (File.Exists(System.IO.Path.Combine(folder, MapFile)))
        {
            return null;
        }

        return new[] { "map.w3x", "map" }
            .Select(name => System.IO.Path.Combine(folder, name))
            .FirstOrDefault(map => File.Exists(System.IO.Path.Combine(map, MapFile)));
    }

    private static List<string> MakeObjectAndStringFiles()
    {
        var names = new List<string>();
        foreach (var kind in Enum.GetValues<ObjectKind>())
        {
            names.Add(Kinds.MainName(kind));
            names.Add(Kinds.SkinName(kind));
        }

        names.Add(WtsFile.FileName);
        return names;
    }
}
