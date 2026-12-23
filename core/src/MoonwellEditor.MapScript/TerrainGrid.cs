using War3Net.Build.Environment;
using War3Net.Build.Info;

namespace MoonwellEditor.MapScript;

/// <summary>
/// The terrain's corners, one every 128, with the heights the game gives them (seen in the game, 2026-10-25): a corner's
/// ground is its height and cliff level, <c>Height × 128 + (CliffLevel − 2) × 128</c>, and where a ramp climbs from it
/// <see cref="Ramps.Raise"/> more. Water stands at <c>WaterHeight × 128</c> plus the tileset's water level (−89.6), and
/// counts only where that is above the ground. Corners run row by row from the bottom left.
/// </summary>
public sealed class TerrainGrid
{
    // How deep water must be for the shore's foam to run up from it: 25.4 is enough and 24.4 is not (seen in 3.0.1).
    private const float FoamDepth = 25f;

    private readonly float[] _ground;
    private readonly float[] _relief;
    private readonly float[] _water;
    private readonly float[] _surface;
    private readonly bool[] _edge;
    private readonly bool[] _boundary;
    private readonly int[] _level;
    private bool _cliffWaves = true;
    private bool _rollingWaves = true;

    private TerrainGrid(int columns, int rows, float left, float bottom)
    {
        Columns = columns;
        Rows = rows;
        Left = left;
        Bottom = bottom;
        _ground = new float[columns * rows];
        _relief = new float[columns * rows];
        _water = new float[columns * rows];
        _surface = new float[columns * rows];
        _edge = new bool[columns * rows];
        _boundary = new bool[columns * rows];
        _level = new int[columns * rows];
    }

    /// <summary>Corners a row: War3Net's <see cref="MapEnvironment.Width"/> counts tiles, one fewer.</summary>
    public int Columns { get; }

    /// <summary>Rows of corners: War3Net's <see cref="MapEnvironment.Height"/> counts tiles, one fewer.</summary>
    public int Rows { get; }

    /// <summary>The x of the first column of corners.</summary>
    public float Left { get; }

    /// <summary>The y of the first row of corners.</summary>
    public float Bottom { get; }

    /// <summary>
    /// The grid of <paramref name="terrain"/>, with water at its height plus <paramref name="waterLevel"/> (the
    /// tileset's <c>TerrainArt\Water.slk</c> <c>height</c> × 128: −0.7 × 128 = −89.6), and with the foam that
    /// <paramref name="info"/>'s two flags for waves on the shore leave; both kinds without it.
    /// </summary>
    public static TerrainGrid From(MapEnvironment terrain, float waterLevel, MapInfo? info = null)
    {
        var grid = new TerrainGrid((int)terrain.Width + 1, (int)terrain.Height + 1, terrain.Left, terrain.Bottom)
        {
            _cliffWaves = info == null || info.MapFlags.HasFlag(MapFlags.ShowWaterWavesOnCliffShores),
            _rollingWaves = info == null || info.MapFlags.HasFlag(MapFlags.ShowWaterWavesOnRollingShores),
        };
        var tiles = terrain.TerrainTiles;
        var ramps = new Ramps(terrain);
        for (var index = 0; index < grid._ground.Length; index++)
        {
            var tile = tiles[index];
            var ground = (tile.Height * 128f) + ((tile.CliffLevel - 2) * 128f)
                + ramps.Raise(index % grid.Columns, index / grid.Columns);
            var surface = (tile.WaterHeight * 128f) + waterLevel;
            grid._ground[index] = ground;
            grid._relief[index] = tile.Height * 128f;
            grid._surface[index] = surface;
            grid._water[index] = tile.IsWater && surface > ground ? surface : float.NaN;
            grid._edge[index] = tile.IsEdgeTile;
            grid._boundary[index] = tile.IsBoundary;
            grid._level[index] = tile.CliffLevel;
        }

        return grid;
    }

    /// <summary>The ground's height at a corner, ramps raised, whatever water is above it.</summary>
    public float Ground(int column, int row) => _ground[Index(column, row)];

