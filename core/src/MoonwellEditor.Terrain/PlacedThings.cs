using System.Globalization;
using System.Text;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.MapScript;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Extensions;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain;

/// <summary>
/// The things placed on a map, with what the view needs to draw them: each type's model, scale and tint from the map's
/// objects, unsaved changes included, and the name triggers use.
/// </summary>
/// <param name="looks">What their types look like.</param>
/// <param name="grid">The map's ground; null without it, and things then stand at their files' heights.</param>
/// <param name="cells">Where units can walk and ships float, a byte a cell; null for a map without the file.</param>
internal sealed class PlacedThings(TypeLooks looks, TerrainGrid? grid, byte[]? cells)
{
    private const int White = 0xFFFFFF;
    private const float Quarter = MathF.PI / 2f;

    // How far a unit's selection circle is across at a selection scale of 1 (UI\MiscData.txt, [SelectionCircle] ScaleFactor).
    private const float CircleScale = 72f;

    private readonly Lazy<UnitShadow?> _itemShadow = new(() => ItemShadow(looks.Game));
    private readonly List<CastShadow> _cast = [];

    /// <summary>The shadows that the buildings and destructables made so far cast on the ground in Classic.</summary>
    public IReadOnlyList<CastShadow> Cast => _cast;

    /// <summary>A thing by its number, as the view draws it.</summary>
    public PlacedThing Of(int number, WidgetData thing) => thing switch
    {
        DoodadData doodad => Of(doodad, number),
        UnitData unit when unit.IsStart() => StartOf(unit, number),
        _ => Of((UnitData)thing, number),
    };

    /// <summary>
    /// Along one axis, where the game puts a building or a destructable whose pathing texture is <paramref name="cells"/>
    /// across: the 64 grid toward 0, then 32 further from 0 when half the cells is odd, a place of 0 counting as above (seen in
    /// the game, 2026-11-08, for CreateDestructable, and measured in 3.0.1 for those of the map's files).
    /// </summary>
    internal static float OnGrid(float at, int cells)
    {
        var grid = 64f * MathF.Truncate(at / 64f);
        return cells / 2 % 2 == 1 ? grid + (at < 0 ? -32f : 32f) : grid;
    }

    /// <summary>
    /// Along one axis, where the game puts a doodad whose pathing texture is <paramref name="cells"/> across, or such a
    /// destructable with the state's first flag: the nearest place of the 64 grid, or between two of them when half the cells is
    /// odd (measured in 3.0.1).
    /// </summary>
    internal static float Nearest(float at, int cells)
    {
        var off = cells / 2 % 2 == 1 ? 32f : 0f;
        return (64f * MathF.Floor(((at - off) / 64f) + 0.5f)) + off;
    }

