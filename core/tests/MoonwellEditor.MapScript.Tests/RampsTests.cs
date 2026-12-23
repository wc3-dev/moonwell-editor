namespace MoonwellEditor.MapScript.Tests;

/// <summary>Ramp-flagged corners in the shapes a test map had in the game (3.0.1), and what the game made of each.</summary>
public sealed class RampsTests
{
    // What the game's GetLocationZ gave for such corners: how far the one marked by the column and row (from the top) is
    // above its cliff level.
    [Theory]
    [InlineData("a straight ramp's low corner", "4 4r 4r 4/3 3r 3r 3/3 3r 3r 3/3 3 3 3", 1, 1, 64)]
    [InlineData("its high corner", "4 4r 4r 4/3 3r 3r 3/3 3r 3r 3/3 3 3 3", 1, 0, 0)]
    [InlineData("its foot", "4 4r 4r 4/3 3r 3r 3/3 3r 3r 3/3 3 3 3", 1, 2, 0)]
    [InlineData("a flagged corner with no foot", "4 4r 4r 4/3 3r 3r 3/3 3 3 3/3 3 3 3", 1, 1, 0)]
    [InlineData("two climbing from it, one beside each", "4r 4r 4r 4r/3r 3r 3r 4r/3r 3r 3r 4r/3 3 3r 4r", 2, 1, 96)]
    [InlineData("the high corner only diagonal", "3r 3r 4r/3r 3r 4r/3r 3r 3r/3r 3r 3r", 1, 2, 32)]
    [InlineData("a step of a slanted ramp", "3 3 3r 3r/3r 3r 3r 4r/3r 4r 4r 4r/4r 4r 4 4", 2, 1, 0)]
    [InlineData("the middle of a trench one corner wide", "4 4r 4r 4r 4/3 3r 3r 3r 3/4 4r 4r 4r 4/4 4 4 4 4", 2, 1, 0)]
    public void A_ramp_raises_its_low_corners_half_a_level(string shape, string rows, int column, int fromTop, float raised)
    {
        foreach (var (terrain, x, y) in Grids.Turned(rows, column, fromTop, corner: true))
        {
            var level = (terrain.At(x, y).CliffLevel - 2) * 128f;

            Assert.True(raised == TerrainGrid.From(terrain, -89.6f).Ground(x, y) - level, shape);
        }
    }
}
