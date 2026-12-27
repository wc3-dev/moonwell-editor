using System.Text;

namespace MoonwellEditor.Session;

/// <summary>Finds the names of files in a script, a text or a model, by their extensions.</summary>
public static class FileNamesIn
{
    // The game takes no longer path.
    private const int Longest = 259;

    private static readonly HashSet<string> Extensions = new(StringComparer.OrdinalIgnoreCase)
    {
        "mdl", "mdx", "blp", "dds", "tga", "png", "jpg", "jpeg", "bmp", "tif", "tiff", "gif", "wav", "mp3", "ogg", "flac", "ai", "wai",
        "txt", "slk", "j", "lua", "fdf", "toc", "ini", "json", "xml", "html", "md", "pld",
    };

    private static readonly int LongestExtension = Extensions.Max(extension => extension.Length);

    /// <summary>The names in a text, each once. It can have the backslashes of a path doubled, as a script does.</summary>
    public static IReadOnlyCollection<string> Text(string text) => Bytes(Encoding.Latin1.GetBytes(text));

    /// <summary>The names in a file, each once: a text, or a model, which has them among its numbers.</summary>
    public static IReadOnlyCollection<string> Bytes(ReadOnlySpan<byte> bytes)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var at = 0; bytes[at..].IndexOf((byte)'.') is >= 0 and var next; at++)
        {
            at += next;
            var end = at + 1;
            while (end < bytes.Length && end - at <= LongestExtension + 1 && char.IsAsciiLetterOrDigit((char)bytes[end]))
            {
                end++;
            }

            if (!Extensions.Contains(Encoding.Latin1.GetString(bytes[(at + 1)..end])))
            {
                continue;
            }

            var from = at;
            while (from > 0 && at - from < Longest && IsOfName(bytes[from - 1]))
            {
                from--;
            }

            var name = NameIn(bytes[from..end]);
            names.Add(name.Trim());
            if (BetweenQuotes(bytes, at, end) is var start and >= 0 && start < from)
            {
                names.Add(NameIn(bytes[start..end]).Trim());
            }

            // Lua can have a text between the first two, and a list of music has the last between its files. A name can have each in it.
            foreach (var mark in new[] { "'", "[[", ";" })
            {
                if (name.LastIndexOf(mark, StringComparison.Ordinal) is >= 0 and var before)
                {
                    names.Add(name[(before + mark.Length)..].Trim());
                }
            }
        }

        return names;
    }

    /// <summary>Whether a whole text can be a file's path: one with a folder, or with an extension that the game knows.</summary>
    public static bool IsPath(string text) =>
        text.AsSpan().ContainsAny('/', '\\') || Extensions.Contains(Path.GetExtension(text).TrimStart('.'));

    private static string NameIn(ReadOnlySpan<byte> bytes) =>
        Encoding.Latin1.GetString(bytes).Replace(@"\\", @"\", StringComparison.Ordinal);

    // Where a name starts that is a whole text of a script. It can have a comma or an equals sign, which end any other. -1 when the quote
    // behind the name has none before it.
    private static int BetweenQuotes(ReadOnlySpan<byte> bytes, int dot, int end)
    {
        var quote = end == bytes.Length ? '\0' : (char)bytes[end];
        if (quote is not ('"' or '\'' or ']'))
        {
            return -1;
        }

        var opens = (byte)(quote == ']' ? '[' : quote);
        for (var at = dot; at > 0 && dot - at < Longest; at--)
        {
            var letter = bytes[at - 1];
            if (letter == opens)
            {
                return at;
            }

            if (!IsOfName(letter) && letter is not ((byte)',' or (byte)'='))
            {
                break;
            }
        }

        return -1;
    }

    private static bool IsOfName(byte letter) => letter is >= (byte)' ' and <= (byte)'~' && !"<>:\"|?*=,".Contains((char)letter);
}
