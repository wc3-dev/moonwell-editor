using System.Text;

namespace MoonwellEditor.MapScript;

/// <summary>A custom script item of the map's triggers.</summary>
/// <param name="Name">Its name, which JASS has above it.</param>
/// <param name="Lines">Its code.</param>
public sealed record ScriptItem(string Name, IReadOnlyList<string> Lines);

/// <summary>What the user wrote of the triggers that a script has.</summary>
/// <param name="Texts">The map's own script, the scripts, the triggers that are text, and the code in custom script actions.</param>
/// <param name="Variables">The names of the variables, as the script has them (<c>udg_Kills</c>).</param>
/// <param name="Whole">
/// Whether that is all of it. When the script has older triggers than the map's files, from before the map was opened, only what the
/// files have now is known.
/// </param>
public sealed record KnownCode(IReadOnlyList<string> Texts, IReadOnlySet<string> Variables, bool Whole = true)
{
    /// <summary>The names of functions that are the user's too, though none of the texts has them any more.</summary>
    public IReadOnlySet<string> Functions { get; init; } = new HashSet<string>();
}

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
/// <param name="Named">Those, the ones that only something switched off names, and the ones in a trigger's own text.</param>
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

    /// <summary>
    /// Whether those triggers could not be written either, as when one had an empty parameter. The script then has the ones from
    /// before them, whose names can have been others.
    /// </summary>
    public bool BeforeUnwritten { get; init; }

    /// <summary>What is known of the user's code in the script, which a save would take out of it; null for nothing to look for.</summary>
    public KnownCode? Known { get; init; }

    /// <summary>
    /// The lines of the user's own JASS that declare natives, which are in none of the others: they come right behind the globals
    /// (<see cref="JassNatives"/>).
    /// </summary>
    public IReadOnlyList<string> Natives { get; init; } = [];

    /// <summary>The regions, cameras and sounds the triggers' functions name: the code cannot do without those either.</summary>
    public IReadOnlySet<string> Needed { get; init; } = new HashSet<string>();

    /// <summary>
    /// The declarations of the variables whose changes an event waits for, in Lua: those are not among the others, but in a call
    /// at the end of the script (<see cref="JassToLua.Watched"/>).
    /// </summary>
    public IReadOnlyList<string> Watched { get; init; } = [];

    /// <summary>
    /// The placed things that the text of a trigger that is on names, be it in a comment: World Editor makes a variable for each
    /// that is on the map. For what the user's other code names it makes none, and that code fails there.
    /// </summary>
    public IReadOnlySet<string> InTexts { get; init; } = new HashSet<string>();

    /// <summary>The functions that the user's own JASS uses and the game does not have: they have to be in the script.</summary>
    public IReadOnlySet<string> Calls { get; init; } = new HashSet<string>();

    /// <summary>For the user, when a save has written the code: what in their own does not fit it.</summary>
    public IReadOnlyList<string> Notes { get; init; } = [];

    /// <summary>A hash of all that it puts in a script: the same for triggers that make the same.</summary>
    public string Hash() => ScriptFile.HashOf(Encoding.UTF8.GetBytes(string.Join('\0', new IEnumerable<string>[]
    {
        Variables, TriggerVariables, InitGlobals, [.. Natives, .. Header], Scripts.SelectMany(item => item.Lines.Prepend(item.Name)), Functions, Watched,
        Named.Order(StringComparer.Ordinal),
    }.Select(lines => string.Join('\n', lines)))));

    /// <summary>The names of the functions that it has.</summary>
    public IReadOnlySet<string> FunctionNames(bool lua) =>
        ScriptCode.FunctionsIn([.. Header, .. Scripts.SelectMany(item => item.Lines), .. Functions], lua);

    /// <summary>All of its code, which can use what the script makes.</summary>
    internal string Uses(bool lua) => ScriptCode.Of([.. Header, .. Scripts.SelectMany(item => item.Lines), .. Functions], lua);
}
