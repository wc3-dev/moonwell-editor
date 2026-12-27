using MoonwellEditor.Files;
using MoonwellEditor.MapScript;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Extensions;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain;

/// <summary>The units, items and start locations placed on a map, for <see cref="PlacedThings"/>.</summary>
/// <param name="looks">What their types look like.</param>
/// <param name="grid">The map's ground; null without it.</param>
/// <param name="cells">Where units can walk and ships float, a byte a cell; null for a map without the file.</param>
internal sealed class PlacedUnits(TypeLooks looks, TerrainGrid? grid, byte[]? cells)
{
    private const int White = 0xFFFFFF;

    // How far a unit's selection circle is across at a selection scale of 1 (UI\MiscData.txt, [SelectionCircle] ScaleFactor).
    private const float CircleScale = 72f;

    private readonly Lazy<UnitShadow?> _itemShadow = new(() => ThingShadows.OfItems(looks.Game));

    /// <summary>One of them, and the shadow a building casts on the ground in Classic, null for none.</summary>
    public (PlacedThing Thing, CastShadow? Shadow) Of(int number, UnitData placed) =>
        placed.IsStart() ? (Start(number, placed), null) : placed.IsItem() ? (Item(number, placed), null) : Unit(number, placed);

    private PlacedThing Start(int number, UnitData placed) => new(
        Number: number,
        Kind: ThingKind.StartLocation,
        TypeId: ThingRules.StartLocation,
        Name: Texts.Get("terrain.startLocation", ("player", placed.OwnerId + 1)),
        Ref: null,
        X: placed.Position.X,
        Y: placed.Position.Y,
        Z: grid?.GroundAt(placed.Position.X, placed.Position.Y) ?? placed.Position.Z,
        Facing: placed.Rotation,
        ScaleX: 1,
        ScaleY: 1,
        ScaleZ: 1,
        Model: EditorModels.StartLocation,
        Texture: null,
        Player: placed.OwnerId,
        Owner: placed.OwnerId,
        Tint: White,
        Variation: placed.Variation);

    private PlacedThing Item(int number, UnitData placed)
    {
        var (id, type, look) = TypeOf(ObjectKind.Item, placed);
        var model = look?.Model("ifil");
        var random = EditorModels.OfRandom(id);
        var scale = look?.Number("isca", 1f) ?? random?.Scale ?? 1f;
        var (x, y) = (placed.Position.X, placed.Position.Y);
        return new PlacedThing(
            Number: number,
            Kind: ThingKind.Item,
            TypeId: id,
            Name: type?.Name ?? PlacedThings.RandomName(id) ?? id,
            Ref: TriggerNames.Item(id, placed.CreationNumber),
            X: x,
            Y: y,
            Z: grid?.GroundAt(x, y) ?? placed.Position.Z,
            Facing: placed.Rotation,
            ScaleX: placed.Scale.X * scale,
            ScaleY: placed.Scale.Y * scale,
            ScaleZ: placed.Scale.Z * scale,
            Model: model ?? NoModel(look, isRandom: random != null),
            Texture: null,
            Player: -1,
            Owner: -1,
            Tint: TypeLook.TintOf(look, "iclr", "iclg", "iclb"),
            Variation: placed.Variation,
            Shadow: model == null ? null : _itemShadow.Value,
            Circle: look?.Number("issc", 0f) ?? (random?.Circle ?? 0f) * CircleScale);
    }

