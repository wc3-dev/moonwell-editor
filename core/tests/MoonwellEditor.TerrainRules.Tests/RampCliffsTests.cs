using MoonwellEditor.MapScript;
using War3Net.Build.Environment;

namespace MoonwellEditor.TerrainRules.Tests;

/// <summary>Ramp-flagged corners in the shapes a test map had in the game (3.0.1), and what the game made of each.</summary>
public sealed class RampCliffsTests
{
    // Each shape: rows of corners from the top, a level each, r for a ramp flag; the column and row (from the top) of the
    // top left corner of the tile across the cliff in question; and whether the game made it a ramp.
    [Theory]
    [InlineData("three wide", "4 4r 4r 4r 4/3 3r 3r 3r 3/3 3r 3r 3r 3/3 3 3 3 3", 1, 0, true)]
    [InlineData("one tile wide", "4 4r 4r 4/3 3r 3r 3/3 3r 3r 3/3 3 3 3", 1, 0, true)]
    [InlineData("a plateau no wider than it", "3 4r 4r 3/3 3r 3r 3/3 3r 3r 3/3 3 3 3", 1, 0, true)]
    [InlineData("in a trench", "4 4r 4r 4/4 3r 3r 4/4 3r 3r 4/3 3 3 3", 1, 0, true)]
    [InlineData("part of its foot", "4 4r 4r 4r 4/3 3r 3r 3r 3/3 3r 3 3 3/3 3 3 3 3", 1, 0, true)]
    [InlineData("a pit beside it", "4 4r 4r 4/2 3r 3r 3/3 3r 3r 3/3 3 3 3", 1, 0, true)]
    [InlineData("pits on both sides, three wide", "4 4r 4r 4r 4/2 3r 3r 3r 2/3 3r 3r 3r 3/3 3 3 3 3", 1, 0, true)]
    [InlineData("three wide across a trench one corner wide", "4 4r 4r 4r 4/3 3r 3r 3r 3/4 4r 4r 4r 4/4 4 4 4 4", 1, 0, true)]
    [InlineData("no foot, one tile", "4 4r 4r 4/3 3r 3r 3/3 3 3 3/3 3 3 3", 1, 0, false)]
    [InlineData("no foot, three wide", "4 4r 4r 4r 4/3 3r 3r 3r 3/3 3 3 3 3/3 3 3 3 3", 1, 0, false)]
    [InlineData("between two cliffs", "4 4r 4r 4/3 3r 3r 3/2 2 2 2/2 2 2 2", 1, 0, false)]
    [InlineData("between two cliffs, flagged down both", "4 4r 4r 4/3 3r 3r 3/2 2r 2r 2/2 2 2 2", 1, 0, false)]
    [InlineData("pits on both sides, one tile wide", "4 4r 4r 4/2 3r 3r 2/3 3r 3r 3/3 3 3 3", 1, 0, false)]
    [InlineData("pits on both sides of its foot", "4 4r 4r 4/3 3r 3r 3/2 3r 3r 2/3 3 3 3", 1, 0, false)]
    [InlineData("one tile wide across a trench one corner wide", "4 4r 4r 4/3 3r 3r 3/4 4r 4r 4/4 4 4 4", 1, 0, false)]
    [InlineData("two levels", "5 5r 5r 5/3 3r 3r 3/3 3r 3r 3/3 3 3 3", 1, 0, false)]
    public void A_ramp_needs_its_foot_and_room_beside_it(string shape, string rows, int column, int fromTop, bool ramp)
    {
        foreach (var (terrain, x, y) in Grids.Turned(rows, column, fromTop))
        {
            var cliffs = Cliffs.Of(terrain, new NoGameFiles(), GraphicsMode.Sd).Tiles;

            Assert.True(ramp == new Ramps(terrain).Tile(x, y), shape);
            Assert.True(ramp != cliffs.Covered(x, y), shape);
            Assert.True(ramp || cliffs.Blocks(x, y), shape);
        }
    }

    // As World Editor 3.0.1 has the pathing of these shapes, turned all four ways (2026-12-24).
    [Theory]
    [InlineData("three wide", "4 4r 4r 4r 4/3 3r 3r 3r 3/3 3r 3r 3r 3/3 3 3 3 3", true)]
    [InlineData("one tile wide", "4 4r 4r 4/3 3r 3r 3/3 3r 3r 3/3 3 3 3", true)]
    [InlineData("a plateau no wider than it", "3 4r 4r 3/3 3r 3r 3/3 3r 3r 3/3 3 3 3", true)]
    [InlineData("in a trench", "4 4r 4r 4/4 3r 3r 4/4 3r 3r 4/3 3 3 3", true)]
    [InlineData("three wide across a trench one corner wide", "4 4r 4r 4r 4/3 3r 3r 3r 3/4 4r 4r 4r 4/4 4 4 4 4", true)]
    [InlineData("a pit beside it", "4 4r 4r 4/2 3r 3r 3/3 3r 3r 3/3 3 3 3", false)]
    [InlineData("pits on both sides, three wide", "4 4r 4r 4r 4/2 3r 3r 3r 2/3 3r 3r 3r 3/3 3 3 3 3", false)]
    public void Units_walk_up_a_ramp_between_two_lines_that_climb(string shape, string rows, bool walked)
    {
        foreach (var (terrain, x, y) in Grids.Turned(rows, 1, 0))
        {
            Assert.True(walked != Cliffs.Of(terrain, new NoGameFiles(), GraphicsMode.Sd).Tiles.Blocks(x, y), shape);
        }
    }

