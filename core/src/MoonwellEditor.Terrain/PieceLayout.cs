using System.Numerics;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Common;

namespace MoonwellEditor.Terrain;

/// <summary>A piece where it goes: all of the map that it is a part of, mirrored and turned.</summary>
/// <param name="Clip">The map's ground, and the things that come along.</param>
/// <param name="Shadows">The shadows on it that are baked for Classic, a byte a quarter tile; null for none.</param>
/// <param name="Whole">Where all of the map is, by its corners.</param>
/// <param name="Part">Where the part of it is that is asked for.</param>
/// <param name="Levels">How many cliff levels it goes up.</param>
internal sealed record PlacedPiece(TerrainClip Clip, byte[]? Shadows, CornerArea Whole, CornerArea Part, int Levels)
{
    /// <summary>The place of a piece of a map.</summary>
    /// <exception cref="RefusedException"><see cref="TerrainError.BadSize"/>: the map has no such part.</exception>
    public static PlacedPiece Of(TerrainState state, MapPiece piece, TerrainClip clip)
    {
        var ground = state.NeedGround();
        var (width, height) = (ground.Columns - 1, ground.Rows - 1);
        var part = piece.Part;
        if (part.Left < 0 || part.Bottom < 0 || part.Right > width || part.Top > height || part.Left >= part.Right || part.Bottom >= part.Top)
        {
            throw new RefusedException(TerrainError.BadSize, Texts.Get("newMap.noPart", ("path", piece.Path)));
        }

        var shadows = ground.Shadows?.Length == width * height * Pathing.CellsAcross * Pathing.CellsAcross ? ground.Shadows : null;
        foreach (var how in Enumerable.Repeat(Arrangement.Left, piece.Turns & 3).Prepend(Arrangement.MirrorX).Skip(piece.Mirrored ? 0 : 1))
        {
            clip = clip.Arranged(how);
            shadows = shadows == null ? null : Arranged(shadows, width * Pathing.CellsAcross, how);
            (part, width, height) = how == Arrangement.Left
                ? (new CornerArea(height - part.Top, part.Left, height - part.Bottom, part.Right), height, width)
                : (new CornerArea(width - part.Right, part.Bottom, width - part.Left, part.Top), width, height);
        }

        var (left, bottom) = (piece.Left - part.Left, piece.Bottom - part.Bottom);
        return new PlacedPiece(
            clip,
            shadows,
            new CornerArea(left, bottom, left + width, bottom + height),
            new CornerArea(piece.Left, piece.Bottom, left + part.Right, bottom + part.Top),
            piece.Levels);
    }

    /// <summary>The corner of the map at a place, or the nearest one that it has, and whether it is the very one.</summary>
    public (ClipCorner Corner, bool Inside) At(int column, int row)
    {
        var (i, j) = (Math.Clamp(column, Whole.Left, Whole.Right), Math.Clamp(row, Whole.Bottom, Whole.Top));
        return (Clip.At(i - Whole.Left, j - Whole.Bottom), i == column && j == row);
    }

    /// <summary>How far a point is from the part, squared; 0 for one in it.</summary>
    public float Away(float x, float y) => Vector2.DistanceSquared(
        new Vector2(x, y), Vector2.Clamp(new Vector2(x, y), new Vector2(Part.Left, Part.Bottom), new Vector2(Part.Right, Part.Top)));

    // Only a mirror and a turn to the left are asked for.
    private static byte[] Arranged(byte[] all, int columns, Arrangement how)
    {
        var rows = all.Length / columns;
        var arranged = new byte[all.Length];
        for (var at = 0; at < all.Length; at++)
        {
            var (column, row) = (at % columns, at / columns);
            arranged[how == Arrangement.Left ? (column * rows) + rows - 1 - row : (row * columns) + columns - 1 - column] = all[at];
        }

        return arranged;
    }
}

/// <summary>
/// Which piece is where on the new map. The pieces' parts are its playable area. Around them, and in the gaps between them, is what lies
/// there on the map of the nearest one, so that the map ends as that one does.
/// </summary>
internal sealed class PieceLayout
{
    private readonly int _left;
    private readonly int _bottom;