    private (PlacedThing Thing, CastShadow? Shadow) Unit(int number, UnitData placed)
    {
        var (id, type, look) = TypeOf(ObjectKind.Unit, placed);
        var model = look?.Model("umdl");
        var random = EditorModels.OfRandom(id);
        var scale = look?.Number("usca", 1f) ?? random?.Scale ?? 1f;
        var (x, y) = (placed.Position.X, placed.Position.Y);
        CastShadow? shadow = null;
        if (looks.FootprintOf(type, "upat") is { } texture)
        {
            (x, y) = (PlacedThings.OnGrid(x, texture.Width), PlacedThings.OnGrid(y, texture.Height));
            shadow = ThingShadows.CastBy(look, "ushb", x, y);
        }

        // What hovers, floats or flies does so over the water where there is some, and what both walks and swims, as a naga,
        // where only ships go, however deep it is there (seen in 3.0.1).
        var moves = type?.Text("umvt");
        var water = moves is "hover" or "float" or "fly" || (moves == "amph" && OnlyShips(x, y)) ? grid?.WaterAt(x, y) : null;
        var (pitch, roll) = water != null || look == null ? (0f, 0f) : LeanOf(look, x, y, placed.Rotation);
        var thing = new PlacedThing(
            Number: number,
            Kind: ThingKind.Unit,
            TypeId: id,
            Name: type?.Name ?? PlacedThings.RandomName(id) ?? id,
            Ref: TriggerNames.Unit(id, placed.CreationNumber),
            X: x,
            Y: y,
            Z: (water ?? GroundOf(look, x, y) ?? placed.Position.Z) + (look?.Number("umvh", 0f) ?? 0f),
            Facing: placed.Rotation,
            ScaleX: placed.Scale.X * scale,
            ScaleY: placed.Scale.Y * scale,
            ScaleZ: placed.Scale.Z * scale,
            Model: model ?? NoModel(look, isRandom: random != null),
            Texture: null,
            Player: ColorOf(placed, look),
            Owner: UnitOwner.Of(placed),
            Tint: TypeLook.TintOf(look, "uclr", "uclg", "uclb"),
            Variation: placed.Variation,
            Shadow: look == null || model == null ? null : ThingShadows.Under(look),
            Roll: roll,
            Pitch: pitch,
            Animation: AnimationOf(id, type, look, swims: moves == "amph" && water != null),
            Under: look == null ? null : looks.UnderOf(look),
            Circle: (look?.Number("ussc", 0f) ?? random?.Circle ?? 0f) * CircleScale,
            Body: BodyOf(id, type));
        return (thing, shadow);
    }

    // A thing's type, and what it looks like: its skin, which can be another type.
    private (string Id, TypeLook? Type, TypeLook? Look) TypeOf(ObjectKind kind, UnitData placed)
    {
        var id = placed.TypeId.ToRawcode();
        var skin = placed.SkinId == 0 ? id : placed.SkinId.ToRawcode();
        var type = looks.Find(kind, id);
        return (id, type, looks.Find(kind, skin) ?? type);
    }

    // World Editor's own model for a type without one.
    private static string NoModel(TypeLook? look, bool isRandom) =>
        look == null && isRandom ? EditorModels.Random : ThingRules.UnknownModel;

    // The room a unit takes up: a building's texture, else its circle, which one that cannot be run into has at 0. Those for a unit
    // and a building picked by chance are World Editor's (UI\WorldEditData.txt, RandomUnitCollisionRadius and
    // RandomBuildingPathingTexture).
    private Body? BodyOf(string id, TypeLook? type)
    {
        if (type == null)
        {
            return id == ThingRules.RandomUnit ? new Body(32)
                : id == ThingRules.RandomBuilding ? looks.FootprintAt(@"PathTextures\12x12Simple.tga")?.Body
                : null;
        }

        return type.Text("ubdg") == "1" && looks.FootprintOf(type, "upat") is { } texture ? texture.Body
            : type.Number("ucol", 0f) is > 0f and var radius ? new Body(radius, type.Text("umvt") == "fly")
            : null;
    }

    // The player whose colour a unit has: the one it is given on the map, else its type's own, as a tavern's and a mercenary
    // camp's (World Editor writes it into the script, seen in 3.0.1), else its owner.
    private static int ColorOf(UnitData placed, TypeLook? look)
    {
        var own = (int)(look?.Number("utco", -1f) ?? -1f);
        return placed.CustomPlayerColorId >= 0 ? placed.CustomPlayerColorId : own >= 0 ? own : UnitOwner.Of(placed);
    }

