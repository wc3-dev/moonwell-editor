using System.Globalization;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.MapScript;

/// <summary>
/// Which values of a placed unit or item count in the game, as its type says. World Editor writes no others into the script, and whoever
/// shows a map goes by the same.
/// </summary>
/// <param name="field">A type's value of a field, by the type's id and the field's; null for none.</param>
/// <param name="baseOf">The standard ability that an ability of the map is based on; null or the ability itself for any other.</param>
public sealed class PlacedRules(Func<string, string, string?> field, Func<string, string?> baseOf)
{
    // The ability of a haunted gold mine.
    private const string HauntedMine = "Abgm";

    /// <summary>Whether a unit has gold: it is a gold mine, as it is, entangled or haunted.</summary>
    public bool HasGold(UnitData unit) => Can(unit, "Agld", "Aegm", HauntedMine);

    /// <summary>Whether a unit is a haunted gold mine.</summary>
    public bool IsHaunted(UnitData unit) => Can(unit, HauntedMine);

    /// <summary>Whether a unit is a waygate, which can lead to a region.</summary>
    public bool IsWaygate(UnitData unit) => Can(unit, "Awrp");

    /// <summary>Whether a unit can have another colour than its type's or its owner's, as a waygate can.</summary>
    public bool TakesColor(UnitData unit) => field(IdOf(unit), "utcc") == "1";

    /// <summary>The player whose colour a unit gets: its own where its type allows one, else its type's; -1 for its owner's.</summary>
    public int ColorOf(UnitData unit) => ColorOf(unit, TakesColor(unit), "utco") ?? -1;

    /// <summary>
    /// The same of an item: 0 where the map's tables have no colour for items, as The Frozen Throne's; -1 for none.
    /// </summary>
    public int ColorOfItem(UnitData item) => ColorOf(item, field(IdOf(item), "itcc") == "1", "itco") ?? 0;

    private int? ColorOf(UnitData thing, bool ownCounts, string standard) =>
        thing.CustomPlayerColorId != -1 && ownCounts ? thing.CustomPlayerColorId
        : int.TryParse(field(IdOf(thing), standard), CultureInfo.InvariantCulture, out var color) ? color
        : null;

    // Whether a unit's type has one of some abilities, or one of the map's that is based on it.
    private bool Can(UnitData unit, params string[] abilities) =>
        (field(IdOf(unit), "uabi") ?? "").Split(',').Any(each => abilities.Contains(baseOf(each) ?? each));

    private static string IdOf(UnitData thing) => thing.TypeId.ToRawcode();
}
