using IOPath = System.IO.Path;

namespace MoonwellEditor.Settings;

/// <summary>Reads and writes text files that other programs may hold or change meanwhile.</summary>
internal static class DiskText
{
    // A file that is held is read up to this many times, this far apart (150 ms in all) before it is given up on.
    private const int ReadAttempts = 4;
    private const int ReadPause = 50;

    /// <summary>Whether the disk did not allow something.</summary>
    public static bool IsOfTheDisk(Exception exception) => exception is IOException or UnauthorizedAccessException;

    /// <summary>Whether a path cannot name a file.</summary>
    public static bool IsOfThePath(Exception exception) => exception is ArgumentException or NotSupportedException;

    /// <summary>
    /// Reads a file. One that another program holds is tried again for a moment, as an editor or a scanner lets go quickly.
    /// </summary>
    /// <param name="path">The file's path.</param>
    /// <param name="text">Its text; null when it is not there.</param>
    /// <param name="patient">Whether one that is held is tried again.</param>
    /// <returns>False when the file is there but cannot be read.</returns>
    public static bool TryRead(string path, out string? text, bool patient = true)
    {
        text = null;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                text = File.ReadAllText(path);
                return true;
            }
            catch (Exception exception) when (
                exception is FileNotFoundException or DirectoryNotFoundException || IsOfThePath(exception))
            {
                return true;
            }
            catch (Exception exception) when (IsOfTheDisk(exception))
            {
                if (!patient || attempt == ReadAttempts)
                {
                    return false;
                }

                Thread.Sleep(ReadPause);
            }
        }
    }

    /// <summary>
    /// Writes a file, and makes its folder if that is not there. The text goes to a side file first, so a crash half way never leaves
    /// a broken file.
    /// </summary>
    /// <exception cref="IOException">It cannot be written; it is as it was.</exception>
    /// <exception cref="UnauthorizedAccessException">The same.</exception>
    public static void Write(string path, string text)
    {
        Directory.CreateDirectory(IOPath.GetDirectoryName(path)!);

        // A name of its own, so a second editor saving the same file never meets this one's half-written side file.
        var side = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(side, text);
            File.Move(side, path, true);
        }
        catch (Exception exception) when (IsOfTheDisk(exception))
        {
            try
            {
                File.Delete(side);
            }
            catch (Exception inner) when (IsOfTheDisk(inner))
            {
                // Left behind; it has a name of its own and nothing reads it.
            }

            throw;
        }
    }
}