    // The words of the animation a unit stands in: its type's own, and "alternate" for one that has the ability to root, as the
    // ancients do in the ground, where they stand at first, and for one that is what an ability of its own turns another type
    // into, as a burrowed crypt fiend or a druid as a bear. A hero's abilities do not count: it has yet to learn them (all seen
    // in 3.0.1). "swim" is for one that swims.
    private string AnimationOf(string id, TypeLook? type, TypeLook? look, bool swims)
    {
        var words = look?.Text("uani") is { Length: > 0 } own && own != "_" ? own.Replace(',', ' ').Trim().ToLowerInvariant() : "";
        var turned = type?.Text("uabi")?.Split(',', StringSplitOptions.TrimEntries).Any(Turns) == true;
        return $"{words}{(turned ? " alternate" : "")}{(swims ? " swim" : "")}".TrimStart();

        bool Turns(string ability) => looks.Objects.BaseOf(ObjectKind.Ability, ability) is "Aro1" or "Aro2"
            || looks.Find(ObjectKind.Ability, ability)?.Text("Emeu", 1) == id;
    }

    // Whether ships float at a point and nothing walks, as the map's pathing has it.
    private bool OnlyShips(float x, float y)
    {
        if (grid == null || cells == null)
        {
            return false;
        }

        var column = (int)MathF.Floor((x - grid.Left) / PathingRules.CellSize);
        var row = (int)MathF.Floor((y - grid.Bottom) / PathingRules.CellSize);
        var across = (grid.Columns - 1) * Pathing.CellsAcross;
        var at = (row * across) + column;
        return column >= 0 && column < across && at >= 0 && at < cells.Length
            && (cells[at] & (PathingRules.NotWalkable | PathingRules.NotFloatable)) == PathingRules.NotWalkable;
    }

    // How high the ground is that a unit stands on: for a type that samples it at four points, as buildings do, the highest of
    // them (measured in 3.0.1). Null without a ground.
    private float? GroundOf(TypeLook? look, float x, float y)
    {
        if (grid?.GroundAt(x, y) is not { } middle || look == null || look.Number("uept", 0f) < 4f)
        {
            return grid?.GroundAt(x, y);
        }

        var reach = look.Number("uerd", 0f);
        ReadOnlySpan<(float East, float North)> points = [(reach, 0f), (-reach, 0f), (0f, reach), (0f, -reach)];
        foreach (var (east, north) in points)
        {
            middle = MathF.Max(middle, grid.GroundAt(x + east, y + north));
        }

        return middle;
    }

    // How far a unit leans with the ground around it: as it lies, but no further than its type does (seen in 3.0.1).
    private (float Pitch, float Roll) LeanOf(TypeLook look, float x, float y, float facing)
    {
        const float Degree = MathF.PI / 180f;
        var (mostPitch, mostRoll) = (look.Number("umxp", 0f) * Degree, look.Number("umxr", 0f) * Degree);
        if (grid == null || (mostPitch <= 0 && mostRoll <= 0))
        {
            return (0f, 0f);
        }

        var reach = MathF.Max(look.Number("uerd", 0f), 1f);
        var (sin, cos) = MathF.SinCos(facing);
        var pitch = Math.Clamp(-MathF.Atan(Climb(cos, sin)), -mostPitch, mostPitch);
        return (pitch, Math.Clamp(MathF.Atan(Climb(-sin, cos) * MathF.Cos(pitch)), -mostRoll, mostRoll));

        float Climb(float east, float north) => (At(east, north) - At(-east, -north)) / (2f * reach);
        float At(float east, float north) => grid.GroundAt(x + (east * reach), y + (north * reach));
    }
}
