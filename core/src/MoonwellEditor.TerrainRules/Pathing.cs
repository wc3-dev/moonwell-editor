using MoonwellEditor.Files.Game;
using MoonwellEditor.MapScript;
using War3Net.Build.Common;
using War3Net.Build.Environment;

namespace MoonwellEditor.TerrainRules;

/// <summary>
/// A pathing picture placed on the map: a doodad's, or a walkable destructable's (a bridge), from its type's <c>dptx</c> or
/// <c>bptx</c>.
/// </summary>
/// <param name="X">Where the thing stands.</param>
/// <param name="Y">Where the thing stands.</param>
/// <param name="Facing">Its facing in radians, as the doodad file holds it.</param>
/// <param name="Picture">The picture: red not walkable, green not flyable, blue not buildable.</param>
/// <param name="Bridge">True for a walkable destructable: everything goes where its picture is not black.</param>
public sealed record PathingStamp(float X, float Y, float Facing, Rgba Picture, bool Bridge);

/// <summary>
/// How World Editor's <c>war3map.wpm</c> follows the map, read from Blizzard's maps and from what World Editor makes of a map it
/// saves (3.0.1). A cell is 32 by 32, four a tile each way, row 0 at the bottom. The first rule that holds gives its byte: the
/// boundary <c>CE</c> (outside the playable area, and the tiles whose bottom left corner is marked: 25,727 of 25,877 such tiles
/// in the install's 273 maps, 2026-12-22), a bridge's footprint <c>00</c>, then the water, the cliffs and the ground. Those go
/// by the quarter of a tile: its cells are as deep as its corner. What a doodad's picture does not allow is added to that, on a
/// bridge too, whichever of them the file has first (all 2,286 such cells of the install's maps, 2026-12-27).
/// Destructables other than bridges and units are not in it: the game adds them when it runs. A cell whose nearest corner is
/// blighted has <c>20</c> as well (the same maps). On 182 maps of the install all but 276 of 62.3 million cells are so
/// (2026-12-24).
/// </summary>
/// <param name="terrain">The terrain.</param>
/// <param name="margins">How many tiles lie outside the playable area on each side; null for none.</param>
/// <param name="grid">The terrain's heights.</param>
/// <param name="cliffs">The terrain's cliffs.</param>
/// <param name="water">Its water.</param>
/// <param name="grounds">For each tile in the map's list, the cell it makes where it is dry (<see cref="GroundOf"/>).</param>
/// <param name="stamps">The doodads' and bridges' pathing pictures.</param>
public sealed class Pathing(
    MapEnvironment terrain,
    RectangleMargins? margins,
    TerrainGrid grid,
    CliffTiles cliffs,
    MapWater water,
    IReadOnlyList<byte> grounds,
    IReadOnlyList<PathingStamp> stamps)
{
    /// <summary>Cells to a tile, each way.</summary>
    public const int CellsAcross = 4;

    private const byte NotWalkable = 0x02;
    private const byte NotFlyable = 0x04;
    private const byte NotBuildable = 0x08;
    private const byte Dry = 0x40;
    private const byte Solid = 0x80;
    private const byte Boundary = 0xCE;
    private const byte Swimmable = NotWalkable | NotBuildable;
    private const byte Impassable = Solid | Dry | NotBuildable | NotWalkable;
    private const byte Blight = 0x20;

    // The bits no rule sets, which a cell keeps.
    private const byte Unused = 0x11;

    // What a bridge marks its cells with, above the bits of a doodad's picture.
    private const int Bridge = 0x100;

    // Water deeper than this is too deep to walk in: 51.9 is not, 52.15 is.
    private const float DeepWater = 52f;

    private readonly int _across = (int)terrain.Width * CellsAcross;

    /// <summary>The cell a ground tile makes where it is dry, from the columns of its row in <c>TerrainArt\Terrain.slk</c>.</summary>
    public static byte GroundOf(Func<string, string> column) => (byte)(Dry
        | (column("walkable") == "0" ? NotWalkable : 0)
        | (column("flyable") == "0" ? NotFlyable : 0)
        | (column("buildable") == "0" ? NotBuildable : 0));

    /// <summary>Whether a building can stand on a cell.</summary>
    public static bool IsBuildable(byte cell) => (cell & NotBuildable) == 0;

    /// <summary>Whether ships float on a cell and nothing walks there, as in deep water.</summary>
    public static bool IsOnlyForShips(byte cell) => (cell & (NotWalkable | Dry)) == NotWalkable;

    /// <summary>Whether two cells are the same but for their blight and the bits that no rule sets.</summary>
    public static bool AreAlike(byte one, byte other) => ((one ^ other) & ~(Blight | Unused)) == 0;

    /// <summary>
    /// Whether blight can lie on a corner: where all the ground around it can be built on, whatever stands there, and in the boundary too.
    /// World Editor lays none elsewhere, and takes it off where a cliff comes (3.0.1, 2026-12-30): of more than 130,000 blighted corners
    /// in the install's 466 maps some eight lie on other ground.
    /// </summary>
    public bool TakesBlight(int column, int row)
    {
        // A cell of each of the four tiles around it, as all in a quarter of a tile are alike.
        var (x, y) = (column * CellsAcross, row * CellsAcross);
        return Takes(x - 1, y - 1) && Takes(x, y - 1) && Takes(x - 1, y) && Takes(x, y);

        bool Takes(int x, int y) => x < 0 || y < 0 || x >= _across || y >= terrain.Height * CellsAcross || IsBuildable(Ground(x, y));
    }

    /// <summary>Works the cells of some tiles out again, as many of them as are on the map.</summary>
    /// <param name="cells">The map's cells, a byte each, row by row from the bottom left.</param>
    /// <param name="tiles">The tiles, by column and row.</param>
    public void Rebuild(byte[] cells, IReadOnlyCollection<(int Column, int Row)> tiles)
    {
        var marks = Marks(tiles);
        foreach (var (column, row) in tiles)
        {
            if (column < 0 || row < 0 || column >= terrain.Width || row >= terrain.Height)
            {
                continue;
            }

            for (var y = row * CellsAcross; y < (row + 1) * CellsAcross; y++)
            {
                for (var x = column * CellsAcross; x < (column + 1) * CellsAcross; x++)
                {
                    var index = (y * _across) + x;
                    var cell = Cell(x, y, marks.GetValueOrDefault(index));

                    // In the boundary a cell keeps its blight too, and only a new one, which is 0, has that of its corner. One that nothing
                    // goes on for another reason has the same value.
                    var keeps = cells[index] != 0 && IsBoundary(column, row);
                    var blight = keeps ? cells[index] & Blight : Nearest(x, y).IsBlighted ? Blight : 0;
                    cells[index] = (byte)(cell | blight | (cells[index] & Unused));
                }
            }
        }
    }

    /// <summary>The numbers of the cells that a corner is the nearest to.</summary>
    /// <param name="corner">The corner's number.</param>
    public IEnumerable<int> CellsBy(int corner)
    {
        var (column, row) = (corner % grid.Columns, corner / grid.Columns);
        return
            from y in Enumerable.Range((row * CellsAcross) - 2, CellsAcross)
            from x in Enumerable.Range((column * CellsAcross) - 2, CellsAcross)
            where x >= 0 && y >= 0 && x < _across && y < terrain.Height * CellsAcross
            select (y * _across) + x;
    }

    /// <summary>
    /// Has the cells by a corner blighted or not as it is itself, in the boundary too (seen in maps saved by World Editor 3.0.1,
    /// 2026-12-30), and leaves the rest of them as it is.
    /// </summary>
    /// <param name="cells">The map's cells.</param>
    /// <param name="corner">The corner's number.</param>
    public void Mark(byte[] cells, int corner)
    {
        var blight = terrain.TerrainTiles[corner].IsBlighted ? Blight : (byte)0;
        foreach (var index in CellsBy(corner))
        {
            cells[index] = (byte)((cells[index] & ~Blight) | blight);
        }
    }

    /// <summary>What a cell of the map is without the doodads and bridges on it, and without its blight.</summary>
    /// <param name="x">Its column.</param>
    /// <param name="y">Its row.</param>
    public byte Bare(int x, int y) => Cell(x, y, 0);

    /// <summary>What the cells of some tiles are with the pictures on them and without their blight, by their columns and rows.</summary>
    /// <param name="tiles">The tiles, by column and row.</param>
    public Func<int, int, byte> Over(IReadOnlyCollection<(int Column, int Row)> tiles)
    {
        var marks = Marks(tiles);
        return (x, y) => Cell(x, y, marks.GetValueOrDefault((y * _across) + x));
    }

    /// <summary>All the cells of the map, worked out from nothing.</summary>
    public byte[] All()
    {
        var cells = new byte[_across * (int)terrain.Height * CellsAcross];
        Rebuild(cells, [.. Enumerable.Range(0, (int)(terrain.Width * terrain.Height))
            .Select(tile => (tile % (int)terrain.Width, tile / (int)terrain.Width))]);
        return cells;
    }

    private TerrainTile Corner(int column, int row) => terrain.TerrainTiles[(row * grid.Columns) + column];

    // The corner nearest a cell's middle.
    private TerrainTile Nearest(int x, int y) => Corner((x + 2) / CellsAcross, (y + 2) / CellsAcross);

    private byte Cell(int x, int y, int mark)
    {
        var (column, row) = (x / CellsAcross, y / CellsAcross);
        if (IsBoundary(column, row))
        {
            return Boundary;
        }

        var under = (mark & Bridge) != 0 ? 0 : Ground(x, y);
        return (byte)(under | (mark & 0xFF) | ((mark & NotWalkable) != 0 ? Dry | Solid : 0));
    }

    // A cell without what stands on it.
    private byte Ground(int x, int y)
    {
        var (column, row) = (x / CellsAcross, y / CellsAcross);
        var depth = DepthAt((x + 2) / CellsAcross, (y + 2) / CellsAcross);
        if (depth > 0 && water.Impassable)
        {
            return Impassable;
        }

        // Shallow water is swum in where it goes down a cliff into the deep: there the tile has no dry corner.
        var wet = depth > 0 && DepthAt(column, row) > 0 && DepthAt(column + 1, row) > 0 && DepthAt(column, row + 1) > 0
            && DepthAt(column + 1, row + 1) > 0;
        var cliff = cliffs.Blocks(column, row);
        if (depth > DeepWater || (cliff && wet))
        {
            return Swimmable;
        }

        if (cliff)
        {
            return Impassable;
        }

        var texture = Nearest(x, y).Texture;
        var ground = texture < grounds.Count ? grounds[texture] : Dry;
        return wet ? NotBuildable : depth > 0 ? (byte)(ground | NotBuildable) : ground;
    }

    // How deep the water is at a corner; 0 where there is none.
    private float DepthAt(int column, int row) => Corner(column, row) is { IsWater: true } corner
        ? MathF.Max((corner.WaterHeight * 128f) + water.Height - grid.Ground(column, row), 0)
        : 0;

    private bool IsBoundary(int column, int row) => Outside(column, row) || Corner(column, row).IsBoundary;

    private bool Outside(int column, int row) => margins != null
        && (column < margins.Left || column >= terrain.Width - margins.Right
            || row < margins.Bottom || row >= terrain.Height - margins.Top);

    // The pictures' bits on the cells of some tiles, by the cells' numbers. A picture's top row is its north edge.
    private Dictionary<int, int> Marks(IReadOnlyCollection<(int Column, int Row)> tiles)
    {
        var marks = new Dictionary<int, int>();
        if (tiles.Count == 0)
        {
            return marks;
        }

        var (first, last) = (tiles.Min(tile => tile.Column) * CellsAcross, (tiles.Max(tile => tile.Column) + 1) * CellsAcross);
        var (lowest, highest) = (tiles.Min(tile => tile.Row) * CellsAcross, (tiles.Max(tile => tile.Row) + 1) * CellsAcross);
        foreach (var stamp in stamps)
        {
            var picture = stamp.Picture;
            var lie = PictureLie.Of(
                picture.Width, picture.Height, stamp.X - terrain.Left, stamp.Y - terrain.Bottom, stamp.Facing);
            var (right, top) = (lie.Left + lie.Across, lie.Bottom + lie.Up);
            if (lie.Left >= last || lie.Bottom >= highest || right <= first || top <= lowest)
            {
                continue;
            }

            for (var y = Math.Max(lie.Bottom, 0); y < Math.Min(top, (int)terrain.Height * CellsAcross); y++)
            {
                for (var x = Math.Max(lie.Left, 0); x < Math.Min(right, _across); x++)
                {
                    var (column, row) = lie.PixelAt(x, y);
                    var pixel = (((picture.Height - 1 - row) * picture.Width) + column) * 4;
                    var bits = (picture.Pixels[pixel] > 127 ? NotWalkable : 0)
                        | (picture.Pixels[pixel + 1] > 127 ? NotFlyable : 0)
                        | (picture.Pixels[pixel + 2] > 127 ? NotBuildable : 0);
                    if (bits != 0)
                    {
                        var index = (y * _across) + x;
                        marks[index] = marks.GetValueOrDefault(index) | (stamp.Bridge ? Bridge : bits);
                    }
                }
            }
        }

        return marks;
    }
}
