using MoonwellEditor.MapScript;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain;

/// <summary>
/// The doodads and destructables placed on a map, for <see cref="PlacedThings"/>. One of a type that is neither any more counts as a
/// doodad, which no trigger can name.
/// </summary>
/// <param name="looks">What their types look like.</param>
/// <param name="grid">The map's ground; null without it.</param>
internal sealed class PlacedDoodads(TypeLooks looks, TerrainGrid? grid)
{
    private const int White = 0xFFFFFF;
    private const float Quarter = MathF.PI / 2f;

    /// <summary>One of them, and the shadow it casts on the ground in Classic, null for none.</summary>
    public (PlacedThing Thing, CastShadow? Shadow) Of(int number, DoodadData placed)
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
        var dead = destructable && placed.Life == 0;
        var (x, y, facing) = PlaceOf(placed, looks.FootprintOf(type, prefix + "ptx"), look?.Number(prefix + "fxr", -1f) ?? -1f, plain);
        var scale = ScaleOf(look, prefix, plain);
        var (scaleX, scaleY) = (scale(placed.Scale.X), scale(placed.Scale.Y));
        var thing = new PlacedThing(
            Number: number,
            Kind: destructable ? ThingKind.Destructable : ThingKind.Doodad,
            TypeId: id,
            Name: type?.Name ?? id,
            Ref: destructable ? TriggerNames.Destructable(id, placed.CreationNumber) : null,
            X: x,
            Y: y,
            Z: HeightOf(placed, x, y, floats: !destructable && look?.Number("dflt", 0f) == 1f),
            Facing: facing,
            ScaleX: scaleX,
            ScaleY: scaleY,
            ScaleZ: scale(placed.Scale.Z),
            Model: looks.ModelOf(look, prefix, placed.Variation) ?? ThingRules.UnknownModel,
            Texture: destructable ? TextureOf(look, x, y) : null,
            Player: (int)(look?.Number(prefix + "tco", -1f) ?? -1f),
            Owner: -1,
            Tint: destructable
                ? TintOf(look, whole: plain || !placed.State.HasFlag(DoodadState.Normal))
                : TypeLook.TintOf(look, "dvr1", "dvg1", "dvb1", placed.Variation + 1),
            Variation: placed.Variation,
            Dead: dead,
            Roll: placed.Roll,
            Pitch: placed.Pitch,
            Circle: (look?.Number(prefix + "sel", 0f) ?? 0f) * MathF.Max(scaleX, scaleY),
            Scale: placed.Scale.X,
            FileFacing: facing == placed.Rotation ? null : placed.Rotation,
            Body: destructable ? BodyOf(type, dead) : looks.FootprintOf(type, "dptx")?.Body);
        return (thing, destructable && !dead ? ThingShadows.CastBy(look, "bshd", x, y) : null);
    }

    // Where the game puts one, and which way it faces: both go by its pathing texture, and without one are the file's. A type with a
    // fixed facing ignores the file's (seen in the game, 2026-10-27), but not one without a pathing texture (seen in 3.0.1 on seven
    // destructables and a doodad).
    private static (float X, float Y, float Facing) PlaceOf(DoodadData placed, Footprint? texture, float fixedFacing, bool plain)
    {
        var (x, y) = (placed.Position.X, placed.Position.Y);
        if (texture == null)
        {
            return (x, y, placed.Rotation);
        }

        // The game turns the texture by quarters only, and what it cannot turn without a change with it.
        var facing = fixedFacing >= 0 ? fixedFacing * MathF.PI / 180f
            : texture.Even ? placed.Rotation
            : MathF.Floor((placed.Rotation / Quarter) + 0.5f) % 4 * Quarter;

        // The texture's width lies along x, except at a facing nearer 0 or 180.
        var swapped = MathF.Abs(MathF.Cos(facing)) > MathF.Abs(MathF.Sin(facing));
        var (across, up) = swapped ? (texture.Height, texture.Width) : (texture.Width, texture.Height);
        return plain
            ? (PlacedThings.Nearest(x, across), PlacedThings.Nearest(y, up), facing)
            : (PlacedThings.OnGrid(x, across), PlacedThings.OnGrid(y, up), facing);
    }

    // The file's height counts only with the state's flag for it (seen in 3.0.1).
    private float HeightOf(DoodadData placed, float x, float y, bool floats) =>
        grid == null || placed.State.HasFlag(DoodadState.WithZ)
            ? placed.Position.Z
            : (floats ? grid.WaterAt(x, y) : null) ?? grid.GroundAt(x, y);

    // A doodad's scale is the file's kept between the type's least and most, times its default scale in the mode, and a
    // destructable's the file's (measured in 3.0.1).
    private static Func<float, float> ScaleOf(TypeLook? look, string prefix, bool plain)
    {
        if (!plain)
        {
            return scale => scale;
        }

        var size = look?.Number(prefix + "des", 1f) ?? 1f;
        var least = look?.Number(prefix + "mis", 0f) ?? 0f;
        var most = look?.Number(prefix + "mas", float.MaxValue) ?? float.MaxValue;
        return scale => MathF.Max(MathF.Min(scale, most), least) * size;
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

    // The room a destructable takes up. A dead one has another texture, a tree's stump none, and a bridge is there to be stood on.
    private Body? BodyOf(TypeLook? type, bool dead) =>
        type?.Text("bwal") == "1" ? null : looks.FootprintOf(type, dead ? "bptd" : "bptx")?.Body;
}
