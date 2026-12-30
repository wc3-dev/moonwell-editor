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
}
