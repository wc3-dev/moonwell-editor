using War3Net.Build.Environment;

namespace MoonwellEditor.TerrainRules;

/// <summary>
/// Where the ramp tool makes a ramp, as World Editor's does (measured in 3.0.1 on some 80 cliffs, 2026-12-26). It is made in the
/// tile the mouse is over, if its corners are of two levels, one apart, and whatever the brush's size. The tile's corner nearest the
/// mouse says which way: the ramp goes down toward or away from it on each side of it where the next corner is of the other level.
/// </summary>
internal static class RampTool
{
    /// <summary>The numbers of the corners a ramp flags; none where there can be none.</summary>
    /// <param name="terrain">The terrain.</param>
    /// <param name="across">Where the mouse is, in columns from the left.</param>
    /// <param name="up">Where the mouse is, in rows from below.</param>
    public static IReadOnlyList<int> At(MapEnvironment terrain, float across, float up)
    {
        var width = (int)terrain.Width + 1;
        TerrainTile? Corner(int column, int row) => column < 0 || row < 0 || column >= width || row > terrain.Height
            ? null
            : terrain.TerrainTiles[(row * width) + column];

        var (left, bottom) = ((int)MathF.Floor(across), (int)MathF.Floor(up));
        TerrainTile?[] tile =
            [Corner(left, bottom), Corner(left + 1, bottom), Corner(left, bottom + 1), Corner(left + 1, bottom + 1)];
        var levels = tile.OfType<TerrainTile>().Select(corner => corner.CliffLevel).ToList();
        if (levels.Count < tile.Length || levels.Max() != levels.Min() + 1)
        {
            return [];
        }

        var high = levels.Max();
        bool IsHigh(int column, int row) => Corner(column, row)!.CliffLevel == high;
        var (column, nextColumn) = across - left < 0.5f ? (left, left + 1) : (left + 1, left);
        var (row, nextRow) = up - bottom < 0.5f ? (bottom, bottom + 1) : (bottom + 1, bottom);
        var columns = Down(column, nextColumn, IsHigh(column, row), IsHigh(nextColumn, row));
        var rows = Down(row, nextRow, IsHigh(column, row), IsHigh(column, nextRow));
        if (columns.Length == 1 && rows.Length == 1)
        {
            return [];
        }

        var flagged = rows.SelectMany(_ => columns, (at, by) => (Column: by, Row: at)).ToList();
        return flagged.TrueForAll(at => Corner(at.Column, at.Row) is { } corner && (corner.CliffLevel == high || corner.CliffLevel == high - 1))
            && IsOpen(columns, rows, high, Corner)
            && IsOpen(rows, columns, high, (along, line) => Corner(line, along))
            ? [.. flagged.Select(at => (at.Row * width) + at.Column)]
            : [];
    }

    // The three columns or rows of a ramp from the cliff's edge down, or just the one the mouse is at when the next is as high.
    private static int[] Down(int at, int next, bool isHigh, bool nextIsHigh)
    {
        var (edge, foot) = isHigh ? (at, next) : (next, at);
        return isHigh == nextIsHigh ? [at] : [edge, foot, foot + (foot - edge)];
    }

    // Whether no cliff stands beside the slope: where a line of the ramp goes down from the edge, the corner past the ramp's side is
    // as low as the line's second one, or another ramp's.
    private static bool IsOpen(int[] down, int[] lines, int high, Func<int, int, TerrainTile?> cornerAt) =>
        down.Length == 1 || lines.All(line =>
            cornerAt(down[0], line)!.CliffLevel < high || cornerAt(down[1], line)!.CliffLevel == high
            || new[] { line - 1, line + 1 }.Except(lines).All(side =>
                cornerAt(down[1], side) is not { } beside || beside.CliffLevel < high || beside.IsRamp));
}
