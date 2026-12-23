using War3Net.Build.Info;

namespace MoonwellEditor.MapScript.Tests;

public sealed class TerrainGridTests
{
    private const float WaterLevel = -89.6f;

    [Fact]
    public void Ground_is_height_and_cliff_level()
    {
        var terrain = Grids.Flat(2, 2);
        terrain.At(1, 1).Height = 0.5f;
        terrain.At(1, 1).CliffLevel = 3;

        var grid = TerrainGrid.From(terrain, WaterLevel);

        Assert.Equal(2, grid.Columns);
        Assert.Equal(2, grid.Rows);
        Assert.Equal(192f, grid.Ground(1, 1));
        Assert.Equal(64f, grid.Relief(1, 1));
        Assert.Equal(0f, grid.Ground(0, 0));
    }

    [Fact]
    public void Water_stands_at_its_height_less_89_6()
    {
        var terrain = Grids.Flat(2, 2);
        terrain.At(0, 0).IsWater = true;
        terrain.At(0, 0).Height = -1;
        terrain.At(1, 0).IsWater = true;
        terrain.At(1, 0).Height = 0;

        var grid = TerrainGrid.From(terrain, WaterLevel);

        Assert.Equal(-89.6f, grid.Water(0, 0)!.Value, 3);
        Assert.Null(grid.Water(1, 0)); // the ground at 0 is above the surface
        Assert.Null(grid.Water(0, 1)); // no water flag
    }

    [Fact]
    public void A_dry_corner_of_a_tile_with_water_has_its_own_surface()
    {
        var terrain = Grids.Flat(4, 2);
        terrain.At(0, 0).IsWater = true;
        terrain.At(0, 0).WaterHeight = 1;
        terrain.At(1, 0).WaterHeight = 2; // dry, its water's height above the ground
        terrain.At(2, 0).WaterHeight = 2;

        var grid = TerrainGrid.From(terrain, WaterLevel);

        Assert.True(grid.Wet(0, 0));
        Assert.False(grid.Wet(1, 0));
        Assert.Equal(38.4f, grid.Surface(0, 0)!.Value, 3);
        Assert.Equal(166.4f, grid.Surface(1, 0)!.Value, 3);
        Assert.Equal(-89.6f, grid.Surface(1, 1)!.Value, 3); // under its ground
        Assert.Null(grid.Surface(2, 0)); // no tile around it has water
        Assert.Null(grid.Water(1, 0));
    }

    [Theory]
    [InlineData(true, 0f, true)] // 38.4 deep: a pool a level down
    [InlineData(true, 13f, true)] // 25.4
    [InlineData(true, 14f, false)] // 24.4
    [InlineData(false, 0f, false)] // dry, though the water over it would be as deep
    public void Water_is_deep_enough_for_foam(bool wet, float raised, bool deep)
    {
        var terrain = Grids.Flat(3, 3);
        var corner = terrain.At(1, 1);
        (corner.IsWater, corner.WaterHeight, corner.Height) = (wet, 1, raised / 128f);

        Assert.Equal(deep, TerrainGrid.From(terrain, WaterLevel).Deep(1, 1));
    }

    [Theory]
    [InlineData(2, true, true, 1)] // a pool dug into level ground
    [InlineData(2, false, true, 1)]
    [InlineData(2, true, false, 0)]
    [InlineData(1, true, true, 1)] // a pool a cliff down
    [InlineData(1, false, true, 0)]
    [InlineData(1, true, false, 1)]
    public void The_maps_options_turn_foam_off_by_shore(int level, bool cliffs, bool rolling, int foam)
    {
        var terrain = Grids.Flat(3, 3);
        var corner = terrain.At(1, 1);
        (corner.IsWater, corner.WaterHeight, corner.CliffLevel) = (true, 1, level);
        var info = new MapInfo(MapInfoFormatVersion.v31)
        {
            MapFlags = (cliffs ? MapFlags.ShowWaterWavesOnCliffShores : 0) | (rolling ? MapFlags.ShowWaterWavesOnRollingShores : 0),
        };

        Assert.Equal(foam, TerrainGrid.From(terrain, WaterLevel, info).Foam(1, 1));
        Assert.Equal(1, TerrainGrid.From(terrain, WaterLevel).Foam(1, 1)); // both kinds without the map's info
    }

    [Fact]
    public void Foam_stops_at_the_tiles_of_the_maps_edge()
    {
        var terrain = Grids.Flat(4, 3);
        var corner = terrain.At(1, 1);
        (corner.IsWater, corner.WaterHeight) = (true, 1);
        terrain.At(0, 0).IsBoundary = true;
        terrain.At(1, 0).IsEdgeTile = true;

        var grid = TerrainGrid.From(terrain, WaterLevel);

        Assert.Equal([0, 0, 2, 1], new[] { grid.Foam(0, 0), grid.Foam(1, 0), grid.Foam(0, 1), grid.Foam(1, 1) });
    }

    [Fact]
    public void GroundAt_blends_the_four_corners()
    {
        var terrain = Grids.Flat(2, 2);
        terrain.At(1, 0).Height = 1;
        terrain.At(1, 1).Height = 1;

        var grid = TerrainGrid.From(terrain, WaterLevel);

        Assert.Equal(64f, grid.GroundAt(64, 64), 3);
        Assert.Equal(32f, grid.GroundAt(32, 100), 3);
        Assert.Equal(128f, grid.GroundAt(500, 500), 3); // outside reads the edge
    }

    [Fact]
    public void A_point_is_blighted_as_its_nearest_corner_is()
    {
        var terrain = Grids.Flat(3, 3);
        terrain.At(1, 1).IsBlighted = true;

        var grid = TerrainGrid.From(terrain, WaterLevel);

        Assert.True(grid.BlightedAt(128, 128));
        Assert.True(grid.BlightedAt(190, 70));
        Assert.True(grid.BlightedAt(64, 64)); // as near to four corners: the one above to the right counts
        Assert.False(grid.BlightedAt(192, 128)); // here that is the next one
        Assert.False(grid.BlightedAt(128, 192));
        Assert.False(grid.BlightedAt(256, 256));
    }

    [Fact]
    public void Edge_and_boundary_are_the_corners_flags()
    {
        var terrain = Grids.Flat(2, 2);
        terrain.At(0, 0).IsEdgeTile = true;
        terrain.At(1, 1).IsBoundary = true;

        var grid = TerrainGrid.From(terrain, WaterLevel);

        Assert.True(grid.Edge(0, 0));
        Assert.False(grid.Edge(1, 1));
        Assert.True(grid.Boundary(1, 1));
        Assert.False(grid.Boundary(0, 0));
    }
}
