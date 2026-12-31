using System.Numerics;
using Moonwell.ModelFiles;
using MoonwellEditor.TerrainRules;

namespace MoonwellEditor.Light;

/// <summary>
/// What the user does to the points of a value. A line that went straight from point to point still does afterwards, also in the older
/// lights, whose keys have tangents: those make a straight line too, and World Editor bends it at each point it adds. A curve stays the
/// same when a point is added to it, and so does a curved way of the sun but for less than what can be seen.
/// </summary>
internal static class Timelines
{
    // How far from straight a tangent can be, as a model's text rounds it.
    private const float Rounding = 0.0001f;

    /// <summary>Whether a line goes straight from point to point.</summary>
    public static bool IsStraight(LightTrack track) =>
        track.Interpolation == LightInterpolation.Linear
        || (HasTangents(track) && track.Keys.Zip(track.Keys.Skip(1)).All(pair => IsStraight(track, pair.First, pair.Second)));

    /// <summary>
    /// Adds a point to a value at an hour, where its line is then, and gives its number. A point that is there already is that one. A
    /// value that was the same all day gets one at each end too.
    /// </summary>
    public static int Add(LightModel model, LightValue value, float hour, float[] usual)
    {
        var turn = IsTurn(value);
        var (first, last) = (TimeOf(model, 0), TimeOf(model, LightRules.HoursInDay));
        var time = TimeOf(model, hour);
        var all = LightDay.At(value, time) ?? usual;
        var track = LightDay.Changes(value)
            ? LightDay.TrackOf(value)!
            : new LightTrack(LightInterpolation.Linear, null, [new LightKey(first, all), new LightKey(last, all)]);
        var keys = track.Keys.ToList();
        var at = keys.FindIndex(key => key.Time >= time);
        at = at < 0 ? keys.Count : at;
        if (at == keys.Count || keys[at].Time != time)
        {
            Split(track, keys, at, time, turn);
        }

        value.SetTrack(new LightTrack(track.Interpolation, track.GlobalSeqId, keys));
        return at;
    }

    /// <summary>
    /// Gives a point another hour, another value or both. It stays between the points beside it, and one at midnight stays there: the
    /// day starts from it. False when there is no such point.
    /// </summary>
    public static bool Set(LightModel model, LightValue value, int index, float? hour, float[]? to)
    {
        if (!LightDay.Changes(value))
        {
            if (index != 0)
            {
                return false;
            }

            if (to != null)
            {
                SetAll(model, value, to);
            }

            return true;
        }

        var track = LightDay.TrackOf(value)!;
        var keys = track.Keys.ToList();
        if (index < 0 || index >= keys.Count)
        {
            return false;
        }

        var straight = Straight(track, keys, index);
        var key = keys[index];
        var (first, last) = (TimeOf(model, 0), TimeOf(model, LightRules.HoursInDay));
        var time = key.Time;
        if (hour is { } wanted && !(index == 0 && time <= first))
        {
            var least = index == 0 ? first : keys[index - 1].Time + 1;
            var most = index == keys.Count - 1 ? last : keys[index + 1].Time - 1;
            time = least <= most ? Math.Clamp(TimeOf(model, wanted), least, most) : time;
        }

        keys[index] = to != null && IsTurn(value) && key.InTan != null
            ? new LightKey(time, to, to, to)
            : new LightKey(time, to ?? key.Value, key.InTan, key.OutTan);
        Straighten(track, keys, index, straight, IsTurn(value));
        value.SetTrack(new LightTrack(track.Interpolation, track.GlobalSeqId, keys));
        return true;
    }

    /// <summary>Takes a point away. The last one that is left is the value all day.</summary>
    public static void Remove(LightModel model, LightValue value, int index)
    {
        var track = LightDay.TrackOf(value)!;
        var keys = track.Keys.ToList();
        var (before, after) = Straight(track, keys, index);
        keys.RemoveAt(index);
        if (keys.Count == 1)
        {
            SetAll(model, value, keys[0].Value);
            return;
        }

        Straighten(track, keys, index, (before && after, false), IsTurn(value));
        value.SetTrack(new LightTrack(track.Interpolation, track.GlobalSeqId, keys));
    }