    // The corners by column and row from the top. The models are the game's.
    [InstallTheory]
    [InlineData("three wide", "4 4r 4r 4r 4/3 3r 3r 3r 3/3 3r 3r 3r 3/3 3 3 3 3", "")]
    [InlineData("in a trench, where no model is for its sides", "4 4r 4r 4/4 3r 3r 4/4 3r 3r 4/3 3 3 3", "1,0 1,1 1,2 2,0 2,1 2,2")]
    [InlineData("no ramp at all", "4 4 4 2/3 3 3 2/3 3 3 2/2 2 2 2", "")]
    [InlineData("the ground beside its top lies lower than its foot", "4 4r 4r 2/3 3r 3r 3/3 3r 3r 3/3 3 3 3", "2,0 2,1 2,2")]
    [InlineData("part of its foot", "4 4r 4r 4r 4/3 3r 3r 3r 3/3 3r 3r 3 3/3 3 3 3 3", "3,0 3,1")]
    public void A_ramp_is_loose_where_it_has_no_side_to_the_cliff_beside_it(string shape, string rows, string loose)
    {
        var terrain = Grids.Of(rows);

        var found = Cliffs.LooseRamps(terrain, new CliffModels(TestGame.Files, GraphicsMode.Sd));

        var columns = (int)terrain.Width + 1;
        var corners = string.Join(" ", found.Select(index => $"{index % columns},{terrain.Height - (index / columns)}").Order());
        Assert.True(loose == corners, $"{shape}: {corners}");
    }

    [Fact]
    public void Corners_of_a_ramp_that_is_none_take_the_cliffs_ground_and_keep_their_level()
    {
        var terrain = Grids.Of("4 4r 4r 4/3 3r 3r 3/3 3 3 3");
        terrain.CliffTypes.Add(CliffType.I_Snow);

        var cliffs = Cliffs.Of(terrain, new NoGameFiles(), GraphicsMode.Sd).Tiles;
        var grid = TerrainGrid.From(terrain, -89.6f);

        Assert.Equal(0, cliffs.GroundType(1, 1));
        Assert.Equal(0, cliffs.GroundType(2, 2));
        Assert.Equal(128f, grid.Ground(1, 1));
        Assert.Equal(256f, grid.Ground(1, 2));
    }

    [Fact]
    public void A_ramps_middle_keeps_its_own_ground_and_its_edges_take_the_cliffs()
    {
        var terrain = Grids.Of("4 4r 4r 4r 4/3 3r 3r 3r 3/3 3r 3r 3r 3/3 3 3 3 3");
        terrain.CliffTypes.Add(CliffType.I_Snow);

        var cliffs = Cliffs.Of(terrain, new NoGameFiles(), GraphicsMode.Sd).Tiles;

        Assert.Equal([0, 0, null, 0, 0], Enumerable.Range(0, 5).Select(column => cliffs.GroundType(column, 2)));
        Assert.Equal([0, 0, null, 0, 0], Enumerable.Range(0, 5).Select(column => cliffs.GroundType(column, 1)));
    }

    [Fact]
    public void A_ramps_corner_by_a_cliff_that_is_no_side_of_it_keeps_its_own_ground()
    {
        // The ramp climbs west; the plateau's cliff bends away one corner past its top (seen in Warcraft III Credits).
        var terrain = Grids.Of("4 4 4r 3r 3r 3/4 4 4r 3r 3r 3/4 4 4r 3r 3r 3/4 3 4r 3r 3r 3/3 3 3 3 3 3");
        terrain.CliffTypes.Add(CliffType.I_Snow);

        var cliffs = Cliffs.Of(terrain, new NoGameFiles(), GraphicsMode.Sd).Tiles;

        Assert.Null(cliffs.GroundType(2, 2));
        Assert.Equal(0, cliffs.GroundType(1, 2));
        Assert.Equal(0, cliffs.GroundType(2, 1)); // the ramp's side
        Assert.True(cliffs.Ramp(2, 2));
        Assert.False(cliffs.Ramp(1, 1));
    }

    [Fact]
    public void A_ramps_side_without_a_model_is_drawn_as_ground_and_walked_against()
    {
        // In a trench: there is no CliffTrans model beside a wall that runs on.
        var terrain = Grids.Of("4 4r 4r 4/4 3r 3r 4/4 3r 3r 4/3 3 3 3");

        var cliffs = Cliffs.Of(terrain, new NoGameFiles(), GraphicsMode.Sd).Tiles;

        Assert.False(cliffs.Covered(0, 2));
        Assert.True(cliffs.Blocks(0, 2));
        Assert.False(cliffs.Blocks(1, 2)); // the ramp itself
    }

    // World Editor 3.0.1, 2026-12-24: the ramp's last corners stand by a drop, so that the ramp ends a tile before them.
    [Fact]
    public void A_ramps_side_with_all_its_corners_flagged_is_walked_against_for_its_whole_length()
    {
        var terrain = Grids.Of("3 3 3 3 1 1/3r 3r 3r 3r 1 1/2r 2r 2r 2r 1 1/2r 2r 2r 2r 1 1/2 2 2 2 1 1");

        var cliffs = Cliffs.Of(terrain, new NoGameFiles(), GraphicsMode.Sd).Tiles;

        Assert.Equal([false, false, true, true, false], Enumerable.Range(0, 5).Select(column => cliffs.Blocks(column, 1)));
        Assert.Equal([false, false, true, true, false], Enumerable.Range(0, 5).Select(column => cliffs.Blocks(column, 2)));
        Assert.False(cliffs.Covered(2, 2));
    }
}
