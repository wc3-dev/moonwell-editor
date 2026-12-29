using System.Text;
using IOPath = System.IO.Path;

namespace MoonwellEditor.Settings;

/// <summary>Reads and writes text files that other programs may hold or change meanwhile.</summary>
internal static class DiskText
{
    // A file that is held is read or replaced up to this many times, this far apart (150 ms in all) before it is given up on.
    private const int Attempts = 4;
    private const int Pause = 50;

    // It throws for what is no UTF-8. A byte order mark is found all the same.
    private static readonly UTF8Encoding Utf8 = new(false, throwOnInvalidBytes: true);

    // What programs from before UTF-8 save in: the computer's own code page.
    private static readonly Encoding Ansi = CodePagesEncodingProvider.Instance.GetEncoding(0) ?? Encoding.Latin1;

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
                text = TextOf(File.ReadAllBytes(path));
                return true;
            }
            catch (Exception exception) when (
                exception is FileNotFoundException or DirectoryNotFoundException || IsOfThePath(exception))
            {
                return true;
            }
            catch (Exception exception) when (IsOfTheDisk(exception))
            {
                if (!patient || attempt == Attempts)
                {
                    return false;
                }

                Thread.Sleep(Pause);
            }
        }
    }

    /// <summary>
    /// Writes a file, and makes its folder if that is not there. The text goes to a side file first, so a crash half way never leaves
    /// a broken file. One that another program holds is tried again for a moment, and of a link the file that it leads to is written.
    /// </summary>
    /// <exception cref="IOException">It cannot be written; it is as it was.</exception>
    /// <exception cref="UnauthorizedAccessException">The same.</exception>
    public static void Write(string path, string text) => Write(path, text, patient: true);

    /// <summary>
    /// Writes a file as <see cref="Write(string, string)"/> does, unless it has another text than the one that the new text was made
    /// from. It is looked at again before each try: a program that holds the file can be saving it.
    /// </summary>
    /// <param name="path">The file's path.</param>
    /// <param name="from">The text that the new one was made from; null when there was no file.</param>
    /// <param name="text">The new text.</param>
    /// <param name="there">The text that is there in place of <paramref name="from"/>; null when there is no file.</param>
    /// <returns>Whether the file has the new text now.</returns>
    /// <exception cref="IOException">It cannot be read or written; it is as it was.</exception>
    /// <exception cref="UnauthorizedAccessException">The same.</exception>
    public static bool TryChange(string path, string? from, string text, out string? there)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                if (!TryRead(path, out there, patient: false))
                {
                    throw new IOException($"{IOPath.GetFileName(path)} is there but cannot be read, so it is left as it is.");
                }

                if (there == from && there != text)
                {
                    Write(path, text, patient: false);
                    return true;
                }

                return there == text;
            }
            catch (Exception exception) when (IsOfTheDisk(exception) && attempt < Attempts)
            {
                Thread.Sleep(Pause);
            }
        }
    }

    private static void Write(string path, string text, bool patient)
    {
        path = TargetOf(path) ?? path;
        Directory.CreateDirectory(IOPath.GetDirectoryName(path)!);

        // A name of its own, so a second editor saving the same file never meets this one's half-written side file.
        var side = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(side, text);
            Replace(side, path, patient);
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

    /// <summary>The file that a symbolic link leads to in the end; null for a file that is none, or is not there.</summary>
    /// <exception cref="IOException">It cannot be told.</exception>
    /// <exception cref="UnauthorizedAccessException">The same.</exception>
    public static string? TargetOf(string path) =>
        new FileInfo(path) is { LinkTarget: not null } link ? link.ResolveLinkTarget(returnFinalTarget: true)?.FullName : null;

    private static string TextOf(byte[] bytes)
    {
        try
        {
            using var reader = new StreamReader(new MemoryStream(bytes), Utf8);
            return reader.ReadToEnd();
        }
        catch (DecoderFallbackException)
        {
            return Ansi.GetString(bytes);
        }
    }

    private static void Replace(string side, string path, bool patient)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                File.Move(side, path, true);
                return;
            }
            catch (Exception exception) when (IsOfTheDisk(exception) && patient && attempt < Attempts)
            {
                Thread.Sleep(Pause);
            }
        }
    }
}
