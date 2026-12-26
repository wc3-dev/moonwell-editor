using MoonwellEditor.Bridge;
using MoonwellEditor.Objects;
using MoonwellEditor.Triggers;
using War3Net.Build.Script;

namespace MoonwellEditor.Ai;

/// <summary>Makes what the page shows of an AI.</summary>
/// <param name="ai">The AI.</param>
/// <param name="catalog">The functions its conditions can have.</param>
/// <param name="objects">The objects of the open map.</param>
internal sealed class AiViewMaker(AiData ai, TriggerCatalog catalog, ObjectsPart objects)
{
    private readonly ObjectNames _names = new(ai, objects);

    /// <summary>The AI.</summary>
    /// <param name="entry">What the list of them shows of it.</param>
    /// <param name="script">Its script; null for a file outside the map.</param>
    public AiView View(AiEntryView entry, AiScriptView? script) => new(
        entry,
        script,
        [.. Enum.GetValues<AiOptions>().Where(option => ai.Options.HasFlag(option))],
        ai.GoldWorker,
        ai.LumberWorker,
        ai.Hall,
        ai.Mine,
        [.. ai.Conditions.Select(condition => new AiConditionView(
            condition.Id, condition.Name, Asks(condition.Function), Whens().Count(when => when.Condition == condition.Id)))],
        [.. ai.Heroes.Select((hero, index) => new AiHeroView(
            hero,
            Abilities(objects, hero),
            [.. Enumerable.Range(0, AiData.HeroCount).Select(place => ai.Skills[AiEdits.SkillsAt(index, place)])]))],
        [.. AiData.Orders.Zip(ai.Chances, (order, chance) => new AiOrderView(order, chance))],
        [.. ai.Builds.Zip(AiCounts.Of(ai), (build, count) => new AiBuildView(
            new AiBuildLine(build.Kind, build.Kind == AiBuildKind.Expansion ? "" : build.Code, build.Town), count, When(build.When)))],
        [.. ai.Harvests.Select(harvest => new AiHarvestView(
            new AiHarvestLine(harvest.Resource, harvest.Town, harvest.Workers), When(harvest.When)))],
        [.. ai.Targets.Select(target => new AiTargetView(
            new AiTargetLine(target.Kind, target.From, target.To, target.Flyers), When(target.When)))],
        [.. ai.Groups.Select(group => new AiGroupView(
            group.Id,
            group.Name,
            [.. group.Units.Select(unit => new AiUnitView(new AiUnitLine(unit.Code, unit.Min, unit.Max), When(unit.When)))],
            ai.Waves.Count(wave => wave.Group == group.Id)))],
        [.. ai.Waves.Select((wave, index) => new AiWaveView(
            new AiWaveLine(wave.Group, wave.Delay), index >= ai.Waves.Count - ai.RepeatedWaves))],
        ai.RepeatedWaves,
        ai.MinimumForces,
        ai.InitialDelay,
        _names.Known);

    /// <summary>What a parameter of a condition can be set to.</summary>
    /// <param name="place">The list the condition is in, or is one of a line of.</param>
    /// <param name="index">The condition or the line.</param>
    /// <param name="path">The parameter.</param>
    /// <exception cref="RefusedException">
    /// <see cref="AiError.NoLine"/>, <see cref="AiError.BadAiValue"/> or <see cref="TriggersError.NotThere"/>.
    /// </exception>
    public ParameterChoices Choices(AiPlace place, int index, string path) =>
        LoneCondition.Choices(AiEdits.Asked(ai, place, index), path, catalog, _names);

    /// <summary>What a hero can learn, its ultimate last; nothing when there is no such unit.</summary>
    public static IReadOnlyList<string> Abilities(ObjectsPart objects, string hero)
    {
        const int UltimateLevel = 6;
        var abilities = Value(ObjectKind.Unit, hero, "uhab").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return [.. abilities.OrderBy(ability => int.TryParse(Value(ObjectKind.Ability, ability, "arlv"), out var level) && level >= UltimateLevel)];

        string Value(ObjectKind kind, string id, string field) =>
            objects.Find(kind, id)?.Fields.FirstOrDefault(each => each.Id == field)?.Value ?? "";
    }

    private IEnumerable<AiWhen> Whens() =>
    [
        .. ai.Builds.Select(line => line.When),
        .. ai.Harvests.Select(line => line.When),
        .. ai.Targets.Select(line => line.When),
        .. ai.Groups.SelectMany(group => group.Units).Select(line => line.When),
    ];

    // A condition that is not there counts for nothing, as in the script.
    private AiWhenView When(AiWhen when) => when.Condition == AiWhen.Own
        ? new AiWhenView(AiWhen.Own, Asks(when.Function))
        : new AiWhenView(ai.Conditions.Exists(condition => condition.Id == when.Condition) ? when.Condition : AiWhen.Always, null);

    private FunctionView? Asks(TriggerFunction? condition) =>
        condition == null ? null : LoneCondition.View(condition, catalog, _names);

    // What conditions name of a map is its objects. An AI can know more of them.
    private sealed class ObjectNames(AiData ai, ObjectsPart objects) : IMapNames
    {
        public IReadOnlyList<MapThing> Things => [];

        public IReadOnlyDictionary<string, string> Known { get; } = AiObjectNames.Of(ai);

        public string? ObjectName(ObjectKind kind, string id) => objects.Find(kind, id)?.Name ?? Known.GetValueOrDefault(id);

        public string Text(string text) => text;
    }
}
