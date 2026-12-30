using MoonwellEditor.Files;
using MoonwellEditor.Objects;

namespace MoonwellEditor.Ai;

/// <summary>What a hero can learn.</summary>
/// <param name="Normal">The abilities it can learn from the start.</param>
/// <param name="Ultimates">Those it can learn from <see cref="UltimateLevel"/> on.</param>
internal sealed record HeroAbilities(IReadOnlyList<string> Normal, IReadOnlyList<string> Ultimates)
{
    /// <summary>The first level at which an ultimate can be learned.</summary>
    public const int UltimateLevel = 6;

    /// <summary>Nothing.</summary>
    public static HeroAbilities None { get; } = new([], []);

    /// <summary>All of them, the ultimates last.</summary>
    public IReadOnlyList<string> All => [.. Normal, .. Ultimates];

    /// <summary>
    /// What the map's data say of a hero; nothing when there is no such unit. The list of a map from elsewhere can have something in it
    /// that is no id, which is left out.
    /// </summary>
    public static HeroAbilities Of(ObjectsPart objects, string hero)
    {
        var abilities = Value(ObjectKind.Unit, hero, "uhab").Split(',', StringSplitOptions.TrimEntries).Where(AiEdits.IsCode)
            .ToLookup(ability => int.TryParse(Value(ObjectKind.Ability, ability, "arlv"), out var level) && level >= UltimateLevel);
        return new HeroAbilities([.. abilities[false]], [.. abilities[true]]);

        string Value(ObjectKind kind, string id, string field) =>
            objects.Find(kind, id)?.Fields.FirstOrDefault(each => each.Id == field)?.Value ?? "";
    }
}
