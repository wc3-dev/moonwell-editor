using MoonwellEditor.MapScript;
using War3Net.Build.Environment;

namespace MoonwellEditor.TerrainRules.Tests;

public sealed class GroundToolsTests
{
    // World Editor's size n covers 2n - 1 corners across, around the corner nearest the mouse (seen there on Lost Temple,
    // 2026-11-07: a size 2 paint gave 3 by 3 corners, size 3 and 5 cliffs 5 by 5 and 9 by 9).
    [Theory]
    [InlineData(BrushShape.Square, 1, 1)]
    [InlineData(BrushShape.Square, 2, 9)]
    [InlineData(BrushShape.Square, 3, 25)]
    [InlineData(BrushShape.Square, 5, 81)]
    [InlineData(BrushShape.Circle, 3, 21)]
    public void A_brush_covers_World_Editors_corners(BrushShape shape, int size, int corners)
    {
        var terrain = Grids.Flat(21, 21);

        var covered = GroundTools.Covered(terrain, 10.4f * 128f, 9.7f * 128f, new Brush(shape, size, 0)).ToList();

        Assert.Equal(corners, covered.Count);
        var middle = covered.MaxBy(c => c.Weight);
        Assert.Equal((10, 10), (middle.Column, middle.Row));
    }

    [Fact]
    public void A_brush_at_the_edge_covers_only_corners_on_the_map()
    {
        var terrain = Grids.Flat(4, 4);

        Assert.Equal(9, GroundTools.Covered(terrain, 0, 0, new Brush(BrushShape.Square, 3, 0)).Count());
    }

    [Fact]
    public void Raise_lifts_the_middle_most_and_lower_takes_it_back()
    {
        var terrain = Grids.Flat(7, 7);
        var brush = new Brush(BrushShape.Circle, 2, 64);
        var changed = new List<int>();

        Use(terrain, GroundTool.Raise, 3 * 128f, 3 * 128f, brush, new StrokeStart(-1, 0, 2, 0), changed);

        Assert.Equal(0.5f, terrain.At(3, 3).Height);
        Assert.InRange(terrain.At(4, 3).Height, 0.01f, 0.49f);
        Assert.Equal(9, changed.Count);
        Use(terrain, GroundTool.Lower, 3 * 128f, 3 * 128f, brush, new StrokeStart(-1, 0, 2, 0));
        Assert.Equal(0f, terrain.At(3, 3).Height, 3);
    }

    [Fact]
    public void Plateau_brings_the_corners_to_its_height_and_smooth_evens_a_bump()
    {
        var terrain = Grids.Flat(7, 7);
        var brush = new Brush(BrushShape.Square, 1, 0);

        Use(terrain, GroundTool.Plateau, 3 * 128f, 3 * 128f, brush, new StrokeStart(-1, 2f, 2, 0));
        Assert.Equal(2f, terrain.At(3, 3).Height);

        Use(terrain, GroundTool.Smooth, 3 * 128f, 3 * 128f, brush, new StrokeStart(-1, 0, 2, 0));
        Assert.InRange(terrain.At(3, 3).Height, 0.1f, 1.9f);
    }

    [Fact]
    public void Paint_gives_the_tile_and_passes_only_corners_that_change()
    {
        var terrain = Grids.Flat(5, 5);
        terrain.At(2, 2).Texture = 1;
        var changed = new List<int>();

        var brush = new Brush(BrushShape.Square, 2, 0);
        Use(terrain, GroundTool.Paint, 2 * 128f, 2 * 128f, brush, new StrokeStart(1, 0, 2, 0), changed);

        Assert.Equal(8, changed.Count);
        Assert.Equal(1, terrain.At(1, 1).Texture);
        Assert.Equal(0, terrain.At(0, 0).Texture);
    }

    [Fact]
    public void Cliff_up_lifts_the_brush_a_level_and_the_corners_around_follow_within_two()
    {
        var terrain = Grids.Flat(9, 9);
        var start = new StrokeStart(-1, 0, 2, 0);
        var brush = new Brush(BrushShape.Square, 1, 0);

        Use(terrain, GroundTool.CliffUp, 4 * 128f, 4 * 128f, brush, start);
        Assert.Equal(3, terrain.At(4, 4).CliffLevel);
        Assert.Equal(2, terrain.At(5, 4).CliffLevel);

        // From level 6 the middle goes to 7; the ring around it comes up to 5, the next ring to 3.
        Use(terrain, GroundTool.CliffUp, 4 * 128f, 4 * 128f, brush, start with { Level = 6 });
        Assert.Equal(7, terrain.At(4, 4).CliffLevel);
        Assert.Equal(5, terrain.At(5, 5).CliffLevel);
        Assert.Equal(3, terrain.At(6, 4).CliffLevel);
        Assert.Equal(2, terrain.At(7, 4).CliffLevel);
    }

