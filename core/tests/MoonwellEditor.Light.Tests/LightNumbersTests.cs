namespace MoonwellEditor.Light.Tests;

public sealed class LightNumbersTests
{
    [Theory]
    [InlineData(0f, 0f)] // straight up
    [InlineData(-0.4f, -0.3f)] // the south-west
    [InlineData(0f, 1f)] // the horizon in the north, but for a hair
    public void A_direction_is_where_the_lamp_stands_seen_from_above(float east, float north)
    {
        var turn = LightNumbers.Kept(LightQuality.Direction, [east, north], [0, 0, 0, 1])!;

        var toward = DayLights.TowardOf(turn);
        Assert.Equal(Math.Sign(east), Math.Sign(MathF.Round(toward[0], 4)));
        Assert.Equal(Math.Sign(north), Math.Sign(MathF.Round(toward[1], 4)));
        Assert.Equal(east * east + north * north < 1 ? 1 : 0, Math.Sign(MathF.Round(toward[2], 3)));
        var shown = LightNumbers.Shown(LightQuality.Direction, turn);
        Assert.Equal(east, shown[0], 0.0001f);
        Assert.Equal(north, shown[1], 0.0002f);
    }

    [Fact]
    public void World_Editors_own_directions_are_at_the_same_place()
    {
        // The first turn of Definitive Edition's light, which World Editor shows at (-0.206, 0.265), its down being our south.
        var shown = LightNumbers.Shown(LightQuality.Direction, [0.264935f, -0.206061f, 0, 0.941992f]);

        Assert.Equal(-0.206061f / 0.941992f, shown[0], 0.0001f);
        Assert.Equal(-0.264935f / 0.941992f, shown[1], 0.0001f);
    }

    [Fact]
    public void Of_the_two_turns_for_a_direction_the_nearer_one_is_taken()
    {
        var one = LightNumbers.Kept(LightQuality.Direction, [0.2f, 0.1f], [0, 0, 0, 1])!;
        var other = LightNumbers.Kept(LightQuality.Direction, [0.2f, 0.1f], [0, 0, 0, -1])!;

        Assert.Equal(one.Select(number => -number), other);
        Assert.Equal(LightNumbers.Shown(LightQuality.Direction, one), LightNumbers.Shown(LightQuality.Direction, other));
    }

    [Fact]
    public void Values_are_kept_to_what_they_can_be()
    {
        Assert.Equal([0.5f, 1f, 0f], LightNumbers.Kept(LightQuality.Color, [-1f, 3f, 0.5f], [0, 0, 0])!);
        Assert.Equal([LightRules.MostIntensity], LightNumbers.Kept(LightQuality.Intensity, [12f], [0])!);
        Assert.Equal([0f], LightNumbers.Kept(LightQuality.AmbientIntensity, [-0.5f], [0])!);
        Assert.Equal(0f, DayLights.TowardOf(LightNumbers.Kept(LightQuality.Direction, [3f, 4f], [0, 0, 0, 1]))[2], 0.0001f);
        Assert.Null(LightNumbers.Kept(LightQuality.Color, [1f], [0, 0, 0]));
    }
}
