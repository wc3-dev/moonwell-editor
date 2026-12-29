using System.Text;

namespace MoonwellEditor.Files;

/// <summary>The game's INI-like text files: World Editor's data (<c>UI\WorldEditData.txt</c>) and its strings.</summary>
public static class GameText
{
    /// <summary>The value of the first <paramref name="key"/> in <c>[<paramref name="section"/>]</c>; null when none.</summary>
    public static string? Entry(string text, string section, string key)
    {
        foreach (var (lineSection, lineKey, value) in Lines(text))
        {
            if (lineSection == section && lineKey == key)
            {
                return value;
            }
        }

        return null;
    }

    /// <summary>
    /// Each <c>KEY=text</c> line of a strings file, whatever its section, its text without quotes; the first of a key
    /// counts, in any case. A text that is the key of another string is that one's.
    /// </summary>
    public static Dictionary<string, string> Strings(byte[]? bytes)
    {
        var strings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (bytes != null)
        {
            foreach (var (_, key, value) in Lines(Encoding.UTF8.GetString(bytes)))
            {
                strings.TryAdd(key, Unquoted(value));
            }
        }

        foreach (var key in strings.Keys.ToList())
        {
            // The game's own name one other. The limit is for two that name each other.
            for (var follows = 0; follows < 8 && strings.TryGetValue(strings[key], out var other); follows++)
            {
                strings[key] = other;
            }
        }

        return strings;
    }

    private static IEnumerable<(string Section, string Key, string Value)> Lines(string text)
    {
        var section = "";
        foreach (var raw in text.TrimStart('﻿').Split('\n'))
        {
            var line = raw.Trim();
            if (line.StartsWith('['))
            {
                section = line.TrimStart('[').TrimEnd(']');
                continue;
            }

            var equals = line.IndexOf('=');
            if (equals > 0 && !line.StartsWith("//", StringComparison.Ordinal))
            {
                yield return (section, line[..equals].TrimEnd(), line[(equals + 1)..].TrimStart());
            }
        }
    }

    /// <summary>A text without its quotes; the game's files leave some closing quotes out.</summary>
    public static string Unquoted(string text) => text.StartsWith('"') ? text[1..].TrimEnd('"') : text;
}