    /// <summary>Makes a value the same all day.</summary>
    public static void SetAll(LightModel model, LightValue value, float[] to)
    {
        // A model without keys for its turn is one that MDX has no room for. The older lights have it on a clock of its own.
        if (value.Track is { Keys.Count: 1 })
        {
            value.SetKeyValue(0, to);
        }
        else if (IsTurn(value) && !value.IsStatic)
        {
            value.SetTrack(new LightTrack(LightInterpolation.Linear, null, [new LightKey(TimeOf(model, 0), to)]));
        }
        else
        {
            value.SetStatic(to);
        }
    }

    /// <summary>The time of a point at an hour: a model has whole ones.</summary>
    public static int TimeOf(LightModel model, float hour) =>
        (int)MathF.Round(LightDay.TimeAt(model, Math.Clamp(hour, 0, LightRules.HoursInDay)));

    private static bool IsTurn(LightValue value) => value.Name == nameof(ModelLight.Rotation);

    private static bool HasTangents(LightTrack track) => track.Interpolation is LightInterpolation.Hermite or LightInterpolation.Bezier;

    // Puts a point into the line where it is at a time: the two parts it makes of a curve are together the same curve.
    private static void Split(LightTrack track, List<LightKey> keys, int at, int time, bool turn)
    {
        var value = LightDay.At(track, time, turn);
        if (!HasTangents(track))
        {
            keys.Insert(at, new LightKey(time, value));
            return;
        }

        if (turn)
        {
            SplitTurn(track, keys, at, new LightKey(time, value, value, value));
            return;
        }

        if (at == 0 || at == keys.Count)
        {
            keys.Insert(at, new LightKey(time, value, new float[value.Length], new float[value.Length]));
            Straighten(track, keys, at, (true, true), turn);
            return;
        }

        var (from, to) = (keys[at - 1], keys[at]);
        var part = (time - from.Time) / (float)(to.Time - from.Time);
        float[] Each(Func<int, float> number) => [.. Enumerable.Range(0, value.Length).Select(number)];
        float[] leaves, comes, inTo, outOf;
        if (track.Interpolation == LightInterpolation.Hermite)
        {
            // How the curve goes on where it is cut, over the length each part has of the whole.
            float Slope(int i) =>
                (((6 * part * part) - (6 * part)) * (from.Value[i] - to.Value[i]))
                + (((3 * part * part) - (4 * part) + 1) * from.OutTan![i]) + (((3 * part * part) - (2 * part)) * to.InTan![i]);
            (leaves, inTo) = (Each(i => from.OutTan![i] * part), Each(i => Slope(i) * part));
            (outOf, comes) = (Each(i => Slope(i) * (1 - part)), Each(i => to.InTan![i] * (1 - part)));
        }
        else
        {
            float Between(float one, float other) => one + ((other - one) * part);
            leaves = Each(i => Between(from.Value[i], from.OutTan![i]));
            comes = Each(i => Between(to.InTan![i], to.Value[i]));
            var middle = Each(i => Between(from.OutTan![i], to.InTan![i]));
            inTo = Each(i => Between(leaves[i], middle[i]));
            outOf = Each(i => Between(middle[i], comes[i]));
        }

        keys[at - 1] = new LightKey(from.Time, from.Value, from.InTan, leaves);
        keys[at] = new LightKey(to.Time, to.Value, comes, to.OutTan);
        keys.Insert(at, new LightKey(time, value, inTo, outOf));
    }

    // The same for a way over the sky. The tangent at each end of a part is a turn that pulls the lamp off the shortest way.
    private static void SplitTurn(LightTrack track, List<LightKey> keys, int at, LightKey point)
    {
        // Outside the keys the lamp stands still.
        var isInside = at > 0 && at < keys.Count;
        var (comes, leaves) = (point.Value, point.Value);
        if (at > 0)
        {
            var from = keys[at - 1];
            (var start, comes) = isInside ? Pulls(track, from, point) : (from.Value, point.Value);
            keys[at - 1] = new LightKey(from.Time, from.Value, from.InTan, start);
        }

        if (at < keys.Count)
        {
            var to = keys[at];
            (leaves, var end) = isInside ? Pulls(track, point, to) : (point.Value, to.Value);
            keys[at] = new LightKey(to.Time, to.Value, end, to.OutTan);
        }

        keys.Insert(at, new LightKey(point.Time, point.Value, comes, leaves));
    }

