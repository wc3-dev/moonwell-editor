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

    // What a corner holds until a tile by it is asked for.
    private const byte Unknown = 255;

    private readonly MapEnvironment _terrain;
    private readonly TerrainTextures _textures;
    private readonly CliffTiles _cliffs;
    private readonly int _columns;
    private readonly byte[] _held;

    private TileLayers(MapEnvironment terrain, TerrainTextures textures, CliffTiles cliffs)
    {
        _terrain = terrain;
        _textures = textures;
        _cliffs = cliffs;
        _columns = (int)terrain.Width + 1;
        _held = new byte[terrain.TerrainTiles.Count];
        Array.Fill(_held, Unknown);
    }

    /// <summary>The layers of a terrain's tiles, each worked out when it is asked for.</summary>
    public static TileLayers From(MapEnvironment terrain, TerrainTextures textures, CliffTiles cliffs) =>
        new(terrain, textures, cliffs);

    /// <summary>The layers of the tile whose bottom left corner is at a column and a row.</summary>
    public IReadOnlyList<TileLayer> At(int column, int row)
    {
        // The corners in the order their bits count: bottom right, bottom left, top right, top left.
        var first = (row * _columns) + column;
        ReadOnlySpan<int> corners = [first + 1, first, first + _columns + 1, first + _columns];
        var blight = 0;
        for (var corner = 0; corner < corners.Length; corner++)
        {
            blight |= _terrain.TerrainTiles[corners[corner]].IsBlighted ? 1 << corner : 0;
        }

        var variation = Cliffs.Raw(_terrain.TerrainTiles[first]) & 0x1F;
        var layers = new List<TileLayer>(Most);
        if (!_cliffs.Covered(column, row) && blight != 15)
        {
            ReadOnlySpan<byte> held = [Held(corners[0]), Held(corners[1]), Held(corners[2]), Held(corners[3])];
            for (var next = Above(held, -1); next is { } texture; next = Above(held, texture))
            {
                layers.Add(new TileLayer(texture, PieceOf(held, texture)));
            }

            // Four textures and the blight are one more than a tile holds: one that only blight lies over goes.
            if (blight != 0 && layers.Count == Most)
            {
                layers.RemoveAt(layers.FindIndex(layer => (layer.Piece & ~blight) == 0));
            }

            layers[0] = Whole(layers[0].Texture, variation);
        }

        if (blight != 0)
        {
            var texture = (byte)_textures.Blight;
            layers.Add(blight == 15 ? Whole(texture, variation) : new TileLayer(texture, (byte)blight));
        }

        return layers;
    }

    // The texture a corner holds: its cliff's ground, else its own.
    private byte Held(int index)
    {
        if (_held[index] == Unknown)
        {
            var (column, row) = (index % _columns, index / _columns);
            var own = _terrain.TerrainTiles[index].Texture;
            _held[index] = (byte)(_cliffs.GroundType(column, row) is { } type && type < _textures.CliffGround.Count
                ? (_cliffs.Upper(column, row) ? _textures.CliffUpper : _textures.CliffGround)[type]
                : own < _textures.Blight ? own : 0);
        }

        return _held[index];
    }

    // The lowest of the textures above one; null when there is none.
    private static byte? Above(ReadOnlySpan<byte> held, int texture)
    {
        byte? next = null;
        foreach (var each in held)
        {
            next = each > texture && (next == null || each < next) ? each : next;
        }

        return next;
    }

    private static byte PieceOf(ReadOnlySpan<byte> held, byte texture)
    {
        var piece = 0;
        for (var corner = 0; corner < held.Length; corner++)
        {
            piece |= held[corner] == texture ? 1 << corner : 0;
        }

        return (byte)piece;
    }

    private TileLayer Whole(byte texture, int variation) =>
        new(texture, WholePiece(_textures.All[texture].Extended, variation));

    // The piece a whole tile is drawn in, by its variation (0 to 31, measured in 3.0.1). An 8 by 4 sheet has 18: the
    // 16 of its right half, then the last and the first piece of its left half; a 4 by 4 sheet has 2, its first and
    // last piece. A higher variation counts on from the first again.
    private static byte WholePiece(bool extended, int variation) => extended
        ? (byte)((variation % 18) switch { 16 => 15, 17 => 0, var piece => 16 + piece })
        : (byte)(variation % 2 == 0 ? 0 : 15);
}
