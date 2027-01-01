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

    /// <summary>The corner of the map at a place.</summary>
    public ClipCorner At(int column, int row) => Clip.At(column - Whole.Left, row - Whole.Bottom);

    /// <summary>Whether a point is in the part, or on its edge.</summary>
    public bool Has(float x, float y) => x >= Part.Left && x <= Part.Right && y >= Part.Bottom && y <= Part.Top;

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
/// Which piece is where on the new map. The pieces' parts are its playable area. Around them, and in the gaps between them, is none
/// (<see cref="OpenGround"/>).
/// </summary>
internal sealed class PieceLayout
{
    /// <summary>The number where there is no piece.</summary>
    public const int None = -1;

    private readonly int _left;
    private readonly int _bottom;

    // What was played on of the open map, which is the first piece; null without one.
    private readonly CornerArea? _played;

    /// <summary>The layout of some pieces.</summary>
    /// <param name="pieces">The pieces.</param>
    /// <param name="played">
    /// What is played on of the first one, when that is the open map. All of that stays, also what lies around its playable area; null when
    /// the map is a new one.
    /// </param>
    /// <exception cref="RefusedException"><see cref="TerrainError.BadSize"/>: no map is so large, or so small.</exception>
    public PieceLayout(IReadOnlyList<PlacedPiece> pieces, CornerArea? played = null)
    {
        (Pieces, _played) = (pieces, played);
        List<CornerArea> parts = [.. pieces.Select((piece, at) => at == 0 ? played ?? piece.Part : piece.Part)];
        var (left, bottom) = (parts.Min(part => (long)part.Left), parts.Min(part => (long)part.Bottom));
        var (across, up) = (parts.Max(part => part.Right) - left, parts.Max(part => part.Top) - bottom);
        var stays = played == null ? null : pieces[0].Whole;
        var x = (Least: NewMapRules.MarginLeft, Most: NewMapRules.MarginRight, Before: left - stays?.Left, After: stays?.Right - left - across);
        var y = (Least: NewMapRules.MarginBottom, Most: NewMapRules.MarginTop, Before: bottom - stays?.Bottom, After: stays?.Top - bottom - up);
        var (width, before, after) = Fitted(across, x.Least, x.Most, x.Before, x.After);
        var (height, below, above) = Fitted(up, y.Least, y.Most, y.Before, y.After);
        if (Math.Max(width, height) > ToolRules.MostSize)
        {
            throw new RefusedException(TerrainError.BadSize, Texts.Get(
                "newMap.tooLarge",
                ("width", across),
                ("height", up),
                ("mostWidth", ToolRules.MostSize - Math.Max(x.Least, x.Before ?? 0) - Math.Max(x.Most, x.After ?? 0)),
                ("mostHeight", ToolRules.MostSize - Math.Max(y.Least, y.Before ?? 0) - Math.Max(y.Most, y.After ?? 0))));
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

    /// <summary>How many tiles the open map, which is the first piece, gets on each side: none less than it has.</summary>
    public (int Left, int Bottom, int Right, int Top) Added => Pieces[0].Whole is var whole
        ? (whole.Left - _left, whole.Bottom - _bottom, _left + Width - whole.Right, _bottom + Height - whole.Top)
        : default;

    /// <summary>Whether another piece than the first shows at a point, which is in tiles from the new map's lower left corner.</summary>
    public bool IsOver(Vector2 at) => At(at.X, at.Y) > 0;

    /// <summary>
    /// Whether a tile that a piece has the corner of stays out of bounds where the piece's map has it so. What a map has around its playable
    /// area is often painted so, and would be a black patch between the pieces.
    /// </summary>
    public bool StaysBoundary(int piece, int column, int row) => HasTile(piece, column, row)
        && (piece > 0 || _played is not { } played || MapSize.Outside(Margins, column, row, Width, Height)
            || (column + _left >= played.Left && column + _left < played.Right && row + _bottom >= played.Bottom && row + _bottom < played.Top));

    /// <summary>The number of the piece that a corner of the new map is from, or <see cref="None"/>.</summary>
    public int OfCorner(int column, int row) => At(column, row);

    /// <summary>The number of the piece that a tile is from, or <see cref="None"/>.</summary>
    public int OfTile(int column, int row) => At(column + 0.5f, row + 0.5f);

    /// <summary>Whether a piece has a tile, be it under another one.</summary>
    public bool HasTile(int piece, int column, int row) => Pieces[piece].Has(column + 0.5f + _left, row + 0.5f + _bottom);

    /// <summary>What a piece's map has at a corner of the new map that is in the piece.</summary>
    public ClipCorner Corner(int piece, int column, int row) => Pieces[piece].At(column + _left, row + _bottom);

    /// <summary>Which quarter tile of a piece's map is at one of the new map that is in the piece, by its place in a list of them.</summary>
    public int Quarter(int piece, int x, int y)
    {
        const int Across = Pathing.CellsAcross;
        var whole = Pieces[piece].Whole;
        var (i, j) = (x + ((_left - whole.Left) * Across), y + ((_bottom - whole.Bottom) * Across));
        return (j * (whole.Right - whole.Left) * Across) + i;
    }

    /// <summary>The middle of a piece's map, in tiles from the new one's lower left corner.</summary>
    public Vector2 MiddleOf(int piece) => Pieces[piece].Whole is var whole
        ? new Vector2(whole.Left + whole.Right, whole.Bottom + whole.Top) / 2f - new Vector2(_left, _bottom)
        : default;

    /// <summary>Whether the new map has a piece's ground at a point, which is in tiles from the middle of the piece's map.</summary>
    public bool Shows(int piece, Vector2 fromMiddle)
    {
        var at = MiddleOf(piece) + fromMiddle;
        return At(at.X, at.Y) == piece;
    }

    // The top one of those that are there.
    private int At(float column, float row)
    {
        var piece = Pieces.Count - 1;
        while (piece >= 0 && !Pieces[piece].Has(column + _left, row + _bottom))
        {
            piece--;
        }

        return piece;
    }

    // The least size that has room for so many tiles to play on, and how the rest lies on the two sides. With the open map there is at
    // least as much on them as that has there, and one that is large enough keeps its size, whatever that is.
    private static (long Size, long Before, long After) Fitted(long tiles, long before, long after, long? staysBefore, long? staysAfter)
    {
        if (staysBefore >= before && staysAfter >= after)
        {
            return (tiles + staysBefore.Value + staysAfter.Value, staysBefore.Value, staysAfter.Value);
        }

        (before, after) = (Math.Max(before, staysBefore ?? 0), Math.Max(after, staysAfter ?? 0));
        var step = ToolRules.SizeStep;
        var size = Math.Max((tiles + before + after + step - 1) / step * step, ToolRules.LeastSize);
        var rest = size - tiles - before - after;
        return (size, before + (rest / 2), after + rest - (rest / 2));
    }
}