    // The highest ground there is, over two cliff levels, and the lowest one, a level down.
    [Theory]
    [InlineData(15.5f, 4)]
    [InlineData(-16f, 1)]
    public void Water_on_the_highest_and_the_lowest_ground_is_as_near_to_it_as_can_be(float height, int level)
    {
        var terrain = Grids.Flat(5, 5);
        terrain.At(2, 2).Height = height;
        terrain.At(2, 2).CliffLevel = level;

        Use(terrain, GroundTool.ShallowWater, 2 * 128f, 2 * 128f, new Brush(BrushShape.Square, 1, 0), new StrokeStart(-1, height, level, 0));

        var corner = terrain.At(2, 2);
        Assert.InRange(corner.WaterHeight - (corner.Height + corner.CliffLevel - 2), -2f, 2f);
    }

    [Fact]
    public void Water_lowers_the_corners_below_the_land_and_floods_them_as_deep_as_World_Editors()
    {
        // Land on a hill half a level up, where the stroke begins.
        var terrain = Grids.Flat(5, 5);
        terrain.At(2, 2).Height = 0.5f;
        var start = new StrokeStart(-1, 0.5f, 2, 0);

        var brush = new Brush(BrushShape.Square, 1, 0);
        Use(terrain, GroundTool.DeepWater, 2 * 128f, 2 * 128f, brush, start);

        var corner = terrain.At(2, 2);
        Assert.Equal((0, true, 0.5f, 0.5f), (corner.CliffLevel, corner.IsWater, corner.WaterHeight, corner.Height));
        var grid = TerrainGrid.From(terrain, -89.6f);
        Assert.Equal(166.4f, grid.Water(2, 2)!.Value - grid.Ground(2, 2), 2);
    }

    [Fact]
    public void Ramp_flags_only_World_Editors_three_corners_across_a_cliff_and_leaves_their_levels()
    {
        // A cliff a level up east of column 5, as World Editor's sample had; its size 3 ramp across the edge flagged the
        // top corner and the two below it, not the plateau behind or the ground further out.
        var terrain = Grids.Flat(11, 11);
        for (var row = 0; row <= 10; row++)
        {
            for (var column = 0; column <= 5; column++)
            {
                terrain.At(column, row).CliffLevel = 3;
            }
        }

        var brush = new Brush(BrushShape.Square, 3, 0);
        Use(terrain, GroundTool.Ramp, 6 * 128f, 5 * 128f, brush, new StrokeStart(-1, 0, 2, 0));

        var flagged = Enumerable.Range(4, 5).Where(column => terrain.At(column, 5).IsRamp).ToList();
        Assert.Equal([5, 6, 7], flagged);
        Assert.Equal((3, 2), (terrain.At(5, 5).CliffLevel, terrain.At(6, 5).CliffLevel));
    }

    [Fact]
    public void Ramp_on_flat_ground_flags_nothing()
    {
        var terrain = Grids.Flat(5, 5);
        var changed = new List<int>();

        var brush = new Brush(BrushShape.Square, 3, 0);
        Use(terrain, GroundTool.Ramp, 2 * 128f, 2 * 128f, brush, new StrokeStart(-1, 0, 2, 0), changed);

        Assert.Empty(changed);
    }

    [Fact]
    public void Ramp_across_a_slanted_cliff_flags_World_Editors_corners()
    {
        // World Editor's size 3 ramp across a cliff whose edge runs corner to corner (seen there, 2026-11-07), from column 19,
        // row 39 at the top left: a level, then R where World Editor flagged a ramp. The ramp covers 5 by 5 tiles.
        string[] map =
        [
            "2.2.2.2.2.2.2.2.2.2.2.2.2.2.2.",
            "2.2.2.2.2.2.2.2.2.2.2.2.2.2.2.",
            "2.2.2.2.2.2.2.2.3.3.3.3.3.2.2.",
            "2.2.2.2.2.2.2.2.3.3.3.3.3.2.2.",
            "2.2.2.2.2.2.2.3.3.3.3.3.3.2.2.",
            "2.2.2.2.2.2.3.3.3.3.3.3.3.2.2.",
            "2.2.2.2.2.3.3.3.3.3.3.3.3.2.2.",
            "2.2.2.2.3.3.3.3.3.3.3.3.3.2.2.",
            "2.2.2.3.3.3.3.3.3.3.3.3.3.2.2.",
            "2.2.3.3.3.3.3.3.3.3.3R3R2R2.2.",
            "2.2.3.3.3.3.3.3.3.3R3R2R2R2.2.",
            "2.2.3.3.3.3.3.3.3R3R2R2R2R2.2.",
            "2.2.3.3.3.3.3.3R3R2R2R2R2.2.2.",
            "2.2.3.3.3.3.3.3R2R2R2R2.2.2.2.",
            "2.2.3.3.3.3.3.2R2R2R2.2.2.2.2.",
            "2.2.2.2.2.2.2.2.2.2.2.2.2.2.2.",
            "2.2.2.2.2.2.2.2.2.2.2.2.2.2.2.",
        ];
        var terrain = Grids.Flat(40, 40);
        for (var line = 0; line < map.Length; line++)
        {
            for (var cell = 0; cell < 15; cell++)
            {
                terrain.At(19 + cell, 39 - line).CliffLevel = map[line][cell * 2] - '0';
            }
        }

        var brush = new Brush(BrushShape.Square, 3, 0);
        Use(terrain, GroundTool.Ramp, 28.5f * 128f, 27.5f * 128f, brush, new StrokeStart(-1, 0, 2, 0));

        char Mark(int cell, int line) => terrain.At(19 + cell, 39 - line).IsRamp ? 'R' : '.';
        var flagged = string.Join(Environment.NewLine, map.Select((row, line) => string.Concat(
            Enumerable.Range(0, 15).Select(cell => $"{row[cell * 2]}{Mark(cell, line)}"))));
        Assert.Equal(string.Join(Environment.NewLine, map), flagged);
    }

