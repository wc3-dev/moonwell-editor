using System.Numerics;
using War3Net.Build.Environment;

namespace MoonwellEditor.Terrain;

/// <summary>The map's ground, whose parts go by its size.</summary>
/// <param name="Terrain">Its corners, with the tileset and the lists of tiles and cliff types they count in.</param>
/// <param name="Cells">
/// Where units can walk, fly and build, a byte a cell, row by row from the bottom left; null when the map has no pathing file
/// that fits its terrain, and then none is made.
/// </param>
/// <param name="Shadows">The shadows baked for Classic, a byte a quarter tile; null without the file.</param>
internal sealed record Ground(MapEnvironment Terrain, byte[]? Cells, byte[]? Shadows)
{
    /// <summary>Corners a row.</summary>
    public int Columns => (int)Terrain.Width + 1;

    /// <summary>Rows of corners.</summary>
    public int Rows => (int)Terrain.Height + 1;

    /// <summary>Cells a row.</summary>
    public int CellsAcross => (int)Terrain.Width * TerrainRules.Pathing.CellsAcross;

    /// <summary>Whether a point is on the map, its edges too.</summary>
    public bool Has(Vector2 at) => at.X >= Terrain.Left && at.Y >= Terrain.Bottom && at.X <= Terrain.Right && at.Y <= Terrain.Top;

    /// <summary>The number of the corner nearest a point, one at the edge for a point outside.</summary>
    public int Nearest(float x, float y)
    {
        var column = Math.Clamp((int)MathF.Round((x - Terrain.Left) / GroundRules.TileSize), 0, Columns - 1);
        var row = Math.Clamp((int)MathF.Round((y - Terrain.Bottom) / GroundRules.TileSize), 0, Rows - 1);
        return (row * Columns) + column;
    }

    /// <summary>The numbers of the corners at most so far from a point.</summary>
    public IEnumerable<int> CornersAround(Vector2 at, float reach)
    {
        var (middle, far) = ((at - new Vector2(Terrain.Left, Terrain.Bottom)) / GroundRules.TileSize, reach / GroundRules.TileSize);
        return
            from row in Between(middle.Y, Rows)
            from column in Between(middle.X, Columns)
            where Vector2.DistanceSquared(middle, new Vector2(column, row)) <= far * far
            select (row * Columns) + column;

        IEnumerable<int> Between(float middle, int count)
        {
            var (first, last) = (Math.Max((int)MathF.Ceiling(middle - far), 0), Math.Min((int)MathF.Floor(middle + far), count - 1));
            return Enumerable.Range(first, Math.Max(last - first + 1, 0));
        }
    }

    /// <summary>The number of the pathing's cell that a point is in; null off the map.</summary>
    public int? CellAt(float x, float y)
    {
        var column = (int)MathF.Floor((x - Terrain.Left) / PathingRules.CellSize);
        var row = (int)MathF.Floor((y - Terrain.Bottom) / PathingRules.CellSize);
        return column >= 0 && column < CellsAcross && row >= 0 && row < Terrain.Height * TerrainRules.Pathing.CellsAcross
            ? (row * CellsAcross) + column
            : null;
    }

    /// <summary>Whether ships float at a point and nothing walks; nowhere without cells.</summary>
    public bool OnlyShipsAt(float x, float y) =>
        Cells != null && CellAt(x, y) is { } cell && TerrainRules.Pathing.IsOnlyForShips(Cells[cell]);

    /// <summary>The column and row of the tile a point is in, which may be off the map.</summary>
    public (int Column, int Row) TileAt(float x, float y) => (
        (int)MathF.Floor((x - Terrain.Left) / GroundRules.TileSize), (int)MathF.Floor((y - Terrain.Bottom) / GroundRules.TileSize));
}
