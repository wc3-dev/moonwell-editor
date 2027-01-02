using System.Drawing;
using System.Globalization;
using War3Net.Build.Common;
using War3Net.Build.Info;
using War3Net.Common.Extensions;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.MapSettings.Tests;

/// <summary>Which field of the map's info has what, as the game and World Editor read it.</summary>
public sealed class InfoFieldTests : IDisposable
{
    private readonly SettingsMap _map = new();

    public void Dispose() => _map.Dispose();

    /// <summary>Each setting with a value that no other of its kind has, and the field that it is in.</summary>
    private static (SettingSheet Sheet, string Id, string Value, Func<MapInfo, object?> Field)[] Values { get; } =
    [
        (SettingSheet.Description, "name", "A name", info => info.MapName),
        (SettingSheet.Description, "players", "Some players", info => info.RecommendedPlayers),
        (SettingSheet.Description, "description", "A description", info => info.MapDescription),
        (SettingSheet.Description, "author", "An author", info => info.MapAuthor),
        (SettingSheet.Options, "dataSet", "1", info => (int)info.GameDataSet),
        (SettingSheet.Options, "dataVersion", "1", info => (int)info.GameDataVersion),
        (SettingSheet.Options, "modes", "4", info => (int)info.SupportedModes),
        (SettingSheet.Options, "alphaTileTint", "#010203", info => Hex(info.AlphaTileMinimapColor)),
        (SettingSheet.Options, "weather", "SNbs", info => ((int)info.GlobalWeather).ToRawcode()),
        (SettingSheet.Options, "soundEnvironment", "lake", info => info.SoundEnvironment),
        (SettingSheet.Options, "lightEnvironment", "A", info => (char)info.LightEnvironment),
        (SettingSheet.Options, "fogStyle", "2", info => (int)info.FogStyle),
        (SettingSheet.Options, "fogColor", "#020304", info => Hex(info.FogColor)),
        (SettingSheet.Options, "fogStart", "101", info => info.FogStartZ),
        (SettingSheet.Options, "fogEnd", "102", info => info.FogEndZ),
        (SettingSheet.Options, "fogDensity", "0.25", info => info.FogDensity),
        (SettingSheet.Options, "fogOverSky", "1", info => info.FogDrawFogOverSky),
        (SettingSheet.Options, "fogHeightStart", "103", info => info.FogHeightStart),
        (SettingSheet.Options, "fogHeightEnd", "104", info => info.FogHeightEnd),
        (SettingSheet.Options, "fogLinearStart", "105", info => info.FogLinearStart),
        (SettingSheet.Options, "fogLinearEnd", "106", info => info.FogLinearEnd),
        (SettingSheet.Options, "fogOpacity", "0.75", info => info.FogMaxOpacity),
        (SettingSheet.Options, "defaultZoomDistance", "1301", info => info.ForceDefaultCameraZoom),
        (SettingSheet.Options, "minZoomDistance", "1302", info => info.ForceMinCameraZoom),
        (SettingSheet.Options, "maxZoomDistance", "1303", info => info.ForceMaxCameraZoom),
        (SettingSheet.Water, "waterTintColor", "#030405", info => Hex(info.WaterTintingColor)),
        (SettingSheet.Water, "waterOverrideColor", "#040506", info => Hex(info.HDWaterOverrideColor)),
        (SettingSheet.Water, "waterMinOpacity", "21", info => info.HDWaterMinOpacity),
        (SettingSheet.Water, "waterMaxOpacity", "22", info => info.HDWaterMaxOpacity),
        (SettingSheet.Water, "waterReflectivity", "23", info => info.HDWaterReflectivity),
        (SettingSheet.Water, "waterEnvmap", "24", info => info.HDWaterEnvmapReflectivity),
        (SettingSheet.Water, "waterEmissivity", "25", info => info.HDWaterEmissivity),
        (SettingSheet.Water, "waterEdge", "26", info => info.HDWaterEdgeSoftness),
        (SettingSheet.Water, "waterDisplacement", "27", info => info.HDWaterWavesVertexDisplacement),
        (SettingSheet.Water, "waterNormals", "28", info => info.HDWaterWavesNormalMapStrength),
        (SettingSheet.LoadingScreen, "screen", "2", info => info.LoadingScreenBackgroundNumber),
        (SettingSheet.LoadingScreen, "screenTitle", "A title", info => info.LoadingScreenTitle),
        (SettingSheet.LoadingScreen, "screenSubtitle", "A subtitle", info => info.LoadingScreenSubtitle),
        (SettingSheet.LoadingScreen, "screenText", "A text", info => info.LoadingScreenText),
        (SettingSheet.LoadingScreen, "crest", "4", info => (int)info.RaceHud),
        (SettingSheet.LoadingScreen, "prologueFile", "Prologue.mdx", info => info.PrologueScreenPath),
        (SettingSheet.LoadingScreen, "prologueTitle", "A prologue", info => info.PrologueScreenTitle),
        (SettingSheet.LoadingScreen, "prologueSubtitle", "A prologue's subtitle", info => info.PrologueScreenSubtitle),
        (SettingSheet.LoadingScreen, "prologueText", "A prologue's text", info => info.PrologueScreenText),
    ];

