using System.Globalization;
using System.Text.Json.Serialization;
using MoonwellEditor.Assets;
using MoonwellEditor.Files;
using MoonwellEditor.Model;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Map;

/// <summary>What kind of thing is placed; it goes to the page by its name (<c>StartLocation</c>).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ThingKind>))]
public enum ThingKind
{
    /// <summary>A unit, from <c>war3mapUnits.doo</c>.</summary>
    Unit,

    /// <summary>An item, from <c>war3mapUnits.doo</c>.</summary>
    Item,

    /// <summary>A player's start location (<c>sloc</c>), from <c>war3mapUnits.doo</c>.</summary>
    StartLocation,

    /// <summary>A destructable, from <c>war3map.doo</c>.</summary>
    Destructable,

    /// <summary>A doodad, from <c>war3map.doo</c>.</summary>
    Doodad,
}

/// <summary>A thing placed on the map, as the view draws and picks it.</summary>
/// <param name="Number">Its number, from 1, in the order of the list: the doodad file's, then the unit file's.</param>
/// <param name="Kind">What it is.</param>
/// <param name="TypeId">Its type's id, <c>hfoo</c>.</param>
/// <param name="Name">Its type's name; its id when the map and game have no such type.</param>
/// <param name="Ref">The name triggers use for it, <c>gg_unit_hfoo_0001</c>; null for a doodad and a start location.</param>
/// <param name="X">Where it stands.</param>
/// <param name="Y">Where it stands.</param>
/// <param name="Z">Where it stands: a unit on the ground plus its fly height, a doodad or destructable at its file's z.</param>
/// <param name="Facing">Its facing in radians, as the files hold it, counter-clockwise from east.</param>
/// <param name="ScaleX">Its scale along x.</param>
/// <param name="ScaleY">Its scale along y.</param>
/// <param name="ScaleZ">Its scale along z.</param>
/// <param name="Model">
/// Its model's game path, as object data writes it; one of World Editor's own (<see cref="EditorModels"/>) for a start
/// location, a random type and a type without a model.
/// </param>
/// <param name="Texture">The texture its model's replaceable texture takes (a tree's), or null.</param>
/// <param name="Player">The player whose colour its team colour takes, 0 for player 1; -1 for none.</param>
/// <param name="Owner">The player who owns it, 0 for player 1, 24 for Neutral Hostile, 27 for Neutral Passive; -1 for none.</param>
/// <param name="Tint">Its tint, 0xRRGGBB.</param>
/// <param name="Variation">Its variation, from its file: which of its model's shapes it is.</param>
/// <param name="Shadow">A unit's shadow image in Classic; null for none (a building's shadow is baked into the map).</param>
/// <param name="Circle">How many game units its selection circle is across; 0 for one the size of its model.</param>
public sealed record PlacedThing(
    int Number,
    ThingKind Kind,
    string TypeId,
    string Name,
    string? Ref,
    float X,
    float Y,
    float Z,
    float Facing,
    float ScaleX,
    float ScaleY,
    float ScaleZ,
    string Model,
    string? Texture,
    int Player,
    int Owner,
    int Tint,
    int Variation = 0,
    UnitShadow? Shadow = null,
    float Circle = 0);

/// <summary>
/// The models World Editor draws what has none of its own with, from <c>UI\WorldEditData.txt</c>'s <c>[WorldEditArt]</c>,
/// and the scales of the random ones from its <c>[TerrainEditor]</c> part.
/// </summary>
internal static class EditorModels
{
    /// <summary>A player's start location, in the player's colour.</summary>
    public const string StartLocation = @"Objects\StartLocation\StartLocation.mdl";

    /// <summary>A type the map no longer has, and one without a model.</summary>
    public const string Invalid = @"Objects\InvalidObject\InvalidObject.mdl";

    /// <summary>A type picked by chance when the game starts.</summary>
    public const string Random = @"Objects\RandomObject\RandomObject.mdl";

