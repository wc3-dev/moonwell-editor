using System.Globalization;
using System.Numerics;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.MapScript;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Build.Widget;
using Color = System.Drawing.Color;

namespace MoonwellEditor.Terrain;

/// <summary>A new region, or what to change of one; what is null stays as it is, or is as World Editor makes a new one.</summary>
/// <param name="Number">The region's number; null for a new one, which needs all four edges.</param>
/// <param name="Left">Its left edge. An edge that is another one than before goes to the grid regions lie on (<c>ToolRules.RegionGrid</c>).</param>
/// <param name="Bottom">Its bottom edge.</param>
/// <param name="Right">Its right edge.</param>
/// <param name="Top">Its top edge.</param>
/// <param name="Name">Its name. The triggers that use it follow; code that the user wrote as text does not.</param>
/// <param name="Color">Its colour in the editor, 0xRRGGBB.</param>
/// <param name="Weather">The id of its weather; empty for none.</param>
/// <param name="Sound">The name of the sound heard in it; empty for none.</param>
public sealed record SetRegionArgs(
    int? Number = null,
    float? Left = null,
    float? Bottom = null,
    float? Right = null,
    float? Top = null,
    string? Name = null,
    int? Color = null,
    string? Weather = null,
    string? Sound = null);

/// <summary>What to change of several regions at once; what is null stays as each of them has it.</summary>
/// <param name="Numbers">The regions' numbers.</param>
/// <param name="X">How far to move them to the right, which goes to the grid regions lie on (<c>ToolRules.RegionGrid</c>).</param>
/// <param name="Y">How far to move them up, on that grid too.</param>
/// <param name="Color">Their colour in the editor, 0xRRGGBB.</param>
/// <param name="Weather">The id of their weather; empty for none.</param>
/// <param name="Sound">The name of the sound heard in them; empty for none.</param>
public sealed record SetRegionsArgs(
    IReadOnlyList<int> Numbers,
    float X = 0,
    float Y = 0,
    int? Color = null,
    string? Weather = null,
    string? Sound = null);

/// <summary>A new camera, or what to change of one; what is null stays as it is, or is as World Editor makes a new one.</summary>
/// <param name="Number">The camera's number; null for a new one.</param>
/// <param name="X">The point it looks at.</param>
/// <param name="Y">The point it looks at.</param>
/// <param name="Z">How high above the ground that point is.</param>
/// <param name="Rotation">Which way it looks, in degrees counter-clockwise from east.</param>
/// <param name="AngleOfAttack">How far down it looks: 270 straight down, 360 level.</param>
/// <param name="Distance">How far from that point it is.</param>
/// <param name="FieldOfView">Its field of view, in degrees.</param>
/// <param name="Roll">Its roll, in degrees.</param>
/// <param name="FarZ">How far away it stops drawing.</param>
/// <param name="NearZ">How near it starts to draw.</param>
/// <param name="LocalPitch">How far it is tilted from where it looks, in degrees.</param>
/// <param name="LocalYaw">How far it is turned from where it looks, in degrees.</param>
/// <param name="LocalRoll">How far it is rolled besides, in degrees.</param>
/// <param name="Name">Its name. The triggers that use it follow; code that the user wrote as text does not.</param>
public sealed record SetCameraArgs(
    int? Number = null,
    float? X = null,
    float? Y = null,
    float? Z = null,
    float? Rotation = null,
    float? AngleOfAttack = null,
    float? Distance = null,
    float? FieldOfView = null,
    float? Roll = null,
    float? FarZ = null,
    float? NearZ = null,
    float? LocalPitch = null,
    float? LocalYaw = null,
    float? LocalRoll = null,
    string? Name = null);

/// <summary>Regions and cameras.</summary>
/// <param name="Regions">The regions' numbers.</param>
/// <param name="Cameras">The cameras' numbers.</param>
public sealed record MarksArgs(IReadOnlyList<int> Regions, IReadOnlyList<int> Cameras);

/// <summary>
/// What is done to the map's regions and cameras. A new one takes World Editor's values, read from Blizzard's maps.
/// </summary>
internal static class MarkEdits
{
    private const float LeastDistance = 100f;
    private const float LeastFieldOfView = 1f;
    private const float MostFieldOfView = 179f;

    // A new region's colour is one of a few, in turn, as World Editor gives each its own.
    private static readonly Color[] RegionColors =
    [
        Color.FromArgb(255, 255, 128, 128), Color.FromArgb(255, 128, 255, 128), Color.FromArgb(255, 128, 128, 255),
        Color.FromArgb(255, 255, 255, 128), Color.FromArgb(255, 255, 128, 255), Color.FromArgb(255, 128, 255, 255),
    ];

