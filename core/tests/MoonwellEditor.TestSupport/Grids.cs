using War3Net.Build.Common;
using War3Net.Build.Environment;

namespace MoonwellEditor.TestSupport;

/// <summary>Small terrains made in the tests: flat ground at cliff level 2, height 0, no water, texture 0.</summary>
public static class Grids
{
    /// <summary>A terrain of <paramref name="columns"/> by <paramref name="rows"/> corners, its bottom left at 0, 0.</summary>
    public static MapEnvironment Flat(int columns, int rows)
    {
        var terrain = new MapEnvironment(MapEnvironmentFormatVersion.v12)
        {
            Tileset = Tileset.LordaeronSummer,
            Width = (uint)(columns - 1),
            Height = (uint)(rows - 1),
            Left = 0,
            Bottom = 0,
        };
        for (var i = 0; i < columns * rows; i++)
        {
            terrain.TerrainTiles.Add(new TerrainTile { CliffLevel = 2, Height = 0, WaterHeight = 0 });
        }

        return terrain;
    }

    /// <summary>The corner at <paramref name="column"/>, <paramref name="row"/>.</summary>
    public static TerrainTile At(this MapEnvironment terrain, int column, int row) =>
        terrain.TerrainTiles[(row * ((int)terrain.Width + 1)) + column];

    /// <summary>
    /// A terrain by its rows of corners from the top, split by <c>/</c>, each corner its level and <c>r</c> for a ramp flag
    /// (<c>4 4r 4r 4/3 3r 3r 3</c>).
    /// </summary>
    public static MapEnvironment Of(string rows)
    {
        var cells = rows.Split('/').Select(row => row.Split(' ')).Reverse().ToArray();
        var terrain = Flat(cells[0].Length, cells.Length);
        for (var row = 0; row < cells.Length; row++)
        {
            for (var column = 0; column < cells[row].Length; column++)
            {
                terrain.At(column, row).CliffLevel = cells[row][column][0] - '0';
                terrain.At(column, row).IsRamp = cells[row][column].EndsWith('r');
            }
        }

        return terrain;
    }

    /// <summary>
    /// The terrain of <see cref="Of"/> as given and turned to climb each of the four ways, with where the tile (by its bottom
    /// left corner), or with <paramref name="corner"/> the corner, at a column and a row from the top went.
    /// </summary>
    public static IEnumerable<(MapEnvironment Terrain, int X, int Y)> Turned(string rows, int column, int fromTop, bool corner = false)
    {
        var from = Of(rows);
        var (width, height) = ((int)from.Width, (int)from.Height);
        var (x, y) = (column, height - fromTop - (corner ? 0 : 1));
        var last = corner ? 0 : 1;
        foreach (var (swapped, mirrored) in new[] { (false, false), (false, true), (true, false), (true, true) })
        {
            var terrain = swapped ? Flat(height + 1, width + 1) : Flat(width + 1, height + 1);
            for (var j = 0; j <= height; j++)
            {
                for (var i = 0; i <= width; i++)
                {
                    var to = mirrored ? height - j : j;
                    var at = swapped ? terrain.At(to, i) : terrain.At(i, to);
                    (at.CliffLevel, at.IsRamp) = (from.At(i, j).CliffLevel, from.At(i, j).IsRamp);
                }
            }

            var toY = mirrored ? height - last - y : y;
            yield return swapped ? (terrain, toY, x) : (terrain, x, toY);
        }
    }
}
