using War3Net.Build.Extensions;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain;

/// <summary>What the files of placed things say of one.</summary>
internal static class WidgetExtensions
{
    private static readonly int StartLocation = ThingRules.StartLocation.FromRawcode();

    /// <summary>The kind of object the types of such things are.</summary>
    public static ObjectKind ObjectKind(this ThingKind kind) => kind switch
    {
        ThingKind.Item => Moonwell.GameData.Kind.Item,
        ThingKind.Destructable => Moonwell.GameData.Kind.Destructable,
        ThingKind.Doodad => Moonwell.GameData.Kind.Doodad,
        _ => Moonwell.GameData.Kind.Unit,
    };

    /// <summary>Whether it is a player's start location.</summary>
    public static bool IsStart(this WidgetData thing) => thing is UnitData && thing.TypeId == StartLocation;

    /// <summary>Whether it drops items, its own or those of one of the map's tables.</summary>
    public static bool Drops(this WidgetData thing) => thing.MapItemTableId >= 0 || thing.ItemTableSets.Count > 0;

    /// <summary>
    /// Whether it has what the file of a Reign of Chaos map has no room for: a hero's own attributes, or a table of the map's to
    /// drop from.
    /// </summary>
    public static bool NeedsExpansion(this UnitData unit) =>
        unit.MapItemTableId >= 0 || unit.HeroStrength != 0 || unit.HeroAgility != 0 || unit.HeroIntelligence != 0;

    /// <summary>Whether it is a doodad or destructable that keeps the height its file has, wherever the ground goes.</summary>
    public static bool IsFixed(this WidgetData thing) =>
        thing is DoodadData { State: var state } && state.HasFlag(DoodadState.WithZ);
}