    /// <summary>Makes a region or changes one, and gives its number.</summary>
    public static int Set(TerrainEdit edit, SetRegionArgs args)
    {
        var all = edit.State.Regions;
        var region = args.Number is { } number ? Copies.Of(all.Find(number) ?? throw NoMark(number)) : NewRegion(edit.State);
        Taken(all, args.Number, args.Name ?? region.Name, each => each.Name, TriggerNames.Region);
        region.Name = args.Name ?? region.Name;
        var isNew = args.Number == null;
        (region.Left, region.Right) = Edges(region.Left, region.Right, args.Left, args.Right, isNew);
        (region.Bottom, region.Top) = Edges(region.Bottom, region.Top, args.Bottom, args.Top, isNew);

        region.Color = args.Color is { } color
            ? Color.FromArgb(255, (color >> 16) & 255, (color >> 8) & 255, color & 255)
            : region.Color;
        region.WeatherType = args.Weather is { } weather ? edit.State.Types.Weather(weather) : region.WeatherType;
        region.AmbientSound = args.Sound is { } sound && sound != region.AmbientSound ? edit.State.Sound(sound) : region.AmbientSound;
        return Put(args.Number, region, edit.Set, edit.Add);
    }

    /// <summary>Changes several regions, all or none of them.</summary>
    public static void Set(TerrainEdit edit, SetRegionsArgs args)
    {
        // The distance alone goes to the grid, so all of them go equally far, and one that another program put beside the grid keeps its size.
        var (x, y) = (OnGrid(args.X), OnGrid(args.Y));
        var moves = x != 0 || y != 0;
        foreach (var number in args.Numbers.Distinct())
        {
            var region = Copies.Of(edit.State.Regions.Find(number) ?? throw NoMark(number));
            if (moves)
            {
                (region.Left, region.Right) = (region.Left + x, region.Right + x);
                (region.Bottom, region.Top) = (region.Bottom + y, region.Top + y);
                edit.Set(number, region);
            }

            Set(edit, new SetRegionArgs(number, Color: args.Color, Weather: args.Weather, Sound: args.Sound));
        }
    }

    /// <summary>Gives the regions other sounds.</summary>
    /// <param name="edit">The edit.</param>
    /// <param name="change">Gives the name of the sound that each has now, by the one it had.</param>
    public static void ChangeSounds(TerrainEdit edit, Func<string, string> change)
    {
        foreach (var (number, region) in edit.State.Regions.All.ToList())
        {
            var before = region.AmbientSound ?? "";
            if (change(before) is var after && after != before)
            {
                var copy = Copies.Of(region);
                copy.AmbientSound = after;
                edit.Set(number, copy);
            }
        }
    }

    /// <summary>Makes a camera or changes one, and gives its number.</summary>
    public static int Set(TerrainEdit edit, SetCameraArgs args)
    {
        var all = edit.State.Cameras;
        var camera = args.Number is { } number ? Copies.Of(all.Find(number) ?? throw NoMark(number)) : NewCamera(all);
        Taken(all, args.Number, args.Name ?? camera.Name, each => each.Name, TriggerNames.Camera);
        camera.Name = args.Name ?? camera.Name;
        camera.TargetPosition = new Vector2(args.X ?? camera.TargetPosition.X, args.Y ?? camera.TargetPosition.Y);
        camera.ZOffset = args.Z ?? camera.ZOffset;
        camera.Rotation = Degrees(args.Rotation) ?? camera.Rotation;
        camera.AngleOfAttack = Degrees(args.AngleOfAttack) ?? camera.AngleOfAttack;
        camera.TargetDistance = args.Distance is { } distance ? Math.Max(distance, LeastDistance) : camera.TargetDistance;
        camera.FieldOfView = args.FieldOfView is { } view
            ? Math.Clamp(view, LeastFieldOfView, MostFieldOfView)
            : camera.FieldOfView;
        camera.Roll = args.Roll ?? camera.Roll;
        camera.FarClippingPlane = args.FarZ is { } far ? Math.Max(far, 1f) : camera.FarClippingPlane;
        camera.NearClippingPlane = args.NearZ ?? camera.NearClippingPlane;
        if (!edit.State.LocalAngles && new[] { args.LocalPitch, args.LocalYaw, args.LocalRoll }.Any(angle => angle is not (null or 0)))
        {
            throw new RefusedException(TerrainError.TerrainFile, Texts.Get("terrain.noLocalAngles"));
        }

        camera.LocalPitch = args.LocalPitch ?? camera.LocalPitch;
        camera.LocalYaw = args.LocalYaw ?? camera.LocalYaw;
        camera.LocalRoll = args.LocalRoll ?? camera.LocalRoll;
        return Put(args.Number, camera, edit.Set, edit.Add);
    }

    /// <summary>Takes regions and cameras off the map.</summary>
    public static void Remove(TerrainEdit edit, MarksArgs args)
    {
        foreach (var region in args.Regions.Distinct())
        {
            RemoveRegion(edit, region);
        }

        foreach (var camera in args.Cameras.Distinct())
        {
            _ = edit.State.Cameras.Find(camera) ?? throw NoMark(camera);
            edit.Set(camera, (Camera?)null);
        }
    }

