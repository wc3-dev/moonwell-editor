using System.Buffers.Binary;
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
        "txt", "slk", "j", "lua", "fdf", "toc", "ini", "json", "xml", "html", "md", "pld", "pkfx", "pkb",
    };

    private static readonly int LongestExtension = Extensions.Max(extension => extension.Length);

    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>The names in a text, each once. It can have the backslashes of a path doubled, as a script does.</summary>
    public static IReadOnlyCollection<string> Text(string text) => Bytes(Encoding.UTF8.GetBytes(text));

    /// <summary>The names in a file, each once: a text, or a model, which has them among its numbers.</summary>
    public static IReadOnlyCollection<string> Bytes(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith(Encoding.UTF8.Preamble))
        {
            bytes = bytes[Encoding.UTF8.Preamble.Length..];
        }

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
            var nonAscii = bytes[from..at].LastIndexOfAnyInRange((byte)0x80, byte.MaxValue);
            if (nonAscii >= 0)
            {
                names.Add(NameIn(bytes[(from + nonAscii + 1)..end]).Trim());
            }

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

        names.UnionWith(BehindNumbers(bytes).Where(name => name.Length > 0));
        return names;
    }

    /// <summary>
    /// A file with other names in it for some that it has. Each is as long as the one before, so that everything else stays in its place.
    /// </summary>
    /// <param name="bytes">What is in the file: a text, or a model.</param>
    /// <param name="stems">
    /// The names now by those before, all without their extensions. Letter case and the slashes make no difference.
    /// </param>
    /// <returns>A copy; the same bytes when it has none of the names.</returns>
    public static byte[] Renamed(byte[] bytes, IReadOnlyDictionary<string, string> stems)
    {
        var names = stems.Select(stem => (Before: Encoding.UTF8.GetBytes(stem.Key), Now: Encoding.UTF8.GetBytes(stem.Value))).ToList();
        if (names.Exists(name => name.Before.Length != name.Now.Length))
        {
            throw new ArgumentException("A name can only become one of the same length.", nameof(stems));
        }

        byte[]? changed = null;
        for (var at = 0; bytes.AsSpan(at).IndexOf((byte)'.') is >= 0 and var next; at++)
        {
            at += next;
            foreach (var (before, now) in names)
            {
                var start = at - before.Length;
                if (start >= 0 && IsAlike(bytes.AsSpan(start, before.Length), before) && Begins(start, before))
                {
                    changed ??= [.. bytes];
                    for (var letter = 0; letter < now.Length; letter++)
                    {
                        // A slash stays as it is there.
                        changed[start + letter] = now[letter] == (byte)'\\' ? bytes[start + letter] : now[letter];
                    }

                    break;
                }
            }
        }

        return changed ?? bytes;

        // A name in a folder can stand right behind a number, whose last byte can be a letter too. Of any other, a letter before it says
        // that it is the end of a longer one.
        bool Begins(int start, byte[] name) => start == 0 || (bytes[start - 1] is not ((byte)'\\' or (byte)'/')
            && (name.Contains((byte)'\\') || !IsOfName(bytes[start - 1])));

        static bool IsAlike(ReadOnlySpan<byte> one, byte[] other)
        {
            for (var letter = 0; letter < one.Length; letter++)
            {
                if (Plain(one[letter]) != Plain(other[letter]))
                {
                    return false;
                }
            }

            return true;
        }

        static byte Plain(byte letter) => letter is >= (byte)'A' and <= (byte)'Z' ? (byte)(letter + 32)
            : letter == (byte)'/' ? (byte)'\\' : letter;
    }

    /// <summary>Whether a whole text can be a file's path: one with a folder, or with an extension that the game knows.</summary>
    public static bool IsPath(string text) =>
        text.AsSpan().ContainsAny('/', '\\') || Extensions.Contains(Path.GetExtension(text).TrimStart('.'));

    private static string Decode(ReadOnlySpan<byte> bytes)
    {
        try
        {
            return StrictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1.GetString(bytes);
        }
    }

    private static string NameIn(ReadOnlySpan<byte> bytes) =>
        Decode(bytes).Replace(@"\\", @"\", StringComparison.Ordinal);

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

    // The paths that a model has right behind a number, whose last bytes can be letters too: those of what an emitter gives off, and of
    // what an attachment point has on it. They are found by their places.
    private static List<string> BehindNumbers(ReadOnlySpan<byte> bytes)
    {
        const int longest = 260;
        var names = new List<string>();
        if (!bytes.StartsWith("MDLX"u8))
        {
            return names;
        }

        // The file is chunks of a name, a size and what is in it. These two have one thing after another, each with its size, that of what
        // it has in common with all things of a model, and that. An emitter has four numbers before its path.
        for (var rest = bytes[4..]; rest.Length >= 8 && Part(rest[4..], from: 4, before: 0) is { } size; rest = rest[(8 + size)..])
        {
            var numbers = rest.StartsWith("PREM"u8) ? 16 : rest.StartsWith("ATCH"u8) ? 0 : -1;
            var things = numbers < 0 ? [] : rest.Slice(8, size);
            while (Part(things, from: 0, before: 8) is { } length)
            {
                var thing = things[..length];
                things = things[length..];
                if (Part(thing[4..], from: 0, before: 4) is { } common && thing.Length >= 4 + common + numbers + longest)
                {
                    var path = thing.Slice(4 + common + numbers, longest);
                    names.Add(Decode(path.IndexOf((byte)0) is >= 0 and var end ? path[..end] : path).Trim());
                }
            }
        }

        return names;

        // The size that stands at the beginning, of what comes after `from` bytes; null where there is not so much, or less than `before`.
        static int? Part(ReadOnlySpan<byte> bytes, int from, int before) =>
            BinaryPrimitives.TryReadUInt32LittleEndian(bytes, out var size) && size >= before && size <= bytes.Length - from ? (int)size : null;
    }

    private static bool IsOfName(byte letter) =>
        (letter is >= (byte)' ' and <= (byte)'~' || letter >= 0x80) && !"<>:\"|?*=,".Contains((char)letter);
}
