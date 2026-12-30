using MoonwellEditor.MapScript;
using War3Net.Build.Common;
using War3Net.Build.Environment;

namespace MoonwellEditor.TerrainRules.Tests;

public sealed class PathingTests
{
    private const float WaterHeight = -89.6f;
    private const byte Ground = 0x40;
    private const byte Unbuildable = 0x48;
    private const byte Cliff = 0xCA;
    private const byte Shallow = 0x08;
    private const byte Deep = 0x0A;

    [Fact]
    public void Flat_ground_is_for_all_and_a_tile_nothing_can_be_built_on_says_so()
    {
        var terrain = Grids.Flat(3, 2);
        terrain.At(2, 0).Texture = terrain.At(2, 1).Texture = 1;

        var cells = Of(terrain, grounds: [Ground, Unbuildable]).All();

        Assert.Equal(8 * 4, cells.Length);

        // A cell goes by the corner nearest it: the last two cells of the second tile by the third column's.
        Assert.Equal([Ground, Ground, Ground, Ground, Ground, Ground, Unbuildable, Unbuildable], cells[..8]);
    }

    [Fact]
    public void A_ground_tile_says_what_nothing_does_on_it()
    {
        Assert.Equal(Ground, Pathing.GroundOf(column => column == "comment" ? "Dirt" : "1"));
        Assert.Equal(Ground, Pathing.GroundOf(_ => ""));
        Assert.Equal(Unbuildable, Pathing.GroundOf(column => column == "buildable" ? "0" : "1"));
        Assert.Equal(0x4A, Pathing.GroundOf(column => column is "buildable" or "walkable" ? "0" : "1")); // Outland's abyss
    }

    [Fact]
    public void Outside_the_playable_area_and_on_the_boundary_nothing_goes()
    {
        var terrain = Grids.Flat(5, 2);
        terrain.At(2, 0).IsBoundary = true;

        var cells = Of(terrain, new RectangleMargins(1, 0, 0, 0)).All();

        Assert.Equal([0xCE, Ground, 0xCE, Ground], new[] { 0, 4, 8, 12 }.Select(cell => cells[cell]));
    }

    // The water stands at 38.4 here: at 0 it is as deep as shallow water a level down is.
    [Theory]
    [InlineData(-13.5f, Shallow)] // 51.9
    [InlineData(-13.75f, Deep)] // 52.15
    [InlineData(0f, Shallow)]
    [InlineData(38.25f, Shallow)]
    [InlineData(38.5f, Ground)]
    public void Water_is_told_by_its_depth(float ground, byte expected)
    {
        var terrain = Wet(3, 3, ground);

        Assert.All(Of(terrain).All(), cell => Assert.Equal(expected, cell));
    }

    [Fact]
    public void A_quarter_of_a_tile_is_as_deep_as_its_corner_and_no_shore_is_swum_along()
    {
        var terrain = Wet(3, 2, 0);
        terrain.At(0, 0).Height = 1; // dry
        terrain.At(2, 1).Height = -1; // 166.4 deep

        Assert.Equal(",,,,ssDD/,,,,ssDD/..,,ssss/..,,ssss", Rows(Of(terrain).All(), 8));
    }

    // The deep a level down from the shallow, and two from the land.
    [Theory]
    [InlineData(1, "DDDD/DDDD/DDDD/DDDD")] // the shallow water goes down the cliff
    [InlineData(2, "####/####/##DD/##DD")] // by land it does not
    public void On_a_cliff_shallow_water_is_swum_in_when_all_of_the_tile_is_wet(int level, string expected)
    {
        var terrain = Wet(2, 2, 0);
        foreach (var corner in terrain.TerrainTiles)
        {
            (corner.WaterHeight, corner.CliffLevel) = (0, 1);
        }

        terrain.At(1, 0).CliffLevel = 0;
        (terrain.At(0, 1).CliffLevel, terrain.At(0, 1).IsWater) = (level, level == 1);

        Assert.Equal(expected, Rows(Of(terrain).All(), 4));
    }

