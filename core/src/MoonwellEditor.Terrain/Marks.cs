using MoonwellEditor.MapScript;
using War3Net.Build.Environment;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain;

/// <summary>A region, as the view draws and picks it.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Ref">The name triggers use for it, <c>gg_rct_Spawn</c>.</param>
/// <param name="Left">Its left edge.</param>
/// <param name="Bottom">Its bottom edge.</param>
/// <param name="Right">Its right edge.</param>
/// <param name="Top">Its top edge.</param>
/// <param name="Color">Its colour, 0xRRGGBB.</param>
/// <param name="Creation">Its creation number, which a waygate names.</param>
/// <param name="Weather">Its weather effect's id, <c>RAhr</c>; empty for none.</param>
/// <param name="Sound">The name of its ambient sound, one of the map's sounds; empty for none.</param>
public sealed record RegionMark(
    string Name,
    string Ref,
    float Left,
    float Bottom,
    float Right,
    float Top,
    int Color,
    int Creation = 0,
    string Weather = "",
    string Sound = "")
{
    /// <summary>The regions of a map's file.</summary>
    internal static IReadOnlyList<RegionMark> Of(MapRegions? regions) =>
    [
        .. (regions?.Regions ?? []).Select(region => new RegionMark(
            region.Name,
            TriggerNames.Region(region.Name),
            region.Left,
            region.Bottom,
            region.Right,
            region.Top,
            region.Color.ToArgb() & 0xFFFFFF,
            region.CreationNumber,
            region.WeatherType == 0 ? "" : ((int)region.WeatherType).ToRawcode(),
            region.AmbientSound ?? "")),
    ];
}

/// <summary>A camera, as the view draws and picks it.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Ref">The name triggers use for it, <c>gg_cam_Intro</c>.</param>
/// <param name="X">The x it looks at.</param>
/// <param name="Y">The y it looks at.</param>
/// <param name="Z">Its height offset.</param>
/// <param name="Rotation">Its rotation in degrees.</param>
/// <param name="AngleOfAttack">Its angle of attack in degrees.</param>
/// <param name="Distance">Its distance from what it looks at.</param>
/// <param name="FieldOfView">Its field of view in degrees.</param>
/// <param name="Roll">Its roll in degrees.</param>
/// <param name="FarZ">How far it sees.</param>
/// <param name="NearZ">How near it sees.</param>
/// <param name="LocalPitch">Its pitch about itself, in degrees.</param>
/// <param name="LocalYaw">Its yaw about itself, in degrees.</param>
/// <param name="LocalRoll">Its roll about itself, in degrees.</param>
public sealed record CameraMark(
    string Name,
    string Ref,
    float X,
    float Y,
    float Z,
    float Rotation,
    float AngleOfAttack,
    float Distance,
    float FieldOfView,
    float Roll = 0,
    float FarZ = 5000,
    float NearZ = 16,
    float LocalPitch = 0,
    float LocalYaw = 0,
    float LocalRoll = 0)
{
    /// <summary>The cameras of a map's file.</summary>
    internal static IReadOnlyList<CameraMark> Of(MapCameras? cameras) =>
    [
        .. (cameras?.Cameras ?? []).Select(camera => new CameraMark(
            camera.Name,
            TriggerNames.Camera(camera.Name),
            camera.TargetPosition.X,
            camera.TargetPosition.Y,
            camera.ZOffset,
            camera.Rotation,
            camera.AngleOfAttack,
            camera.TargetDistance,
            camera.FieldOfView,
            camera.Roll,
            camera.FarClippingPlane,
            camera.NearClippingPlane,
            camera.LocalPitch,
            camera.LocalYaw,
            camera.LocalRoll)),
    ];
}
