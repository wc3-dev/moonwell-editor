using System.Globalization;
using System.Numerics;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.MapScript;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using Color = System.Drawing.Color;

namespace MoonwellEditor.Terrain;

/// <summary>A new region, or what to change of one; what is null stays as it is, or is as World Editor makes a new one.</summary>
/// <param name="Number">The region's number; null for a new one, which needs all four edges.</param>
/// <param name="Left">Its left edge. All edges go to the grid regions lie on (<c>ToolRules.RegionGrid</c>).</param>
/// <param name="Bottom">Its bottom edge.</param>
/// <param name="Right">Its right edge.</param>
/// <param name="Top">Its top edge.</param>
/// <param name="Name">Its name. The triggers and the script that use it do not follow.</param>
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
/// <param name="Name">Its name. The triggers and the script that use it do not follow.</param>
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
        var region = args.Number is { } number ? Copies.Of(all.Find(number) ?? throw NoMark(number)) : NewRegion(all);
        Taken(all, args.Number, args.Name ?? region.Name, each => each.Name, TriggerNames.Region);
        region.Name = args.Name ?? region.Name;
        if ((args.Left ?? args.Bottom ?? args.Right ?? args.Top) != null || args.Number == null)
        {
            var (left, right) = Edges(args.Left ?? region.Left, args.Right ?? region.Right);
            var (bottom, top) = Edges(args.Bottom ?? region.Bottom, args.Top ?? region.Top);
            (region.Left, region.Bottom, region.Right, region.Top) = (left, bottom, right, top);
        }

        region.Color = args.Color is { } color
            ? Color.FromArgb(255, (color >> 16) & 255, (color >> 8) & 255, color & 255)
            : region.Color;
        region.WeatherType = args.Weather is { } weather ? edit.State.Types.Weather(weather) : region.WeatherType;
        region.AmbientSound = args.Sound ?? region.AmbientSound;
        return Put(args.Number, region, edit.Set, edit.Add);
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
            _ = edit.State.Regions.Find(region) ?? throw NoMark(region);
            edit.Set(region, (Region?)null);
        }

        foreach (var camera in args.Cameras.Distinct())
        {
            _ = edit.State.Cameras.Find(camera) ?? throw NoMark(camera);
            edit.Set(camera, (Camera?)null);
        }
    }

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

    private static Region NewRegion(Numbered<Region> all) => new()
    {
        Name = FreeName(all.All.Values.Select(region => region.Name), "Region {0:000}", 0),
        CreationNumber = all.All.Values.Select(region => region.CreationNumber).DefaultIfEmpty(-1).Max() + 1,
        WeatherType = WeatherType.None,
        AmbientSound = string.Empty,
        Color = RegionColors[all.All.Count % RegionColors.Length],
        AlphaTileMinimapColor = Color.FromArgb(0, 0, 0, 0),
    };

    // A new camera looks as the game's does.
    private static Camera NewCamera(Numbered<Camera> all) => new()
    {
        Name = FreeName(all.All.Values.Select(camera => camera.Name), "Camera {0:000}", 1),
        Rotation = 90,
        AngleOfAttack = 304,
        TargetDistance = 1650,
        FieldOfView = 70,
        FarClippingPlane = 5000,
        NearClippingPlane = 16,
        DofScale = 0.01f,
    };

    // The two edges on the grid, whichever is the first.
    private static (float Low, float High) Edges(float one, float other)
    {
        var (low, high) = (OnGrid(Math.Min(one, other)), OnGrid(Math.Max(one, other)));
        return high - low >= ToolRules.RegionGrid
            ? (low, high)
            : throw new RefusedException(
                TerrainError.BadSize, Texts.Get("terrain.regionTooSmall", ("least", ToolRules.RegionGrid)));

        static float OnGrid(float edge) => MathF.Round(edge / ToolRules.RegionGrid) * ToolRules.RegionGrid;
    }

    // Refuses no name, and one that the triggers could not tell from another's.
    private static void Taken<T>(Numbered<T> all, int? number, string name, Func<T, string> named, Func<string, string> trigger)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new RefusedException(TerrainError.MarkName, Texts.Get("terrain.noName"));
        }

        var own = number is { } known ? named(all.Find(known)!) : null;
        if (name != own && all.All.Any(each => each.Key != number && trigger(named(each.Value)) == trigger(name)))
        {
            throw new RefusedException(TerrainError.MarkName, Texts.Get("terrain.nameTaken", ("name", name)));
        }
    }

    // The first name with a number from `first` on that none has.
    private static string FreeName(IEnumerable<string> names, string format, int first)
    {
        var taken = names.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return Enumerable.Range(first, taken.Count + 1)
            .Select(number => string.Format(CultureInfo.InvariantCulture, format, number)).First(name => !taken.Contains(name));
    }

    private static float? Degrees(float? value) => value is { } angle ? ((angle % 360f) + 360f) % 360f : null;

    private static RefusedException NoMark(int number) =>
        new(TerrainError.NoMark, Texts.Get("terrain.noMark", ("number", number)));
}
