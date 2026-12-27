using System.Text.RegularExpressions;

namespace MoonwellEditor.Files;

/// <summary>
/// A map stored as a folder of loose files (a World Editor folder map, or a Moonwell project's <c>map/</c>).
/// </summary>
public sealed partial class MapFolder : IMapStore
{
    private MapFolder(string path)
    {
        Path = path;
    }

    /// <summary>The folder's full path.</summary>
    public string Path { get; }

    /// <summary>False: a folder is not an archive.</summary>
    public bool IsArchive => false;

    /// <summary>
    /// Opens a map folder; throws <see cref="DirectoryNotFoundException"/> when there is no folder there.
    /// </summary>
    public static MapFolder Open(string path)
    {
        var full = System.IO.Path.GetFullPath(path);
        if (!Directory.Exists(full))
        {
            throw new DirectoryNotFoundException(Texts.Get("map.noFolder", ("path", full)));
        }

        return new MapFolder(full);
    }

    /// <summary>A file's bytes, or null when the folder has no such file.</summary>
    public byte[]? Read(string name)
    {
        var path = FilePath(name);
        return File.Exists(path) ? File.ReadAllBytes(path) : null;
    }

    /// <inheritdoc />
    public byte[]? ReadImport(string path) =>
        Below(ImportList.Normal(path)) is { } full && File.Exists(full) ? File.ReadAllBytes(full) : null;

    /// <inheritdoc />
    public IReadOnlyDictionary<string, long> Sizes()
    {
        var sizes = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        Add(new DirectoryInfo(Path), "");
        return sizes;

        void Add(DirectoryInfo folder, string inside)
        {
            foreach (var entry in folder.EnumerateFileSystemInfos().Where(entry => !entry.Name.StartsWith('.')))
            {
                if (entry is FileInfo file)
                {
                    sizes[inside + file.Name] = file.Length;
                }
                else
                {
                    Add((DirectoryInfo)entry, inside + entry.Name + '\\');
                }
            }
        }
    }

    /// <summary>Null: a folder's files may always be written.</summary>
    public string? WriteProblem(string name) => null;

    /// <summary>
    /// Writes files: each one is written to a temporary file first, which then replaces the old one, or is deleted when it
    /// cannot. A folder that the file is in is made. Null bytes delete the file (nothing happens when it is not there), and the
    /// folders of the map's that are empty then. The stamp is not checked (see <see cref="IMapStore.Write"/>).
    /// </summary>
    public void Write(IReadOnlyList<(string Name, byte[]? Bytes)> files, string? stamp = null)
    {
        var paths = files.Select(file => FilePath(file.Name)).ToList();
        for (var i = 0; i < files.Count; i++)
        {
            var path = paths[i];
            var bytes = files[i].Bytes;
            if (bytes is null)
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                    DeleteEmpty(System.IO.Path.GetDirectoryName(path)!);
                }

                continue;
            }

            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
            var temporary = path + ".writing";
            try
            {
                File.WriteAllBytes(temporary, bytes);
                File.Move(temporary, path, true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                TryDelete(temporary);
                throw;
            }
        }
    }

    /// <inheritdoc />
    public string Stamp(string name) => StampOf(FilePath(name));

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
        return file.Exists ? $"{file.LastWriteTimeUtc.Ticks}:{file.Length}" : "missing";
    }

    // One that cannot be deleted either is left: what went wrong before is what the user should hear of.
    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    // The folders of the map's that a deleted file leaves empty, up to the map's own. One that cannot be deleted is left.
    private void DeleteEmpty(string folder)
    {
        try
        {
            while (folder.Length > Path.Length && !Directory.EnumerateFileSystemEntries(folder).Any())
            {
                Directory.Delete(folder);
                folder = System.IO.Path.GetDirectoryName(folder)!;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    // A file of this folder: a path that leaves it is a mistake of the caller's.
    private string FilePath(string name) =>
        Below(name) ?? throw new ArgumentException($"\"{name}\" is not a file of a map.", nameof(name));

    // The full path of a file below this folder; null for a path that names none or leaves it.
    private string? Below(string name)
    {
        var parts = name.Split('\\');
        return parts.All(part => part.Length > 0 && part is not ("." or "..") && part.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) < 0)
            ? System.IO.Path.Combine([Path, .. parts])
            : null;
    }

    [GeneratedRegex(@"^(con|prn|aux|nul|com\d|lpt\d)(\..*)?$", RegexOptions.IgnoreCase)]
    private static partial Regex Device();
}
