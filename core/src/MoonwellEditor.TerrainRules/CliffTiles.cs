namespace MoonwellEditor.TerrainRules;

/// <summary>What there is of cliffs and ramps on a tile.</summary>
[Flags]
internal enum CliffTile : byte
{
    /// <summary>Nothing.</summary>
    None = 0,

    /// <summary>A cliff that is no ramp's ground and no ramp's side.</summary>
    Cliff = 1,

    /// <summary>One of the two tiles of a ramp's side.</summary>
    Side = 2,

    /// <summary>A model takes the ground's place.</summary>
    Covered = 4,

    /// <summary>It is a cliff to walk against.</summary>
    Blocks = 8,

    /// <summary>A ramp's own ground.</summary>
    RampGround = 16,
}

/// <summary>Which tiles a cliff or ramp model covers, and which corners take a cliff type's ground texture.</summary>
public sealed class CliffTiles
{
    private readonly int _columns;
    private readonly int _rows;
    private readonly CliffTile[] _tiles;
    private readonly int?[] _types;
    private readonly int[] _levels;

    /// <summary>Holds what is found out about a terrain.</summary>
    /// <param name="columns">How many corners it has across; each tile goes by its bottom left one.</param>
    /// <param name="tiles">What there is on each tile.</param>
    /// <param name="types">The cliff type whose ground texture the corners of a cliff or a ramp's side take, by its tile.</param>
    /// <param name="levels">Each corner's cliff level.</param>
    internal CliffTiles(int columns, CliffTile[] tiles, int?[] types, int[] levels)
    {
        _columns = columns;
        _rows = tiles.Length / columns;
        _tiles = tiles;
        _types = types;
        _levels = levels;
    }

    /// <summary>
    /// The cliff type whose ground texture the corner takes: that of the ramp side, else of the cliff, on one of the four
    /// tiles around it, the upper tiles before the lower and of two in a row the right one (seen in the game, 3.0.1).
    /// Null when it keeps its own texture: away from cliffs, by a ramp side whose upper corner names no type, and as a
    /// corner of a ramp's own ground by a cliff that is no ramp's side.
    /// </summary>
    public int? GroundType(int column, int row) => GroundTile(column, row) is { } tile ? _types[tile] : null;

    /// <summary>
    /// Whether a corner that takes a cliff type's ground texture stands above the foot of the cliff it has it from: it
    /// takes the type's upper texture then, where the type has one (seen in 3.0.1, Outland's).
    /// </summary>
    public bool Upper(int column, int row) => GroundTile(column, row) is { } tile
        && _levels[(row * _columns) + column] > Math.Min(
            Math.Min(_levels[tile], _levels[tile + 1]), Math.Min(_levels[tile + _columns], _levels[tile + _columns + 1]));

    /// <summary>
    /// Whether the tile is a ramp's own ground: all its corners are ramp-flagged and it is no cliff. The game lights the
    /// ground there by its slope and once more by its relief (seen in 3.0.1).
    /// </summary>
    public bool Ramp(int column, int row) => Is(CliffTile.RampGround, column, row);

    /// <summary>Whether a cliff or ramp model takes the ground's place on the tile, so the ground is not drawn there.</summary>
    public bool Covered(int column, int row) => Is(CliffTile.Covered, column, row);

    /// <summary>
    /// Whether the tile is a cliff to walk against: one a model covers, or a ramp's side for which there is no model, whose
    /// ground is drawn (as World Editor's pathing has it in the install's maps). A side whose corners are all ramp-flagged is so
    /// for its whole length, also where it is a ramp's ground (the same maps, and World Editor 3.0.1).
    /// </summary>
    public bool Blocks(int column, int row) => Is(CliffTile.Blocks, column, row);

    private bool Is(CliffTile what, int column, int row) => (_tiles[(row * _columns) + column] & what) != 0;

    // The cliff's or ramp side's tile a corner has its ground texture from.
    private int? GroundTile(int column, int row) => Around(CliffTile.Side, column, row)
        ?? (Around(CliffTile.RampGround, column, row) == null ? Around(CliffTile.Cliff, column, row) : null);

    // The first of the four tiles around a corner that has something.
    private int? Around(CliffTile what, int column, int row)
    {
        for (var y = Math.Min(row, _rows - 2); y >= Math.Max(row - 1, 0); y--)
        {
            for (var x = Math.Min(column, _columns - 2); x >= Math.Max(column - 1, 0); x--)
            {
                if (Is(what, x, y))
                {
                    return (y * _columns) + x;
                }
            }
        }

        return null;
    }
}
