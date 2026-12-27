using System.Collections.Immutable;
using MoonwellEditor.MapScript;
using War3Net.Build.Script;

namespace MoonwellEditor.Triggers;

/// <summary>
/// What a map's trigger files hold, and where its cards are. Neither it nor anything in it ever changes: an edit makes another
/// one, which has the same objects for all the edit did not touch. So undo only has to put the one before back.
/// </summary>
public sealed record TriggerState
{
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

    /// <summary>The items in the tree.</summary>
    internal IEnumerable<TriggerItem> Live => Items.Where(item => item is not DeletedTriggerItem);

    /// <summary>The triggers that have a text of their own in the file: all but the comments.</summary>
    internal IEnumerable<TriggerDefinition> WithCode =>
        Items.OfType<TriggerDefinition>().Where(trigger => trigger.Type != TriggerItemType.Comment);

    /// <summary>The variables a script made from this has for its triggers.</summary>
    public IReadOnlySet<string> ScriptNames => Live.OfType<TriggerDefinition>().Where(trigger => trigger.Type == TriggerItemType.Gui)
        .Select(trigger => TriggerNames.Trigger(trigger.Name))
        .ToHashSet(StringComparer.Ordinal);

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
    internal string NameHere(string name, TriggerState from)
    {
        // What was renamed since the last state both come from, undone there and done again here.
        var shared = Renamed.Zip(from.Renamed).TakeWhile(both => ReferenceEquals(both.First, both.Second)).Count();
        foreach (var names in from.Renamed.Skip(shared).Reverse())
        {
            name = names.Where(each => each.Value == name).Select(each => each.Key).FirstOrDefault(name);
        }

        return Renamed.Skip(shared).Aggregate(name, (now, names) => names.GetValueOrDefault(now, now));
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