    // A doodad or a destructable. One of a type that is neither any more counts as a doodad, which no trigger can name.
    private PlacedThing Of(DoodadData placed, int number)
    {
        var id = placed.TypeId.ToRawcode();
        var skin = placed.SkinId == 0 ? id : placed.SkinId.ToRawcode();
        var destructable = looks.Find(ObjectKind.Destructable, id) != null;
        var kind = destructable ? ObjectKind.Destructable : ObjectKind.Doodad;
        var type = looks.Find(kind, id);
        var look = looks.Find(kind, skin) ?? type;
        var prefix = destructable ? "b" : "d";
        // A destructable with the state's first flag, as those outside the playable area have, the game makes like a doodad.
        var plain = !destructable || placed.State.HasFlag(DoodadState.NonSolidVisible);
        var texture = looks.FootprintOf(type, destructable ? "bptx" : "dptx");
        // A type with a fixed facing ignores the file's (seen in the game, 2026-10-27), but not one without a pathing texture
        // (seen in 3.0.1 on seven destructables and a doodad).
        var turned = texture == null ? -1f : look?.Number(prefix + "fxr", -1f) ?? -1f;
        var facing = turned >= 0 ? turned * MathF.PI / 180f : placed.Rotation;

        var (x, y) = (placed.Position.X, placed.Position.Y);
        if (texture != null)
        {
            // The game turns the texture by quarters only, and what it cannot turn without a change with it.
            if (turned < 0 && !texture.Even)
            {
                facing = MathF.Floor((facing / Quarter) + 0.5f) % 4 * Quarter;
            }

            // The texture's width lies along x, except at a facing nearer 0 or 180.
            var swapped = MathF.Abs(MathF.Cos(facing)) > MathF.Abs(MathF.Sin(facing));
            var (across, up) = swapped ? (texture.Height, texture.Width) : (texture.Width, texture.Height);

            (x, y) = plain ? (Nearest(x, across), Nearest(y, up)) : (OnGrid(x, across), OnGrid(y, up));
        }

        // The file's height counts only with the state's flag for it (seen in 3.0.1).
        var floats = !destructable && look?.Number("dflt", 0f) == 1f;
        var z = grid == null || placed.State.HasFlag(DoodadState.WithZ)
            ? placed.Position.Z
            : (floats ? grid.WaterAt(x, y) : null) ?? grid.GroundAt(x, y);
        var dead = destructable && placed.Life == 0;
        if (destructable && !dead)
        {
            Casts(look, "bshd", x, y);
        }

        // A doodad's scale is the file's kept between the type's least and most, times its default scale in the mode, and a
        // destructable's the file's (measured in 3.0.1).
        var size = look?.Number(prefix + "des", 1f) ?? 1f;
        var (least, most) = (look?.Number(prefix + "mis", 0f) ?? 0f, look?.Number(prefix + "mas", float.MaxValue) ?? float.MaxValue);
        float Sized(float scale) => plain ? MathF.Max(MathF.Min(scale, most), least) * size : scale;
        var (scaleX, scaleY) = (Sized(placed.Scale.X), Sized(placed.Scale.Y));

        return new PlacedThing(
            number,
            destructable ? ThingKind.Destructable : ThingKind.Doodad,
            id,
            type?.Name ?? id,
            destructable ? TriggerNames.Destructable(id, placed.CreationNumber) : null,
            x,
            y,
            z,
            facing,
            scaleX,
            scaleY,
            Sized(placed.Scale.Z),
            looks.ModelOf(look, prefix, placed.Variation) ?? ThingRules.UnknownModel,
            destructable ? TextureOf(look, x, y) : null,
            (int)(look?.Number(prefix + "tco", -1f) ?? -1f),
            -1,
            destructable
                ? TintOf(look, whole: plain || !placed.State.HasFlag(DoodadState.Normal))
                : TypeLook.TintOf(look, "dvr1", "dvg1", "dvb1", placed.Variation + 1),
            placed.Variation,
            Dead: dead,
            Roll: placed.Roll,
            Pitch: placed.Pitch,
            Circle: (look?.Number(prefix + "sel", 0f) ?? 0f) * MathF.Max(scaleX, scaleY),
            Scale: placed.Scale.X,
            FileFacing: facing == placed.Rotation ? null : placed.Rotation,
            Body: BodyOf(type, destructable, dead));
    }

    private PlacedThing Of(UnitData placed, int number)
    {
        var id = placed.TypeId.ToRawcode();
        var skin = placed.SkinId == 0 ? id : placed.SkinId.ToRawcode();
        var item = placed.IsItem();
        var kind = item ? ObjectKind.Item : ObjectKind.Unit;
        var type = looks.Find(kind, id);
        var look = looks.Find(kind, skin) ?? type;
        var prefix = item ? "i" : "u";
        var model = look?.Model(item ? "ifil" : "umdl");
        var random = EditorModels.OfRandom(id);
        var scale = look?.Number(prefix + "sca", 1f) ?? random?.Scale ?? 1f;
        var circle = look == null
            ? (random?.Circle ?? 0f) * CircleScale
            : look.Number(prefix + "ssc", 0f) * (item ? 1f : CircleScale);
        var (x, y) = (placed.Position.X, placed.Position.Y);
        if (!item && looks.FootprintOf(type, "upat") is { } texture)
        {
            (x, y) = (OnGrid(x, texture.Width), OnGrid(y, texture.Height));
            Casts(look, "ushb", x, y);
        }

        // What hovers, floats or flies does so over the water where there is some, and what both walks and swims, as a naga,
        // where only ships go, however deep it is there (seen in 3.0.1).
        var moves = item ? null : type?.Text("umvt");
        var water = moves is "hover" or "float" or "fly" || (moves == "amph" && OnlyShips(x, y)) ? grid?.WaterAt(x, y) : null;
        var swims = moves == "amph" && water != null;
        var ground = water ?? (item ? grid?.GroundAt(x, y) : GroundOf(look, x, y)) ?? placed.Position.Z;
        var (pitch, roll) = item || water != null || look == null ? (0f, 0f) : LeanOf(look, x, y, placed.Rotation);
        return new PlacedThing(
            number,
            item ? ThingKind.Item : ThingKind.Unit,
            id,
            type?.Name ?? RandomName(id) ?? id,
            item ? TriggerNames.Item(id, placed.CreationNumber) : TriggerNames.Unit(id, placed.CreationNumber),
            x,
            y,
            ground + (item ? 0f : look?.Number("umvh", 0f) ?? 0f),
            placed.Rotation,
            placed.Scale.X * scale,
            placed.Scale.Y * scale,
            placed.Scale.Z * scale,
            model ?? (look == null && random != null ? EditorModels.Random : ThingRules.UnknownModel),
            null,
            item ? -1 : ColorOf(placed, look),
            item ? -1 : UnitOwner.Of(placed),
            TypeLook.TintOf(look, prefix + "clr", prefix + "clg", prefix + "clb"),
            placed.Variation,
            look == null || model == null ? null : item ? _itemShadow.Value : ShadowOf(look),
            Roll: roll,
            Pitch: pitch,
            Animation: item ? "" : AnimationOf(id, type, look, swims),
            Under: item || look == null ? null : looks.UnderOf(look),
            Circle: circle,
            Body: item ? null : BodyOf(id, type));
    }

