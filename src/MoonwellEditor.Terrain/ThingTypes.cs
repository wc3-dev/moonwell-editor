using System.Numerics;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.MapScript;
using MoonwellEditor.Objects;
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

    /// <summary>The name of a placed thing in the script; null for a doodad or a start location, which have none.</summary>
    public string? ScriptNameOf(WidgetData thing)
    {
        var id = thing.TypeId.ToRawcode();
        return KindOf(thing) switch
        {
            ThingKind.Unit => TriggerNames.Unit(id, thing.CreationNumber),
            ThingKind.Item => TriggerNames.Item(id, thing.CreationNumber),
            ThingKind.Destructable => TriggerNames.Destructable(id, thing.CreationNumber),
            _ => null,
        };
    }

    /// <summary>Whether a thing is of a type of doodad that the map or the game has.</summary>
    public bool IsDoodad(WidgetData thing) =>
        KindOf(thing) == ThingKind.Doodad && looks.Find(ObjectKind.Doodad, thing.TypeId.ToRawcode()) != null;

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

    /// <summary>
    /// How many variations a type has, at least one and at most what an object can be given
    /// (<see cref="ObjectRules.MostLevels"/>).
    /// </summary>
    public int VariationsOf(ThingKind kind, string id) => kind is ThingKind.Doodad or ThingKind.Destructable
        ? Math.Clamp((int)(looks.Find(kind.ObjectKind(), id)?.Number(kind == ThingKind.Doodad ? "dvar" : "bvar", 1f) ?? 1f), 1, ObjectRules.MostLevels)
        : 1;

    /// <summary>
    /// How many levels an ability has, at least one. For one that neither the map nor the game has, the most there can be
    /// (<see cref="ObjectRules.MostLevels"/>).
    /// </summary>
    public int LevelsOf(string ability) => looks.Find(ObjectKind.Ability, ability) is { } look
        ? Math.Clamp((int)look.Number("alev", 1f), 1, ObjectRules.MostLevels)
        : ObjectRules.MostLevels;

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
    /// The way a doodad or destructable faces that is asked to face a way, in radians: its type's own where it has one, and a quarter
    /// turn where its type's pathing texture is another when it is turned.
    /// </summary>
    public float Faced(DoodadData thing)
    {
        const float Quarter = MathF.PI / 2f;
        if (looks.FixedFacingOf(thing) is { } own)
        {
            return own;
        }

        var kind = KindOf(thing);
        var texture = looks.FootprintOf(
            looks.Find(kind.ObjectKind(), thing.TypeId.ToRawcode()), kind == ThingKind.Destructable ? "bptx" : "dptx");
        return texture is { Even: false } ? MathF.Floor((thing.Rotation / Quarter) + 0.5f) % 4 * Quarter : thing.Rotation;
    }

    /// <summary>Where a thing goes that is asked to a point, by its type and the way it faces.</summary>
    public Vector2 Snapped(WidgetData thing, Vector2 at)
    {
        var facing = (thing is DoodadData doodad ? looks.FixedFacingOf(doodad) : null) ?? thing.Rotation;
        var (x, y) = Snapped(KindOf(thing), thing.TypeId.ToRawcode(), at.X, at.Y, facing);
        return new Vector2(x, y);
    }

    /// <summary>
    /// Where World Editor puts a thing asked to a point: a type with a pathing texture on the 64 grid, its middle 32 off it along
    /// an axis with an odd number of 64s. In the middle between two places it goes to the greater one. All of these are places the
    /// game leaves it at.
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

        // The texture lies turned a quarter at 0 and 180 degrees, but for a building's, which never turns.
        if (kind != ThingKind.Unit && (int)MathF.Round(facing / (MathF.PI / 2f)) % 2 == 0)
        {
            (across, up) = (up, across);
        }

        return (Near(x, across), Near(y, up));

        static float Near(float at, int cells) => cells / 2 % 2 == 1
            ? (MathF.Floor(at / Grid) * Grid) + (Grid / 2f)
            : MathF.Floor((at / Grid) + 0.5f) * Grid;
    }
}
