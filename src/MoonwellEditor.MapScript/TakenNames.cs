using System.Text.RegularExpressions;

namespace MoonwellEditor.MapScript;

/// <summary>The names that code uses and a script may not have: variables, and functions that drop items.</summary>
internal static partial class TakenNames
{
    /// <summary>Those that a text uses, of what the script's parts make.</summary>
    public static IEnumerable<string> In(string text) => Taken().Matches(text).Select(match => match.Value);

    /// <summary>Whether one of some lines uses a name.</summary>
    public static bool Has(IEnumerable<string> lines, string name) => lines.Any(line => In(line).Contains(name));

    /// <summary>Those that a script declares, among its globals or as a function.</summary>
    public static IEnumerable<string> DeclaredIn(Script script)
    {
        var globals = script.GlobalsEnd;
        return script.Lines.SelectMany((line, i) => In(i < globals ? line : Script.FunctionIn(line) ?? ""));
    }

    /// <summary>Those of World Editor's variables, of any kind, that a script has among its globals.</summary>
    public static HashSet<string> VariablesOf(Script script) =>
        [.. Variables(ScriptCode.Of(script.Lines.Take(script.GlobalsEnd), script.Lua))];

    /// <summary>
    /// The variables called like World Editor's that some code uses and does not make itself, as a local, a parameter or, in Lua, by
    /// giving it a value.
    /// </summary>
    /// <param name="code">The code, without comments and strings.</param>
    /// <param name="lua">Whether it is Lua.</param>
    public static HashSet<string> UsedVariables(string code, bool lua)
    {
        var used = Variables(code).ToHashSet(StringComparer.Ordinal);
        if (used.Count > 0)
        {
            used.ExceptWith((lua ? MadeInLua() : MadeInJass()).Matches(code).SelectMany(match => Variables(match.Value)));
        }

        return used;
    }

    private static IEnumerable<string> Variables(string code) => Variable().Matches(code).Select(match => match.Groups[1].Value);

    [GeneratedRegex(@"(?<!\w)(?:gg_(?:rct|cam|snd|rg|dest)_\w+|(?:ItemTable|Doodad)\d+_DropItems)")]
    private static partial Regex Taken();

    // In Lua a field of a table is none, but for the game's own table of globals.
    [GeneratedRegex(@"(?<![\w.:])(?:globals\s*\.\s*)?((?:udg|gg)_\w+)")]
    private static partial Regex Variable();

    // The name of a function can be like a variable's.
    [GeneratedRegex(@"\blocal\s[^=\n]*|\b\w+\s+takes\b.*?\breturns\b")]
    private static partial Regex MadeInJass();

    // Several can get values at once: a, b = 1, 2.
    [GeneratedRegex(@"\blocal\s[^=\n;]*|\bfunction\b[^()\n]*\([^)]*|\bfor\s[^=\n]*?\bin\b|(?<![\w.:])(?:udg|gg)_\w+\s*(?:,[^=\n;()]*)?=(?!=)")]
    private static partial Regex MadeInLua();
}
