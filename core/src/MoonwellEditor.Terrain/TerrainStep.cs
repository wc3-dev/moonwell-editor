using System.Collections.Immutable;
using War3Net.Build.Environment;
using War3Net.Build.Info;
using War3Net.Build.Widget;

namespace MoonwellEditor.Terrain;

/// <summary>A value before a step of an edit and after it.</summary>
internal readonly record struct Swap<T>(T Before, T After);

/// <summary>
/// One step of an edit: every value of the map's terrain it changes, as it was and as it is then. Undo and redo put them back.
/// </summary>
/// <param name="columns">Corners a row of the ground the corners are on.</param>
internal sealed class TerrainStep(int columns)
{
    /// <summary>The whole ground, when its size, its tileset or its lists of tiles change; the corners are then the new one's.</summary>
    public Swap<Ground>? Ground { get; set; }

    /// <summary>The map's info.</summary>
    public Swap<MapInfo>? Info { get; set; }

    /// <summary>The minimap's picture and marks.</summary>
    public Swap<MinimapFiles?>? Minimap { get; set; }

    /// <summary>The positions that random groups have lost (<see cref="TerrainState.PositionsGone"/>).</summary>
    public Swap<ImmutableList<RemovePositionArgs>>? PositionsGone { get; set; }

    /// <summary>The corners, by their numbers.</summary>
    public Dictionary<int, Swap<TerrainTile>> Corners { get; } = [];

    /// <summary>The pathing's cells, by their numbers.</summary>
    public Dictionary<int, Swap<byte>> Cells { get; } = [];

    /// <summary>The doodads that belong to the cliffs (<see cref="TerrainState.SpecialDoodads"/>).</summary>
    public Swap<IReadOnlyList<SpecialDoodadData>>? SpecialDoodads { get; set; }

    /// <summary>The placed things, by their numbers; null where there is none.</summary>
    public Dictionary<int, Swap<WidgetData?>> Things { get; } = [];

    /// <summary>The regions, by their numbers.</summary>
    public Dictionary<int, Swap<Region?>> Regions { get; } = [];

    /// <summary>The cameras, by their numbers.</summary>
    public Dictionary<int, Swap<Camera?>> Cameras { get; } = [];

    /// <summary>Whether it changes nothing.</summary>
    public bool Empty => Ground == null && Info == null && Minimap == null && SpecialDoodads == null
        && Corners.Count + Cells.Count + Things.Count + Regions.Count + Cameras.Count == 0;

    /// <summary>The rectangle its corners are in; null without any.</summary>
    public TileRect? Area => Corners.Count == 0 ? null : new TileRect(
        Corners.Keys.Min(index => index % columns),
        Corners.Keys.Min() / columns,
        Corners.Keys.Max(index => index % columns),
        Corners.Keys.Max() / columns);

    /// <summary>Whether cliff and ramp models change with its corners.</summary>
    public bool ChangesCliffs => Corners.Values.Any(corner =>
        CliffOf(corner.Before) != CliffOf(corner.After));

    /// <summary>Whether the map looks another way by its info, and not only in one place.</summary>
    public bool ChangesLook => Info is var (before, after) && !InfoLook.Of(before).Equals(InfoLook.Of(after));

    /// <summary>Whether what stands on its corners stands or looks another way.</summary>
    public bool ChangesFooting => Corners.Values.Any(corner =>
        FootingOf(corner.Before) != FootingOf(corner.After));

    /// <summary>Whether two corners are the same.</summary>
    public static bool Same(TerrainTile one, TerrainTile other) => FootingOf(one) == FootingOf(other)
        && (one.Texture, one.Flags, one.Variation, one.CliffTexture, one.CliffVariation, one.IsEdgeTile)
            == (other.Texture, other.Flags, other.Variation, other.CliffTexture, other.CliffVariation, other.IsEdgeTile);

    /// <summary>The values before it or after it.</summary>
    public static T Pick<T>(Swap<T> swap, bool after) => after ? swap.After : swap.Before;

    private static (int Level, int Type, bool Ramp, int Variation) CliffOf(TerrainTile corner) =>
        (corner.CliffLevel, corner.CliffTexture, corner.IsRamp, corner.CliffVariation >> 1);

    private static (float Height, int Level, bool Ramp, bool Water, float WaterHeight, bool Blight) FootingOf(TerrainTile corner) =>
        (corner.Height, corner.CliffLevel, corner.IsRamp, corner.IsWater, corner.WaterHeight, corner.IsBlighted);
}

/// <summary>Some columns and rows of corners or tiles, the last ones too.</summary>
/// <param name="Left">The first column.</param>
/// <param name="Bottom">The first row.</param>
/// <param name="Right">The last column.</param>
/// <param name="Top">The last row.</param>
internal readonly record struct TileRect(int Left, int Bottom, int Right, int Top)
{
    /// <summary>The smallest that holds both.</summary>
    public TileRect With(TileRect other) => new(
        Math.Min(Left, other.Left), Math.Min(Bottom, other.Bottom), Math.Max(Right, other.Right), Math.Max(Top, other.Top));

    /// <summary>One that reaches further each way.</summary>
    public TileRect Wider(int by) => new(Left - by, Bottom - by, Right + by, Top + by);

    /// <summary>As much of it as is on a map of some columns and rows; null for none.</summary>
    public TileRect? On(int columns, int rows)
    {
        var on = new TileRect(Math.Max(Left, 0), Math.Max(Bottom, 0), Math.Min(Right, columns - 1), Math.Min(Top, rows - 1));
        return on.Left > on.Right || on.Bottom > on.Top ? null : on;
    }

    /// <summary>Whether a column and a row are in it.</summary>
    public bool Holds(int column, int row) => column >= Left && column <= Right && row >= Bottom && row <= Top;
}

/// <summary>The files of the minimap.</summary>
/// <param name="Picture">Its picture, <c>war3mapMap.blp</c>.</param>
/// <param name="Marks">Its marks, <c>war3map.mmp</c>.</param>
internal sealed record MinimapFiles(byte[] Picture, byte[] Marks)
{
    /// <summary>What the picture was made of (<see cref="TerrainOutputs.ShownNow"/>); null for the one that the map was opened with.</summary>
    public string? Of { get; init; }
}
