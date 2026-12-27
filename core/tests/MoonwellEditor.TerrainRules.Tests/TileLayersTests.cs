using War3Net.Build.Environment;
using Xunit.Abstractions;

namespace MoonwellEditor.TerrainRules.Tests;

public sealed class TileLayersTests(ITestOutputHelper output)
{
    [InstallFact]
    public void Variations_16_and_17_are_as_common_as_0_so_the_ground_variation_has_five_bits()
    {
        var files = TestGame.Files;

        var terrain = InstallMaps.Terrain(InstallMaps.LostTemple);
        var (_, tiles) = Cliffs.Of(terrain, files, GraphicsMode.Sd);
        var columns = (int)terrain.Width + 1;
        var counts = new int[32];
        for (var index = 0; index < terrain.TerrainTiles.Count; index++)
        {
            if (tiles.GroundType(index % columns, index / columns) == null)
            {
                counts[Cliffs.Raw(terrain.TerrainTiles[index]) & 0x1F]++;
            }
        }

        output.WriteLine(string.Join(" ", counts.Select((count, value) => $"{value}:{count}")));
        // World Editor gives a new tile 0, 4, 8, 12, 16 or 17 most often: if bit 4 were a cliff bit (War3Net's split),
        // 16 and 17 would not be as common as 0 on ground away from cliffs.
        Assert.InRange(counts[16], counts[0] * 0.8, counts[0] * 1.2);
        Assert.InRange(counts[17], counts[0] * 0.8, counts[0] * 1.2);
        Assert.True(counts[1] * 4 < counts[0]);
    }

    [Fact]
    public void One_texture_draws_its_variation_piece()
    {
        Assert.Equal([new TileLayer(2, 19)], Layers(variation: 3, extended: true));
        Assert.Equal([new TileLayer(2, 15)], Layers(variation: 16, extended: true));
        Assert.Equal([new TileLayer(2, 0)], Layers(variation: 17, extended: true));
        Assert.Equal([new TileLayer(2, 0)], Layers(variation: 0, extended: false));
        Assert.Equal([new TileLayer(2, 15)], Layers(variation: 5, extended: false));

        static IReadOnlyList<TileLayer> Layers(int variation, bool extended)
        {
            var terrain = Grids.Flat(2, 2);
            foreach (var corner in terrain.TerrainTiles)
            {
                corner.Texture = 2;
            }

            terrain.At(0, 0).Variation = variation & 0x0F;
            terrain.At(0, 0).CliffVariation = variation >> 4;
            return TileLayers.From(terrain, Textures(extended), Flat(terrain)).At(0, 0);
        }
    }

    // War3Net splits a corner's variation byte four and four; the map file holds the ground's in the low five bits and
    // the cliff's in the top three (docs/game-facts.md), so `<< 4` gives the byte back before `& 0x1F` and `>> 5` split it.
    [Theory]
    [InlineData(0b101_10001, 17, 5)]
    [InlineData(0b000_11111, 31, 0)]
    [InlineData(0b111_00000, 0, 7)]
    public void A_corners_byte_splits_five_for_the_ground_and_three_for_the_cliff(int whole, int ground, int cliff)
    {
        var corner = Grids.Flat(2, 2).At(0, 0);
        corner.Variation = whole & 0x0F;
        corner.CliffVariation = whole >> 4;

        Assert.Equal(whole, Cliffs.Raw(corner));
        Assert.Equal(ground, Cliffs.Raw(corner) & 0x1F);
        Assert.Equal(cliff, Cliffs.CliffVariation(corner));
    }

    [Fact]
    public void Mixed_corners_draw_lowest_first_then_by_corner_mask()
    {
        var terrain = Grids.Flat(2, 2);
        terrain.At(0, 0).Texture = 1; // bottom left
        terrain.At(1, 0).Texture = 3; // bottom right
        terrain.At(0, 1).Texture = 3; // top left
        terrain.At(1, 1).Texture = 1; // top right

        var layers = TileLayers.From(terrain, Textures(extended: false), Flat(terrain)).At(0, 0);

        Assert.Equal([new TileLayer(1, 0), new TileLayer(3, 1 + 8)], layers);
    }

    [Fact]
    public void A_corner_by_a_cliff_takes_its_cliff_types_ground_tile()
    {
        var terrain = Grids.Flat(3, 2);
        terrain.CliffTypes.Add(CliffType.L_Dirt);
        terrain.At(0, 0).CliffLevel = 3;
        terrain.At(0, 1).CliffLevel = 3;

        var layers = TileLayers.From(terrain, Textures(extended: false), Cliffs.Of(terrain, new NoGameFiles(), GraphicsMode.Sd).Tiles)
            .At(1, 0);

        // The tile beside the cliff's, its left corners at the cliff's foot; the cliff type's ground tile is texture 3.
        Assert.Equal([new TileLayer(0, 0), new TileLayer(3, 2 + 8)], layers);
    }

    [Fact]
    public void A_corner_above_a_cliff_takes_its_types_upper_tile()
    {
        var terrain = Grids.Flat(3, 2);
        terrain.CliffTypes.Add(CliffType.L_Dirt);
        terrain.At(2, 0).CliffLevel = terrain.At(1, 0).CliffLevel = 3;
        terrain.At(2, 1).CliffLevel = terrain.At(1, 1).CliffLevel = 3;

        var layers = TileLayers.From(terrain, Textures(extended: false), Cliffs.Of(terrain, new NoGameFiles(), GraphicsMode.Sd).Tiles)
            .At(1, 0);

        Assert.Equal([new TileLayer(0, 0), new TileLayer(1, 2 + 8)], layers);
    }