    [Fact]
    public void Blight_and_boundary_mark_corners_and_a_paint_takes_the_blight_off()
    {
        var terrain = Grids.Flat(7, 7);
        var brush = new Brush(BrushShape.Square, 2, 0);
        var start = new StrokeStart(-1, 0, 2, 0);
        void On(GroundTool tool, StrokeStart with) => Use(terrain, tool, 3 * 128f, 3 * 128f, brush, with);

        On(GroundTool.Blight, start);
        On(GroundTool.Boundary, start);
        Assert.Equal(9, terrain.TerrainTiles.Count(corner => corner.IsBlighted && corner.IsBoundary));

        On(GroundTool.Paint, start with { Texture = 0 });
        Assert.DoesNotContain(terrain.TerrainTiles, corner => corner.IsBlighted);
        On(GroundTool.BoundaryRemove, start);
        Assert.DoesNotContain(terrain.TerrainTiles, corner => corner.IsBoundary);
        On(GroundTool.Blight, start);
        On(GroundTool.BlightRemove, start);
        Assert.DoesNotContain(terrain.TerrainTiles, corner => corner.IsBlighted);
    }

    [Fact]
    public void Noise_moves_each_corner_within_the_strength_and_roughen_undoes_what_smooth_would_do()
    {
        var terrain = Grids.Flat(9, 9);
        var brush = new Brush(BrushShape.Square, 3, 64);
        var start = new StrokeStart(-1, 0, 2, 0);

        Use(terrain, GroundTool.Noise, 4 * 128f, 4 * 128f, brush, start);
        Assert.All(terrain.TerrainTiles, corner => Assert.InRange(corner.Height, -0.5f, 0.5f));
        Assert.True(terrain.TerrainTiles.Select(corner => corner.Height).Distinct().Count() > 10);

        var bump = Grids.Flat(7, 7);
        bump.At(3, 3).Height = 1;
        Use(bump, GroundTool.Roughen, 3 * 128f, 3 * 128f, new Brush(BrushShape.Square, 1, 0), start);
        Assert.InRange(bump.At(3, 3).Height, 1.01f, 1.1f);
    }

    [Fact]
    public void Two_cliff_levels_at_once_take_the_tile_too_and_can_keep_the_water()
    {
        var terrain = Grids.Flat(11, 11);
        terrain.At(5, 5).IsWater = true;
        var brush = new Brush(BrushShape.Square, 1, 0);
        var start = new StrokeStart(3, 0, 2, 0, KeepWater: true);

        Use(terrain, GroundTool.CliffUpTwo, 5 * 128f, 5 * 128f, brush, start);
        Assert.Equal((4, true, 3), (terrain.At(5, 5).CliffLevel, terrain.At(5, 5).IsWater, terrain.At(5, 5).Texture));
        Use(terrain, GroundTool.CliffDownTwo, 5 * 128f, 5 * 128f, brush, start with { KeepWater = false });
        Assert.Equal((0, false), (terrain.At(5, 5).CliffLevel, terrain.At(5, 5).IsWater));
    }

    [Fact]
    public void Painted_corners_vary_as_often_as_World_Editors_and_keep_their_cliffs_variation()
    {
        var picked = Enumerable.Range(0, 20000).Select(_ => GroundTools.AnyVariation()).GroupBy(each => each)
            .ToDictionary(group => group.Key, group => group.Count());

        Assert.Equal(18, picked.Count);
        Assert.True(picked[0] > picked[1] && picked[1] > picked[3]);
        var corner = new TerrainTile { CliffVariation = 0x0E, Variation = 5 };
        GroundTools.Vary(corner, 17);
        var raw = (corner.CliffVariation << 4) | corner.Variation;
        Assert.Equal((7, 17), (raw >> 5, raw & 0x1F));
    }

    private static void Use(
        MapEnvironment terrain, GroundTool tool, float x, float y, Brush brush, StrokeStart start, List<int>? changed = null) =>
        GroundTools.Use(terrain, tool, x, y, brush, start, index =>
        {
            changed?.Add(index);
            return terrain.TerrainTiles[index];
        });
}
