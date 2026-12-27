using MoonwellEditor.Files.Game;
using MoonwellEditor.TerrainRules;
using Moonwell.ModelFiles;

namespace MoonwellEditor.Light;

/// <summary>The values of a light that change over the day.</summary>
public enum LightQuality
{
    /// <summary>Its colour.</summary>
    Color,

    /// <summary>How strong it is.</summary>
    Intensity,

    /// <summary>The colour of what lights every side alike. Classic has it white, whatever this says.</summary>
    AmbientColor,

    /// <summary>How strong that is.</summary>
    AmbientIntensity,

    /// <summary>How strongly the sky lights what is in shadow, in Reforged and Definitive Edition.</summary>
    ShadowIntensity,

    /// <summary>Where it comes from.</summary>
    Direction,
}

/// <summary>The lights of a map: one for the ground and one for all that stands on it.</summary>
/// <param name="Terrain">The terrain's.</param>
/// <param name="Units">The units'.</param>
public sealed record LightsView(LightView Terrain, LightView Units);

/// <summary>A light of a map.</summary>
/// <param name="Own">Whether it is the map's own; else it is the tileset's, which cannot be changed.</param>
/// <param name="Problem">Why the map's own cannot be shown or changed; empty when it can.</param>
/// <param name="Lamps">What it is made of: one lamp, but for some of Reforged's, which have another for the edges.</param>
public sealed record LightView(bool Own, string Problem, IReadOnlyList<LampView> Lamps)
{
    /// <summary>What a model has to show.</summary>
    internal static IReadOnlyList<LampView> LampsOf(LightModel? model) =>
        model == null ? [] : [.. model.Lights.Select(light => LampView.Of(model, light))];
}

/// <summary>One lamp of a light.</summary>
/// <param name="Name">Its name in the model, which is not always one for people: <c>Unit_Light|world_axis_pivot|Main_Key_Light</c>.</param>
/// <param name="Values">Its values, one of each <see cref="LightQuality"/>.</param>
public sealed record LampView(string Name, IReadOnlyList<LightTimeline> Values)
{
    internal static LampView Of(LightModel model, ModelLight light) => new(
        light.Name ?? "", [.. Enum.GetValues<LightQuality>().Select(quality => LightTimeline.Of(model, light, quality))]);
}

/// <summary>
/// A value of a lamp over the day. Its numbers are red, green and blue from 0 to 1 for a colour, one number for a strength, and
/// for the direction where the lamp stands in the sky seen from above: east and north from the middle, which is straight up, with
/// the horizon 1 away (<see cref="LightNumbers"/>).
/// </summary>
/// <param name="Quality">Which it is.</param>
/// <param name="Points">Its points by their hours, from midnight on. One alone is the value all day.</param>
/// <param name="Line">
/// The value at every quarter of an hour, the last one's midnight too, when it does not go straight from point to point; else null.
/// </param>
public sealed record LightTimeline(LightQuality Quality, IReadOnlyList<LightPoint> Points, IReadOnlyList<float[]>? Line)
{
    private const int QuartersInDay = 96;

    internal static LightTimeline Of(LightModel model, ModelLight light, LightQuality quality)
    {
        var value = LightNumbers.ValueOf(light, quality);
        float[] At(float hour) =>
            LightNumbers.Shown(quality, LightDay.At(value, LightDay.TimeAt(model, hour)) ?? LightNumbers.UsualOf(quality));

        if (!LightDay.Changes(value))
        {
            return new LightTimeline(quality, [new LightPoint(0, At(0))], null);
        }

        var track = LightDay.TrackOf(value)!;
        var straight = quality != LightQuality.Direction && Timelines.IsStraight(track);
        return new LightTimeline(
            quality,
            [.. track.Keys.Select(key => new LightPoint(LightDay.HourAt(model, key.Time), LightNumbers.Shown(quality, key.Value)))],
            straight ? null : [.. Enumerable.Range(0, QuartersInDay + 1).Select(quarter => At(quarter * LightDay.Hours / QuartersInDay))]);
    }
}

/// <summary>A point of a value's line over the day.</summary>
/// <param name="Hour">Its hour, 0 to 24.</param>
/// <param name="Value">The value then.</param>
public sealed record LightPoint(float Hour, float[] Value);

/// <summary>One of the game's own lights, which a map's can start from.</summary>
/// <param name="Name">Its name, <c>Lordaeron</c>.</param>
/// <param name="Tileset">The letter of a tileset that has it.</param>
public sealed record StockLight(string Name, string Tileset);

/// <summary>Whose lights to show.</summary>
/// <param name="Mode">The graphics mode the map shows in: the game has other lights in each.</param>
public sealed record ShownLightsArgs(GraphicsMode Mode);
