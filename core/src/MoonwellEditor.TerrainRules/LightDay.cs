using System.Numerics;
using Moonwell.ModelFiles;

namespace MoonwellEditor.TerrainRules;

/// <summary>
/// The day of a day and night light: a model whose first sequence is 24 hours from midnight, over which the values of its lights
/// change. A value is the same all day, or has keys that the game goes between.
/// </summary>
public static class LightDay
{
    /// <summary>How many hours a day has in the game.</summary>
    public const float Hours = 24;

    // A day as every light of the game and of World Editor has it, for a model without a sequence.
    private const int UsualStart = 333;
    private const int UsualLength = 60_000;

    /// <summary>
    /// Reads a light's model, MDL or MDX, also one in the MDX layout from before Reforged; null when it is none, or when a value of its
    /// lights is not what it should be.
    /// </summary>
    public static LightModel? Read(byte[] file)
    {
        try
        {
            // The model reads its values only when they are asked for, and throws then.
            var model = LightModel.Read(OldLights.Renewed(file));
            _ = DayOf(model);
            return model.Lights.All(IsWhole) ? model : null;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // The reader says what is wrong with a file by its line or byte, which is nothing to the user of a light.
            return null;
        }
    }

    /// <summary>The time in a model of an hour of the day.</summary>
    public static float TimeAt(LightModel model, float hour)
    {
        var (start, length) = DayOf(model);
        return start + (hour / Hours * length);
    }

    /// <summary>The hour of the day of a time in a model.</summary>
    public static float HourAt(LightModel model, float time)
    {
        var (start, length) = DayOf(model);
        return (time - start) / length * Hours;
    }

    /// <summary>
    /// Whether a value has keys over the day. One key is the same as none, and so are keys on a clock of their own
    /// (<c>GlobalSeqId</c>), as the direction of the Classic lights has.
    /// </summary>
    public static bool Changes(LightValue value) => value.Track is { GlobalSeqId: null, Keys.Count: > 1 };

    /// <summary>
    /// The keys of a value in the order of their times; null for one without. World Editor can write them in another order
    /// (<c>tests/fixtures/we-lights</c>).
    /// </summary>
    public static LightTrack? TrackOf(LightValue value)
    {
        if (value.Track is not { } track || track.Keys.Zip(track.Keys.Skip(1)).All(pair => pair.First.Time <= pair.Second.Time))
        {
            return value.Track;
        }

        return new LightTrack(track.Interpolation, track.GlobalSeqId, [.. track.Keys.OrderBy(key => key.Time)]);
    }

    /// <summary>
    /// A value at a time, as the model has its numbers: a colour blue, green and red, a direction as a turn. Null when the light does
    /// not have the value.
    /// </summary>
    public static float[]? At(LightValue value, float time)
    {
        if (TrackOf(value) is not { } track)
        {
            return value.Static;
        }

        return track.GlobalSeqId != null ? track.Keys[0].Value : At(track, time, value.Name == nameof(ModelLight.Rotation));
    }

    /// <summary>What keys come to at a time: outside them the first or the last one's.</summary>
    /// <param name="track">The keys, in the order of their times.</param>
    /// <param name="time">The time.</param>
    /// <param name="turn">Whether they are turns, between which the game goes round.</param>
    public static float[] At(LightTrack track, float time, bool turn = false)
    {
        var keys = track.Keys;
        var next = 0;
        while (next < keys.Count && keys[next].Time <= time)
        {
            next++;
        }

        if (next == 0 || next == keys.Count)
        {
            return keys[Math.Max(next - 1, 0)].Value;
        }

        var (from, to) = (keys[next - 1], keys[next]);
        var part = (time - from.Time) / (to.Time - from.Time);
        if (track.Interpolation == LightInterpolation.DontInterp)
        {
            return from.Value;
        }

        if (turn)
        {
            return Turned(from, to, part);
        }

        return track.Interpolation switch
        {
            LightInterpolation.Hermite => Mixed(from, to, HermiteParts(part)),
            LightInterpolation.Bezier => Mixed(from, to, BezierParts(part)),
            _ => [.. from.Value.Select((value, index) => value + ((to.Value[index] - value) * part))],
        };
    }

    private static bool IsWhole(ModelLight light)
    {
        _ = light.Type;
        LightValue[] values = [light.Color, light.Intensity, light.AmbColor, light.AmbIntensity, light.ShadowIntensity, light.Rotation];
        return values.All(value => value.Data switch
        {
            null => true,
            { Track: { } track } => track.Keys.Count > 0 && track.Keys.All(key => IsKey(value, track, key)),
            { Static: var all } => IsNumbers(value, all),
        });

        static bool IsKey(LightValue value, LightTrack track, LightKey key) => IsNumbers(value, key.Value)
            && (track.Interpolation is not (LightInterpolation.Hermite or LightInterpolation.Bezier)
                || (IsNumbers(value, key.InTan) && IsNumbers(value, key.OutTan)));

        static bool IsNumbers(LightValue value, float[]? numbers) =>
            numbers?.Length == value.Components && numbers.All(float.IsFinite);
    }

    private static (int Start, int Length) DayOf(LightModel model) =>
        model.Sequences is [var day, ..] && day.End > day.Start ? (day.Start, day.End - day.Start) : (UsualStart, UsualLength);

    private static float[] Mixed(LightKey from, LightKey to, (float From, float Out, float In, float To) parts) =>
    [
        .. from.Value.Select((value, index) =>
            (value * parts.From) + (from.OutTan![index] * parts.Out) + (to.InTan![index] * parts.In) + (to.Value[index] * parts.To)),
    ];

    private static (float From, float Out, float In, float To) HermiteParts(float part)
    {
        var square = part * part;
        return ((square * ((2 * part) - 3)) + 1, (square * (part - 2)) + part, square * (part - 1), square * (3 - (2 * part)));
    }

    private static (float From, float Out, float In, float To) BezierParts(float part)
    {
        var rest = 1 - part;
        return (rest * rest * rest, 3 * part * rest * rest, 3 * part * part * rest, part * part * part);
    }

    // The tangents of turns are turns too. World Editor gives a point it makes ones of nothing: they count for nothing.
    private static float[] Turned(LightKey from, LightKey to, float part)
    {
        var turn = Quaternion.Slerp(TurnOf(from.Value), TurnOf(to.Value), part);
        if (from.OutTan is { } leaves && to.InTan is { } comes && (IsSome(leaves) || IsSome(comes)))
        {
            var pull = Quaternion.Slerp(TurnOf(IsSome(leaves) ? leaves : from.Value), TurnOf(IsSome(comes) ? comes : to.Value), part);
            turn = Quaternion.Slerp(turn, pull, 2 * part * (1 - part));
        }

        return [turn.X, turn.Y, turn.Z, turn.W];

        static bool IsSome(float[] tangent) => tangent.Any(each => each != 0);
    }

    private static Quaternion TurnOf(float[] value)
    {
        var turn = new Quaternion(value[0], value[1], value[2], value[3]);
        return turn.Length() == 0 ? Quaternion.Identity : Quaternion.Normalize(turn);
    }
}
