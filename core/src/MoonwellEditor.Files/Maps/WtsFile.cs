using System.Text;

namespace MoonwellEditor.Files;

/// <summary>
/// A map's <c>war3map.wts</c> strings file. The file is kept as the bytes that were read, plus where each entry's text
/// sits in them; <see cref="ToBytes"/> writes every byte back as read except the text of entries that were set. That
/// keeps the byte order mark, the line ends, comments and any spacing World Editor wrote (War3Net loses the first two).
/// Entries that are added come after all of it.
/// </summary>
public sealed class WtsFile
{
    /// <summary>What it is called in a map.</summary>
    public const string FileName = "war3map.wts";

    private const string TriggerPrefix = "TRIGSTR_";
    private static readonly UTF8Encoding Utf8 = new(false);

    private readonly byte[] _original;
    private readonly byte[] _lineEnd;
    private readonly List<Entry> _entries;

    // The first entry of each number.
    private readonly Dictionary<int, Entry> _byNumber = [];

    // The lines of those that were added, by their numbers, each higher than any that was read.
    private readonly SortedDictionary<int, string[]> _added = [];

    private WtsFile(byte[] original, byte[] lineEnd, List<Entry> entries)
    {
        _original = original;
        _lineEnd = lineEnd;
        _entries = entries;
        foreach (var entry in entries)
        {
            _byNumber.TryAdd(entry.Number, entry);
        }
    }

    /// <summary>A file without entries, as World Editor starts one.</summary>
    public static WtsFile New() => new([.. Encoding.UTF8.Preamble], "\r\n"u8.ToArray(), []);

    /// <summary>
    /// Reads a strings file. An entry is a <c>STRING n</c> line, optional <c>//</c> comment lines, a <c>{</c> line, the
    /// text, and a <c>}</c> line. Anything else is kept as it is but is not an entry.
    /// </summary>
    public static WtsFile Read(byte[] bytes)
    {
        var original = (byte[])bytes.Clone();
        var lines = SplitLines(original);

        // The first line's own line end is the file's; a file with none uses CRLF.
        var lineEnd = lines.Count > 0 && lines[0].End < lines[0].Next
            ? original[lines[0].End..lines[0].Next]
            : "\r\n"u8.ToArray();

        // Behind the last end there is no entry, and each start there would have the rest of the file looked through for one.
        var last = lines.FindLastIndex(line => LineText(original, line) == "}");
        var entries = new List<Entry>();
        var index = 0;
        while (index < last)
        {
            var number = EntryNumber(original, lines[index]);
            var found = number is null ? null : FindBody(original, lines, index, number.Value);
            if (found is null)
            {
                index++;
                continue;
            }

            entries.Add(found.Value.Entry);
            index = found.Value.NextLine;
        }

        return new WtsFile(original, lineEnd, entries);
    }

    /// <summary>Whether it is one of <see cref="New"/> to which nothing was added.</summary>
    public bool IsNew => _original.Length <= Encoding.UTF8.Preamble.Length && _added.Count == 0;

    /// <summary>
    /// The text of entry <paramref name="number"/>, with its lines joined by <c>\n</c>; null when there is no such
    /// entry. When a number appears twice, the first is the one used.
    /// </summary>
    public string? Get(int number)
    {
        if (_added.TryGetValue(number, out var added))
        {
            return string.Join("\n", added);
        }

        var entry = Find(number);
        if (entry is null)
        {
            return null;
        }

        if (entry.NewLines is not null)
        {
            return string.Join("\n", entry.NewLines);
        }

        return Utf8.GetString(TextOf(entry)).Replace("\r\n", "\n");
    }

    /// <summary>
    /// Replaces the text of entry <paramref name="number"/>; lines in <paramref name="text"/> (split on <c>\n</c> or
    /// <c>\r\n</c>) are joined with the file's line end. Returns false, and changes nothing, when there is no such
    /// entry or when a line of the text is a lone <c>}</c>, which the format cannot hold.
    /// </summary>
    public bool Set(int number, string text)
    {
        var entry = Find(number);
        if ((entry is null && !_added.ContainsKey(number)) || LinesOf(text) is not { } lines)
        {
            return false;
        }

        if (entry is null)
        {
            _added[number] = lines;
        }
        else
        {
            entry.NewLines = lines;
        }

        return true;
    }

    /// <summary>
    /// Adds an entry with the next number after the highest there is, and gives that; null, and nothing is added, when the format cannot
    /// hold the text (<see cref="Set"/>).
    /// </summary>
    public int? Add(string text)
    {
        if (LinesOf(text) is not { } lines)
        {
            return null;
        }

        var highest = _byNumber.Keys.Concat(_added.Keys).DefaultIfEmpty(-1).Max();
        if (highest == int.MaxValue)
        {
            return null;
        }

        _added[highest + 1] = lines;
        return highest + 1;
    }

    /// <summary>Takes away an entry that was added.</summary>
    public void Remove(int number) => _added.Remove(number);

    /// <summary>What entry <paramref name="number"/> holds now, for <see cref="Restore"/>.</summary>
    public string[]? Held(int number) => _added.GetValueOrDefault(number) ?? Find(number)?.NewLines;

