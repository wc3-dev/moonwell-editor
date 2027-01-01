using System.Collections.Immutable;
using MoonwellEditor.Files;
using MoonwellEditor.MapScript;
using War3Net.Build.Script;

namespace MoonwellEditor.Triggers;

/// <summary>
/// What a map's trigger files hold, and where its cards are. Neither it nor anything in it ever changes: an edit makes another
/// one, which has the same objects for all the edit did not touch. So undo only has to put the one before back.
/// </summary>
public sealed record TriggerState
{
    // Its event, then its actions (all 262 melee maps of the install, 3.0.1).
    private static readonly string[] StartsMelee =
    [
        "MapInitializationEvent", "MeleeStartingVisibility", "MeleeStartingHeroLimit", "MeleeGrantHeroItems", "MeleeStartingResources",
        "MeleeClearExcessUnits", "MeleeStartingUnits", "MeleeStartingAI", "MeleeInitVictoryDefeat",
    ];

    /// <summary>What the tree has, in the file's order, and the items the file says were deleted.</summary>
    internal IReadOnlyList<TriggerItem> Items { get; init; } = [];

    /// <summary>The variables, in the file's order; each has an item in the tree too.</summary>
    internal IReadOnlyList<VariableDefinition> Variables { get; init; } = [];

    /// <summary>
    /// How many items of each type the file says there are, which can be more than it has. Empty once items came or went:
    /// they are then counted when the file is written.
    /// </summary>
    internal ImmutableDictionary<TriggerItemType, int> Counts { get; init; } = ImmutableDictionary<TriggerItemType, int>.Empty;

    /// <summary>The text of each trigger that is no comment, by its id, as <see cref="ScriptText"/> stores it.</summary>
    internal ImmutableDictionary<int, string> Code { get; init; } = ImmutableDictionary<int, string>.Empty;

    /// <summary>The comment on the map's own script.</summary>
    internal string HeaderComment { get; init; } = "";

    /// <summary>The map's own script, as <see cref="ScriptText"/> stores it.</summary>
    internal string HeaderCode { get; init; } = "";

    /// <summary>Where the cards that were moved or folded are, by their items' ids.</summary>
    internal ImmutableDictionary<int, CardPlace> Places { get; init; } = ImmutableDictionary<int, CardPlace>.Empty;

    /// <summary>
    /// What was renamed since the map was opened, in order: names as parameters have them, by those before. It tells what was
    /// copied before how the same thing is called now: nothing for one that is gone.
    /// </summary>
    internal ImmutableList<IReadOnlyDictionary<string, string>> Renamed { get; init; } = [];

    /// <summary>The paths of files that moved since then, likewise: values as they are now, by those before.</summary>
    internal ImmutableList<IReadOnlyDictionary<string, string>> Moved { get; init; } = [];

    /// <summary>The items in the tree.</summary>
    internal IEnumerable<TriggerItem> Live => Items.Where(item => item is not DeletedTriggerItem);

    /// <summary>Whether the user wrote any of the script: that of the map, or a trigger that is only text.</summary>
    public bool HasOwnCode => ScriptText.Shown(HeaderCode).Length > 0
        || Live.OfType<TriggerDefinition>().Any(trigger => trigger.Type == TriggerItemType.Script || trigger.IsCustomTextTrigger);

    /// <summary>
    /// The user's own code that goes into the script, each with the name of what has it: nothing that is switched off, and no custom
    /// script action that is a comment.
    /// </summary>
    internal IEnumerable<(string Name, string Code)> OwnCode =>
        new[] { (Name: Texts.Get("trigger.mapScript"), Code: ScriptText.Shown(HeaderCode)) }
            .Concat(
                from trigger in Live.OfType<TriggerDefinition>().Where(TriggerScript.IsWritten)
                from code in trigger.Type == TriggerItemType.Script || trigger.IsCustomTextTrigger
                    ? [CodeOf(trigger.Id)]
                    : Functions.OwnCode(trigger.Functions).Where(code => !Functions.IsComment(code))
                select (trigger.Name, Code: code))
            .Where(own => own.Code.Trim().Length > 0);

    /// <summary>The triggers that have a text of their own in the file: all but the comments.</summary>
    internal IEnumerable<TriggerDefinition> WithCode =>
        Items.OfType<TriggerDefinition>().Where(trigger => trigger.Type != TriggerItemType.Comment);

    /// <summary>The variables a script made from this has for its triggers.</summary>
    public IReadOnlySet<string> ScriptNames => Live.OfType<TriggerDefinition>().Where(trigger => trigger.Type == TriggerItemType.Gui)
        .Select(trigger => TriggerNames.Trigger(trigger.Name))
        .ToHashSet(StringComparer.Ordinal);

