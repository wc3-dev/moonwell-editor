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
/// <param name="Number">Its number, from 1, in the order of the list: the doodad file's, then the unit file's.</param>
/// <param name="Kind">What it is.</param>
/// <param name="TypeId">Its type's id, <c>hfoo</c>.</param>
/// <param name="Name">Its type's name; its id when neither the map nor the game has such a type.</param>
/// <param name="Ref">The name triggers use for it, <c>gg_unit_hfoo_0001</c>; null for a doodad and a start location.</param>
/// <param name="X">Where it stands.</param>
/// <param name="Y">Where it stands.</param>
/// <param name="Z">Where it stands: a unit on the ground plus its fly height, a doodad or destructable at its file's z.</param>
/// <param name="Facing">Its facing in radians, counter-clockwise from east.</param>
/// <param name="ScaleX">Its scale along x.</param>
/// <param name="ScaleY">Its scale along y.</param>
/// <param name="ScaleZ">Its scale along z.</param>
/// <param name="Model">Its model's path, as object data writes it; null for a marker (no such type, or one with no model).</param>
/// <param name="Texture">The texture its model's replaceable texture takes (a tree's); null for none.</param>
/// <param name="Player">The player whose colour its team colour takes, 0 for player 1; -1 for none.</param>
/// <param name="Owner">The player who owns it, 0 for player 1; -1 for none.</param>
/// <param name="Tint">Its tint, 0xRRGGBB.</param>
/// <param name="Variation">Which of its model's shapes it is.</param>
/// <param name="Shadow">A unit's shadow image in Classic; null for none (a building's shadow is baked into the map).</param>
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
    string? Model,
    string? Texture,
    int Player,
    int Owner,
    int Tint,
    int Variation = 0,
    UnitShadow? Shadow = null);

/// <summary>
/// A unit's shadow image, the picture Classic lays flat on the ground under it (<c>ushu</c>, <c>ushx</c>, <c>ushy</c>,
/// <c>ushw</c>, <c>ushh</c>).
/// </summary>
/// <param name="Texture">The picture's path, <c>ReplaceableTextures\Shadows\Shadow.blp</c>.</param>
/// <param name="X">How far right of the picture's left edge the unit stands.</param>
/// <param name="Y">How far up from the picture's bottom edge the unit stands.</param>
/// <param name="Width">The picture's width.</param>
/// <param name="Height">The picture's height.</param>
public sealed record UnitShadow(string Texture, float X, float Y, float Width, float Height);