    /// <summary>
    /// Takes a region off the map. A waygate that led to it leads nowhere then, as in World Editor's maps: none of their 147
    /// waygates leads to a region that is not there (seen 2026-12-25).
    /// </summary>
    public static void RemoveRegion(TerrainEdit edit, int number)
    {
        var gone = (edit.State.Regions.Find(number) ?? throw NoMark(number)).CreationNumber;
        edit.Set(number, (Region?)null);
        if (edit.State.Regions.All.Values.All(region => region.CreationNumber != gone))
        {
            ThingEdits.Each(
                edit,
                edit.State.Things.All.Where(thing => LedTo(thing.Value) == gone).Select(thing => thing.Key),
                thing => ((UnitData)thing).WaygateDestinationRegionId = -1);
        }
    }

    /// <summary>
    /// Refuses a name that is not one line of text: the script has a random group's in a comment, and no file can hold a NUL.
    /// </summary>
    /// <exception cref="RefusedException"><see cref="TerrainError.MarkName"/>.</exception>
    public static void NeedOneLine(string name)
    {
        if (name.Any(char.IsControl))
        {
            throw new RefusedException(TerrainError.MarkName, Texts.Get("terrain.badName"));
        }
    }

    // The number of the region a waygate leads to; -1 for none, and for anything else.
    private static int LedTo(WidgetData thing) => thing is UnitData unit ? unit.WaygateDestinationRegionId : -1;

    private static int Put<T>(int? number, T mark, Action<int, T?> set, Func<T, int> add)
        where T : class
    {
        if (number is not { } known)
        {
            return add(mark);
        }

        set(known, mark);
        return known;
    }

    private static Region NewRegion(TerrainState state)
    {
        var all = state.Regions.All.Values;
        var numbers = all.Select(region => region.CreationNumber).ToHashSet();

        // A map can have a waygate whose region is gone. It would lead to a new one with that number.
        var led = state.Things.All.Values.Select(LedTo).ToHashSet();
        var number = TerrainState.NumberAfter(
            numbers.DefaultIfEmpty(-1).Max(), next => numbers.Contains(next) || led.Contains(next));
        return new Region
        {
            Name = FreeName(all.Select(region => region.Name), "Region {0:000}", 0, TriggerNames.Region),
            CreationNumber = number,
            WeatherType = WeatherType.None,
            AmbientSound = string.Empty,
            Color = RegionColors[all.Count() % RegionColors.Length],
            AlphaTileMinimapColor = Color.FromArgb(0, 0, 0, 0),
        };
    }

    // A new camera looks as the game's does.
    private static Camera NewCamera(Numbered<Camera> all) => new()
    {
        Name = FreeName(all.All.Values.Select(camera => camera.Name), "Camera {0:000}", 1, TriggerNames.Camera),
        Rotation = 90,
        AngleOfAttack = 304,
        TargetDistance = 1650,
        FieldOfView = 70,
        FarClippingPlane = 5000,
        NearClippingPlane = 16,
        DofScale = 0.01f,
    };

    // Two edges across from each other, with those that are given in the place of the ones there. What is another one goes to the grid;
    // an edge that stays can lie beside it, as another program put it. They come in order, whichever was the first.
    private static (float Low, float High) Edges(float lowNow, float highNow, float? lowGiven, float? highGiven, bool isNew)
    {
        var (one, other) = (Placed(lowNow, lowGiven), Placed(highNow, highGiven));
        if (!isNew && (one, other) == (lowNow, highNow))
        {
            return (one, other);
        }

        var (low, high) = (Math.Min(one, other), Math.Max(one, other));
        return high - low >= ToolRules.RegionGrid
            ? (low, high)
            : throw new RefusedException(
                TerrainError.BadSize, Texts.Get("terrain.regionTooSmall", ("least", ToolRules.RegionGrid)));

        static float Placed(float now, float? given) => given is { } edge && edge != now ? OnGrid(edge) : now;
    }

    private static float OnGrid(float edge) => MathF.Round(edge / ToolRules.RegionGrid) * ToolRules.RegionGrid;

    // Refuses no name, one of several lines, and one that the triggers could not tell from another's. The one it has it keeps.
    private static void Taken<T>(Numbered<T> all, int? number, string name, Func<T, string> named, Func<string, string> trigger)
        where T : class
    {
        if (number is { } known && name == named(all.Find(known)!))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new RefusedException(TerrainError.MarkName, Texts.Get("terrain.noName"));
        }

        NeedOneLine(name);
        if (all.All.Any(each => each.Key != number && trigger(named(each.Value)) == trigger(name)))
        {
            throw new RefusedException(TerrainError.MarkName, Texts.Get("terrain.nameTaken", ("name", name)));
        }
    }

    // The first name with a number from `first` on that the triggers can tell from every other.
    private static string FreeName(IEnumerable<string> names, string format, int first, Func<string, string> trigger)
    {
        var taken = names.Select(trigger).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Enumerable.Range(first, taken.Count + 1)
            .Select(number => string.Format(CultureInfo.InvariantCulture, format, number)).First(name => !taken.Contains(trigger(name)));
    }

    private static float? Degrees(float? value) => value is { } angle ? ((angle % 360f) + 360f) % 360f : null;

    private static RefusedException NoMark(int number) =>
        new(TerrainError.NoMark, Texts.Get("terrain.noMark", ("number", number)));
}
