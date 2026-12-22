using War3Net.Build.Environment;

namespace MoonwellEditor.Triggers;

// The terrain's height at a point, as World Editor gives a region's ambient sound.
public sealed partial class PlacedScript
{
    // The bilinear blend of the four corners of the point's tile; a point outside the terrain reads its edge. The same
    // rule as the map view's TerrainGrid, which this project cannot use.
    private static float GroundAt(MapEnvironment terrain, float x, float y)
    {
        var columns = (int)terrain.Width + 1;
        var rows = (int)terrain.Height + 1;
        var u = Math.Clamp((x - terrain.Left) / 128f, 0f, columns - 1);
        var v = Math.Clamp((y - terrain.Bottom) / 128f, 0f, rows - 1);
        var i = Math.Min((int)u, Math.Max(columns - 2, 0));
        var j = Math.Min((int)v, Math.Max(rows - 2, 0));
        var right = Math.Min(i + 1, columns - 1);
        var top = Math.Min(j + 1, rows - 1);
        var (fx, fy) = (u - i, v - j);
        float Corner(int column, int row) => CornerHeight(terrain.TerrainTiles, columns, rows, column, row);
        return ((1f - fy) * (((1f - fx) * Corner(i, j)) + (fx * Corner(right, j))))
            + (fy * (((1f - fx) * Corner(i, top)) + (fx * Corner(right, top))));
    }

    // A corner's height and cliff level, raised 32 for each tile around it that has a ramp corner one level higher.
    private static float CornerHeight(IReadOnlyList<TerrainTile> tiles, int columns, int rows, int column, int row)
    {
        var tile = tiles[(row * columns) + column];
        var height = (tile.Height * 128f) + ((tile.CliffLevel - 2) * 128f);
        if (!tile.IsRamp)
        {
            return height;
        }

        for (var tileRow = row - 1; tileRow <= row; tileRow++)
        {
            for (var tileColumn = column - 1; tileColumn <= column; tileColumn++)
            {
                var higher = Enumerable.Range(0, 4)
                    .Select(corner => (X: tileColumn + (corner % 2), Y: tileRow + (corner / 2)))
                    .Where(at => at != (column, row) && at.X >= 0 && at.X < columns && at.Y >= 0 && at.Y < rows)
                    .Select(at => tiles[(at.Y * columns) + at.X])
                    .Any(other => other.IsRamp && other.CliffLevel == tile.CliffLevel + 1);
                height += higher ? 32f : 0f;
            }
        }

        return height;
    }
}
