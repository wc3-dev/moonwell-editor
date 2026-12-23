using MoonwellEditor.MapScript;
using MoonwellEditor.TerrainRules;

namespace MoonwellEditor.Terrain;

/// <summary>
/// The ground's corners and tiles as bytes, little-endian, row by row from the bottom left:
/// <list type="number">
/// <item>int32 columns and int32 rows of corners;</item>
/// <item>float32 a corner, three times over: the ground's height, its height without its cliff level, and the water's surface
/// at every corner of a tile that has some, the dry ones too (NaN elsewhere);</item>
/// <item>a tile's layers, <see cref="GroundRules.Layers"/> pairs of a texture's number and a piece's;</item>
/// <item>a tile's flags, one byte (<see cref="GroundRules"/>);</item>
/// <item>a byte a quarter tile, <see cref="GroundRules.QuartersAcross"/> times as many each way as there are tiles: the shadow
/// World Editor bakes for Classic, 255 in shadow.</item>
/// </list>
/// </summary>
internal static class GroundBytes
{
    /// <summary>
    /// The bytes of a map's ground. <paramref name="shadows"/> is <c>war3map.shd</c>; without it, or with one of another size,
    /// nothing is in shadow.
    /// </summary>
    public static byte[] Write(TerrainGrid grid, TileLayers layers, CliffTiles cliffs, byte[]? shadows)
    {
        var (columns, rows) = (grid.Columns, grid.Rows);
        var tiles = (columns - 1) * (rows - 1);
        var quarters = tiles * GroundRules.QuartersAcross * GroundRules.QuartersAcross;
        using var stream = new MemoryStream(8 + (columns * rows * 12) + (tiles * ((GroundRules.Layers * 2) + 1)) + quarters);
        using var writer = new BinaryWriter(stream);
        writer.Write(columns);
        writer.Write(rows);
        Corners(grid.Ground);
        Corners(grid.Relief);
        Corners((column, row) => grid.Surface(column, row) ?? float.NaN);
        Tiles((column, row) =>
        {
            var layer = layers.At(column, row);
            for (var k = 0; k < GroundRules.Layers; k++)
            {
                writer.Write(k < layer.Count ? layer[k].Texture : (byte)GroundRules.NoLayer);
                writer.Write(k < layer.Count ? layer[k].Piece : (byte)GroundRules.NoLayer);
            }
        });
        Tiles((column, row) => writer.Write(Flags(grid, cliffs, column, row)));
        writer.Write(shadows?.Length == quarters ? shadows : new byte[quarters]);
        writer.Flush();
        return stream.ToArray();

        void Corners(Func<int, int, float> value)
        {
            for (var row = 0; row < rows; row++)
            {
                for (var column = 0; column < columns; column++)
                {
                    writer.Write(value(column, row));
                }
            }
        }

        void Tiles(Action<int, int> write)
        {
            for (var row = 0; row < rows - 1; row++)
            {
                for (var column = 0; column < columns - 1; column++)
                {
                    write(column, row);
                }
            }
        }
    }

    private static byte Flags(TerrainGrid grid, CliffTiles cliffs, int column, int row) => (byte)(
        (cliffs.Covered(column, row) ? 0 : GroundRules.Drawn)
        | (grid.Edge(column, row) || grid.Boundary(column, row) ? GroundRules.Outside : 0)
        | (cliffs.Ramp(column, row) ? GroundRules.RampGround : 0)
        | (grid.Wet(column, row) ? GroundRules.Wet : 0)
        | (grid.Foam(column, row) * GroundRules.Foam));
}

/// <summary>How <c>/terrain/ground</c> lays its bytes out, for both sides.</summary>
public static class GroundRules
{
    /// <summary>How far apart two corners of the ground are.</summary>
    public static int TileSize => 128;

    /// <summary>How many layers of texture each tile has room for.</summary>
    public static int Layers => TileLayers.Most;

    /// <summary>The texture's and the piece's number of a layer that is not there.</summary>
    public static int NoLayer => 255;

    /// <summary>
    /// The flag of a tile whose ground is drawn. Without it a cliff's model covers the tile, whose one layer, if any, is its
    /// blight.
    /// </summary>
    public static int Drawn => 1;

    /// <summary>The flag of a tile outside the playable area or on the boundary, by its bottom left corner.</summary>
    public static int Outside => 2;

    /// <summary>The flag of a tile that is a ramp's own ground.</summary>
    public static int RampGround => 4;

    /// <summary>The flag of a tile with water.</summary>
    public static int Wet => 8;

    /// <summary>
    /// The flag of a tile whose water at the bottom left corner is deep enough for the shore's foam. Those of the bottom right,
    /// the top left and the top right corner follow, each twice the one before. A tile the game gives no foam has none.
    /// </summary>
    public static int Foam => 16;

    /// <summary>How many quarters a tile's baked shadow has each way.</summary>
    public static int QuartersAcross => 4;
}