    /// <summary>The layout of some pieces.</summary>
    /// <exception cref="RefusedException"><see cref="TerrainError.BadSize"/>: no map is so large, or so small.</exception>
    public PieceLayout(IReadOnlyList<PlacedPiece> pieces)
    {
        Pieces = pieces;
        var (left, bottom) = (pieces.Min(piece => (long)piece.Part.Left), pieces.Min(piece => (long)piece.Part.Bottom));
        var (across, up) = (pieces.Max(piece => piece.Part.Right) - left, pieces.Max(piece => piece.Part.Top) - bottom);
        var (width, before, after) = Fitted(across, NewMapRules.MarginLeft, NewMapRules.MarginRight);
        var (height, below, above) = Fitted(up, NewMapRules.MarginBottom, NewMapRules.MarginTop);
        if (Math.Max(width, height) > ToolRules.MostSize)
        {
            throw new RefusedException(TerrainError.BadSize, Texts.Get(
                "newMap.tooLarge",
                ("width", across),
                ("height", up),
                ("mostWidth", ToolRules.MostSize - NewMapRules.MarginLeft - NewMapRules.MarginRight),
                ("mostHeight", ToolRules.MostSize - NewMapRules.MarginBottom - NewMapRules.MarginTop)));
        }

        if (Math.Min(across, up) < ToolRules.LeastPlayable)
        {
            throw new RefusedException(TerrainError.BadSize, Texts.Get("terrain.playableSize", ("least", ToolRules.LeastPlayable)));
        }

        (Width, Height) = ((int)width, (int)height);
        (_left, _bottom) = ((int)(left - before), (int)(bottom - below));
        Margins = new RectangleMargins((int)before, (int)after, (int)below, (int)above);
    }

    /// <summary>The pieces. Where two overlap the later one shows.</summary>
    public IReadOnlyList<PlacedPiece> Pieces { get; }

    /// <summary>The new map's tiles across.</summary>
    public int Width { get; }

    /// <summary>The new map's tiles from the bottom to the top.</summary>
    public int Height { get; }

    /// <summary>What lies outside its playable area.</summary>
    public RectangleMargins Margins { get; }

    /// <summary>The number of the piece that a corner of the new map is from.</summary>
    public int OfCorner(int column, int row) => At(column, row);

    /// <summary>The number of the piece that a tile is from.</summary>
    public int OfTile(int column, int row) => At(column + 0.5f, row + 0.5f);

    /// <summary>Whether a tile is in the part that is asked for of a piece's map, and not in what lies around that.</summary>
    public bool IsAsked(int piece, int column, int row) => Pieces[piece].Away(column + 0.5f + _left, row + 0.5f + _bottom) == 0;

    /// <summary>What a piece's map has at a corner of the new map.</summary>
    public (ClipCorner Corner, bool Inside) Corner(int piece, int column, int row) => Pieces[piece].At(column + _left, row + _bottom);

    /// <summary>Which quarter tile of a piece's map is at one of the new map, by its place in a list of them; null for none.</summary>
    public int? Quarter(int piece, int x, int y)
    {
        const int Across = Pathing.CellsAcross;
        var whole = Pieces[piece].Whole;
        var (i, j) = (x + ((_left - whole.Left) * Across), y + ((_bottom - whole.Bottom) * Across));
        var (width, height) = ((whole.Right - whole.Left) * Across, (whole.Top - whole.Bottom) * Across);
        return i >= 0 && j >= 0 && i < width && j < height ? (j * width) + i : null;
    }

    /// <summary>The middle of a piece's map, in tiles from the new one's lower left corner.</summary>
    public Vector2 MiddleOf(int piece) => Pieces[piece].Whole is var whole
        ? new Vector2(whole.Left + whole.Right, whole.Bottom + whole.Top) / 2f - new Vector2(_left, _bottom)
        : default;

    /// <summary>Whether the new map has a piece's ground at a point, which is in tiles from the middle of the piece's map.</summary>
    public bool Shows(int piece, Vector2 fromMiddle)
    {
        var at = MiddleOf(piece) + fromMiddle;
        return at.X >= 0 && at.Y >= 0 && at.X <= Width && at.Y <= Height && At(at.X, at.Y) == piece;
    }

    // The top one of those that are nearest.
    private int At(float column, float row)
    {
        var (nearest, away) = (0, float.PositiveInfinity);
        for (var piece = Pieces.Count - 1; piece >= 0; piece--)
        {
            var distance = Pieces[piece].Away(column + _left, row + _bottom);
            if (distance < away)
            {
                (nearest, away) = (piece, distance);
            }
        }

        return nearest;
    }

    // The least size that has room for so many tiles to play on, and how the rest lies on the two sides.
    private static (long Size, long Before, long After) Fitted(long tiles, int before, int after)
    {
        var step = ToolRules.SizeStep;
        var size = Math.Max((tiles + before + after + step - 1) / step * step, ToolRules.LeastSize);
        var rest = size - tiles - before - after;
        return (size, before + (rest / 2), after + rest - (rest / 2));
    }
}