    /// <summary>How large a random type's model is, and its selection circle's scale; null for any other type.</summary>
    public static (float Scale, float Circle)? RandomScale(string id) => id switch
    {
        "uDNR" => (2.5f, 1f),
        "bDNR" => (5f, 2f),
        "iDNR" => (1.5f, 1f),
        _ => null,
    };
}

/// <summary>
/// A unit's shadow image, the picture Classic lays flat on the ground under it (<c>ushu</c>, <c>ushx</c>, <c>ushy</c>,
/// <c>ushw</c>, <c>ushh</c>): the unit stands <paramref name="X"/>, <paramref name="Y"/> from the picture's bottom left
/// (*claim*), which is <paramref name="Width"/> by <paramref name="Height"/>.
/// </summary>
/// <param name="Texture">The picture's path, <c>ReplaceableTextures\Shadows\Shadow.blp</c>.</param>
/// <param name="X">How far right of the picture's left edge the unit stands.</param>
/// <param name="Y">How far up from the picture's bottom edge the unit stands.</param>
/// <param name="Width">The picture's width.</param>
/// <param name="Height">The picture's height.</param>
public sealed record UnitShadow(string Texture, float X, float Y, float Width, float Height);

/// <summary>A region, as the view draws and picks it.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Ref">The name triggers use for it, <c>gg_rct_Spawn</c>.</param>
/// <param name="Left">Its left edge.</param>
/// <param name="Bottom">Its bottom edge.</param>
/// <param name="Right">Its right edge.</param>
/// <param name="Top">Its top edge.</param>
/// <param name="Color">Its colour, 0xRRGGBB.</param>
/// <param name="Creation">Its creation number, which a waygate names.</param>
/// <param name="Weather">Its weather effect's id, <c>RAhr</c>; empty for none.</param>
/// <param name="Sound">The name of its ambient sound, one of the map's sounds; empty for none.</param>
public sealed record RegionMark(
    string Name,
    string Ref,
    float Left,
    float Bottom,
    float Right,
    float Top,
    int Color,
    int Creation = 0,
    string Weather = "",
    string Sound = "");

/// <summary>A camera, as the view draws and picks it.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Ref">The name triggers use for it, <c>gg_cam_Intro</c>.</param>
/// <param name="X">The x it looks at.</param>
/// <param name="Y">The y it looks at.</param>
/// <param name="Z">Its height offset.</param>
/// <param name="Rotation">Its rotation in degrees.</param>
/// <param name="AngleOfAttack">Its angle of attack in degrees.</param>
/// <param name="Distance">Its distance from what it looks at.</param>
/// <param name="FieldOfView">Its field of view in degrees.</param>
/// <param name="Roll">Its roll in degrees.</param>
/// <param name="FarZ">How far it sees.</param>
/// <param name="NearZ">How near it sees.</param>
/// <param name="LocalPitch">Its pitch about itself, in degrees.</param>
/// <param name="LocalYaw">Its yaw about itself, in degrees.</param>
/// <param name="LocalRoll">Its roll about itself, in degrees.</param>
public sealed record CameraMark(
    string Name,
    string Ref,
    float X,
    float Y,
    float Z,
    float Rotation,
    float AngleOfAttack,
    float Distance,
    float FieldOfView,
    float Roll = 0,
    float FarZ = 5000,
    float NearZ = 16,
    float LocalPitch = 0,
    float LocalYaw = 0,
    float LocalRoll = 0);

/// <summary>
/// The things placed on the map, its regions and its cameras, with what the view needs to draw them: each type's model,
/// scale and tint from the session's object data (the map's own objects and unsaved changes included), and the name
/// triggers use.
/// </summary>
public static class Placed
{
    private const string StartLocation = "sloc";

    // How many game units a unit's selection circle is across at a selection scale of 1: UI\MiscData.txt's
    // [SelectionCircle] ScaleFactor.
    private const float CircleScale = 72f;