    // The tangents with which the lamp goes from one key to another as it does by a track there. No pair makes quite the same way, so
    // these have it meet that way at a third and at two thirds of it, which each step comes nearer to.
    private static (float[] Leaves, float[] Comes) Pulls(LightTrack track, LightKey from, LightKey to)
    {
        const int Steps = 12;
        var (leaves, comes) = (TurnOf(from.Value), Beside(TurnOf(to.Value), TurnOf(from.Value)));
        for (var step = 0; step < Steps; step++)
        {
            var (first, second) = (Off(1 / 3f), Off(2 / 3f));
            leaves = Normalized(leaves + (((first * 2) - second) * (9 / 4f)));
            comes = Normalized(comes + (((second * 2) - first) * (9 / 4f)));
        }

        return (NumbersOf(leaves), NumbersOf(comes));

        Quaternion Off(float part)
        {
            var time = from.Time + ((to.Time - from.Time) * part);
            var made = new LightTrack(
                track.Interpolation,
                null,
                [
                    new LightKey(from.Time, from.Value, from.Value, NumbersOf(leaves)),
                    new LightKey(to.Time, to.Value, NumbersOf(comes), to.Value),
                ]);
            var now = TurnOf(LightDay.At(made, time, turn: true));
            return Beside(TurnOf(LightDay.At(track, time, turn: true)), now) - now;
        }

        static Quaternion TurnOf(float[] value) => Normalized(new Quaternion(value[0], value[1], value[2], value[3]));

        static Quaternion Normalized(Quaternion turn) => turn.Length() == 0 ? Quaternion.Identity : Quaternion.Normalize(turn);

        static float[] NumbersOf(Quaternion turn) => [turn.X, turn.Y, turn.Z, turn.W];

        // Two numbers make each turn: the one that is nearer to another.
        static Quaternion Beside(Quaternion turn, Quaternion other) => Quaternion.Dot(turn, other) < 0 ? -turn : turn;
    }

    // Whether the line is straight before a point and after it.
    private static (bool Before, bool After) Straight(LightTrack track, List<LightKey> keys, int index) =>
        HasTangents(track)
            ? (index > 0 && IsStraight(track, keys[index - 1], keys[index]),
                index < keys.Count - 1 && IsStraight(track, keys[index], keys[index + 1]))
            : (false, false);

    private static bool IsStraight(LightTrack track, LightKey from, LightKey to)
    {
        var (leaves, comes) = StraightTangents(track, from, to);
        return Near(from.OutTan!, leaves) && Near(to.InTan!, comes);

        static bool Near(float[] one, float[] other) =>
            one.Zip(other).All(pair => Math.Abs(pair.First - pair.Second) <= Rounding);
    }

    private static (float[] Leaves, float[] Comes) StraightTangents(LightTrack track, LightKey from, LightKey to)
    {
        float[] way = [.. from.Value.Zip(to.Value, (one, other) => other - one)];
        return track.Interpolation == LightInterpolation.Hermite
            ? (way, way)
            : ([.. from.Value.Zip(way, (value, by) => value + (by / 3))], [.. to.Value.Zip(way, (value, by) => value - (by / 3))]);
    }

    // Has the line go straight again to a point from the one before it, and on to the next.
    private static void Straighten(LightTrack track, List<LightKey> keys, int index, (bool Before, bool After) straight, bool turn)
    {
        if (turn || !HasTangents(track))
        {
            return;
        }

        if (straight.Before && index > 0 && index < keys.Count)
        {
            Go(index - 1);
        }

        if (straight.After && index < keys.Count - 1)
        {
            Go(index);
        }

        void Go(int from)
        {
            var (one, other) = (keys[from], keys[from + 1]);
            var (leaves, comes) = StraightTangents(track, one, other);
            keys[from] = new LightKey(one.Time, one.Value, one.InTan, leaves);
            keys[from + 1] = new LightKey(other.Time, other.Value, comes, other.OutTan);
        }
    }
}
