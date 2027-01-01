using System.Text;
using War3Net.IO.Mpq;

namespace MoonwellEditor.Files;

/// <summary>
/// What counts as a file that a map does not have, though its list of imports or its data name it: one by a name that no file of such a
/// map can have, and, for whoever can do without it, one that cannot be read. One such file never keeps the others from being
/// shown, saved or packed.
/// <para>
/// A map's store goes by the names itself (<see cref="IMapStore.Read"/>). It throws for a file that cannot be read: only who asks
/// knows whether that is as good as none (<see cref="OrNull"/>, <see cref="IMapStore.ReadReadable"/>), or would lose what is in it.
/// </para>
/// </summary>
public static class MissingFiles
{
    /// <summary>What a map's file has in it, for whoever can do without it: null for one that cannot be read too.</summary>
    /// <param name="read">Reads it from the map.</param>
    public static byte[]? OrNull(Func<byte[]?> read) => TryRead(read, out var bytes) ? bytes : null;

    /// <summary>Reads what a map's file has in it; false for one that cannot be read, which is not the same as none.</summary>
    /// <param name="read">Reads it from the map.</param>
    /// <param name="bytes">What is in it; null when the map does not have it.</param>
    public static bool TryRead(Func<byte[]?> read, out byte[]? bytes)
    {
        try
        {
            bytes = read();
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or MapArchiveException)
        {
            bytes = null;
            return false;
        }
    }

    /// <summary>
    /// Whether an archive can have a file by a name. It has a name as the hash of its bytes in UTF-8, and Windows lets a file be called
    /// by half a letter (of a pair of surrogates), which has none.
    /// </summary>
    internal static bool CanArchiveHold(string name) => Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(name)) == name;

    /// <summary>What an archive has a file's name as; null for a name that none in it can have.</summary>
    internal static ulong? HashOf(string name) => CanArchiveHold(name) ? MpqHash.GetHashedFileName(name) : null;

    /// <summary>
    /// The files below a folder whose names do not start with a dot, following directory links while skipping any link that leads back
    /// to a folder already above it.
    /// </summary>
    /// <param name="folder">The root folder.</param>
    public static IEnumerable<(FileInfo File, string Name)> FilesIn(string folder)
    {
        var root = new DirectoryInfo(folder);
        var above = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { RealPath(root) };
        return Walk(root, "", above);

        static IEnumerable<(FileInfo, string)> Walk(DirectoryInfo from, string inside, HashSet<string> above)
        {
            foreach (var entry in from.EnumerateFileSystemInfos().Where(entry => !entry.Name.StartsWith('.')))
            {
                var name = inside + entry.Name;
                if (entry is FileInfo file)
                {
                    yield return (file, name);
                }
                else if (entry is DirectoryInfo sub)
                {
                    string real;
                    try
                    {
                        real = RealPath(sub);
                    }
                    catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                    {
                        continue;
                    }

                    if (!above.Add(real))
                    {
                        continue;
                    }

                    try
                    {
                        foreach (var found in Walk(sub, name + '\\', above))
                        {
                            yield return found;
                        }
                    }
                    finally
                    {
                        above.Remove(real);
                    }
                }
            }
        }

        static string RealPath(DirectoryInfo directory) =>
            Path.TrimEndingDirectorySeparator(
                (directory.LinkTarget != null ? directory.ResolveLinkTarget(returnFinalTarget: true)?.FullName : null)
                ?? directory.FullName);
    }

    /// <summary>The full path of a file below a folder; null for a name that no file there can have, or that leads out of it.</summary>
    internal static string? PathIn(string folder, string name)
    {
        var parts = name.Split('\\');
        return parts.All(part => part.Length > 0 && part is not ("." or "..") && part.IndexOfAny(Path.GetInvalidFileNameChars()) < 0)
            ? Path.Combine([folder, .. parts])
            : null;
    }
}