    /// <summary>Puts back what <see cref="Held"/> gave, so an entry as read is written as its bytes were.</summary>
    public void Restore(int number, string[]? held)
    {
        if (Find(number) is { } entry)
        {
            entry.NewLines = held;
        }
        else if (held != null)
        {
            _added[number] = held;
        }
    }

    /// <summary>The file's bytes: as read, except for the text of entries that were set, and with those that were added.</summary>
    public byte[] ToBytes()
    {
        var output = new List<byte>(_original.Length);
        var position = 0;
        foreach (var entry in _entries)
        {
            if (entry.NewLines is null)
            {
                continue;
            }

            output.AddRange(_original.AsSpan(position, entry.Start - position).ToArray());
            foreach (var line in entry.NewLines)
            {
                output.AddRange(Utf8.GetBytes(line));
                output.AddRange(_lineEnd);
            }

            position = entry.End;
        }

        output.AddRange(_original.AsSpan(position).ToArray());
        if (_added.Count > 0 && output.Count > Encoding.UTF8.Preamble.Length && output[^1] != '\n')
        {
            output.AddRange(_lineEnd);
        }

        foreach (var (number, lines) in _added)
        {
            foreach (var line in (string[])[$"STRING {number}", "{", .. lines, "}", ""])
            {
                output.AddRange(Utf8.GetBytes(line));
                output.AddRange(_lineEnd);
            }
        }

        return output.ToArray();
    }

    /// <summary>
    /// The number in a trigger string such as <c>TRIGSTR_016</c> (16); null when <paramref name="value"/> is not one.
    /// </summary>
    public static int? TriggerString(string value)
    {
        if (!value.StartsWith(TriggerPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var digits = value[TriggerPrefix.Length..];
        if (digits.Length == 0 || !digits.All(char.IsAsciiDigit))
        {
            return null;
        }

        return int.TryParse(digits, out var number) ? number : null;
    }

    // The lines of a text; null when one of them is the mark of an entry's end.
    private static string[]? LinesOf(string text)
    {
        var lines = text.Replace("\r\n", "\n").Split('\n');
        return lines.Any(line => line.Trim() == "}") ? null : lines;
    }

    private Entry? Find(int number) => _byNumber.GetValueOrDefault(number);

    /// <summary>The entry's text as read: the body lines without the last line end.</summary>
    private byte[] TextOf(Entry entry)
    {
        var span = _original.AsSpan(entry.Start, entry.End - entry.Start);
        if (span.EndsWith("\r\n"u8))
        {
            span = span[..^2];
        }
        else if (span.EndsWith("\n"u8))
        {
            span = span[..^1];
        }

        return span.ToArray();
    }

    private static int? EntryNumber(byte[] bytes, Line line)
    {
        var text = LineText(bytes, line);
        if (!text.StartsWith("STRING ", StringComparison.Ordinal))
        {
            return null;
        }

        var digits = text["STRING ".Length..].Trim();
        return digits.Length > 0 && digits.All(char.IsAsciiDigit) && int.TryParse(digits, out var number)
            ? number
            : null;
    }

    private static (Entry Entry, int NextLine)? FindBody(byte[] bytes, List<Line> lines, int stringLine, int number)
    {
        var brace = stringLine + 1;
        while (brace < lines.Count && LineText(bytes, lines[brace]).StartsWith("//", StringComparison.Ordinal))
        {
            brace++;
        }

        if (brace >= lines.Count || LineText(bytes, lines[brace]) != "{")
        {
            return null;
        }

        for (var close = brace + 1; close < lines.Count; close++)
        {
            if (LineText(bytes, lines[close]) == "}")
            {
                return (new Entry(number, lines[brace].Next, lines[close].Start), close + 1);
            }
        }

        return null;
    }

    /// <summary>A line's text without surrounding spaces; a byte order mark at the file's start is not text.</summary>
    private static string LineText(byte[] bytes, Line line) =>
        Utf8.GetString(bytes, line.Start, line.End - line.Start).Trim().TrimStart('﻿');

    private static List<Line> SplitLines(byte[] bytes)
    {
        var lines = new List<Line>();
        var start = 0;
        while (start < bytes.Length)
        {
            var newline = Array.IndexOf(bytes, (byte)'\n', start);
            if (newline < 0)
            {
                lines.Add(new Line(start, bytes.Length, bytes.Length));
                break;
            }

            var end = newline > start && bytes[newline - 1] == (byte)'\r' ? newline - 1 : newline;
            lines.Add(new Line(start, end, newline + 1));
            start = newline + 1;
        }

        return lines;
    }

    /// <summary>A line: where its text starts and ends, and where the next line starts (after the line end).</summary>
    private readonly record struct Line(int Start, int End, int Next);

    private sealed class Entry(int number, int start, int end)
    {
        public int Number { get; } = number;

        /// <summary>Where the body starts: the first byte after the <c>{</c> line.</summary>
        public int Start { get; } = start;

        /// <summary>Where the body ends: the first byte of the <c>}</c> line.</summary>
        public int End { get; } = end;

        /// <summary>The lines set with <see cref="Set"/>; null while the entry is as read.</summary>
        public string[]? NewLines { get; set; }
    }
}
