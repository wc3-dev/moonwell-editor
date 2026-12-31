using War3Net.CodeAnalysis;

namespace MoonwellEditor.MapScript;

/// <summary>Writes the script's lines, in JASS first and for a Lua map as World Editor's Lua of that.</summary>
internal static class ScriptLines
{
    /// <summary>The lines a writer is given.</summary>
    public static List<string> Of(Action<IndentedTextWriter> write)
    {
        using var text = new StringWriter { NewLine = "\n" };
        using var writer = new IndentedTextWriter(text);
        write(writer);
        writer.Flush();
        var lines = text.ToString().Split('\n').ToList();
        if (lines[^1].Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        return lines;
    }

    /// <summary>A section's functions, each with a blank line after it, in the map's language.</summary>
    public static List<string> Functions(PlacedFiles files, Action<IndentedTextWriter> write)
    {
        var lines = Of(write);
        return files.Lua ? Blanks(new JassToLua(ScriptTypes.Read()).Lines(lines)) : lines;
    }

    /// <summary>The declarations of variables without a value, in the map's language.</summary>
    public static List<string> Variables(PlacedFiles files, string type, IEnumerable<string> names) =>
        [.. names.Select(name => files.Lua ? $"{name} = nil" : $"    {type,-23} {name,-26} = null")];

    // World Editor's Lua keeps one blank line in a function, after its locals where it has some, and one after each function.
    private static List<string> Blanks(List<string> lines)
    {
        var kept = new List<string>();
        var depth = 0;
        var blank = false;
        foreach (var line in lines)
        {
            var text = line.Trim();
            if (text.Length == 0)
            {
                if (depth > 0 && !blank && kept[^1].TrimStart().StartsWith("local ", StringComparison.Ordinal))
                {
                    kept.Add("");
                    blank = true;
                }

                continue;
            }

            kept.Add(line);
            if (Script.IsFunction(text))
            {
                (depth, blank) = (1, false);
            }
            else if (Script.OpensBlock(text))
            {
                depth++;
            }
            else if (text == "end" && --depth == 0)
            {
                kept.Add("");
            }
        }

        return kept;
    }
}
