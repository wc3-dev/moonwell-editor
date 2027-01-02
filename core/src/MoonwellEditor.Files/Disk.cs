namespace MoonwellEditor.Files;

/// <summary>Files on the computer's disk, as every part of the editor uses them.</summary>
public static class Disk
{
    /// <summary>Deletes a file when it can. One that stays is no trouble: it goes another time, or something worse is told of.</summary>
    /// <param name="path">Its path.</param>
    public static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    /// <summary>
    /// Whether two paths lead to the same file, as they can through a link or another name of the drive: then nobody can open it by the one
    /// while it is open for nobody else by the other.
    /// </summary>
    /// <param name="path">The path of a file that is about to be written over, which can be of none.</param>
    /// <param name="other">The path of a file that is there.</param>
    /// <exception cref="IOException">Another program has the first one.</exception>
    public static bool IsSameFile(string path, string other)
    {
        const int SharingViolation = 32;
        if (!File.Exists(path))
        {
            return false;
        }

        using var alone = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
        try
        {
            using var second = new FileStream(other, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return false;
        }
        catch (IOException exception) when ((exception.HResult & 0xFFFF) == SharingViolation)
        {
            return true;
        }
    }
}
