using MoonwellEditor.Bridge;
using MoonwellEditor.Files;

namespace MoonwellEditor.Imports;

/// <summary>Files outside the map: those to import, and those that are written for the user.</summary>
internal static class DiskFiles
{
    /// <summary>
    /// The files that a choice of the user's brings, with the paths they get in the map. A folder comes with its name and all that is
    /// in it, also in its own folders; what starts with a dot is left out.
    /// </summary>
    /// <param name="paths">Files and folders.</param>
    /// <param name="into">The folder of the map they go to; empty for none.</param>
    /// <exception cref="RefusedException"><see cref="ImportsError.Disk"/>: one is not there, or cannot be read.</exception>
    public static IReadOnlyList<ChosenFile> Gather(IReadOnlyList<string> paths, string into) => OnDisk(() =>
    {
        var folder = ImportPath.Normal(into).TrimEnd('\\');
        folder = folder.Length > 0 ? folder + '\\' : "";
        var files = new List<ChosenFile>();
        foreach (var path in paths.Select(Path.GetFullPath).Select(Path.TrimEndingDirectorySeparator))
        {
            if (Directory.Exists(path))
            {
                // A whole drive has no name.
                var name = Path.GetFileName(path);
                var place = ImportRules.Roots.Contains(name, StringComparer.OrdinalIgnoreCase) ? "" : folder;
                Add(new DirectoryInfo(path), place + (name.Length > 0 ? name + '\\' : ""));
            }
            else
            {
                files.Add(new ChosenFile(
                    File.Exists(path) ? path : throw new FileNotFoundException(Texts.Get("imports.notOnDisk", ("path", path))),
                    folder + Path.GetFileName(path)));
            }
        }

        return files;

        void Add(DirectoryInfo from, string inside)
        {
            foreach (var entry in from.EnumerateFileSystemInfos().Where(entry => !entry.Name.StartsWith('.') && !MissingFiles.IsLink(entry)))
            {
                if (entry is DirectoryInfo sub)
                {
                    Add(sub, inside + sub.Name + '\\');
                }
                else
                {
                    files.Add(new ChosenFile(entry.FullName, inside + entry.Name));
                }
            }
        }
    });

    /// <summary>A file's bytes.</summary>
    /// <exception cref="RefusedException"><see cref="ImportsError.Disk"/>.</exception>
    public static byte[] Read(string path) => OnDisk(() => File.ReadAllBytes(path));

    /// <summary>Writes a file, over one that is there: the user was asked where it goes.</summary>
    /// <exception cref="RefusedException"><see cref="ImportsError.Disk"/>.</exception>
    public static void Write(string path, byte[] bytes) => OnDisk(() =>
    {
        File.WriteAllBytes(path, bytes);
        return true;
    });

    /// <summary>Writes a file below a folder, unless there is one: nobody was asked about that.</summary>
    /// <returns>Why it was not written, for the user; null when it was, or is there with the same in it.</returns>
    public static string? Write(string folder, string path, byte[] bytes)
    {
        // A map from elsewhere can name a file anything, also one outside the folder.
        if (!ImportPath.IsSafe(path) || MissingFiles.HasLink(folder, path))
        {
            return Texts.Get("imports.badPath", ("path", path));
        }

        try
        {
            var file = Path.Combine([folder, .. path.Split('\\')]);
            if (File.Exists(file))
            {
                return File.ReadAllBytes(file).AsSpan().SequenceEqual(bytes) ? null : Texts.Get("imports.thereAlready", ("path", file));
            }

            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllBytes(file, bytes);
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return exception.Message;
        }
    }

    private static T OnDisk<T>(Func<T> act)
    {
        try
        {
            return act();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            throw new RefusedException(ImportsError.Disk, exception.Message, exception);
        }
    }
}