    [Fact]
    public void A_corner_naming_a_texture_the_map_does_not_list_draws_its_first()
    {
        var terrain = Grids.Flat(2, 2);
        terrain.At(1, 1).Texture = 40; // the map lists four textures and the blight

        var layers = TileLayers.From(terrain, Textures(extended: false), Flat(terrain)).At(0, 0);

        Assert.Equal([new TileLayer(0, 0)], layers);
    }

    [Fact]
    public void A_blighted_corner_takes_the_blight_texture()
    {
        var terrain = Grids.Flat(2, 2);
        terrain.At(1, 1).IsBlighted = true;

        var layers = TileLayers.From(terrain, Textures(extended: false), Flat(terrain)).At(0, 0);

        Assert.Equal([new TileLayer(0, 0), new TileLayer(4, 4)], layers); // blight is the last texture, 4
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Blight_over_one_of_four_textures_leaves_the_other_three(int blighted)
    {
        var terrain = Grids.Flat(2, 2);
        for (var corner = 0; corner < 4; corner++)
        {
            terrain.TerrainTiles[corner].Texture = corner;
        }

        terrain.TerrainTiles[blighted].IsBlighted = true;

        var layers = TileLayers.From(terrain, Textures(extended: false), Flat(terrain)).At(0, 0);

        Assert.Equal(Enumerable.Range(0, 5).Where(each => each != blighted), layers.Select(layer => (int)layer.Texture));
        Assert.Equal(0, layers[0].Piece); // the lowest is drawn whole
    }

    [Fact]
    public void Blight_lies_over_a_cliffs_ground_tile()
    {
        var terrain = Grids.Flat(3, 2);
        terrain.CliffTypes.Add(CliffType.L_Dirt);
        terrain.At(0, 0).CliffLevel = 3;
        terrain.At(0, 1).CliffLevel = 3;
        terrain.At(1, 1).IsBlighted = true;

        var layers = TileLayers.From(terrain, Textures(extended: false), Cliffs.Of(terrain, new NoGameFiles(), GraphicsMode.Sd).Tiles);

        // The tile beside the cliff: the cliff's ground (3) at both its left corners, blight (4) over it at its top left.
        Assert.Equal([new TileLayer(0, 0), new TileLayer(3, 2 + 8), new TileLayer(4, 8)], layers.At(1, 0));
    }

    [Fact]
    public void Blight_over_four_textures_takes_the_place_of_one_it_covers()
    {
        var terrain = Grids.Flat(2, 2);
        for (var corner = 0; corner < 4; corner++)
        {
            terrain.TerrainTiles[corner].Texture = corner;
        }

        terrain.At(0, 1).IsBlighted = true; // of texture 2

        var layers = TileLayers.From(terrain, Textures(extended: false), Flat(terrain)).At(0, 0);

        Assert.Equal([new TileLayer(0, 0), new TileLayer(1, 1), new TileLayer(3, 4), new TileLayer(4, 8)], layers);
    }

    [Theory]
    [InlineData(0b0000, new int[0])]
    [InlineData(0b0001, new[] { 4, 2 })] // the bottom left corner
    [InlineData(0b1010, new[] { 4, 1 + 4 })] // both right ones
    [InlineData(0b1111, new[] { 4, 0 })] // drawn whole, in the piece the variation picks
    public void A_tile_under_a_cliff_draws_its_blight_alone(int blighted, int[] expected)
    {
        var terrain = Grids.Flat(2, 2);
        terrain.CliffTypes.Add(CliffType.L_Dirt);
        terrain.At(1, 1).CliffLevel = 3;
        for (var index = 0; index < 4; index++)
        {
            terrain.TerrainTiles[index].IsBlighted = (blighted & (1 << index)) != 0;
        }

        var cliffs = Cliffs.Of(terrain, new NoGameFiles(), GraphicsMode.Sd).Tiles;
        Assert.True(cliffs.Covered(0, 0));

        var layers = TileLayers.From(terrain, Textures(extended: false), cliffs).At(0, 0);

        Assert.Equal(expected, layers.SelectMany(layer => new int[] { layer.Texture, layer.Piece }));
    }

    [InstallFact]
    public void Lost_Temples_textures_are_found()
    {
        var files = TestGame.Files;

        var terrain = InstallMaps.Terrain(InstallMaps.LostTemple);
        foreach (var mode in new[] { GraphicsMode.Sd, GraphicsMode.Hd })
        {
            var textures = TerrainTextures.Read(terrain, files, mode);
            Assert.Equal(terrain.TerrainTypes.Count + 1, textures.All.Count);
            Assert.Equal(terrain.TerrainTypes.Count, textures.Blight);
            Assert.All(textures.All, texture => Assert.NotNull(files.File(texture.Path, mode)));
            Assert.Contains(textures.All, texture => texture.Extended);
            // Outside Classic the ground is the HD textures, the _diffuse files (2048 by 1024 where Classic's are 512).
            Assert.All(textures.All, texture => Assert.Equal(mode != GraphicsMode.Sd, texture.Path.Contains("_diffuse")));
            Assert.Equal(terrain.CliffTypes.Count, textures.CliffGround.Count);
            Assert.All(textures.CliffGround, ground => Assert.InRange(ground, 0, textures.All.Count - 1));
        }
    }

    // Four textures and the blight, with cliff type 0's ground tile texture 3.
    private static TerrainTextures Textures(bool extended) => new(
        [
            new TerrainTexture("Ldrt", "a", extended), new TerrainTexture("Ldro", "b", extended),
            new TerrainTexture("Ldrg", "c", extended), new TerrainTexture("Lgrs", "d", extended),
            new TerrainTexture("blight", "e", false),
        ],
        4,
        [3],
        [1]);

    private static CliffTiles Flat(MapEnvironment terrain) => Cliffs.Of(terrain, new NoGameFiles(), GraphicsMode.Sd).Tiles;
}