    [Fact]
    public void Nothing_goes_in_Outlands_abyss()
    {
        var terrain = Wet(2, 2, 0);
        terrain.At(0, 0).IsWater = false;

        Assert.Equal("####/####/..##/..##", Rows(Of(terrain, impassable: true).All(), 4));
    }

    [Fact]
    public void A_cliff_stops_all_but_what_flies()
    {
        var terrain = Grids.Flat(4, 4);
        terrain.At(0, 0).CliffLevel = 3;

        var cells = Of(terrain).All();

        Assert.Equal(Cliff, cells[0]);
        Assert.Equal(Ground, cells[4]);
    }

    [Fact]
    public void A_cell_by_a_blighted_corner_has_the_blight_and_keeps_the_bits_no_rule_sets()
    {
        var terrain = Grids.Flat(2, 2);
        terrain.At(0, 0).IsBlighted = true;
        var cells = Enumerable.Repeat((byte)0xFF, 16).ToArray();

        Of(terrain).Rebuild(cells, [(0, 0)]);

        Assert.Equal([0x71, 0x71, 0x51, 0x51], cells[..4]);
    }

    [Fact]
    public void The_blight_of_a_corner_is_marked_on_the_cells_nearest_to_it_and_nothing_else_of_them_changes()
    {
        var terrain = Grids.Flat(3, 2);
        terrain.At(1, 0).IsBlighted = terrain.At(2, 0).IsBoundary = terrain.At(2, 0).IsBlighted = true;
        var cells = Enumerable.Range(0, 32).Select(cell => (byte)(cell % 2 == 0 ? 0xCE : 0x20)).ToArray();
        var pathing = Of(terrain);

        foreach (var corner in Enumerable.Range(0, 3))
        {
            pathing.Mark(cells, corner);
        }

        Assert.Equal([0xCE, 0x00, 0xEE, 0x20, 0xEE, 0x20, 0xEE, 0x20], cells[..8]);
        Assert.Equal(cells[..8], cells[8..16]);
        Assert.Equal([0xCE, 0x20, 0xCE, 0x20], cells[16..20]);
        Assert.Equal([2, 3, 4, 5, 10, 11, 12, 13], pathing.CellsBy(1));
    }

    // A picture 4 by 2 whose top left cell nothing can walk and whose others nothing is built on, in the middle of a tile.
    // World Editor turns it a quarter at a facing of 0, and once more for each quarter of the facing.
    [Theory]
    [InlineData(270, ".... CBBB BBBB ....")]
    [InlineData(0, ".BB. .BB. .BB. .CB.")]
    [InlineData(90, ".... BBBB BBBC ....")]
    [InlineData(180, ".BC. .BB. .BB. .BB.")]
    public void A_doodads_picture_turns_with_it(int facing, string rows)
    {
        var picture = Picture(4, 2, (x, y) => new Color(x == 0 && y == 0 ? (byte)255 : (byte)0, 0, 255));

        var cells = Of(Grids.Flat(2, 2), stamps: [new PathingStamp(64, 64, facing * MathF.PI / 180f, picture, false)]).All();

        static char Mark(byte cell) => cell switch { Ground => '.', 0x48 => 'B', Cliff => 'C', _ => '?' };
        Assert.Equal(rows, string.Join(' ', cells.Chunk(4).Reverse().Select(row => string.Concat(row.Select(Mark)))));
    }

    [Fact]
    public void On_a_bridge_all_goes_where_its_picture_is_not_black()
    {
        var picture = Picture(4, 2, (x, _) => x == 0 ? new Color(0, 0, 0) : new Color(255, 0, 255));

        var cells = Of(Wet(2, 2, 0), stamps: [new PathingStamp(64, 64, MathF.PI * 1.5f, picture, true)]).All();

        Assert.Equal([Shallow, 0, 0, 0], cells[4..8]);
    }

