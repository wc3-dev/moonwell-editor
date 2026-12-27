namespace MoonwellEditor.TerrainRules;

/// <summary>
/// How a pathing picture lies on the map's cells: it turns counter-clockwise by its facing's quarter turns plus one (World
/// Editor's, from the maps), whole cells, with its middle where the thing stands.
/// </summary>
/// <param name="Left">Its first column of cells.</param>
/// <param name="Bottom">Its lowest row.</param>
/// <param name="Across">Its columns as it lies.</param>
/// <param name="Up">Its rows as it lies.</param>
/// <param name="Turns">How many quarters it is turned.</param>
public readonly record struct PictureLie(int Left, int Bottom, int Across, int Up, int Turns)
{
    /// <summary>A picture under a thing.</summary>
    /// <param name="width">The picture's width, a pixel a cell.</param>
    /// <param name="height">Its height.</param>
    /// <param name="x">Where the thing stands, from the map's left edge.</param>
    /// <param name="y">Where it stands, from the map's bottom edge.</param>
    /// <param name="facing">Its facing, in radians.</param>
    public static PictureLie Of(int width, int height, float x, float y, float facing)
    {
        const float Cell = 32f;
        var turns = (QuartersOf(facing) + 1) % 4;
        var (across, up) = turns % 2 == 0 ? (width, height) : (height, width);
        return new PictureLie(
            (int)MathF.Round((x / Cell) - (across / 2f)), (int)MathF.Round((y / Cell) - (up / 2f)), across, up, turns);
    }

    /// <summary>
    /// How many quarters from east a facing counts as, from 0 to 3, for what turns by whole quarters only: the nearest, and halfway
    /// between two the next one counter-clockwise. All that lays a pathing picture on the map or draws what has one goes by this.
    /// </summary>
    /// <param name="facing">The facing, in radians.</param>
    public static int QuartersOf(float facing)
    {
        // 315 degrees in radians are just below the half.
        var quarters = (int)MathF.Floor(MathF.Round(facing / (MathF.PI / 2), 3) + 0.5f) % 4;
        return quarters < 0 ? quarters + 4 : quarters;
    }

    /// <summary>The pixel that lies on a cell of it: its column, and its row from the picture's bottom.</summary>
    public (int Column, int Row) PixelAt(int x, int y)
    {
        var (column, row) = (x - Left, y - Bottom);
        return Turns switch
        {
            0 => (column, row),
            1 => (row, Across - 1 - column),
            2 => (Across - 1 - column, Up - 1 - row),
            _ => (Up - 1 - row, column),
        };
    }
}