    /// <summary>The doodads, destructables, units, items and start locations of the map, in a graphics mode.</summary>
    public static IReadOnlyList<PlacedThing> Things(
        MapFiles files, TerrainGrid? grid, Session session, IMapGameFiles game, string mode)
    {
        var things = new List<PlacedThing>();
        var types = new Dictionary<(ObjectKind, string), ObjectView?>();
        var cells = new Dictionary<string, (int Width, int Height)?>(StringComparer.OrdinalIgnoreCase);
        ObjectView? View(ObjectKind kind, string id)
        {
            if (!types.TryGetValue((kind, id), out var view))
            {
                view = types[(kind, id)] = session.Object(kind, id);
            }

            return view;
        }

        foreach (var doodad in files.Doodads?.Doodads ?? [])
        {
            var id = doodad.TypeId.ToRawcode();
            var skin = doodad.SkinId == 0 ? id : doodad.SkinId.ToRawcode();
            var destructable = View(ObjectKind.Destructable, id);
            var kind = destructable != null || View(ObjectKind.Doodad, id) == null
                ? ThingKind.Destructable
                : ThingKind.Doodad;
            var objectKind = kind == ThingKind.Destructable ? ObjectKind.Destructable : ObjectKind.Doodad;
            var view = View(objectKind, id);
            var look = View(objectKind, skin) ?? view;
            var (x, y, facing) = (doodad.Position.X, doodad.Position.Y, doodad.Rotation);
            var prefix = kind == ThingKind.Destructable ? "b" : "d";
            var fixedRotation = look == null ? -1f : Number(look, prefix + "fxr", mode, 0, -1f);
            if (fixedRotation >= 0)
            {
                // The game ignores a fixed-rotation type's facing, and puts the destructable where CreateDestructable
                // puts one (docs/game-facts.md, Destructables, 10-27 and 11-08).
                facing = fixedRotation * MathF.PI / 180f;
                if (kind == ThingKind.Destructable && view != null && CellsOf(view, game, cells) is var (width, height))
                {
                    // The texture's width lies along x, except at a facing of exactly 0 or 180.
                    var across = fixedRotation is 0f or 180f ? height : width;
                    var up = fixedRotation is 0f or 180f ? width : height;
                    x = OnGrid(x, across);
                    y = OnGrid(y, up);
                }
            }

            var tint = kind == ThingKind.Destructable
                ? Tint(look, "bvcr", "bvcg", "bvcb", mode, 0)
                : Tint(look, "dvr1", "dvg1", "dvb1", mode, doodad.Variation + 1);
            var texture = kind == ThingKind.Destructable && look != null ? Text(look, "btxf", mode, 0) : null;
            things.Add(new PlacedThing(
                things.Count + 1,
                kind,
                id,
                view?.Name ?? id,
                kind == ThingKind.Destructable ? TriggerNames.Destructable(id, doodad.CreationNumber) : null,
                x,
                y,
                doodad.Position.Z,
                facing,
                doodad.Scale.X,
                doodad.Scale.Y,
                doodad.Scale.Z,
                look == null ? EditorModels.Invalid : Model(look, prefix + "fil", prefix + "var", doodad.Variation, mode),
                string.IsNullOrEmpty(texture) ? null : texture,
                -1,
                -1,
                tint,
                doodad.Variation,
                Circle: look == null ? 0 : Number(look, prefix + "sel", mode, 0, 0f) * Math.Max(doodad.Scale.X, doodad.Scale.Y)));
        }

        foreach (var unit in files.Units?.Units ?? [])
        {
            var id = unit.TypeId.ToRawcode();
            var skin = unit.SkinId == 0 ? id : unit.SkinId.ToRawcode();
            var player = unit.CustomPlayerColorId >= 0 ? unit.CustomPlayerColorId : unit.OwnerId;
            var ground = grid?.GroundAt(unit.Position.X, unit.Position.Y) ?? unit.Position.Z;
            if (id == StartLocation)
            {
                things.Add(new PlacedThing(
                    things.Count + 1, ThingKind.StartLocation, id,
                    Texts.Get("app.mapView.startLocation", ("player", unit.OwnerId + 1)), null,
                    unit.Position.X, unit.Position.Y, ground, unit.Rotation, 1, 1, 1, EditorModels.StartLocation, null, player, unit.OwnerId, 0xFFFFFF,
                    unit.Variation));
                continue;
            }

            var item = unit.IsItem();
            var objectKind = item ? ObjectKind.Item : ObjectKind.Unit;
            var view = View(objectKind, id);
            var look = View(objectKind, skin) ?? view;
            var prefix = item ? "i" : "u";
            var random = EditorModels.RandomScale(id);
            var scale = look == null ? random?.Scale ?? 1f : Number(look, item ? "isca" : "usca", mode, 0, 1f);
            var circle = look == null ? (random?.Circle ?? 0) * CircleScale
                : item ? Number(look, "issc", mode, 0, 0f)
                : Number(look, "ussc", mode, 0, 0f) * CircleScale;
            var height = look == null || item ? 0f : Number(look, "umvh", mode, 0, 0f);
            things.Add(new PlacedThing(
                things.Count + 1,
                item ? ThingKind.Item : ThingKind.Unit,
                id,
                view?.Name ?? RandomName(id) ?? id,
                item ? TriggerNames.Item(id, unit.CreationNumber) : TriggerNames.Unit(id, unit.CreationNumber),
                unit.Position.X,
                unit.Position.Y,
                ground + height,
                unit.Rotation,
                unit.Scale.X * scale,
                unit.Scale.Y * scale,
                unit.Scale.Z * scale,
                look != null ? Model(look, item ? "ifil" : "umdl", null, 0, mode) : random != null ? EditorModels.Random : EditorModels.Invalid,
                null,
                item ? -1 : player,
                item ? -1 : unit.OwnerId,
                Tint(look, prefix + "clr", prefix + "clg", prefix + "clb", mode, 0),
                unit.Variation,
                item || look == null ? null : ShadowOf(look, mode),
                circle));
        }

        return things;
    }

