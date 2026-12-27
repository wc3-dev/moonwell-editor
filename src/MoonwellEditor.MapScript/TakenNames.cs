using System.Text.RegularExpressions;

namespace MoonwellEditor.MapScript;

/// <summary>The names that code uses and a script may not have: variables, and functions that drop items.</summary>
internal static partial class TakenNames
{
    /// <summary>Those that a text uses.</summary>
    public static IEnumerable<string> In(string text) => Taken().Matches(text).Select(match => match.Value);

    /// <summary>Whether one of some lines uses a name.</summary>
    public static bool Has(IEnumerable<string> lines, string name) => lines.Any(line => In(line).Contains(name));

    /// <summary>Those that a script declares, among its globals or as a function.</summary>
    public static IEnumerable<string> DeclaredIn(Script script)
    {
        var globals = script.GlobalsEnd;
        return script.Lines.Where((line, i) => i < globals || Script.IsFunction(line)).SelectMany(In);
    }

    [GeneratedRegex(@"(?<!\w)(?:gg_(?:rct|cam|snd|rg|dest)_\w+|(?:ItemTable|Doodad)\d+_DropItems)")]
    private static partial Regex Taken();
}
