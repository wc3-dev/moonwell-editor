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

    [GeneratedRegex(@"\bfunction\s+([\w.:]+)")]
    private static partial Regex Function();

    // A string can have a line's end in it. What has a string's quote in it, but is none, is an object's id: 'A"00'.
    [GeneratedRegex("""//[^\n]*|"[^"\\]*(?:\\.[^"\\]*)*"|'[^'\n]*'""", RegexOptions.Singleline)]
    private static partial Regex JassText();

    // Comments and strings in brackets go on over several lines: --[[ ]], [==[ ]==].
    [GeneratedRegex(
        """--\[(=*)\[.*?\]\1\]|--[^\n]*|\[(=*)\[.*?\]\2\]|"[^"\\\n]*(?:\\.[^"\\\n]*)*"|'[^'\\\n]*(?:\\.[^'\\\n]*)*'""",
        RegexOptions.Singleline)]
    private static partial Regex LuaText();
}
