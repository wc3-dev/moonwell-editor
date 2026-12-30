using MoonwellEditor.TerrainRules;

namespace MoonwellEditor.Terrain;

/// <summary>What both sides know of the tools for the terrain.</summary>
public static class ToolRules
{
    /// <summary>The largest brush's size; the smallest is 1.</summary>
    public static int LargestBrush => GroundTools.LargestBrush;

    /// <summary>
    /// The most tiles a map lists: what a corner's six bits count in the terrain file's version 12, which a map that lists more
    /// than the 16 of version 11 is saved as (one of the install's maps lists 38).
    /// </summary>
    public static int MostTiles => 64;

    /// <summary>The most cliff types a map lists: a corner has four bits for them, and 15 there means none.</summary>
    public static int MostCliffTypes => 15;

    /// <summary>The least tiles a map has each way.</summary>
    public static int LeastSize => 32;

    /// <summary>The most tiles a map has each way.</summary>
    public static int MostSize => 480;

    /// <summary>A map's size goes in steps of so many tiles.</summary>
    public static int SizeStep => 32;

    /// <summary>
    /// The least tiles the playable area has each way, so that the camera's bounds, up to eight tiles less, still hold some.
    /// </summary>
    public static int LeastPlayable => 16;

    /// <summary>The pixels of the minimap's picture each way.</summary>
    public static int MinimapSize => 256;

    /// <summary>The edges of a region lie on a grid so far apart.</summary>
    public static int RegionGrid => 32;
}
