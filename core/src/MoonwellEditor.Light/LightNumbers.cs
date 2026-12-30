using System.Numerics;
using Moonwell.ModelFiles;
using MoonwellEditor.TerrainRules;

namespace MoonwellEditor.Light;

/// <summary>What the values of a light can be, as World Editor's Light Editor has it (3.0.1).</summary>
public static class LightRules
{
    /// <summary>How many hours a day has.</summary>
    public static float HoursInDay => LightDay.Hours;

    /// <summary>The highest intensity, of all three kinds. The lowest is 0.</summary>
    public static float MostIntensity => 9.999999f;
}

/// <summary>
/// Turns the numbers of a light's model into those the page shows, and back. A model has a colour blue first, and the direction as the
/// turn of the lamp's node from straight up.
/// </summary>
/// <remarks>
/// World Editor shows the direction as a point in a circle, whose edge is the horizon. It reads that point straight from two numbers of
/// the turn, which is right only for a turn that it made itself. Here it is worked out from where the lamp stands, for every turn.
/// </remarks>
internal static class LightNumbers
{
    // How far out a lamp can stand, a hundredth of a degree above the horizon: from one point of that to the one across is half a turn,
    // for which the way under the ground is as short as the one over it.
    private const float Furthest = 0.9999f;

    // A lamp straight below the ground has no place in the circle: it is shown this far out.
    private const float Lowest = 0.001f;

    /// <summary>The value of a lamp's model.</summary>
    public static LightValue ValueOf(ModelLight light, LightQuality quality) => quality switch
    {
        LightQuality.Color => light.Color,
        LightQuality.Intensity => light.Intensity,
        LightQuality.AmbientColor => light.AmbColor,
        LightQuality.AmbientIntensity => light.AmbIntensity,
        LightQuality.ShadowIntensity => light.ShadowIntensity,
        LightQuality.Direction => light.Rotation,
        _ => throw new ArgumentOutOfRangeException(nameof(quality)),
    };

    /// <summary>What a lamp without the value has, as the model has it.</summary>
    public static float[] UsualOf(LightQuality quality) => quality switch
    {
        LightQuality.Color or LightQuality.AmbientColor => [1, 1, 1],
        LightQuality.Intensity => [1],
        LightQuality.Direction => [0, 0, 0, 1],
        _ => [0],
    };

    /// <summary>A value of the model as the page shows it.</summary>
    public static float[] Shown(LightQuality quality, float[] value)
    {
        switch (quality)
        {
            case LightQuality.Color or LightQuality.AmbientColor:
                return [value[2], value[1], value[0]];
            case LightQuality.Direction:
                var toward = DayLights.TowardOf(value);
                var out_ = MathF.Max(1 + toward[2], Lowest);
                return [toward[0] / out_, toward[1] / out_];
            default:
                return value;
        }
    }

    /// <summary>
    /// A value of the page as the model has it, kept to what it can be; null when it has another number of numbers.
    /// </summary>
    /// <param name="quality">Which value.</param>
    /// <param name="shown">Its numbers on the page.</param>
    /// <param name="near">
    /// What the model has there or beside it. Two turns make each direction: the one is taken that is nearer, so that the lamp goes the
    /// short way.
    /// </param>
    public static float[]? Kept(LightQuality quality, float[] shown, float[] near)
    {
        switch (quality)
        {
            case LightQuality.Color or LightQuality.AmbientColor when shown.Length == 3:
                return [.. shown.Reverse().Select(channel => Math.Clamp(channel, 0, 1))];
            case LightQuality.Direction when shown.Length == 2:
                return TurnTo(new Vector2(shown[0], shown[1]), near);
            case LightQuality.Intensity or LightQuality.AmbientIntensity or LightQuality.ShadowIntensity when shown.Length == 1:
                return [Math.Clamp(shown[0], 0, LightRules.MostIntensity)];
            default:
                return null;
        }
    }

    private static float[] TurnTo(Vector2 place, float[] near)
    {
        place = place.Length() > Furthest ? Vector2.Normalize(place) * Furthest : place;
        var turn = Quaternion.Normalize(new Quaternion(-place.Y, place.X, 0, 1));
        turn = Quaternion.Dot(turn, new Quaternion(near[0], near[1], near[2], near[3])) < 0 ? -turn : turn;
        return [turn.X, turn.Y, turn.Z, turn.W];
    }
}