    // As in 2,286 cells of the install's maps where the doodad comes first.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_doodad_on_a_bridge_stops_what_walks_whichever_the_file_has_first(bool doodadFirst)
    {
        var bridge = new PathingStamp(64, 64, MathF.PI * 1.5f, Picture(4, 4, (_, _) => new Color(255, 255, 255)), true);
        var doodad = new PathingStamp(64, 64, MathF.PI * 1.5f, Picture(4, 4, (x, _) => x == 0 ? new Color(255, 0, 255) : new Color(0, 0, 0)), false);

        var cells = Of(Wet(2, 2, 0), stamps: doodadFirst ? [doodad, bridge] : [bridge, doodad]).All();

        Assert.Equal([Cliff, 0, 0, 0], cells[..4]);
    }

    // Its cells have the value of the boundary, whose blight stays as it is.
    [Theory]
    [InlineData(true, 0xCE, 0xEE)]
    [InlineData(false, 0xEE, 0xCE)]
    public void Under_a_doodad_that_blocks_all_the_blight_is_the_grounds(bool blighted, byte before, byte expected)
    {
        var terrain = Grids.Flat(3, 2);
        terrain.TerrainTiles.ForEach(corner => corner.IsBlighted = blighted);
        terrain.At(0, 0).IsBoundary = true;
        var picture = Picture(8, 4, (_, _) => new Color(255, 255, 255));
        var cells = Enumerable.Repeat(before, 32).ToArray();

        Of(terrain, stamps: [new PathingStamp(128, 64, MathF.PI * 1.5f, picture, false)]).Rebuild(cells, [(0, 0), (1, 0)]);

        Assert.Equal((before, expected), (cells[0], cells[4]));
    }

    // World Editor adds what a doodad does not allow to what the water and the cliffs do not.
    [Theory]
    [InlineData(0, 0, Shallow)]
    [InlineData(0, 255, Shallow)]
    [InlineData(255, 255, Cliff)]
    public void A_doodad_in_the_water_adds_to_it(byte red, byte blue, byte expected)
    {
        var picture = Picture(4, 4, (_, _) => new Color(red, 0, blue));

        var cells = Of(Wet(2, 2, 0), stamps: [new PathingStamp(64, 64, 0, picture, false)]).All();

        Assert.All(cells, cell => Assert.Equal(expected, cell));
    }

    [Fact]
    public void Only_the_tiles_asked_for_are_worked_out_and_none_off_the_map()
    {
        var terrain = Grids.Flat(3, 2);
        var cells = new byte[32];

        Of(terrain).Rebuild(cells, [(1, 0), (2, 0), (-1, 0), (0, 5)]);

        Assert.Equal([0, 0, 0, 0, Ground, Ground, Ground, Ground], cells[..8]);
    }

    internal static Pathing Of(
        MapEnvironment terrain,
        RectangleMargins? margins = null,
        IReadOnlyList<byte>? grounds = null,
        IReadOnlyList<PathingStamp>? stamps = null,
        bool impassable = false) =>
        new(
            terrain,
            margins,
            TerrainGrid.From(terrain, WaterHeight),
            Cliffs.Of(terrain, new NoGameFiles(), GraphicsMode.Sd).Tiles,
            new MapWater(WaterHeight, impassable),
            grounds ?? [],
            stamps ?? []);

    // Water at 38.4 over all of a ground.
    private static MapEnvironment Wet(int columns, int rows, float ground)
    {
        var terrain = Grids.Flat(columns, rows);
        foreach (var corner in terrain.TerrainTiles)
        {
            (corner.IsWater, corner.WaterHeight, corner.Height) = (true, 1f, ground / 128f);
        }

        return terrain;
    }

    // The cells from the top row down.
    private static string Rows(byte[] cells, int across) => string.Join('/', cells.Chunk(across).Reverse().Select(row => string.Concat(
        row.Select(cell => cell switch { Ground => '.', Unbuildable => ',', Shallow => 's', Deep => 'D', Cliff => '#', _ => '?' }))));

    private static Rgba Picture(int width, int height, Func<int, int, Color> pixel)
    {
        var pixels = Enumerable.Range(0, width * height).Select(at => pixel(at % width, at / width))
            .SelectMany(color => new byte[] { color.Red, color.Green, color.Blue, 255 });
        return new Rgba(width, height, [.. pixels]);
    }

    private readonly record struct Color(byte Red, byte Green, byte Blue);
}
