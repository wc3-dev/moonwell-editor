namespace MoonwellEditor.MapScript;

/// <summary>A custom script item of the map's triggers.</summary>
/// <param name="Name">Its name, which JASS has above it.</param>
/// <param name="Lines">Its code.</param>
public sealed record ScriptItem(string Name, IReadOnlyList<string> Lines);

/// <summary>What a map's triggers put in its script, in the map's language.</summary>
/// <param name="Variables">The user's variables, as the globals declare them.</param>
/// <param name="TriggerVariables">The triggers' own variables, likewise.</param>
/// <param name="InitGlobals">The function <c>InitGlobals</c>.</param>
/// <param name="Header">The map's own script.</param>
/// <param name="Scripts">The custom script items that have code.</param>
/// <param name="Functions">
/// The triggers' functions and those that start them, each with a blank line after it; the user's own code ends as its text does.
/// </param>
/// <param name="Starts">Whether <c>InitCustomTriggers</c> is one of them.</param>
/// <param name="RunsAtStart">Whether <c>RunInitializationTriggers</c> is.</param>
/// <param name="Placed">
/// The placed things the triggers' functions name (<c>gg_unit_hfoo_0001</c>): the code cannot do without a variable for each.
/// </param>
/// <param name="Named">Those, and the ones that only something switched off names.</param>
public sealed record TriggerCode(
    IReadOnlyList<string> Variables,
    IReadOnlyList<string> TriggerVariables,
    IReadOnlyList<string> InitGlobals,
    IReadOnlyList<string> Header,
    IReadOnlyList<ScriptItem> Scripts,
    IReadOnlyList<string> Functions,
    bool Starts,
    bool RunsAtStart,
    IReadOnlySet<string> Placed,
    IReadOnlySet<string> Named)
{
    /// <summary>
    /// The variables of the triggers the map's files had before the save, to see whether the script was made from those; null
    /// when it was.
    /// </summary>
    public IReadOnlySet<string>? Before { get; init; }

    /// <summary>All of it that can use what the script makes.</summary>
    internal IEnumerable<string> Uses => [.. Header, .. Scripts.SelectMany(item => item.Lines), .. Functions];
}
