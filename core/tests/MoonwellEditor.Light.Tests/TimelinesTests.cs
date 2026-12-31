namespace MoonwellEditor.Light.Tests;

public sealed class TimelinesTests
{
    private static readonly float[] Red = [0, 0, 1];

    private static float[] Quarters => [.. Enumerable.Range(0, 97).Select(quarter => quarter / 4f)];

    [Theory]
    [InlineData("we-lights/classic.mdl")]
    [InlineData("we-lights/079d2a69-355a-4d2d-ba0a-fe2ce2e17f10.mdl")]
    public void A_new_point_is_on_the_line_and_leaves_it_as_it_was(string light)
    {
        var (model, color) = Color(light);
        var before = Line(model, color);

        var at = Timelines.Add(model, color, 19.3f, [1, 1, 1]);

        Assert.Equal(19.3f, HourOf(model, color, at), 0.001f);
        Near(before, Line(model, color));
        Assert.True(Timelines.IsStraight(color.Track!));
        Assert.Equal(at, Timelines.Add(model, color, 19.3f, [1, 1, 1]));
    }

    [Theory]
    [InlineData(LightInterpolation.Hermite)]
    [InlineData(LightInterpolation.Bezier)]
    public void A_curve_stays_the_same_when_a_point_is_added(LightInterpolation interpolation)
    {
        var (model, color) = Color("we-lights/classic.mdl");
        var (start, end) = (model.Sequences[0].Start, model.Sequences[0].End);
        color.SetTrack(new LightTrack(interpolation, null,
        [
            new LightKey(start, [0, 0.2f, 1], [0, 0, 0], [0.9f, 0.1f, 0.3f]),
            new LightKey(end, [1, 0.5f, 0], [0.2f, 0.8f, 0.6f], [0, 0, 0]),
        ]));
        var before = Line(model, color);
        Assert.False(Timelines.IsStraight(color.Track!));

        Timelines.Add(model, color, 7, [1, 1, 1]);
        Timelines.Add(model, color, 16, [1, 1, 1]);

        Near(before, Line(model, color));
    }

    [Theory]
    [InlineData(LightInterpolation.Hermite)]
    [InlineData(LightInterpolation.Bezier)]
    public void A_turn_without_tangents_does_not_pull_at_the_line(LightInterpolation interpolation)
    {
        var turn = new[] { 0.6f, 0, 0, 0.8f };

        // World Editor gives a point that it makes tangents of nothing. The one beside it can have some.
        LightKey With(int time) => new(time, turn, turn, turn);
        LightKey Without(int time) => new(time, turn, new float[4], new float[4]);

        Near([turn], [LightDay.At(new LightTrack(interpolation, null, [With(0), Without(100)]), 50, true)]);
        Near([turn], [LightDay.At(new LightTrack(interpolation, null, [Without(0), With(100)]), 50, true)]);
    }

    [Fact]
    public void A_curved_way_of_the_sun_stays_the_same_when_a_point_is_added()
    {
        var model = LightDay.Read(Fixtures.Bytes("we-lights/classic.mdl"))!;
        var turn = model.Lights[0].Rotation;

        // East, north, west, south and back, with the tangents that make the way smooth.
        float[][] ways = [[0, 0.6247f, 0, 0.7809f], [-0.2873f, 0, 0, 0.9578f], [0, -0.6247f, 0, 0.7809f], [0.2873f, 0, 0, 0.9578f]];
        float[][] tangents = [[0, 0.8425f, 0, 0.5387f], [-0.4024f, 0, 0, 0.9155f], [0, -0.8425f, 0, 0.5387f], [0.4024f, 0, 0, 0.9155f]];
        turn.SetTrack(new LightTrack(LightInterpolation.Hermite, null,
            [.. Enumerable.Range(0, 5).Select(at => new LightKey(333 + (at * 15000), ways[at % 4], tangents[at % 4], tangents[at % 4]))]));
        double[] Heights() =>
            [.. Quarters.Select(hour => Math.Asin(DayLights.TowardOf(LightDay.At(turn, LightDay.TimeAt(model, hour))!)[2]) * 180 / Math.PI)];
        var before = Heights();

        Timelines.Add(model, turn, 3, [0, 0, 0, 1]);

        Assert.All(before.Zip(Heights()), pair => Assert.Equal(pair.First, pair.Second, 0.5));
    }

    [Theory]
    [InlineData(LightInterpolation.Hermite)]
    [InlineData(LightInterpolation.Bezier)]
    public void Adding_a_point_on_a_zero_length_rotation_key_keeps_the_model_finite(LightInterpolation interpolation)
    {
        var model = LightDay.Read(Fixtures.Bytes("we-lights/classic.mdl"))!;
        var turn = model.Lights[0].Rotation;
        var (start, end) = (model.Sequences[0].Start, model.Sequences[0].End);
        turn.SetTrack(new LightTrack(interpolation, null,
        [
            new LightKey(start, [0, 0, 0, 0], [0, 0, 0, 0], [0, 0, 0, 0]),
            new LightKey(end, [0, 0, 0, 1], [0, 0, 0, 1], [0, 0, 0, 1]),
        ]));

        Timelines.Add(model, turn, 12, [0, 0, 0, 1]);

        Assert.All(
            turn.Track!.Keys.SelectMany(key => key.Value.Concat(key.InTan ?? []).Concat(key.OutTan ?? [])),
            number => Assert.True(float.IsFinite(number)));
    }