    // The room a doodad or a destructable takes up. A dead one has another texture, a tree's stump none, and a bridge is there to
    // be stood on.
    private Body? BodyOf(TypeLook? type, bool destructable, bool dead) => destructable && type?.Text("bwal") == "1"
        ? null
        : looks.FootprintOf(type, !destructable ? "dptx" : dead ? "bptd" : "bptx")?.Body;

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

    // A destructable's tint, its type's. Of a standard type the game takes one that the map changes in part for none, except for
    // those made like doodads and those that the script makes, which have neither of the state's first two flags: World Editor
    // writes the whole tint there (seen in 3.0.1).
    private static int TintOf(TypeLook? look, bool whole) =>
        !whole && look?.ChangedInPart("bvcr", "bvcg", "bvcb") == true ? White : TypeLook.TintOf(look, "bvcr", "bvcg", "bvcb");

    // The texture a destructable's type gives its model: on blight the one of that name for it, where there is one, as for most
    // trees (seen in 3.0.1).
    private string? TextureOf(TypeLook? look, float x, float y)
    {
        if (look?.Text("btxf") is not { Length: > 0 } texture)
        {
            return null;
        }

        var blighted = Path.ChangeExtension(texture, null) + "Blight";
        return grid?.BlightedAt(x, y) == true && looks.HasTexture(blighted) ? blighted : texture;
    }

    // Notes the shadow a type casts on the ground, by the field that names its picture.
    private void Casts(TypeLook? look, string field, float x, float y)
    {
        if (look?.Text(field) is { Length: > 0 } picture && picture is not ("_" or "none"))
        {
            _cast.Add(new CastShadow(x, y, ShadowPicture(Path.ChangeExtension(picture, null))));
        }
    }

    private PlacedThing StartOf(UnitData placed, int number) => new(
        number,
        ThingKind.StartLocation,
        ThingRules.StartLocation,
        Texts.Get("terrain.startLocation", ("player", placed.OwnerId + 1)),
        null,
        placed.Position.X,
        placed.Position.Y,
        grid?.GroundAt(placed.Position.X, placed.Position.Y) ?? placed.Position.Z,
        placed.Rotation,
        1,
        1,
        1,
        EditorModels.StartLocation,
        null,
        placed.OwnerId,
        placed.OwnerId,
        White,
        placed.Variation);

    // The name of a type that stands for one picked by chance when the game starts; null for any other.
    internal static string? RandomName(string id) =>
        id == ThingRules.RandomUnit ? Texts.Get("terrain.randomUnit")
        : id == ThingRules.RandomBuilding ? Texts.Get("terrain.randomBuilding")
        : id == ThingRules.RandomItem ? Texts.Get("terrain.randomItem")
        : null;

    // A unit type's shadow image; null for none ("_" or nothing) or one of no size, and for a building: an ancient has one for
    // when it walks (seen in 3.0.1).
    private static UnitShadow? ShadowOf(TypeLook look)
    {
        static bool Named(string? picture) => !string.IsNullOrWhiteSpace(picture) && picture != "_";
        if (look.Text("ushu") is not { } image || !Named(image) || Named(look.Text("ushb")))
        {
            return null;
        }

        var shadow = new UnitShadow(
            ShadowPicture(image),
            look.Number("ushx", 0f),
            look.Number("ushy", 0f),
            look.Number("ushw", 0f),
            look.Number("ushh", 0f),
            look.Number("ushr", 0f) != 0f);
        return shadow.Width > 0 && shadow.Height > 0 ? shadow : null;
    }

    // The shadow image all items have; null without the game's file that says so.
    private static UnitShadow? ItemShadow(IGameFiles game)
    {
        if (game.File("Units/MiscData.txt", GraphicsMode.Sd) is not { } bytes)
        {
            return null;
        }

        var text = Encoding.UTF8.GetString(bytes);
        float[] Pair(string key) => [.. (GameText.Entry(text, "Misc", key) ?? "").Split(',').Select(Number)];
        static float Number(string part) => float.TryParse(part, CultureInfo.InvariantCulture, out var value) ? value : 0f;
        return GameText.Entry(text, "Misc", "ItemShadowFile") is { Length: > 0 } image
            && Pair("ItemShadowSize") is [> 0f and var width, > 0f and var height] && Pair("ItemShadowOffset") is [var x, var y]
                ? new UnitShadow(ShadowPicture(image), x, y, width, height, OnWater: false)
                : null;
    }

    private static string ShadowPicture(string name) => $@"ReplaceableTextures\Shadows\{name}.blp";
}
