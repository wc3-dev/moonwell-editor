using MoonwellEditor.MapScript;
using War3Net.Build.Environment;

namespace MoonwellEditor.TerrainRules.Tests;

public sealed class BlightTests
{
    private const byte Buildable = 0x40, Unbuildable = 0x48;

    [Fact]
    public void It_has_another_tile_under_it_and_here_and_there_two_corners_off_which_keep_their_variation()
    {
        var terrain = Grids.Flat(81, 81);
        terrain.TerrainTiles.ForEach(corner => GroundTools.Vary(corner, 17));
        var blight = On(terrain);
        for (var at = 0; at < 100; at++)
        {
            Lay(blight, terrain, [((4 + (at / 10 * 8)) * 81) + 4 + (at % 10 * 8)]);
        }

        Assert.Equal((100, 100), (terrain.TerrainTiles.Count(corner => corner.IsBlighted), terrain.TerrainTiles.Count(corner => corner is { IsBlighted: true, Texture: 1 })));
        for (var at = 0; at < terrain.TerrainTiles.Count; at++)
        {
            var (column, row) = ((at % 81) - 4, (at / 81) - 4);
            var off = Math.Max(Math.Abs(column - (8 * (int)Math.Round(column / 8.0))), Math.Abs(row - (8 * (int)Math.Round(row / 8.0))));
            Assert.True(terrain.TerrainTiles[at].Texture == 0 || off is 0 or 2, $"{column}, {row}");
        }

        Assert.InRange(terrain.TerrainTiles.Count(corner => corner is { IsBlighted: false, Texture: 1 }) / 1600.0, 0.12, 0.215);
        Assert.All(terrain.TerrainTiles, corner => Assert.Equal(17, GroundTools.VariationOf(corner)));
    }

    // From the left a corner of a tile that nothing is built on, a cliff, water, and at the edge a corner in the boundary.
    [Fact]
    public void It_lies_only_where_all_the_ground_around_can_be_built_on()
    {
        var terrain = Grids.Flat(15, 5);
        terrain.At(1, 2).Texture = 2;
        terrain.At(5, 2).CliffLevel = 3;
        terrain.At(10, 2).IsWater = true;
        terrain.At(10, 2).WaterHeight = 1;
        terrain.At(14, 2).IsBoundary = true;

        Lay(On(terrain), terrain, Enumerable.Range(0, 15 * 5));

        Assert.Equal(
            ["###############", "####...########", "#.##...###.####", "####...########", "###############"],
            terrain.TerrainTiles.Chunk(15).Select(row => string.Concat(row.Select(corner => corner.IsBlighted ? '#' : '.'))));
        Assert.All(terrain.TerrainTiles, corner => Assert.Equal(corner.IsBlighted, corner.Texture == 1));
    }

    [Fact]
    public void What_has_it_already_changes_nothing_around_it()
    {
        var terrain = Grids.Flat(9, 9);
        terrain.TerrainTiles.ForEach(corner => corner.IsBlighted = corner.Texture == 0);
        terrain.At(2, 2).IsBlighted = false;
        var blight = On(terrain);

        for (var time = 0; time < 50; time++)
        {
            Lay(blight, terrain, [40]);
        }

        Assert.All(terrain.TerrainTiles, corner => Assert.Equal(0, corner.Texture));
    }

    [Fact]
    public void Without_a_tile_of_its_own_it_leaves_the_tiles()
    {
        var terrain = Grids.Flat(9, 9);

        Lay(On(terrain, tile: -1), terrain, [40]);

        Assert.True(Assert.Single(terrain.TerrainTiles, corner => corner.IsBlighted) == terrain.At(4, 4));
        Assert.All(terrain.TerrainTiles, corner => Assert.Equal(0, corner.Texture));
    }

    private static Blight On(MapEnvironment terrain, int tile = 1) => new(terrain, PathingTests.Of(terrain, grounds: [Buildable, Buildable, Unbuildable]), tile);

    private static void Lay(Blight blight, MapEnvironment terrain, IEnumerable<int> corners) => blight.Lay(corners, index => terrain.TerrainTiles[index]);
}
