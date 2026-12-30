using MoonwellEditor.Triggers;

namespace MoonwellEditor.Ai;

/// <summary>An AI of the map or of a file outside it, as the list of them shows it.</summary>
/// <param name="Id">What it goes by: its path, in the map or on the disk.</param>
/// <param name="Name">Its name; empty when it cannot be read.</param>
/// <param name="Race">Its race.</param>
/// <param name="InMap">Whether it is in the map.</param>
/// <param name="Changed">Whether it has edits that are not saved.</param>
/// <param name="Problem">Why it cannot be read or edited; null when it can.</param>
public sealed record AiEntryView(string Id, string Name, AiRace Race, bool InMap, bool Changed, string? Problem);

/// <summary>The script of an AI in the map, which a trigger starts.</summary>
/// <param name="Path">Its path in the map: that of the AI, but for the extension.</param>
/// <param name="State">Whether it is the one made of the AI.</param>
/// <param name="Problem">Why the AI as it is now can have none; null when it can.</param>
public sealed record AiScriptView(string Path, AiScriptState State, string? Problem);

/// <summary>An AI script in the map that no AI is beside, as somebody wrote it.</summary>
/// <param name="Path">Its path in the map.</param>
/// <param name="Text">Its text, in JASS whatever the map's own script is in.</param>
/// <param name="Problem">Why it cannot be edited; null when it can.</param>
public sealed record AiScriptTextView(string Path, string Text, string? Problem);

/// <summary>What the script of an AI is.</summary>
public enum AiScriptState
{
    /// <summary>The map has none.</summary>
    None,

    /// <summary>The one made of the AI as it is now. It follows every edit.</summary>
    Made,

    /// <summary>One that was made of the AI before, as none can be made of it as it is now. It follows once one can.</summary>
    Old,

    /// <summary>Another one than is made of the AI, or one that nobody knows where it is from. Edits leave it as it is.</summary>
    Other,
}

/// <summary>An AI.</summary>
/// <param name="Entry">What the list of them shows of it.</param>
/// <param name="Script">Its script; null for an AI outside the map.</param>
/// <param name="Options">What it does; an option that is not here it does not.</param>
/// <param name="GoldWorker">The type that harvests gold; empty for none.</param>
/// <param name="LumberWorker">The type that harvests lumber.</param>
/// <param name="Hall">The type of a town hall, which an expansion is.</param>
/// <param name="Mine">The type on a gold mine that an expansion needs; the town hall for a race without.</param>
/// <param name="Conditions">The conditions that its lines can name.</param>
/// <param name="Heroes">Its heroes, <see cref="AiRules.Heroes"/> of them.</param>
/// <param name="Orders">In which orders they can be trained, and how often each comes.</param>
/// <param name="Builds">What it builds, trains and researches; what comes first matters most.</param>
/// <param name="Harvests">What its workers harvest; what comes first matters most.</param>
/// <param name="Targets">What it attacks: the first there is.</param>
/// <param name="Groups">The groups that attack.</param>
/// <param name="Waves">The attacks, in order.</param>
/// <param name="RepeatedWaves">How many of the last waves come again after the last one.</param>
/// <param name="MinimumForces">
/// What has to be there before it attacks: the id of a group, or <see cref="AiRules.FirstHeroOnly"/>.
/// </param>
/// <param name="InitialDelay">How many seconds pass before the first wave.</param>
/// <param name="Names">The names of the custom objects that only the AI knows, by their ids.</param>
public sealed record AiView(
    AiEntryView Entry,
    AiScriptView? Script,
    IReadOnlyList<AiOptions> Options,
    string GoldWorker,
    string LumberWorker,
    string Hall,
    string Mine,
    IReadOnlyList<AiConditionView> Conditions,
    IReadOnlyList<AiHeroView> Heroes,
    IReadOnlyList<AiOrderView> Orders,
    IReadOnlyList<AiBuildView> Builds,
    IReadOnlyList<AiHarvestView> Harvests,
    IReadOnlyList<AiTargetView> Targets,
    IReadOnlyList<AiGroupView> Groups,
    IReadOnlyList<AiWaveView> Waves,
    int RepeatedWaves,
    int MinimumForces,
    int InitialDelay,
    IReadOnlyDictionary<string, string> Names);

/// <summary>A condition with a name.</summary>
/// <param name="Id">Its number, by which lines name it.</param>
/// <param name="Name">Its name.</param>
/// <param name="Asks">What it asks; null when it asks nothing yet, and so always holds.</param>
/// <param name="Uses">How many lines have it.</param>
public sealed record AiConditionView(int Id, string Name, FunctionView? Asks, int Uses);

