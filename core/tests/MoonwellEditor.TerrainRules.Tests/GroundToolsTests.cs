using MoonwellEditor.MapScript;
using War3Net.Build.Environment;

namespace MoonwellEditor.TerrainRules.Tests;

public sealed class GroundToolsTests
{
    private static readonly StrokeStart Start = new(-1, 0, 2, 0);

    // Counted in maps World Editor 3.0.1 saved after a click of each brush, 2026-12-26.
    [Theory]
    [InlineData(BrushShape.Square, 1, 1)]
    [InlineData(BrushShape.Square, 2, 9)]
    [InlineData(BrushShape.Square, 3, 25)]
    [InlineData(BrushShape.Square, 5, 81)]
    [InlineData(BrushShape.WorldEditorCircle, 1, 1)]
    [InlineData(BrushShape.WorldEditorCircle, 2, 5)]
    [InlineData(BrushShape.WorldEditorCircle, 3, 13)]
    [InlineData(BrushShape.WorldEditorCircle, 5, 49)]
    [InlineData(BrushShape.WorldEditorCircle, 8, 149)]
    public void A_brush_covers_World_Editors_corners(BrushShape shape, int size, int corners)
    {
        var terrain = Grids.Flat(21, 21);

        var covered = GroundTools.Covered(terrain, 10.4f * 128f, 9.7f * 128f, new Brush(shape, size, 0)).ToList();

        Assert.Equal(corners, covered.Count);
        var middle = covered.MaxBy(c => c.Weight);
        Assert.Equal((10, 10), (middle.Column, middle.Row));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 9)]
    [InlineData(3, 21)]
    [InlineData(5, 69)]
    [InlineData(8, 177)]
    public void A_round_brush_covers_a_true_circle_and_raises_all_of_it(int size, int corners)
    {
        var terrain = Grids.Flat(21, 21);
        var brush = new Brush(BrushShape.Circle, size, 1);

        var covered = GroundTools.Covered(terrain, 10 * 128f, 10 * 128f, brush).ToList();
        Use(terrain, GroundTool.Raise, 10 * 128f, 10 * 128f, brush, Start);

        Assert.Equal(corners, covered.Count);
        Assert.All(covered, corner => Assert.True(float.Hypot(corner.Column - 10, corner.Row - 10) <= size - 0.5f));
        Assert.Equal(corners, terrain.TerrainTiles.Count(corner => corner.Height > 0));

        // The middle goes as high as with World Editor's brush of that size.
        var other = Grids.Flat(21, 21);
        Use(other, GroundTool.Raise, 10 * 128f, 10 * 128f, brush with { Shape = BrushShape.WorldEditorCircle }, Start);
        Assert.Equal(Steps(other, 10, 10), Steps(terrain, 10, 10));
    }

    [Fact]
    public void A_brush_at_the_edge_covers_only_corners_on_the_map()
    {
        var terrain = Grids.Flat(4, 4);

        Assert.Equal(9, GroundTools.Covered(terrain, 0, 0, new Brush(BrushShape.Square, 3, 0)).Count());
    }

    // The heights are in the terrain file's steps, 512 to a level, from maps World Editor 3.0.1 saved after a click, 2026-12-26: those
    // of the middle row, from the middle out.
    [Theory]
    [InlineData(GroundTool.Raise, 1, new[] { 25, 0 })]
    [InlineData(GroundTool.Raise, 2, new[] { 51, 0 })]
    [InlineData(GroundTool.Raise, 3, new[] { 76, 54, 0 })]
    [InlineData(GroundTool.Raise, 5, new[] { 128, 118, 90, 48, 0 })]
    [InlineData(GroundTool.Raise, 8, new[] { 204, 199, 184, 160, 127, 88, 45, 0 })]
    [InlineData(GroundTool.Lower, 3, new[] { -77, -55, 0 })]
    [InlineData(GroundTool.Lower, 5, new[] { -128, -119, -91, -49, 0 })]
    public void A_raise_and_a_lower_go_as_far_as_World_Editors(GroundTool tool, int size, int[] heights)
    {
        foreach (var shape in new[] { BrushShape.WorldEditorCircle, BrushShape.Square })
        {
            var terrain = Grids.Flat(21, 21);

            Use(terrain, tool, 10 * 128f, 10 * 128f, new Brush(shape, size, 1), Start);

            Assert.Equal(heights.Select(height => (float)height), heights.Select((_, right) => Steps(terrain, 10 + right, 10)));
            Assert.Equal(heights.Select(height => (float)height), heights.Select((_, up) => Steps(terrain, 10, 10 - up)));
        }
    }

    [Fact]
    public void A_raise_rounds_each_time_and_goes_by_the_strength()
    {
        var terrain = Grids.Flat(7, 7);
        var brush = new Brush(BrushShape.WorldEditorCircle, 3, 1);

        Use(terrain, GroundTool.Raise, 3 * 128f, 3 * 128f, brush, Start);
        Use(terrain, GroundTool.Raise, 3 * 128f, 3 * 128f, brush, Start);

        // As World Editor saved two clicks in one place.
        Assert.Equal((152, 108, 68), (Steps(terrain, 3, 3), Steps(terrain, 4, 3), Steps(terrain, 4, 4)));
        Use(terrain, GroundTool.Raise, 3 * 128f, 3 * 128f, brush with { Size = 1, Strength = 2 }, Start);
        Assert.Equal(152 + 51, Steps(terrain, 3, 3));
    }

    // A hill of a size 5 raise with World Editor's smooth, and with its smooth turned round, over the middle (2026-12-26).
    [Theory]
    [InlineData(GroundTool.Smooth, 2, new[] { 125, 115, 90 })]
    [InlineData(GroundTool.Roughen, 3, new[] { 133, 123, 93 })]
    public void Smooth_and_roughen_change_a_hill_as_much_as_World_Editors(GroundTool tool, int size, int[] heights)
    {
        var terrain = Grids.Flat(13, 13);
        Use(terrain, GroundTool.Raise, 6 * 128f, 6 * 128f, new Brush(BrushShape.WorldEditorCircle, 5, 1), Start);

        Use(terrain, tool, 6 * 128f, 6 * 128f, new Brush(BrushShape.WorldEditorCircle, size, 1), Start);

        Assert.Equal(heights.Select(height => (float)height), heights.Select((_, right) => Steps(terrain, 6 + right, 6)));
    }

    [Fact]
    public void Smooth_leaves_level_ground_and_plateau_brings_the_corners_to_its_height()
    {
        var terrain = Grids.Flat(7, 7);
        var brush = new Brush(BrushShape.Square, 3, 1);

        Use(terrain, GroundTool.Plateau, 3 * 128f, 3 * 128f, brush, Start with { Plateau = 2.125f });
        Use(terrain, GroundTool.Smooth, 3 * 128f, 3 * 128f, brush with { Size = 1 }, Start);

        Assert.Equal((2.125f, 2.125f, 2.125f), (terrain.At(1, 1).Height, terrain.At(5, 5).Height, terrain.At(3, 3).Height));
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

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void The_water_of_a_lake_is_level_as_far_as_its_shore(int level)
    {
        var terrain = Grids.Flat(13, 13);
        terrain.TerrainTiles.ForEach(corner => corner.CliffLevel = level);

        Use(terrain, GroundTool.ShallowWater, 6 * 128f, 6 * 128f, new Brush(BrushShape.Square, 3, 1), new StrokeStart(-1, 0, level, 0));

        var grid = TerrainGrid.From(terrain, -89.6f);
        Assert.Equal(grid.Surface(6, 6)!.Value, grid.Surface(3, 6)!.Value, 2); // the middle, and the dry corner beside the lake
        Assert.Equal(0, terrain.At(2, 6).WaterHeight); // no water is drawn there
    }

    [Theory]
    [InlineData(GroundTool.ShallowWater, 0, true)]
    [InlineData(GroundTool.ShallowWater, 1, false)]
    [InlineData(GroundTool.DeepWater, 1, true)]
    [InlineData(GroundTool.DeepWater, 2, false)]
    [InlineData(GroundTool.CliffDownTwo, 0, false)]
    public void Land_with_no_level_for_the_water_below_it_is_too_low(GroundTool tool, int level, bool tooLow)
    {
        Assert.Equal(tooLow, GroundTools.IsTooLow(tool, new StrokeStart(-1, 0, level, 0)));
        Assert.False(GroundTools.IsTooLow(tool, new StrokeStart(-1, 0, level, 0, Water: 0))); // it goes on in water that is there
    }

    // A lake in land of level 3 beside a plateau of level 4, whose water stands against the cliff.
    [Fact]
    public void In_water_a_stroke_goes_by_the_land_that_the_water_was_made_in()
    {
        var terrain = Grids.Flat(13, 13);
        foreach (var index in Enumerable.Range(0, 13 * 13))
        {
            terrain.TerrainTiles[index].CliffLevel = index % 13 > 6 ? 4 : 3;
            terrain.TerrainTiles[index].Height = 0.25f;
        }

        Use(terrain, GroundTool.ShallowWater, 4 * 128f, 6 * 128f, new Brush(BrushShape.Square, 3, 1), new StrokeStart(-1, 0.25f, 3, 0));
        terrain.At(6, 6).Height = -0.9f;

        var start = GroundTools.StartAt(terrain, TerrainGrid.From(terrain, -89.6f), (6 * 13) + 6);

        Assert.Equal((3, 1.25f), (start.Level, start.Water));
        Assert.Null(GroundTools.StartAt(terrain, TerrainGrid.From(terrain, -89.6f), (6 * 13) + 7).Water);
    }

    [Fact]
    public void In_a_map_of_water_alone_a_stroke_goes_by_the_waters_height()
    {
        // As a new map of level 3 with shallow water, and uneven ground.
        var terrain = Grids.Flat(5, 5);
        terrain.TerrainTiles.ForEach(corner => (corner.CliffLevel, corner.IsWater, corner.WaterHeight, corner.Height) = (3, true, 2, 0.1f));
        terrain.At(2, 2).Height = -0.7f;

        var start = GroundTools.StartAt(terrain, TerrainGrid.From(terrain, -89.6f), 12);

        Assert.Equal((4, 2f), (start.Level, start.Water));
    }

    [Theory]
    [InlineData(2, 0)] // flat ground, where no ramp can be
    [InlineData(3, 3)] // the edge of a cliff
    public void The_ramp_tool_paints_only_where_it_makes_a_ramp(int level, int corners)
    {
        var terrain = Grids.Flat(21, 21);
        foreach (var index in Enumerable.Range(0, 21 * 21).Where(index => index / 21 > 10))
        {
            terrain.TerrainTiles[index].CliffLevel = level;
        }

        Use(terrain, GroundTool.Ramp, 10.4f * 128f, 10.4f * 128f, new Brush(BrushShape.Circle, 3, 1), Start with { Texture = 1 });

        Assert.Equal(corners, terrain.TerrainTiles.Count(corner => corner.Texture == 1));
        Assert.All(terrain.TerrainTiles, corner => Assert.Equal(corner.IsRamp, corner.Texture == 1));
    }

    // Cliffs World Editor 3.0.1 had a click of its ramp tool on, 2026-12-26: a level a corner, then R where the ramp is. The mouse is
    // so many columns and rows from the lower left corner.
    [Theory]
    [InlineData("an edge", 2.2f, 1.5f, "3.3.3.3.3. 3.3.3.3.3. 3.3.3R3.3. 2.2.2R2.2. 2.2.2R2.2.")]
    [InlineData("an edge, by the next column", 2.8f, 1.99f, "3.3.3.3.3. 3.3.3.3.3. 3.3.3.3R3. 2.2.2.2R2. 2.2.2.2R2.")]
    [InlineData("behind an edge", 2.2f, 2.3f, "3.3.3.3.3. 3.3.3.3.3. 3.3.3.3.3. 2.2.2.2.2. 2.2.2.2.2.")]
    [InlineData("a corner", 2.25f, 2.25f, "2.2.2R2R2R 2.2.2R2R2R 3.3.3R2R2R 3.3.3.2.2. 3.3.3.2.2.")]
    [InlineData("a corner, out along its side", 2.7f, 2.25f, "2.2.2.2.2. 2.2.2.2.2. 3.3.3R2R2R 3.3.3.2.2. 3.3.3.2.2.")]
    [InlineData("a corner, up along its side", 2.25f, 2.7f, "2.2.2R2.2. 2.2.2R2.2. 3.3.3R2.2. 3.3.3.2.2. 3.3.3.2.2.")]
    [InlineData("a corner, far out", 2.7f, 2.7f, "2.2.2.2.2. 2.2.2.2.2. 3.3.3.2.2. 3.3.3.2.2. 3.3.3.2.2.")]
    [InlineData("an inner corner", 2.02f, 2.78f, "2.2R2R2R2. 2.2R2R3R3. 3.3R3R3R3. 3.3.3.3.3. 3.3.3.2.2.")]
    [InlineData("an inner corner, along its side", 2.72f, 2.85f, "2.2.2.2.2. 2.2.2.3.3. 3.3.3.3.3. 3.3.3.3.3. 3.3.3.2.2.")]
    [InlineData("a cliff of one corner", 1.6f, 2.09f, "2.2.2.2.2. 2.2.2.2.2. 2.3R2R2R2. 2.2.2.2.2. 2.2.2.2.2.")]
    [InlineData("a cliff of two levels", 2.65f, 2f, "2.2.2.2.2. 4.4.4.2.2. 4.4.4.2.2. 4.4.4.2.2. 2.2.2.2.2.")]
    [InlineData("another cliff past the slope", 2.7f, 2.09f, "2.2.2.2.2. 3.3.3.2.3. 3.3.3R2R3R 3.3.3.2.3. 2.2.2.2.2.")]
    [InlineData("a lower level past the slope", 2.63f, 2.15f, "2.2.2.2.2. 3.3.3.2.1. 3.3.3.2.1. 3.3.3.2.1. 2.2.2.2.2.")]
    [InlineData("a corner of a slanted cliff", 2.23f, 1.76f, "3.3.3.3.3. 3.3.3.3.2. 3.3.3.2.2. 3.3.2.2.2. 2.2.2.2.2.")]
    public void A_ramp_is_where_World_Editor_makes_it(string where, float across, float up, string cliff)
    {
        var rows = cliff.Split(' ');
        var terrain = Grids.Flat(5, 5);
        for (var at = 0; at < 25; at++)
        {
            terrain.At(at % 5, 4 - (at / 5)).CliffLevel = rows[at / 5][at % 5 * 2] - '0';
        }

        // The brush's size and shape make no difference to it.
        foreach (var brush in new Brush[] { new(BrushShape.WorldEditorCircle, 1, 1), new(BrushShape.Square, 3, 1), new(BrushShape.WorldEditorCircle, 8, 1) })
        {
            terrain.TerrainTiles.ForEach(corner => corner.IsRamp = false);

            Use(terrain, GroundTool.Ramp, across * 128f, up * 128f, brush, Start);

            var made = string.Join(' ', Enumerable.Range(0, 5).Select(row => string.Concat(Enumerable.Range(0, 5)
                .Select(column => terrain.At(column, 4 - row)).Select(corner => $"{corner.CliffLevel}{(corner.IsRamp ? 'R' : '.')}"))));
            Assert.True(cliff == made, $"{where}: {made}");
        }
    }

    [Fact]
    public void Ramps_along_a_slanted_cliff_flag_World_Editors_corners()
    {
        // World Editor's ramps along a cliff whose edge runs corner to corner (seen there, 2026-11-07), from column 19, row 39 at the
        // top left: a level, then R where it flagged a ramp.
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

        // By its inner corners, a little toward the cliff from each.
        var brush = new Brush(BrushShape.WorldEditorCircle, 1, 1);
        foreach (var (cell, line) in new[] { (8, 13), (9, 12), (10, 11), (11, 10) })
        {
            Use(terrain, GroundTool.Ramp, (19 + cell - 0.2f) * 128f, (39 - line + 0.2f) * 128f, brush, Start);
        }

        string Marked() => string.Join(Environment.NewLine, map.Select((row, line) => string.Concat(Enumerable.Range(0, 15)
            .Select(cell => $"{row[cell * 2]}{(terrain.At(19 + cell, 39 - line).IsRamp ? 'R' : '.')}"))));
        Assert.Equal(string.Join(Environment.NewLine, map), Marked());

        // An outer corner between two of those has a ramp then, as World Editor's (2026-12-26), and one with a cliff beside it none.
        Use(terrain, GroundTool.Ramp, (19 + 9 + 0.2f) * 128f, (39 - 11 - 0.2f) * 128f, brush, Start);
        Assert.True(terrain.At(19 + 11, 39 - 13).IsRamp);
        var before = Marked();
        Use(terrain, GroundTool.Ramp, (19 + 12 + 0.2f) * 128f, (39 - 8 - 0.2f) * 128f, brush, Start);
        Use(terrain, GroundTool.Ramp, (19 + 7 + 0.2f) * 128f, (39 - 13 - 0.2f) * 128f, brush, Start);
        Assert.NotEqual(before, Marked());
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
    public void Blight_has_rough_dirt_under_it_and_here_and_there_two_corners_off()
    {
        var terrain = Grids.Flat(81, 81);
        var brush = new Brush(BrushShape.WorldEditorCircle, 1, 1);
        for (var at = 0; at < 100; at++)
        {
            Use(terrain, GroundTool.Blight, (4 + (at % 10 * 8)) * 128f, (4 + (at / 10 * 8)) * 128f, brush, Start with { BlightTile = 1 });
        }

        Assert.Equal((100, 100), (terrain.TerrainTiles.Count(corner => corner.IsBlighted), terrain.TerrainTiles.Count(corner => corner is { IsBlighted: true, Texture: 1 })));
        for (var at = 0; at < terrain.TerrainTiles.Count; at++)
        {
            var (column, row) = ((at % 81) - 4, (at / 81) - 4);
            var off = Math.Max(Math.Abs(column - (8 * (int)Math.Round(column / 8.0))), Math.Abs(row - (8 * (int)Math.Round(row / 8.0))));
            Assert.True(terrain.TerrainTiles[at].Texture == 0 || off is 0 or 2, $"{column}, {row}");
        }

        // World Editor's had it on 18 of 64 around single corners, and on 33 of 64 that three to five corners reach.
        Assert.InRange(terrain.TerrainTiles.Count(corner => corner is { IsBlighted: false, Texture: 1 }) / 1600.0, 0.15, 0.25);
    }

    [Fact]
    public void Noise_moves_every_corner_up_to_World_Editors_64_units()
    {
        var terrain = Grids.Flat(21, 21);

        Use(terrain, GroundTool.Noise, 10 * 128f, 10 * 128f, new Brush(BrushShape.Square, 8, 1), Start);

        var steps = Enumerable.Range(3 * 21, 15 * 21).Where(at => at % 21 is >= 3 and < 18).Select(at => Steps(terrain, at % 21, at / 21)).ToList();
        Assert.All(steps, step => Assert.Contains(step, Enumerable.Range(-10, 21).Select(lifts => (float)Math.Floor(lifts * 25.6))));
        Assert.InRange(steps.Distinct().Count(), 15, 21);
        Assert.True(steps.Max() > 150 && steps.Min() < -150);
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

    // A corner's height in the terrain file's steps, 512 to a level.
    private static float Steps(MapEnvironment terrain, int column, int row) => terrain.At(column, row).Height * 512;

    private static void Use(
        MapEnvironment terrain, GroundTool tool, float x, float y, Brush brush, StrokeStart start, List<int>? changed = null) =>
        GroundTools.Use(terrain, tool, x, y, brush, start, index =>
        {
            changed?.Add(index);
            return terrain.TerrainTiles[index];
        });
}
