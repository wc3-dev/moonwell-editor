using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.MapScript;
using MoonwellEditor.Objects;
using War3Net.Build.Extensions;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain;

/// <summary>
/// The things placed on a map, with what the view needs to draw them: each type's model, scale and tint from the map's
/// objects, unsaved changes included, and the name triggers use.
/// </summary>
/// <param name="objects">The map's objects.</param>
/// <param name="game">The game's files.</param>
/// <param name="mode">The graphics mode the map is shown in.</param>
internal sealed class PlacedThings(ObjectsPart objects, IGameFiles game, GraphicsMode mode)
{
    private const string StartLocation = "sloc";
    private const int White = 0xFFFFFF;

    private readonly Dictionary<(ObjectKind Kind, string Id), TypeLook?> _types = [];
    private readonly Dictionary<string, (int Width, int Height)?> _cells = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The things of a map's files. Without its ground, units stand at their files' heights.</summary>
    public IReadOnlyList<PlacedThing> Of(MapDoodads? doodads, MapUnits? units, TerrainGrid? grid)
    {
        var things = new List<PlacedThing>();
        foreach (var doodad in doodads?.Doodads ?? [])
        {
            things.Add(Of(doodad, things.Count + 1));
        }

        foreach (var unit in units?.Units ?? [])
        {
            var ground = grid?.GroundAt(unit.Position.X, unit.Position.Y) ?? unit.Position.Z;
            things.Add(unit.TypeId.ToRawcode() == StartLocation
                ? StartOf(unit, things.Count + 1, ground)
                : Of(unit, things.Count + 1, ground));
        }

        return things;
    }

    /// <summary>
    /// Along one axis, where the game puts a destructable whose pathing texture is <paramref name="cells"/> across: the 64
    /// grid toward 0, then 32 further from 0 when half the cells is odd, a place of 0 counting as above (seen in the game,
    /// 2026-11-08).
    /// </summary>
    internal static float OnGrid(float at, int cells)
    {
        var grid = 64f * MathF.Truncate(at / 64f);
        return cells / 2 % 2 == 1 ? grid + (at < 0 ? -32f : 32f) : grid;
    }

    // A doodad or a destructable. One of a type that is neither any more counts as a doodad, which no trigger can name.
    private PlacedThing Of(DoodadData placed, int number)
    {
        var id = placed.TypeId.ToRawcode();
        var skin = placed.SkinId == 0 ? id : placed.SkinId.ToRawcode();
        var destructable = Look(ObjectKind.Destructable, id) != null;
        var kind = destructable ? ObjectKind.Destructable : ObjectKind.Doodad;
        var type = Look(kind, id);
        var look = Look(kind, skin) ?? type;
        var prefix = destructable ? "b" : "d";
        var (x, y, facing) = (placed.Position.X, placed.Position.Y, placed.Rotation);
        if (look?.Number(prefix + "fxr", -1f) is >= 0 and var turned)
        {
            // The game ignores the facing of a type with a fixed one, and puts such a destructable where
            // CreateDestructable puts it (seen in the game, 2026-10-27 and 2026-11-08).
            facing = turned * MathF.PI / 180f;
            if (destructable && type != null && CellsOf(type) is var (width, height))
            {
                // The texture's width lies along x, except at a facing of exactly 0 or 180.
                var swapped = turned is 0f or 180f;
                x = OnGrid(x, swapped ? height : width);
                y = OnGrid(y, swapped ? width : height);
            }
        }

        return new PlacedThing(
            number,
            destructable ? ThingKind.Destructable : ThingKind.Doodad,
            id,
            type?.Name ?? id,
            destructable ? TriggerNames.Destructable(id, placed.CreationNumber) : null,
            x,
            y,
            placed.Position.Z,
            facing,
            placed.Scale.X,
            placed.Scale.Y,
            placed.Scale.Z,
            look?.Model(prefix + "fil", prefix + "var", placed.Variation),
            destructable && look?.Text("btxf") is { Length: > 0 } texture ? texture : null,
            -1,
            -1,
            destructable
                ? TypeLook.TintOf(look, "bvcr", "bvcg", "bvcb")
                : TypeLook.TintOf(look, "dvr1", "dvg1", "dvb1", placed.Variation + 1),
            placed.Variation);
    }