/// <summary>When a line counts.</summary>
/// <param name="Condition">
/// The id of a condition with a name, or <see cref="AiRules.Always"/> or <see cref="AiRules.OwnCondition"/>.
/// </param>
/// <param name="Asks">What the line's own condition asks; null when it asks nothing yet, and for any other.</param>
public sealed record AiWhenView(int Condition, FunctionView? Asks);

/// <summary>A hero.</summary>
/// <param name="Code">Its type; empty for none.</param>
/// <param name="Abilities">The abilities it can learn, for the page to choose from; its ultimate comes last.</param>
/// <param name="Skills">
/// What it learns at each level when it is the first hero trained, the second and the third.
/// </param>
public sealed record AiHeroView(string Code, IReadOnlyList<string> Abilities, IReadOnlyList<IReadOnlyList<string>> Skills);

/// <summary>An order the heroes can be trained in.</summary>
/// <param name="Heroes">Which hero comes first, second and third, by their places in <see cref="AiView.Heroes"/>.</param>
/// <param name="Chance">How often it comes, of 100 times.</param>
public sealed record AiOrderView(IReadOnlyList<int> Heroes, int Chance);

/// <summary>Something to build, train or research.</summary>
/// <param name="Line">What it is.</param>
/// <param name="Count">
/// How many there are to be of it by then, where it is: one more than the lines before it ask for. For an upgrade, its level.
/// </param>
/// <param name="When">When it counts.</param>
public sealed record AiBuildView(AiBuildLine Line, int Count, AiWhenView When);

/// <summary>Workers at a town.</summary>
/// <param name="Line">What they do.</param>
/// <param name="When">When it counts.</param>
public sealed record AiHarvestView(AiHarvestLine Line, AiWhenView When);

/// <summary>Something to attack.</summary>
/// <param name="Line">What it is.</param>
/// <param name="When">When it counts.</param>
public sealed record AiTargetView(AiTargetLine Line, AiWhenView When);

/// <summary>Units that attack together.</summary>
/// <param name="Id">Its number, by which waves name it.</param>
/// <param name="Name">Its name.</param>
/// <param name="Units">What is in it.</param>
/// <param name="Waves">How many waves are its.</param>
public sealed record AiGroupView(int Id, string Name, IReadOnlyList<AiUnitView> Units, int Waves);

/// <summary>Some units of a group.</summary>
/// <param name="Line">Which, and how many.</param>
/// <param name="When">When they count.</param>
public sealed record AiUnitView(AiUnitLine Line, AiWhenView When);

/// <summary>An attack.</summary>
/// <param name="Line">Who, and what comes after.</param>
/// <param name="Repeated">Whether it comes again after the last one.</param>
public sealed record AiWaveView(AiWaveLine Line, bool Repeated);

/// <summary>What a line of the building list is.</summary>
/// <param name="Kind">What it makes.</param>
/// <param name="Code">The type of the unit, the building or the upgrade, or a hero of <see cref="AiRules"/>; empty for an expansion.</param>
/// <param name="Town">Where, as the numbers of <see cref="AiRules"/> have it.</param>
public sealed record AiBuildLine(AiBuildKind Kind, string Code, int Town);

/// <summary>What a line of the harvesting list is.</summary>
/// <param name="Resource">What the workers harvest.</param>
/// <param name="Town">Where, as the numbers of <see cref="AiRules"/> have it.</param>
/// <param name="Workers">
/// How many, or <see cref="AiRules.AllWorkers"/> or <see cref="AiRules.WorkersNotAttacking"/>.
/// </param>
public sealed record AiHarvestLine(AiResource Resource, int Town, int Workers);

/// <summary>What a line of the target list is.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="From">The least strength of a creep camp; 0 for any other target, as the next two.</param>
/// <param name="To">The most.</param>
/// <param name="Flyers">Whether it can have flying creeps.</param>
public sealed record AiTargetLine(AiTargetKind Kind, int From, int To, bool Flyers);

/// <summary>What a line of a group is.</summary>
/// <param name="Code">The type of the units, or a hero of <see cref="AiRules"/>.</param>
/// <param name="Min">
/// How many there have to be. <see cref="AiRules.AllUnits"/> for all there are; <paramref name="Max"/> then says how many of them stay
/// at home, or is <see cref="AiRules.AllUnits"/> too.
/// </param>
/// <param name="Max">How many there can be, or <see cref="AiRules.AllUnits"/>.</param>
public sealed record AiUnitLine(string Code, int Min, int Max);

/// <summary>What a wave is.</summary>
/// <param name="Group">The number of the group that attacks.</param>
/// <param name="Delay">How many seconds pass before the next one.</param>
public sealed record AiWaveLine(int Group, int Delay);