    [Fact]
    public void A_point_with_another_value_has_straight_lines_to_it_also_in_a_light_with_tangents()
    {
        var (model, color) = Color("we-lights/classic.mdl");
        var at = Timelines.Add(model, color, 18, [1, 1, 1]);

        Assert.True(Timelines.Set(model, color, at, null, Red));

        Assert.True(Timelines.IsStraight(color.Track!));
        Near([Red], [LightDay.At(color, LightDay.TimeAt(model, 18))!]);
        var next = color.Track!.Keys[at + 1];
        var half = LightDay.At(color, (color.Track.Keys[at].Time + next.Time) / 2f)!;
        Near([[.. Red.Zip(next.Value, (one, other) => (one + other) / 2)]], [half]);
    }

    [Fact]
    public void A_point_stops_at_those_beside_it_and_the_one_at_midnight_stays()
    {
        var (model, color) = Color("we-lights/classic.mdl");
        var times = color.Track!.Keys.Select(key => key.Time).ToList();

        Timelines.Set(model, color, 1, 23, null);
        Timelines.Set(model, color, 0, 3, null);

        Assert.Equal([times[0], times[2] - 1, .. times.Skip(2)], color.Track!.Keys.Select(key => key.Time));
        Assert.False(Timelines.Set(model, color, 99, 3, null));
    }

    [Fact]
    public void A_point_that_is_taken_away_leaves_a_straight_line()
    {
        var (model, color) = Color("we-lights/classic.mdl");
        var count = color.Track!.Keys.Count;

        Timelines.Remove(model, color, 2);

        Assert.Equal(count - 1, color.Track!.Keys.Count);
        Assert.True(Timelines.IsStraight(color.Track));
    }

    [Fact]
    public void A_value_that_is_the_same_all_day_gets_points_at_both_ends_with_its_first_one()
    {
        var (model, _) = Color("we-lights/classic.mdl");
        var intensity = model.Lights[0].Intensity;

        var at = Timelines.Add(model, intensity, 18, [1]);

        Assert.Equal(1, at);
        Assert.Equal([0f, 18f, 24f], intensity.Track!.Keys.Select((_, key) => HourOf(model, intensity, key)));
        Assert.All(intensity.Track.Keys, key => Assert.Equal(1.3f, key.Value[0]));

        Timelines.Remove(model, intensity, 2);
        Timelines.Remove(model, intensity, 1);
        Assert.Equal([1.3f], intensity.Static!);
    }

    [Theory]
    [InlineData("we-lights/classic.mdl")] // one turn on a clock of its own
    [InlineData("we-lights/079d2a69-355a-4d2d-ba0a-fe2ce2e17f10.mdl")] // six over the day
    public void The_direction_can_be_the_same_all_day_and_change_again(string light)
    {
        var (model, _) = Color(light);
        var turn = model.Lights[0].Rotation;
        var to = LightNumbers.Kept(LightQuality.Direction, [-0.5f, 0.25f], [0, 0, 0, 1])!;

        Timelines.SetAll(model, turn, to);

        Assert.False(LightDay.Changes(turn));
        Near([[-0.5f, 0.25f]], [LightNumbers.Shown(LightQuality.Direction, LightDay.At(turn, LightDay.TimeAt(model, 15))!)]);
        Assert.Equal(1, Timelines.Add(model, turn, 6, [0, 0, 0, 1]));
        Assert.Equal(3, turn.Track!.Keys.Count);

        // Both forms have room for it.
        Assert.Equal(3, LightModel.Read(model.ConvertTo(LightModelFormat.Mdx).Write()).Lights[0].Rotation.Track!.Keys.Count);
    }

    // From one point of the horizon to the one across is as short under the ground as over it.
    [Fact]
    public void A_sun_that_crosses_the_sky_goes_over_the_ground()
    {
        var under = new List<int>();
        for (var bearing = 0; bearing < 180; bearing++)
        {
            var model = LightDay.Read(Fixtures.Bytes("we-lights/079d2a69-355a-4d2d-ba0a-fe2ce2e17f10.mdl"))!;
            var turn = model.Lights[0].Rotation;
            Timelines.SetAll(model, turn, [0, 0, 0, 1]);
            Timelines.Add(model, turn, 6, [0, 0, 0, 1]);
            Timelines.Add(model, turn, 18, [0, 0, 0, 1]);
            Timelines.Set(model, turn, 1, null, LightNumbers.Kept(LightQuality.Direction, Edge(bearing), [0, 0, 0, 1]));
            Timelines.Set(model, turn, 2, null, LightNumbers.Kept(LightQuality.Direction, Edge(bearing + 180), [0, 0, 0, 1]));
            if (DayLights.At(model.Write(), 12)!.Toward[2] < 0.99f)
            {
                under.Add(bearing);
            }
        }

        Assert.Empty(under);

        static float[] Edge(int bearing) => [MathF.Sin(bearing * MathF.PI / 180), MathF.Cos(bearing * MathF.PI / 180)];
    }

    private static (LightModel Model, LightValue Color) Color(string light)
    {
        var model = LightDay.Read(Fixtures.Bytes(light))!;
        return (model, model.Lights[0].Color);
    }

    private static float HourOf(LightModel model, LightValue value, int key) => LightDay.HourAt(model, value.Track!.Keys[key].Time);

    private static float[][] Line(LightModel model, LightValue value) =>
        [.. Quarters.Select(hour => LightDay.At(value, LightDay.TimeAt(model, hour))!)];

    private static void Near(float[][] expected, float[][] actual) => Assert.All(
        expected.Zip(actual), pair => Assert.All(pair.First.Zip(pair.Second), each => Assert.Equal(each.First, each.Second, 0.002f)));
}
