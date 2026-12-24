using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Extensions;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain;

/// <summary>What placing a thing needs to know of its type.</summary>
internal sealed class ThingTypes(TypeLooks looks)
{
    // World Editor keeps what has a pathing texture to places this far apart, in game units.
    private const float Grid = 64f;

    /// <summary>What a placed thing is. One of a type that neither the map nor the game has counts as a doodad.</summary>
    public ThingKind KindOf(WidgetData thing) => thing switch
    {
        DoodadData => looks.Find(ObjectKind.Destructable, thing.TypeId.ToRawcode()) != null
            ? ThingKind.Destructable
            : ThingKind.Doodad,
        _ when thing.IsStart() => ThingKind.StartLocation,
        UnitData unit when unit.IsItem() => ThingKind.Item,
        _ => ThingKind.Unit,
    };

    /// <summary>A type's look; null for one that stands for another picked by chance, and for a start location.</summary>
    /// <exception cref="RefusedException"><see cref="TerrainError.NoType"/>: there is no such type.</exception>
    public TypeLook? Need(ThingKind kind, string id)
    {
        if (looks.Find(kind.ObjectKind(), id) is { } look)
        {
            return look;
        }

        var byChance = kind switch
        {
            ThingKind.Unit => id == ThingRules.RandomUnit || id == ThingRules.RandomBuilding,
            ThingKind.Item => id == ThingRules.RandomItem,
            ThingKind.StartLocation => id == ThingRules.StartLocation,
            _ => false,
        };
        return byChance ? null : throw new RefusedException(TerrainError.NoType, Texts.Get("terrain.noType", ("id", id)));
    }

    /// <summary>How many variations a type has, at least one.</summary>
    public int VariationsOf(ThingKind kind, string id) => kind is ThingKind.Doodad or ThingKind.Destructable
        ? Math.Max((int)(looks.Find(kind.ObjectKind(), id)?.Number(kind == ThingKind.Doodad ? "dvar" : "bvar", 1f) ?? 1f), 1)
        : 1;

    /// <summary>
    /// The cells of 32 of a type's pathing texture, along x and y where it lies unturned; 0 for a type that World Editor lets
    /// stand anywhere, as it does with units that walk.
    /// </summary>
    public (int Across, int Up) CellsOf(ThingKind kind, string id)
    {
        var look = looks.Find(kind.ObjectKind(), id);
        var footprint = kind switch
        {
            ThingKind.Unit when look?.Text("ubdg") == "1" => looks.FootprintOf(look, "upat"),
            ThingKind.Destructable => looks.FootprintOf(look, "bptx"),
            ThingKind.Doodad => looks.FootprintOf(look, "dptx"),
            _ => null,
        };
        return (footprint?.Width ?? 0, footprint?.Height ?? 0);
    }

    /// <summary>
    /// Where World Editor puts a thing asked to a point: a type with a pathing texture on the 64 grid, its middle 32 off it along
    /// an axis with an odd number of 64s. All of these are places the game leaves it at.
    /// </summary>
    /// <param name="kind">What it is.</param>
    /// <param name="id">Its type.</param>
    /// <param name="x">The point.</param>
    /// <param name="y">The point.</param>
    /// <param name="facing">Its facing, in radians.</param>
    public (float X, float Y) Snapped(ThingKind kind, string id, float x, float y, float facing)
    {
        var (across, up) = CellsOf(kind, id);
        if (across == 0 || up == 0)
        {
            return (x, y);
        }

        // The texture lies turned a quarter at 0 and 180 degrees.
        if ((int)MathF.Round(facing / (MathF.PI / 2f)) % 2 == 0)
        {
            (across, up) = (up, across);
        }

        return (Near(x, across), Near(y, up));

        static float Near(float at, int cells) => cells / 2 % 2 == 1
            ? (MathF.Floor(at / Grid) * Grid) + (Grid / 2f)
            : MathF.Round(at / Grid) * Grid;
    }
}
