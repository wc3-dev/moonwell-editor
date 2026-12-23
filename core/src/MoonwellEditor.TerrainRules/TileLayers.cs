using War3Net.Build.Environment;

namespace MoonwellEditor.TerrainRules;

/// <summary>One texture drawn on a tile: its number in <see cref="TerrainTextures.All"/> and the piece of its sheet.</summary>
/// <param name="Texture">The texture's number.</param>
/// <param name="Piece">The piece, 0 to 15 across the sheet's 4 by 4 grid row by row from the top left, 16 to 31 the
/// right half of an 8 by 4 sheet.</param>
public readonly record struct TileLayer(byte Texture, byte Piece);

/// <summary>
/// The textures each tile draws, lowest first (as HiveWE has it): every texture its four corners hold, in the
/// textures' order. The first is drawn whole, in the piece its variation picks; each one after it in the piece of its
/// corners: bottom right 1, bottom left 2, top right 4, top left 8. A corner by a cliff holds that cliff's ground
/// texture, and one naming a texture the map does not list the map's first. The blight lies over them all in the piece of
/// its corners, which hold their own texture under it: that shows through the blight's edge (seen in 3.0.1).
/// <para>A tile under a cliff model has only its blight, if any: the game draws that at the corners' heights too, and it
/// shows where the model lies below it (seen in 3.0.1, Classic graphics).</para>
/// </summary>
public sealed class TileLayers
{
    /// <summary>The most layers a tile has.</summary>
    public const int Most = 4;

    private readonly int _columns;
    private readonly TileLayer[][] _tiles;

    private TileLayers(int columns, TileLayer[][] tiles)
    {
        _columns = columns;
        _tiles = tiles;
    }

    /// <summary>The layers of every tile of <paramref name="terrain"/>.</summary>
    public static TileLayers From(MapEnvironment terrain, TerrainTextures textures, CliffTiles cliffs)
    {
        var columns = (int)terrain.Width + 1;
        var rows = (int)terrain.Height + 1;
        var corners = terrain.TerrainTiles;
        var held = new byte[corners.Count];
        for (var index = 0; index < corners.Count; index++)
        {
            var corner = corners[index];
            var (column, row) = (index % columns, index / columns);
            held[index] = (byte)(cliffs.GroundType(column, row) is { } type && type < textures.CliffGround.Count
                ? (cliffs.Upper(column, row) ? textures.CliffUpper : textures.CliffGround)[type]
                : corner.Texture < textures.Blight ? corner.Texture : 0);
        }

        byte Piece(int x, int y, Func<int, bool> has) => (byte)((has((y * columns) + x + 1) ? 1 : 0)
            | (has((y * columns) + x) ? 2 : 0) | (has(((y + 1) * columns) + x + 1) ? 4 : 0)
            | (has(((y + 1) * columns) + x) ? 8 : 0));

        var tiles = new TileLayer[(columns - 1) * (rows - 1)][];
        for (var y = 0; y < rows - 1; y++)
        {
            for (var x = 0; x < columns - 1; x++)
            {
                var first = (y * columns) + x;
                var variation = Cliffs.Raw(corners[first]) & 0x1F;
                TileLayer Layer(byte texture, byte piece, bool whole) =>
                    new(texture, whole ? WholePiece(textures.All[texture].Extended, variation) : piece);

                var blight = Piece(x, y, corner => corners[corner].IsBlighted);
                var layers = new List<TileLayer>(Most);
                if (!cliffs.Covered(x, y) && blight != 15)
                {
                    var used = new[] { held[first], held[first + 1], held[first + columns], held[first + columns + 1] }
                        .Distinct().Order().ToArray();
                    layers.AddRange(used.Select(texture => Layer(
                        texture, Piece(x, y, corner => held[corner] == texture), texture == used[0])));
                }

                if (blight != 0)
                {
                    // Four textures and the blight are one more than a tile holds: one that only blight lies over goes.
                    if (layers.Count == Most)
                    {
                        layers.RemoveAt(Math.Max(layers.FindIndex(1, layer => (layer.Piece & ~blight) == 0), 1));
                    }

                    layers.Add(Layer((byte)textures.Blight, blight, blight == 15));
                }

                tiles[first - y] = [.. layers];
            }
        }

        return new TileLayers(columns, tiles);
    }

    /// <summary>The layers of the tile whose bottom-left corner is at <paramref name="column"/>, <paramref name="row"/>.</summary>
    public IReadOnlyList<TileLayer> At(int column, int row) => _tiles[(row * (_columns - 1)) + column];

    // The piece a whole tile is drawn in, by its variation (0 to 31, measured in 3.0.1). An 8 by 4 sheet has 18: the
    // 16 of its right half, then the last and the first piece of its left half; a 4 by 4 sheet has 2, its first and
    // last piece. A higher variation counts on from the first again.
    private static byte WholePiece(bool extended, int variation) => extended
        ? (byte)((variation % 18) switch { 16 => 15, 17 => 0, var piece => 16 + piece })
        : (byte)(variation % 2 == 0 ? 0 : 15);
}