    /// <summary>The name of a type that stands for one picked by chance when the game starts; null for any other.</summary>
    internal static string? RandomName(string id) => id switch
    {
        "uDNR" => Texts.Get("app.terrain.randomUnit"),
        "bDNR" => Texts.Get("app.terrain.randomBuilding"),
        "iDNR" => Texts.Get("app.terrain.randomItem"),
        _ => null,
    };

    // Along one axis, where the game puts a destructable whose pathing texture is `cells` across: the 64 grid toward
    // 0, then 32 further from 0 when half the cells is odd, a place of 0 counting as above (docs/game-facts.md).
    internal static float OnGrid(float at, int cells)
    {
        var grid = 64f * MathF.Truncate(at / 64f);
        return cells / 2 % 2 == 1 ? grid + (at < 0 ? -32f : 32f) : grid;
    }

    // The cells of a destructable type's pathing texture (bptx), its width and height; null for a type with none, which
    // the game leaves where it is asked to stand (to a quarter, too little to draw).
    private static (int Width, int Height)? CellsOf(
        ObjectView view, IMapGameFiles game, Dictionary<string, (int Width, int Height)?> known)
    {
        var path = Text(view, "bptx", "sd", 0);
        if (string.IsNullOrEmpty(path) || path == "_")
        {
            return null;
        }

        if (!known.TryGetValue(path, out var cells))
        {
            cells = known[path] = game.File(path, "sd") is { } bytes && Textures.Decode(bytes) is { } picture
                ? (picture.Width, picture.Height)
                : null;
        }

        return cells;
    }

