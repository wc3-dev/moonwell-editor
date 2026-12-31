namespace MoonwellEditor.Files;

/// <summary>
/// One write of files into a map's folder, all of them or none: the new files are all on the disk under other names before the first
/// one takes its place, and when one cannot, those that have are put back. So a file that another program holds, one that is read only
/// or a full disk leaves the map as it was.
/// </summary>
/// <param name="folder">The map's folder.</param>
/// <param name="files">The files to write; those without bytes are deleted, or have no path where a folder cannot have them.</param>
internal sealed class FolderWrite(string folder, IReadOnlyList<(string Name, string? Path, byte[]? Bytes)> files)
{
    private const string Writing = ".writing";

    // What the write has changed so far, with each file as it was before; no bytes for one that was not there.
    private readonly List<(string Name, string Path, byte[]? Before, DateTime Time)> _done = [];

    /// <summary>For tests: runs after a file could not be written and before the others are put back.</summary>
    public Action? BeforePuttingBack { get; init; }

    /// <summary>Writes them.</summary>
    /// <exception cref="MapFolderException">One could not be written or deleted.</exception>
    public void Run()
    {
        var at = "";
        try
        {
            foreach (var (name, path, bytes) in files.Where(file => file.Bytes != null && !IsInTheWay(file.Path!)))
            {
                at = name;
                Prepare(path!, bytes!);
            }

            foreach (var (name, path, bytes) in files)
            {
                at = name;
                Put(name, path, bytes);
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // What went wrong is what the user should hear of, and not that one of these cannot be deleted either.
            foreach (var path in files.Where(file => file.Bytes != null).Select(file => file.Path!))
            {
                Disk.TryDelete(StagingOf(path));
                DeleteEmpty(Path.GetDirectoryName(path)!);
            }

            BeforePuttingBack?.Invoke();
            throw new MapFolderException(at, PutBack(), exception);
        }
    }

    // Whether a file stands where a folder of this one's has to be. The same write deletes it, just before.
    private bool IsInTheWay(string path)
    {
        for (var above = Path.GetDirectoryName(path)!; above.Length > folder.Length; above = Path.GetDirectoryName(above)!)
        {
            if (File.Exists(above))
            {
                return true;
            }
        }

        return false;
    }

    // A leading dot keeps staging files out of MapFolder.CanHold and MapFolder.Sizes so they cannot collide with real map files.
    private static string StagingOf(string path) =>
        Path.Combine(Path.GetDirectoryName(path)!, $".{Path.GetFileName(path)}{Writing}");

    private static void Prepare(string path, byte[] bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(StagingOf(path), bytes);
    }

    private void Put(string name, string? path, byte[]? bytes)
    {
        var there = File.Exists(path);
        if (path == null || (bytes == null && !there))
        {
            return;
        }

        var before = there ? File.ReadAllBytes(path) : null;
        var time = File.GetLastWriteTimeUtc(path);
        if (bytes == null)
        {
            File.Delete(path);
        }
        else
        {
            var staging = StagingOf(path);
            if (!File.Exists(staging))
            {
                Prepare(path, bytes);
            }

            File.Move(staging, path, true);
        }

        _done.Add((name, path, before, time));
        if (bytes == null)
        {
            DeleteEmpty(Path.GetDirectoryName(path)!);
        }
    }

    // Gives the names of the files that stay as they are now.
    private List<string> PutBack()
    {
        var left = new List<string>();
        foreach (var (name, path, before, time) in Enumerable.Reverse(_done))
        {
            try
            {
                if (before == null)
                {
                    File.Delete(path);
                    DeleteEmpty(Path.GetDirectoryName(path)!);
                }
                else
                {
                    var staging = StagingOf(path);
                    Prepare(path, before);
                    File.SetLastWriteTimeUtc(staging, time);
                    File.Move(staging, path, true);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Disk.TryDelete(StagingOf(path));
                left.Insert(0, name);
            }
        }

        return left;
    }

    // The folders of the map's that are empty now, up to the map's own. One that cannot be deleted is left.
    private void DeleteEmpty(string inside)
    {
        try
        {
            while (inside.Length > folder.Length && !MissingFiles.IsLink(new DirectoryInfo(inside))
                && (!Directory.Exists(inside) || !Directory.EnumerateFileSystemEntries(inside).Any()))
            {
                if (Directory.Exists(inside))
                {
                    Directory.Delete(inside);
                }

                inside = Path.GetDirectoryName(inside)!;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
