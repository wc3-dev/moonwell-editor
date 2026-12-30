namespace MoonwellEditor.Terrain;

/// <summary>What kind of thing is placed.</summary>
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
/// <param name="Number">
/// Its number, which it keeps as long as the map is open; at first from 1, the doodad file's things and then the unit file's.
/// </param>
/// <param name="Kind">What it is.</param>
/// <param name="TypeId">Its type's id, <c>hfoo</c>.</param>
/// <param name="Name">Its type's name; its id when neither the map nor the game has such a type.</param>
/// <param name="Ref">The name triggers use for it, <c>gg_unit_hfoo_0001</c>; null for a doodad and a start location.</param>
/// <param name="X">Where it stands.</param>
/// <param name="Y">Where it stands.</param>
/// <param name="Z">
/// Where it stands: on the ground or, if it floats, on the water, plus a unit's fly height; a doodad or destructable at its
/// file's z where its state says so.
/// </param>
/// <param name="Facing">Its facing in radians, counter-clockwise from east.</param>
/// <param name="ScaleX">Its scale along x.</param>
/// <param name="ScaleY">Its scale along y.</param>
/// <param name="ScaleZ">Its scale along z.</param>
/// <param name="Model">
/// Its model's path, as object data writes it; one of World Editor's own for a start location, a random type, a type that is
/// not there and one without a model.
/// </param>
/// <param name="Texture">The texture its model's replaceable texture takes (a tree's); null for none.</param>
/// <param name="Player">The player whose colour its team colour takes, 0 for player 1; -1 for none.</param>
/// <param name="Owner">The player who owns it, 0 for player 1; -1 for none.</param>
/// <param name="Tint">Its tint, 0xRRGGBB.</param>
/// <param name="Variation">Which of its model's shapes it is.</param>
/// <param name="Shadow">
/// A unit's or an item's shadow image in Classic; null for none (those of buildings, gates and trees are in the scene's ground).
/// </param>
/// <param name="Dead">Whether it is a destructable placed dead, a tree's stump.</param>
/// <param name="Roll">How far it is turned about its own x, in radians: a doodad as its file says, a unit with the ground.</param>
/// <param name="Pitch">How far it is turned about its own y, in radians: a doodad as its file says, a unit with the ground.</param>
/// <param name="Animation">
/// The words its animations have in their names beside <c>stand</c>, <c>upgrade first</c> for a keep; empty for a plain one.
/// </param>
/// <param name="Under">The picture a building lays on the ground under it; null for none.</param>
/// <param name="Circle">How far its selection circle is across; 0 for one the size of its model.</param>
/// <param name="Scale">
/// The scale along x that the map has for a doodad or a destructable, of which its type can make another <paramref name="ScaleX"/>.
/// </param>
/// <param name="FileFacing">
/// The facing that the map has for a doodad or a destructable which faces another way, in radians: its type's own, or the
/// nearest quarter. Null for all others.
/// </param>
/// <param name="Body">The room it takes up; null for a thing that others can stand in.</param>
/// <param name="Limits">What its type keeps it to; null when it stands anywhere, any way and as large as its file says.</param>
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
    bool Dead = false,
    float Roll = 0f,
    float Pitch = 0f,
    string Animation = "",
    GroundPicture? Under = null,
    float Circle = 0f,
    float Scale = 1f,
    float? FileFacing = null,
    Body? Body = null,
    TypeLimits? Limits = null);

/// <summary>A picture that lies on the ground, whatever its shape, with its middle under what it belongs to.</summary>
/// <param name="Texture">The picture's path; outside Classic its <c>_diffuse</c> file, which has two more beside it, if there is one.</param>
/// <param name="Half">How far it reaches each way from its middle.</param>
public sealed record GroundPicture(string Texture, float Half);

/// <summary>
/// A unit's shadow image, the picture Classic lays flat on the ground under it (<c>ushu</c>, <c>ushx</c>, <c>ushy</c>,
/// <c>ushw</c>, <c>ushh</c>, <c>ushr</c>).
/// </summary>
/// <param name="Texture">The picture's path, <c>ReplaceableTextures\Shadows\Shadow.blp</c>.</param>
/// <param name="X">How far right of the picture's left edge the unit stands.</param>
/// <param name="Y">How far up from the picture's bottom edge the unit stands.</param>
/// <param name="Width">The picture's width.</param>
/// <param name="Height">The picture's height.</param>
/// <param name="OnWater">Whether it lies on the water over the ground too, as an item's does not (seen in 3.0.1).</param>
public sealed record UnitShadow(string Texture, float X, float Y, float Width, float Height, bool OnWater);
