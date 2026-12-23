using MoonwellEditor.MapScript;
using MoonwellEditor.TerrainRules;

namespace MoonwellEditor.Terrain.Tests;

public sealed class GroundBytesTests
{
    private const float WaterLevel = -89.6f;

    [Fact]
    public void Each_corner_tile_and_quarter_is_where_it_says()
    {
        var terrain = Grids.Flat(3, 3);
        terrain.At(1, 1).Height = 0.5f;
        terrain.At(2, 2).CliffLevel = 3;
        (terrain.At(0, 0).IsWater, terrain.At(0, 0).Height) = (true, -1);
        (terrain.At(0, 2).IsWater, terrain.At(0, 2).Height) = (true, -1);
        terrain.At(0, 0).IsEdgeTile = true;
        terrain.At(1, 0).IsBoundary = true;
        terrain.At(0, 1).Texture = 1;
        var grid = TerrainGrid.From(terrain, WaterLevel);
        var cliffs = Cliffs.Of(terrain, new NoGameFiles(), GraphicsMode.Sd).Tiles;
        var layers = TileLayers.From(terrain, Textures(3), cliffs);
        var shadows = new byte[2 * 4 * 2 * 4];
        shadows[0] = 255; // the bottom left quarter tile
        shadows[^1] = 255;

        var bytes = GroundBytes.Write(grid, layers, cliffs, shadows);

        using var reader = new BinaryReader(new MemoryStream(bytes));
        Assert.Equal(3, reader.ReadInt32());
        Assert.Equal(3, reader.ReadInt32());
        var ground = Floats(reader, 9);
        var relief = Floats(reader, 9);
        var water = Floats(reader, 9);
        var layerBytes = reader.ReadBytes(4 * 8);
        var flags = reader.ReadBytes(4);
        var shadowBytes = reader.ReadBytes(64);
        Assert.Equal(bytes.Length, reader.BaseStream.Position);
        Assert.Equal(255, shadowBytes[0]);
        Assert.Equal(0, shadowBytes[1]);
        Assert.Equal(255, shadowBytes[63]);
        Assert.All(GroundBytes.Write(grid, layers, cliffs, null)[^64..], value => Assert.Equal(0, value));
        Assert.All(GroundBytes.Write(grid, layers, cliffs, [1, 2, 3])[^64..], value => Assert.Equal(0, value));
        Assert.Equal(64f, ground[4]);
        Assert.Equal(128f, ground[8]);
        Assert.Equal(64f, relief[4]);
        Assert.Equal(0f, relief[8]);
        Assert.Equal(WaterLevel, water[0], 3);
        Assert.Equal(WaterLevel, water[1], 3); // the dry corners of its tile have their own surface
        Assert.True(float.IsNaN(water[2]));
        Assert.Equal([0, 0, 1, 8, 255, 255, 255, 255], layerBytes[..8].Select(b => (int)b)); // tile 0, 0
        Assert.Equal(GroundRules.Drawn | GroundRules.Outside | GroundRules.Wet, flags[0]); // outside, so without foam
        Assert.Equal(GroundRules.Drawn | GroundRules.Outside, flags[1]); // the boundary
        Assert.Equal(GroundRules.Drawn | GroundRules.Wet | (GroundRules.Foam << 2), flags[2]); // deep at its top left
        Assert.Equal(0, flags[3]); // under the cliff at its top right
    }

    [Theory]
    [InlineData(0, 0, 16)]
    [InlineData(1, 0, 32)]
    [InlineData(0, 1, 64)]
    [InlineData(1, 1, 128)]
    public void A_tiles_flags_say_which_corners_water_is_deep(int column, int row, int flag)
    {
        var terrain = Grids.Flat(2, 2);
        (terrain.At(column, row).IsWater, terrain.At(column, row).WaterHeight) = (true, 1);
        var cliffs = Cliffs.Of(terrain, new NoGameFiles(), GraphicsMode.Sd).Tiles;

        var bytes = GroundBytes.Write(
            TerrainGrid.From(terrain, WaterLevel), TileLayers.From(terrain, Textures(1), cliffs), cliffs, null);

        Assert.Equal(1 | 8 | flag, bytes[8 + (4 * 12) + 8]);
    }

    // So many textures, the blight last.
    private static TerrainTextures Textures(int count) => new(
        [.. Enumerable.Range(0, count).Select(number => new TerrainTexture("t" + number, "p" + number, false))],
        Math.Max(count - 1, 1),
        [],
        []);

    private static float[] Floats(BinaryReader reader, int count) =>
        [.. Enumerable.Range(0, count).Select(_ => reader.ReadSingle())];
}