    // A unit type's shadow image; null for none ("_" or nothing, as a building has) or one of no size.
    private static UnitShadow? ShadowOf(ObjectView look, string mode)
    {
        var image = Text(look, "ushu", mode, 0);
        if (string.IsNullOrWhiteSpace(image) || image == "_")
        {
            return null;
        }

        var shadow = new UnitShadow(
            @"ReplaceableTextures\Shadows\" + image + ".blp",
            Number(look, "ushx", mode, 0, 0f),
            Number(look, "ushy", mode, 0, 0f),
            Number(look, "ushw", mode, 0, 0f),
            Number(look, "ushh", mode, 0, 0f));
        return shadow.Width > 0 && shadow.Height > 0 ? shadow : null;
    }

    /// <summary>The map's regions.</summary>
    public static IReadOnlyList<RegionMark> Regions(MapRegions? regions) =>
        (regions?.Regions ?? []).Select(region => new RegionMark(
            region.Name,
            TriggerNames.Region(region.Name),
            region.Left,
            region.Bottom,
            region.Right,
            region.Top,
            region.Color.ToArgb() & 0xFFFFFF,
            region.CreationNumber,
            region.WeatherType == 0 ? "" : FourCC.Text((int)region.WeatherType),
            region.AmbientSound ?? "")).ToList();

    /// <summary>The map's cameras.</summary>
    public static IReadOnlyList<CameraMark> Cameras(MapCameras? cameras) =>
        (cameras?.Cameras ?? []).Select(camera => new CameraMark(
            camera.Name,
            TriggerNames.Camera(camera.Name),
            camera.TargetPosition.X,
            camera.TargetPosition.Y,
            camera.ZOffset,
            camera.Rotation,
            camera.AngleOfAttack,
            camera.TargetDistance,
            camera.FieldOfView,
            camera.Roll,
            camera.FarClippingPlane,
            camera.NearClippingPlane,
            camera.LocalPitch,
            camera.LocalYaw,
            camera.LocalRoll)).ToList();

    // The model a type draws in the mode: with more than one variation, the variation's number before the extension
    // (*claim*, checked against the install's files on five maps). World Editor's own when the type has none.
    private static string Model(ObjectView view, string field, string? variations, int variation, string mode)
    {
        var path = Text(view, field, mode, 0);
        if (string.IsNullOrWhiteSpace(path))
        {
            return EditorModels.Invalid;
        }

        var count = variations == null ? 1 : (int)Number(view, variations, mode, 0, 1f);
        return VariationOf(path, count, variation);
    }

    // A model path with its variation's number before the extension when there is more than one, and .mdl when it has
    // none of the model extensions.
    internal static string VariationOf(string path, int count, int variation)
    {
        var extension = Path.GetExtension(path);
        if (extension.Equals(".mdl", StringComparison.OrdinalIgnoreCase) || extension.Equals(".mdx", StringComparison.OrdinalIgnoreCase))
        {
            path = path[..^extension.Length];
        }
        else
        {
            extension = ".mdl";
        }

        return count > 1 ? path + variation.ToString(CultureInfo.InvariantCulture) + extension : path + extension;
    }

    // A field's value in the mode: the map's own when it changes the field, else the mode's standard value.
    internal static string? Text(ObjectView view, string field, string mode, int level)
    {
        var found = view.Fields.FirstOrDefault(each => each.Id == field && (each.Level == level || level == 0))
            ?? view.Fields.FirstOrDefault(each => each.Id == field);
        if (found == null)
        {
            return null;
        }

        return !found.Changed && found.Modes != null && found.Modes.TryGetValue(mode, out var standard)
            ? standard
            : found.Value;
    }

    private static float Number(ObjectView view, string field, string mode, int level, float fallback) =>
        float.TryParse(Text(view, field, mode, level), NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? value
            : fallback;

    // Three colour fields as 0xRRGGBB; white for a missing type or field.
    private static int Tint(ObjectView? view, string red, string green, string blue, string mode, int level)
    {
        if (view == null)
        {
            return 0xFFFFFF;
        }

        int Part(string field) => Math.Clamp((int)Number(view, field, mode, level, 255f), 0, 255);
        return (Part(red) << 16) | (Part(green) << 8) | Part(blue);
    }
}