    private PlacedThing Of(UnitData placed, int number, float ground)
    {
        var id = placed.TypeId.ToRawcode();
        var skin = placed.SkinId == 0 ? id : placed.SkinId.ToRawcode();
        var item = placed.IsItem();
        var kind = item ? ObjectKind.Item : ObjectKind.Unit;
        var type = Look(kind, id);
        var look = Look(kind, skin) ?? type;
        var prefix = item ? "i" : "u";
        var scale = look?.Number(prefix + "sca", 1f) ?? 1f;
        return new PlacedThing(
            number,
            item ? ThingKind.Item : ThingKind.Unit,
            id,
            type?.Name ?? RandomName(id) ?? id,
            item ? TriggerNames.Item(id, placed.CreationNumber) : TriggerNames.Unit(id, placed.CreationNumber),
            placed.Position.X,
            placed.Position.Y,
            ground + (item ? 0f : look?.Number("umvh", 0f) ?? 0f),
            placed.Rotation,
            placed.Scale.X * scale,
            placed.Scale.Y * scale,
            placed.Scale.Z * scale,
            look?.Model(item ? "ifil" : "umdl"),
            null,
            item ? -1 : placed.CustomPlayerColorId >= 0 ? placed.CustomPlayerColorId : placed.OwnerId,
            item ? -1 : placed.OwnerId,
            TypeLook.TintOf(look, prefix + "clr", prefix + "clg", prefix + "clb"),
            placed.Variation,
            item || look == null ? null : ShadowOf(look));
    }

    private static PlacedThing StartOf(UnitData placed, int number, float ground) => new(
        number,
        ThingKind.StartLocation,
        StartLocation,
        Texts.Get("terrain.startLocation", ("player", placed.OwnerId + 1)),
        null,
        placed.Position.X,
        placed.Position.Y,
        ground,
        placed.Rotation,
        1,
        1,
        1,
        null,
        null,
        placed.OwnerId,
        placed.OwnerId,
        White,
        placed.Variation);

    // The name of a type that stands for one picked by chance when the game starts; null for any other.
    private static string? RandomName(string id) => id switch
    {
        "uDNR" => Texts.Get("terrain.randomUnit"),
        "bDNR" => Texts.Get("terrain.randomBuilding"),
        "iDNR" => Texts.Get("terrain.randomItem"),
        _ => null,
    };

    // A unit type's shadow image; null for none ("_" or nothing, as a building has) or one of no size.
    private static UnitShadow? ShadowOf(TypeLook look)
    {
        var image = look.Text("ushu");
        if (string.IsNullOrWhiteSpace(image) || image == "_")
        {
            return null;
        }

        var shadow = new UnitShadow(
            $@"ReplaceableTextures\Shadows\{image}.blp",
            look.Number("ushx", 0f),
            look.Number("ushy", 0f),
            look.Number("ushw", 0f),
            look.Number("ushh", 0f));
        return shadow.Width > 0 && shadow.Height > 0 ? shadow : null;
    }

    private TypeLook? Look(ObjectKind kind, string id)
    {
        if (!_types.TryGetValue((kind, id), out var look))
        {
            look = _types[(kind, id)] = objects.Find(kind, id) is { } type ? new TypeLook(type, mode) : null;
        }

        return look;
    }

    // The cells of a destructable type's pathing texture (bptx), its width and height; null for a type with none, which the
    // game leaves where it is asked to stand (to a quarter, too little to draw).
    private (int Width, int Height)? CellsOf(TypeLook type)
    {
        if (type.Text("bptx") is not { Length: > 0 } path || path == "_")
        {
            return null;
        }

        if (!_cells.TryGetValue(path, out var cells))
        {
            cells = _cells[path] = game.File(path, GraphicsMode.Sd) is { } bytes && Textures.Decode(bytes) is { } picture
                ? (picture.Width, picture.Height)
                : null;
        }

        return cells;
    }
}
