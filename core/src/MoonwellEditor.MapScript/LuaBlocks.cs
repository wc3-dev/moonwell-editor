using System.Text.RegularExpressions;

namespace MoonwellEditor.MapScript;

/// <summary>Where a function of a Lua script ends.</summary>
internal static partial class LuaBlocks
{
    /// <summary>
    /// The line with the <c>end</c> of the function that starts at a line; -1 when there is none. World Editor's Lua has no indent, and
    /// what others put into it can open a block in any way, so its words are counted, but for those in comments and strings.
    /// </summary>
    public static int EndOf(IReadOnlyList<string> lines, int function)
    {
        var depth = 0;
        var elseif = false;

        // What ends the comment or string in brackets that a line is in; null for none.
        string? close = null;

        // The quote of a string that a \ at the end of a line takes on into the next one, where it counts as begun anew.
        var quote = "";
        for (var i = function; i < lines.Count; i++)
        {
            var line = quote + lines[i];
            quote = "";
            var at = 0;
            while (at < line.Length)
            {
                if (close != null)
                {
                    var end = line.IndexOf(close, at, StringComparison.Ordinal);
                    if (end < 0)
                    {
                        break;
                    }

                    at = end + close.Length;
                    close = null;
                }

                if (Token().Match(line, at) is not { Success: true } token)
                {
                    break;
                }

                at = token.Index + token.Length;
                close = token.Groups["level"] is { Success: true } level ? $"]{level.Value}]" : null;
                quote = token.Groups["on"].Success ? token.Value[..1] : "";
                switch (token.Value)
                {
                    case "function" or "do" or "repeat":
                        depth++;
                        break;
                    case "then":
                        // The one after an elseif goes on with the block there is.
                        depth += elseif ? 0 : 1;
                        elseif = false;
                        break;
                    case "elseif":
                        elseif = true;
                        break;
                    case "end" or "until":
                        depth--;
                        if (depth == 0)
                        {
                            return i;
                        }

                        break;
                }
            }
        }

        return -1;
    }

    // A word, or what hides some: a string, a comment, and the start of either in brackets.
    [GeneratedRegex("""(?:--)?\[(?<level>=*)\[|--.*|"(?:\\.|[^"\\])*(?:"|(?<on>\\$))?|'(?:\\.|[^'\\])*(?:'|(?<on>\\$))?|\w+""")]
    private static partial Regex Token();
}
