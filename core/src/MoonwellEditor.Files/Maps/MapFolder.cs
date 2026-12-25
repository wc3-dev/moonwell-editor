namespace MoonwellEditor.Files;

/// <summary>
/// A map stored as a folder of loose files (a World Editor folder map, or a Moonwell project's <c>map/</c>). Files are
/// named by their plain file name, such as <c>war3map.w3u</c>.
/// </summary>
public sealed class MapFolder : IMapStore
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
    public byte[]? ReadImport(string path)
    {
        var separator = System.IO.Path.DirectorySeparatorChar;
        var relative = path.Trim().Replace('\\', separator).Replace('/', separator).TrimStart(separator);
        if (relative.Length == 0 || relative.IndexOfAny(System.IO.Path.GetInvalidPathChars()) >= 0)
        {
            return null;
        }

        var root = System.IO.Path.TrimEndingDirectorySeparator(System.IO.Path.GetFullPath(Path)) + separator;
        var full = System.IO.Path.GetFullPath(System.IO.Path.Combine(root, relative));
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) && File.Exists(full)
            ? File.ReadAllBytes(full)
            : null;
    }

    /// <summary>Null: a folder's files may always be written.</summary>
    public string? WriteProblem(string name) => null;

    /// <summary>
    /// Writes files: each one is written to a temporary file first, which then replaces the old one, or is deleted when it
    /// cannot. Null bytes delete the file (nothing happens when it is not there). The stamp is not checked (see
    /// <see cref="IMapStore.Write"/>).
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
                File.Delete(path);
                continue;
            }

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

    // A file of this folder: the name must be a plain file name, never a path that leaves the folder.
    private string FilePath(string name)
    {
        if (string.IsNullOrEmpty(name) || name != System.IO.Path.GetFileName(name) || name is "." or ".."
            || name.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new ArgumentException($"\"{name}\" is not a file name.", nameof(name));
        }

        return System.IO.Path.Combine(Path, name);
    }
}
