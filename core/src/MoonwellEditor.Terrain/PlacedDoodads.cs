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
/// <param name="bridges">Whether bridges take up room too.</param>
internal sealed class PlacedDoodads(TypeLooks looks, TerrainGrid? grid, bool bridges = false)
{
    private const int White = 0xFFFFFF;

    private readonly ThingTypes _types = new(looks);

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

        var plain = !destructable || placed.State.HasFlag(DoodadState.NonSolidVisible);
        var dead = destructable && placed.Life == 0;
        var (x, y, facing) = _types.StandOf(placed);
        var limits = _types.LimitsOf(placed);
        var (scaleX, scaleY) = (Drawn(placed.Scale.X), Drawn(placed.Scale.Y));
        var thing = new PlacedThing(
            Number: number,
            Kind: destructable ? ThingKind.Destructable : ThingKind.Doodad,
            TypeId: id,
            Name: type?.Name ?? id,
            Ref: destructable ? TriggerNames.Destructable(id, placed.CreationNumber) : null,
            X: x,
            Y: y,
            Z: HeightOf(placed, x, y, floats: limits?.Floats == Floating.Always),
            Facing: facing,
            ScaleX: scaleX,
            ScaleY: scaleY,
            ScaleZ: Drawn(placed.Scale.Z),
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
            Body: destructable ? BodyOf(type, dead) : looks.FootprintOf(type, "dptx")?.Body,
            Limits: limits);
        return (thing, destructable && !dead ? ThingShadows.CastBy(look, "bshd", x, y) : null);

        float Drawn(float scale) => limits?.Scales is { } scales ? scales.Counted(scale) * scales.Own : scale;
    }

    // The file's height counts only with the state's flag for it (seen in 3.0.1).
    private float HeightOf(DoodadData placed, float x, float y, bool floats) =>
        grid == null || placed.State.HasFlag(DoodadState.WithZ)
            ? placed.Position.Z
            : (floats ? grid.WaterAt(x, y) : null) ?? grid.GroundAt(x, y);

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
        !bridges && type?.Text("bwal") == "1" ? null : looks.FootprintOf(type, dead ? "bptd" : "bptx")?.Body;
}
