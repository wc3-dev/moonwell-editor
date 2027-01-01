using System.Text.RegularExpressions;

namespace MoonwellEditor.MapScript;

/// <summary>What of a script's text is code.</summary>
public static partial class ScriptCode
{
    /// <summary>
    /// Lines of a script, in Lua or else in JASS, without their comments and strings. It has as many lines: one that goes on over
    /// several leaves their ends.
    /// </summary>
    public static string Of(IEnumerable<string> lines, bool lua) =>
        (lua ? LuaText() : JassText()).Replace(string.Join('\n', lines), left => " " + new string('\n', left.ValueSpan.Count('\n')));

    /// <summary>The names of the functions that some lines of a script have.</summary>
    public static HashSet<string> FunctionsIn(IEnumerable<string> lines, bool lua) =>
        Function().Matches(Of(lines, lua)).Select(match => match.Groups[1].Value).ToHashSet(StringComparer.Ordinal);

    /// <summary>The names of the functions that some lines of JASS call, or give to another.</summary>
    public static HashSet<string> CallsIn(IEnumerable<string> lines) =>
        Call().Matches(Of(lines, lua: false)).Select(match => match.Groups[1].Value).ToHashSet(StringComparer.Ordinal);

    /// <summary>A name for a comment: the rest of one with a line break, which another program can give it, would be code.</summary>
    public static string OneLine(string name) => name.ReplaceLineEndings(" ");

    /// <summary>
    /// JASS that War3Net's parser gets through when the game does: it does not know the operator <c>%</c>, and gets one of the same rank.
    /// </summary>
    public static string ForWar3Net(string jass) => ModuloOrText().Replace(jass, found => found.Value == "%" ? "/" : found.Value);

    /// <summary>
    /// Whether some JASS has more in one another than War3Net's parser is given: it calls itself for each bracket, block and operator, and a
    /// stack that overflows ends the program. That takes some 500 brackets or 6,000 operators. Real maps have up to 6 and 51.
    /// </summary>
    /// <param name="jass">The JASS.</param>
    /// <param name="mostInside">How many brackets and blocks it can have in one another.</param>
    public static bool IsTooDeep(string jass, int mostInside = 300)
    {
        const int MostOperators = 1000;
        var (inside, operators) = (0, 0);
        foreach (var match in Nesting().EnumerateMatches(jass))
        {
            switch (jass.AsSpan(match.Index, match.Length))
            {
                case "(" or "[" or "if" or "loop":
                    inside++;
                    break;
                case ")" or "]" or "endif" or "endloop":
                    inside = Math.Max(inside - 1, 0);
                    break;
                case "\n":
                    operators = 0;
                    break;
                case ['/', '/', ..] or ['"', ..] or ['\'', ..]:
                    break;
                default:
                    operators++;
                    break;
            }

            if (inside > mostInside || operators > MostOperators)
            {
                return true;
            }
        }

        return false;
    }

    // Comments, strings and ids are in it for what they have inside to be left out. An id is as the parser takes it, with up to four characters.
    [GeneratedRegex(
        """//[^\r\n]*|"[^"\\]*(?:\\.[^"\\]*)*"?|'(?:\\.|[^'\n]{1,4})'|[()\[\]\n+*/%<>=!-]|\b(?:if|endif|loop|endloop|and|or|not)\b""",
        RegexOptions.Singleline)]
    private static partial Regex Nesting();

    // What stands before a ( and is no name of a function is a word of the language.
    [GeneratedRegex(@"(?<![\w.])(?!(?:if|elseif|exitwhen|return|and|or|not|set)\b)([A-Za-z]\w*)\s*\(|\bfunction\s+(?<1>\w+)(?!\w|\s+takes\b)")]
    private static partial Regex Call();

    [GeneratedRegex("""%|//[^\n]*|"[^"\\]*(?:\\.[^"\\]*)*"?|'[^'\n]*'""", RegexOptions.Singleline)]
    private static partial Regex ModuloOrText();

    [GeneratedRegex(@"\bfunction\s+([\w.:]+)")]
    private static partial Regex Function();

    // A string can have a line's end in it. What has a string's quote in it, but is none, is an object's id: 'A"00'. One that never ends
    // goes to the end, or each quote in it would be looked at as the start of another.
    [GeneratedRegex("""//[^\n]*|"[^"\\]*(?:\\.[^"\\]*)*"?|'[^'\n]*'""", RegexOptions.Singleline)]
    private static partial Regex JassText();

    // Comments and strings in brackets go on over several lines: --[[ ]], [==[ ]==]. A string in quotes that never ends goes to the end of its
    // line, for the same reason as in JASS.
    [GeneratedRegex(
        """--\[(=*)\[.*?\]\1\]|--[^\n]*|\[(=*)\[.*?\]\2\]|"[^"\\\n]*(?:\\.[^"\\\n]*)*"?|'[^'\\\n]*(?:\\.[^'\\\n]*)*'?""",
        RegexOptions.Singleline)]
    private static partial Regex LuaText();
}
