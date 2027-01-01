using System.Drawing;
using MoonwellEditor.Files;
using War3Net.Build.Common;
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
            info.CameraBoundsComplements ??= new RectangleMargins(0, 0, 0, 0);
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
}
