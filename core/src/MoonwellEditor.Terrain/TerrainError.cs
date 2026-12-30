using MoonwellEditor.TerrainRules;

namespace MoonwellEditor.Terrain;

/// <summary>Why a message about the map's terrain is refused.</summary>
public enum TerrainError
{
    /// <summary>The map has no terrain file.</summary>
    NoTerrain,

    /// <summary>The map has no info file, which its bounds and its players are in.</summary>
    NoInfo,

    /// <summary>The map's file with what would change cannot be read or written, so it stays as it is.</summary>
    TerrainFile,

    /// <summary>There is no such tile, cliff type, tileset, type of thing, player, sound, item table or random group.</summary>
    NoType,

    /// <summary>There is no placed thing with that number.</summary>
    NoThing,

    /// <summary>There is no region or camera with that number.</summary>
    NoMark,

    /// <summary>
    /// A region or camera has no name, or triggers would call another one the same; or a name, also one of an item table or a
    /// random group, is not one line of text.
    /// </summary>
    MarkName,

    /// <summary>The map cannot have that many tiles or cliff types, or so few.</summary>
    TileCount,

    /// <summary>Not a size a map or a region can have.</summary>
    BadSize,

    /// <summary>The map is too small for things that are turned or mirrored together.</summary>
    NoRoom,

    /// <summary>Something that takes up room (<see cref="Body"/>) stands where a thing would go.</summary>
    Taken,

    /// <summary>The ground lies too low for the water that a tool makes (<see cref="GroundTools.IsTooLow"/>).</summary>
    TooLow,

    /// <summary>A unit that walks would stand in water where only ships go (<see cref="DeepWater"/>).</summary>
    TooDeep,

    /// <summary>Nothing has been copied yet.</summary>
    NothingCopied,
}
