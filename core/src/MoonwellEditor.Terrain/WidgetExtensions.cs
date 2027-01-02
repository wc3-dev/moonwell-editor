using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain;

/// <summary>What the files of placed things say of one.</summary>
internal static class WidgetExtensions
{
    // A unit's flags are numbers that War3Net does not name: 1 as with a doodad, and 2 for any.
    private const int OutsideFlag = 1;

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

    /// <summary>Whether its file marks it as one outside the playable area.</summary>
    public static bool IsMarkedOutside(this WidgetData thing) => thing switch
    {
        DoodadData doodad => doodad.State.HasFlag(DoodadState.NonSolidVisible),
        UnitData unit => (unit.Flags & OutsideFlag) != 0,
        _ => false,
    };

    /// <summary>Marks it as one outside the playable area, or as one inside.</summary>
    public static void MarkOutside(this WidgetData thing, bool outside)
    {
        switch (thing)
        {
            case DoodadData doodad:
                doodad.State = outside ? doodad.State | DoodadState.NonSolidVisible : doodad.State & ~DoodadState.NonSolidVisible;
                break;
            case UnitData unit:
                unit.Flags = (byte)(outside ? unit.Flags | OutsideFlag : unit.Flags & ~OutsideFlag);
                break;
        }
    }

    /// <summary>Whether it is a doodad or destructable that keeps the height its file has, wherever the ground goes.</summary>
    public static bool IsFixed(this WidgetData thing) =>
        thing is DoodadData { State: var state } && state.HasFlag(DoodadState.WithZ);
}