    /// <summary>The corner's height without its cliff level (<c>Height × 128</c>): what a cliff model stands on.</summary>
    public float Relief(int column, int row) => _relief[Index(column, row)];

    /// <summary>The water's surface at a corner; null where there is none, or it is not above the ground.</summary>
    public float? Water(int column, int row)
    {
        var water = _water[Index(column, row)];
        return float.IsNaN(water) ? null : water;
    }

    /// <summary>Whether a tile has water at one of its corners, so that the game draws water over all of it.</summary>
    public bool Wet(int column, int row) =>
        Water(column, row) != null || Water(column + 1, row) != null || Water(column, row + 1) != null || Water(column + 1, row + 1) != null;

    /// <summary>
    /// Whether a corner's water is deep enough for the foam along the shore, which the game lays on the tiles where some
    /// corners' is and some's is not (seen in 3.0.1).
    /// </summary>
    public bool Deep(int column, int row) => Water(column, row) - Ground(column, row) > FoamDepth;

    /// <summary>
    /// The corners of a tile whose water is deep enough for the foam (1 bottom left, 2 bottom right, 4 top left, 8 top
    /// right); 0 where the game lays none: on a tile outside the playable area or boundary, by its bottom-left corner,
    /// and where the map's options turn the waves off, on cliff shores for a tile with corners of two cliff levels and on
    /// rolling shores for any other (seen in 3.0.1).
    /// </summary>
    public int Foam(int column, int row)
    {
        var level = _level[Index(column, row)];
        var cliff = level != _level[Index(column + 1, row)] || level != _level[Index(column, row + 1)]
            || level != _level[Index(column + 1, row + 1)];
        return Edge(column, row) || Boundary(column, row) || !(cliff ? _cliffWaves : _rollingWaves)
            ? 0
            : (Deep(column, row) ? 1 : 0) | (Deep(column + 1, row) ? 2 : 0) | (Deep(column, row + 1) ? 4 : 0)
                | (Deep(column + 1, row + 1) ? 8 : 0);
    }

    /// <summary>
    /// The height the game draws water at over a corner of a wet tile, which a corner without water has too: by its own
    /// <c>WaterHeight</c>, above the ground or under it (seen in 3.0.1). Null where no tile around the corner is wet.
    /// </summary>
    public float? Surface(int column, int row)
    {
        for (var y = Math.Max(row - 1, 0); y <= Math.Min(row, Rows - 2); y++)
        {
            for (var x = Math.Max(column - 1, 0); x <= Math.Min(column, Columns - 2); x++)
            {
                if (Wet(x, y))
                {
                    return _surface[Index(column, row)];
                }
            }
        }

        return null;
    }

    /// <summary>Whether the corner is outside the playable area (War3Net's <see cref="TerrainTile.IsEdgeTile"/>).</summary>
    public bool Edge(int column, int row) => _edge[Index(column, row)];

    /// <summary>Whether the corner has the boundary flag.</summary>
    public bool Boundary(int column, int row) => _boundary[Index(column, row)];

    /// <summary>
    /// The ground's height at a point: the bilinear blend of its tile's four corners, as <c>GetLocationZ</c> gives it
    /// (seen in the game, 2026-10-28). A point outside the grid reads its edge.
    /// </summary>
    public float GroundAt(float x, float y)
    {
        var u = Math.Clamp((x - Left) / 128f, 0f, Columns - 1);
        var v = Math.Clamp((y - Bottom) / 128f, 0f, Rows - 1);
        var i = Math.Min((int)MathF.Floor(u), Math.Max(Columns - 2, 0));
        var j = Math.Min((int)MathF.Floor(v), Math.Max(Rows - 2, 0));
        var right = Math.Min(i + 1, Columns - 1);
        var top = Math.Min(j + 1, Rows - 1);
        var fx = u - i;
        var fy = v - j;
        var z00 = Ground(i, j);
        var z10 = Ground(right, j);
        var z01 = Ground(i, top);
        var z11 = Ground(right, top);
        return ((1f - fy) * (((1f - fx) * z00) + (fx * z10))) + (fy * (((1f - fx) * z01) + (fx * z11)));
    }

    private int Index(int column, int row) => (row * Columns) + column;
}