    private static (SettingSheet Sheet, string Id, MapFlags Flag)[] Flags { get; } =
    [
        (SettingSheet.Options, "itemClassification", MapFlags.UseItemClassificationSystem),
        (SettingSheet.Options, "accurateProbability", MapFlags.AccurateProbabilityForCalculations),
        (SettingSheet.Options, "abilitySkin", MapFlags.CustomAbilitySkin),
        (SettingSheet.Options, "noDenyIcon", MapFlags.DisableDenyIcon),
        (SettingSheet.Options, "hideMinimap", MapFlags.HideMinimapInPreviewScreens),
        (SettingSheet.Options, "maskedAreas", MapFlags.MaskedAreasArePartiallyVisible),
        (SettingSheet.Options, "dynamicMinimap", MapFlags.DynamicMinimap),
        (SettingSheet.Options, "alphaTileColor", MapFlags.HasAlphaTileDefaultMinimapColor),
        (SettingSheet.Options, "fog", MapFlags.HasTerrainFog),
        (SettingSheet.Options, "defaultZoom", MapFlags.ForceDefaultCameraZoom),
        (SettingSheet.Options, "minZoom", MapFlags.ForceMinCameraZoom),
        (SettingSheet.Options, "maxZoom", MapFlags.ForceMaxCameraZoom),
        (SettingSheet.Water, "cliffWaves", MapFlags.ShowWaterWavesOnCliffShores),
        (SettingSheet.Water, "rollingWaves", MapFlags.ShowWaterWavesOnRollingShores),
        (SettingSheet.Water, "waterTint", MapFlags.HasWaterTintingColor),
        (SettingSheet.Water, "waterOverride", MapFlags.HasWaterColorHD),
    ];

    // The script's language and a screen from a file change more than one field, and have tests of their own.
    [Fact]
    public void Every_setting_is_listed_here()
    {
        string[] all =
        [
            .. InfoSettings.Description.Concat(InfoSettings.Options).Concat(InfoSettings.Water).Concat(InfoSettings.LoadingScreen)
                .Select(setting => setting.Id).Except(["language", "screenFile"]),
        ];

        Assert.Equal(all.Order(), Values.Select(each => each.Id).Concat(Flags.Select(each => each.Id)).Order());
    }

    [Fact]
    public void Every_setting_is_in_its_own_field()
    {
        // Each color of the water turns the other off, and the later one's is the one that counts.
        foreach (var (sheet, id) in new[] { (SettingSheet.Options, "fog"), (SettingSheet.Water, "waterOverride") })
        {
            _map.Set(sheet, id, "1");
        }

        foreach (var (sheet, id, value, _) in Values)
        {
            _map.Set(sheet, id, value);
        }

        _map.Save();

        Assert.All(Values, each => Assert.Equal(each.Value, _map.Map.Strings.Shown(Said(each.Field(_map.Info)))));
    }

    [Fact]
    public void Every_switch_is_a_flag_of_its_own()
    {
        var before = _map.Info.MapFlags;
        Assert.All(Flags, each =>
        {
            _map.Set(each.Sheet, each.Id, before.HasFlag(each.Flag) ? "0" : "1");
            Assert.Equal(each.Flag, _map.Info.MapFlags ^ before);
            Assert.True(_map.Map.Undo());
        });
    }

    private static string Hex(Color color) => $"#{color.R:x2}{color.G:x2}{color.B:x2}";

    private static string Said(object? value) => value is IFormattable number ? number.ToString(null, CultureInfo.InvariantCulture) : $"{value}";
}
