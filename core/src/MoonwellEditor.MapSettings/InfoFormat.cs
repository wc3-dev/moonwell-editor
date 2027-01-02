using System.Drawing;
using MoonwellEditor.Files;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.MapSettings;

/// <summary>
/// The format of the map's info. World Editor writes its latest at each save; here a map gets that once it is given a setting that its own
/// has no place for.
/// </summary>
internal static class InfoFormat
{
    /// <summary>The format of World Editor 3.0.1.</summary>
    public const MapInfoFormatVersion Latest = MapInfoFormatVersion.v39;

    private const int EditorVersion = 7003;

    // The camera's target keeps so many tiles inside the playable area, as in MapSize.SetPlayable.
    private const int CameraInX = 4;
    private const int CameraInY = 2;
    private const float TileSize = 128f;

    private static readonly Version GameVersion = new(3, 0, 1, 24371);

    /// <summary>
    /// Gives an info the latest format, with what World Editor gives a map that has no such setting yet (3.0.1, seen on a map in format 31,
    /// 2026-12-31). It gives the crest of the loading screen Forsaken, which counts for nothing as long as the map has the game's own
    /// screen; here it is none, as in a new map.
    /// </summary>
    public static void Raise(MapInfo info, IMapStore store)
    {
        var from = info.FormatVersion;
        if (from >= Latest)
        {
            return;
        }

        if (from < MapInfoFormatVersion.v23)
        {
            info.CameraBoundsComplements ??= MarginsOf(info, store);
            info.LoadingScreenBackgroundNumber = from >= MapInfoFormatVersion.v18 ? info.CampaignBackgroundNumber : InfoSettings.NoScreen;
            info.LoadingScreenPath ??= "";
            info.PrologueScreenPath ??= "";
            info.GameDataSet = GameDataSet.Default;
            (info.FogStyle, info.FogStartZ, info.FogEndZ, info.FogDensity) = (FogStyle.Linear, 3000, 5000, 0.5f);
            info.FogColor = Color.FromArgb(byte.MaxValue, 0, 0, 0);
            info.SoundEnvironment = "";
            info.LightEnvironment = Tileset.Unspecified;
            info.WaterTintingColor = Color.FromArgb(byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue);
        }

        if (from < MapInfoFormatVersion.v31)
        {
            info.SupportedModes = SupportedModes.SD | SupportedModes.HD;
            info.GameDataVersion = MapOptions.VersionOf(store, info);
        }

        if (from < MapInfoFormatVersion.v32)
        {
            (info.ForceDefaultCameraZoom, info.ForceMaxCameraZoom) = (InfoSettings.Zoom, InfoSettings.Zoom);
        }

        if (from < MapInfoFormatVersion.v33)
        {
            info.ForceMinCameraZoom = InfoSettings.Zoom;
        }

        (info.FogHeightStart, info.FogHeightEnd, info.FogMaxOpacity, info.FogDrawFogOverSky) = (0, 0, 1, 0);
        (info.FogLinearStart, info.FogLinearEnd) = (InfoSettings.LinearFog, InfoSettings.LinearFog);
        (info.HDWaterMinOpacity, info.HDWaterMaxOpacity, info.HDWaterReflectivity, info.HDWaterEmissivity) = (0, 100, 10, 0);
        (info.HDWaterEdgeSoftness, info.HDWaterWavesVertexDisplacement, info.HDWaterWavesNormalMapStrength) = (50, 20, 100);
        info.HDWaterEnvmapReflectivity = 100;
        info.HDWaterOverrideColor = Color.FromArgb(0, 0, 0, 0);
        info.AlphaTileMinimapColor = Color.FromArgb(byte.MaxValue, byte.MaxValue, byte.MaxValue, byte.MaxValue);
        info.RaceHud = PlayerRaceHud.Selectable;
        info.Players.ForEach(player => player.RaceHud = PlayerRaceHud.Selectable);

        info.FormatVersion = Latest;
        info.EditorVersion = (EditorVersion)EditorVersion;
        info.GameVersion = GameVersion;
    }

    // An info before v15 has no margins; work them back out from CameraBounds and the terrain, the other way round from
    // MapSize.SetPlayable, and take zeros only when they do not add up with the playable size.
    private static RectangleMargins MarginsOf(MapInfo info, IMapStore store)
    {
        if (store.Read(MapEnvironment.FileName) is not { } bytes)
        {
            return new RectangleMargins(0, 0, 0, 0);
        }

        MapEnvironment terrain;
        try
        {
            using var reader = new BinaryReader(new MemoryStream(bytes));
            terrain = reader.ReadMapEnvironment();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return new RectangleMargins(0, 0, 0, 0);
        }

        var bounds = info.CameraBounds;
        if (Margin(bounds.BottomLeft.X - terrain.Left, CameraInX) is { } left
            && Margin(terrain.Right - bounds.TopRight.X, CameraInX) is { } right
            && Margin(bounds.BottomLeft.Y - terrain.Bottom, CameraInY) is { } bottom
            && Margin(terrain.Top - bounds.TopRight.Y, CameraInY) is { } top
            && (int)terrain.Width - left - right == info.PlayableMapAreaWidth
            && (int)terrain.Height - bottom - top == info.PlayableMapAreaHeight)
        {
            return new RectangleMargins(left, right, bottom, top);
        }

        return new RectangleMargins(0, 0, 0, 0);

        static int? Margin(float span, int inset)
        {
            var tiles = (span / TileSize) - inset;
            if (!float.IsFinite(tiles))
            {
                return null;
            }

            var whole = (int)MathF.Round(tiles);
            return whole >= 0 && MathF.Abs(tiles - whole) < 0.001f ? whole : null;
        }
    }
}