    /// <summary>
    /// Whether all there is is the trigger that starts a melee game, as World Editor makes it in a new map, in a folder of its own. The
    /// folder's name, the comments and the map's own script do not matter to World Editor, and all else does (3.0.1, 2026-12-29).
    /// </summary>
    public bool IsMelee => Live.Where(item => item.Type != TriggerItemType.RootCategory).ToList() is
        [TriggerCategoryDefinition folder, TriggerDefinition { Name: "Melee Initialization", IsEnabled: true, IsInitiallyOn: true } trigger]
        && !folder.IsComment && trigger.ParentId == folder.Id && Kinds.Of(trigger) == TriggerItemKind.Trigger
        && trigger.Functions.All(function => function.IsEnabled && function.Parameters.Count == 0)
        && trigger.Functions.Select(function => function.Name).SequenceEqual(StartsMelee, StringComparer.Ordinal);

    /// <summary>The top of the tree; null when the file has none.</summary>
    internal TriggerItem? Root => Items.FirstOrDefault(item => item.Type == TriggerItemType.RootCategory);

    /// <summary>A trigger's text as the user sees it.</summary>
    internal string CodeOf(int id) => ScriptText.Shown(Code.GetValueOrDefault(id, ""));

    /// <summary>
    /// The type of a variable, or of a thing on the map by the name the script gives it; null when the name is neither's.
    /// </summary>
    internal string? TypeOf(string name) => VariableOf(name)?.Type ?? MapNames.TypeOf(name);

    /// <summary>The variable of a name; null when there is none.</summary>
    internal VariableDefinition? VariableOf(string name) => Variables.FirstOrDefault(variable => variable.Name == name);

    /// <summary>
    /// Whether a parameter's name is that of a thing on the map or of a trigger. In a map from another editor a variable of the user's
    /// can be called like one.
    /// </summary>
    internal bool IsThing(string name) => MapNames.IsThing(name) && VariableOf(name) == null;

    /// <summary>What something is called here that another state, before or after this one, has by a name.</summary>
    internal string NameHere(string name, TriggerState from) => Now(name, Renamed, from.Renamed);

    /// <summary>What a value that was typed there is here: another one when it is the path of a file that moved.</summary>
    internal string ValueHere(string value, TriggerState from) => Now(value, Moved, from.Moved);

    // What was renamed since the last state both come from, undone there and done again here.
    private static string Now(
        string name, ImmutableList<IReadOnlyDictionary<string, string>> here, ImmutableList<IReadOnlyDictionary<string, string>> there)
    {
        var shared = here.Zip(there).TakeWhile(both => ReferenceEquals(both.First, both.Second)).Count();
        foreach (var names in there.Skip(shared).Reverse())
        {
            name = names.Where(each => each.Value == name).Select(each => each.Key).FirstOrDefault(name);
        }

        return here.Skip(shared).Aggregate(name, (now, names) => names.GetValueOrDefault(now, now));
    }

    /// <summary>Whether all but the cards' places is the same in another state, so that both make the same script.</summary>
    public bool SameTriggers(TriggerState other) => (this with { Places = other.Places }).DifferencesFrom(other) == 0;

    /// <summary>
    /// How many things are not the same in another state: items, the map's own script, and the cards' places as one.
    /// </summary>
    public int DifferencesFrom(TriggerState other)
    {
        if (ReferenceEquals(this, other))
        {
            return 0;
        }

        var (now, then) = (ById(this), ById(other));
        var differences = now.Keys.Union(then.Keys).Count(id => !now.TryGetValue(id, out var one)
            || !then.TryGetValue(id, out var another)
            || !TriggerFiles.Same(one, another)
            || CodeOf(id) != other.CodeOf(id));
        if (HeaderComment != other.HeaderComment || HeaderCode != other.HeaderCode)
        {
            differences++;
        }

        if (!SamePlaces(Places, other.Places))
        {
            differences++;
        }

        // Things that only changed places with each other.
        return differences == 0 && !Live.Select(item => item.Id).SequenceEqual(other.Live.Select(item => item.Id)) ? 1 : differences;
    }

    /// <summary>Whether cards are at the same places.</summary>
    internal static bool SamePlaces(ImmutableDictionary<int, CardPlace> one, ImmutableDictionary<int, CardPlace> other) =>
        ReferenceEquals(one, other)
        || (one.Count == other.Count && one.All(card => other.GetValueOrDefault(card.Key) == card.Value));

    private static Dictionary<int, (TriggerItem Item, VariableDefinition? Variable)> ById(TriggerState state)
    {
        var variables = state.Variables.DistinctBy(variable => variable.Id).ToDictionary(variable => variable.Id);
        return state.Live.DistinctBy(item => item.Id).ToDictionary(
            item => item.Id,
            item => (item, item is TriggerVariableDefinition ? variables.GetValueOrDefault(item.Id) : null));
    }
}
