using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.TerrainRules;

namespace MoonwellEditor.Light;

/// <summary>Where a value of a map's light is.</summary>
/// <param name="Kind">Which light.</param>
/// <param name="Lamp">Which of its lamps, by its place.</param>
/// <param name="Quality">Which of the lamp's values.</param>
public abstract record LightPlace(LightKind Kind, int Lamp, LightQuality Quality);

/// <summary>What the user does to the values of a map's own lights, each one edit.</summary>
internal static class LightEdits
{
    /// <summary>Adds a point, and gives its number.</summary>
    public static int Add(LightPart part, AddLightPointArgs args) => part.Edit(
        args, (model, value) => Timelines.Add(model, value, args.Hour, LightNumbers.UsualOf(args.Quality)));

    /// <summary>Moves a point or gives it another value.</summary>
    public static void Set(LightPart part, SetLightPointArgs args) => part.Edit(
        args,
        (model, value) =>
        {
            var now = LightDay.Changes(value) && LightDay.TrackOf(value)!.Keys is var keys && args.Point >= 0 && args.Point < keys.Count
                ? keys[args.Point].Value
                : LightDay.At(value, LightDay.TimeAt(model, 0)) ?? LightNumbers.UsualOf(args.Quality);
            var to = args.Value == null ? null : LightNumbers.Kept(args.Quality, args.Value, now) ?? throw LightPart.NoPoint();
            return Timelines.Set(model, value, args.Point, args.Hour, to) ? true : throw LightPart.NoPoint();
        },
        args.Trail is { } trail ? (typeof(LightEdits), trail) : null);

    /// <summary>Takes a point away. The one at midnight stays, and so does the only one of a value that is the same all day.</summary>
    public static void Remove(LightPart part, RemoveLightPointArgs args) => part.Edit(args, (model, value) =>
    {
        var keys = LightDay.Changes(value) ? LightDay.TrackOf(value)!.Keys : null;
        if (args.Point < 0 || args.Point >= (keys?.Count ?? 1))
        {
            throw LightPart.NoPoint();
        }

        if (args.Point == 0 && (keys == null || keys[0].Time <= Timelines.TimeOf(model, 0)))
        {
            throw new RefusedException(LightError.FirstPoint, Texts.Get("light.firstPoint"));
        }

        Timelines.Remove(model, value, args.Point);
        return true;
    });

    /// <summary>Makes a value the same all day.</summary>
    public static void Hold(LightPart part, HoldLightArgs args) => part.Edit(args, (model, value) =>
    {
        if (LightDay.Changes(value))
        {
            Timelines.SetAll(model, value, LightDay.At(value, Timelines.TimeOf(model, args.Hour))!);
        }

        return true;
    });
}
