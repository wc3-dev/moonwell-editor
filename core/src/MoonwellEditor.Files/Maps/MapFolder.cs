using System.Text.RegularExpressions;

namespace MoonwellEditor.Files;

/// <summary>
/// A map stored as a folder of loose files (a World Editor folder map, or a Moonwell project's <c>map/</c>).
/// </summary>
public sealed partial class MapFolder : IMapStore
{
    // The stamp of a file that is not there.
    private const string Missing = "missing";

    private MapFolder(string path)
    {
        Path = path;
    }

    /// <summary>The folder's full path.</summary>
    public string Path { get; }

    /// <summary>False: a folder is not an archive.</summary>
    public bool IsArchive => false;

    /// <inheritdoc cref="FolderWrite.BeforePuttingBack"/>
    internal Action? BeforePuttingBack { get; set; }

    /// <summary>
    /// Opens a map folder; throws <see cref="DirectoryNotFoundException"/> when there is no folder there.
    /// </summary>
    public static MapFolder Open(string path)
    {
        // A folder is the same map with a separator at the end of its path or without.
        var full = System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(path));
        if (!Directory.Exists(full))
        {
            throw new DirectoryNotFoundException(Texts.Get("map.noFolder", ("path", full)));
        }

        return new MapFolder(full);
    }

    /// <summary>A file's bytes, or null when the folder has no such file.</summary>
    public byte[]? Read(string name)
    {
        if (MissingFiles.PathIn(Path, name) is not { } path || !File.Exists(path))
        {
            return null;
        }

        using var stream = OpenRead(path);
        if (stream.Length > Array.MaxLength)
        {
            // It says that this is too long.
            return File.ReadAllBytes(path);
        }

        var bytes = new byte[stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }

    /// <inheritdoc />
    public byte[]? ReadImport(string path) => Read(ImportList.Normal(path));

    /// <inheritdoc />
    public IReadOnlyDictionary<string, long> Sizes()
    {
        var sizes = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        foreach (var (file, name) in MissingFiles.FilesIn(Path))
        {
            sizes[name] = file.Length;
        }

        return sizes;
    }

    /// <inheritdoc />
    public bool Has(string name) => CanHold(name) && File.Exists(MissingFiles.PathIn(Path, name));

    /// <summary>Null: a folder's files may always be written.</summary>
    public string? WriteProblem(string name) => null;

    /// <summary>
    /// Writes files, all of them or none (<see cref="FolderWrite"/>). A folder that a file is in is made. Null bytes delete the file
    /// (nothing happens when it is not there), and the folders of the map's that are empty then. The stamp is not checked (see
    /// <see cref="IMapStore.Write"/>).
    /// </summary>
    /// <exception cref="ArgumentException">One to write has a name that no file of a folder can have. Nothing is written.</exception>
    /// <exception cref="MapFolderException">One could not be written or deleted.</exception>
    public void Write(IReadOnlyList<(string Name, byte[]? Bytes)> files, string? stamp = null)
    {
        var paths = files.Select(file => (file.Name, MissingFiles.PathIn(Path, file.Name)
            ?? (file.Bytes == null ? null : throw new ArgumentException($"\"{file.Name}\" is not a file of a map.", nameof(files))), file.Bytes));
        new FolderWrite(Path, [.. paths]) { BeforePuttingBack = BeforePuttingBack }.Run();
    }

    /// <inheritdoc />
    public string Stamp(string name) => MissingFiles.PathIn(Path, name) is { } path ? StampOf(path) : Missing;

    /// <summary>
    /// Whether a folder can keep a file by the name a map has it by. Windows has devices of its own by some names, and drops a dot or a
    /// space at the end of one; and what starts with a dot is no file of the map's.
    /// </summary>
    public static bool CanHold(string name) => name.Split('\\').All(part =>
        part.Length > 0 && part[0] != '.' && part[^1] is not ('.' or ' ') && !Device().IsMatch(part)
        && part.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) < 0);

    /// <summary>
    /// A file's write time (UTC, in ticks) and its length, as <c>ticks:length</c>; <c>missing</c> when there is no such
    /// file.
    /// </summary>
    internal static string StampOf(string path)
    {
        var file = new FileInfo(path);
        return file.Exists ? $"{file.LastWriteTimeUtc.Ticks}:{file.Length}" : Missing;
    }

    /// <summary>
    /// Opens a file to read it. Another program can delete it meanwhile, as the map is also read while the user does something else. It
    /// cannot write into it: half of what it writes would be read.
    /// </summary>
    internal static FileStream OpenRead(string path) => new(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);

    [GeneratedRegex(@"^(con|prn|aux|nul|com\d|lpt\d)(\..*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex Device();
}
