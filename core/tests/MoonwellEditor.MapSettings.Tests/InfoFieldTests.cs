using System.Collections;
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

    // World Editor gives a map that has no such setting yet these (3.0.1, seen on a map in format 31, 2026-12-31), but for the crests.
    [Theory]
    [InlineData(MapInfoFormatVersion.v18)]
    [InlineData(MapInfoFormatVersion.v25)]
    public void An_older_info_that_gets_the_latest_format_keeps_all_that_it_has(MapInfoFormatVersion format)
    {
        _map.PutInfo(info =>
        {
            (info.FormatVersion, info.EditorVersion, info.MapVersion) = (format, (EditorVersion)6059, 12);
            (info.MapName, info.MapAuthor, info.MapDescription, info.RecommendedPlayers) = ("A name", "An author", "A description", "Some");
            info.MapFlags |= MapFlags.HasTerrainFog | MapFlags.HideMinimapInPreviewScreens;
            (info.CampaignBackgroundNumber, info.LoadingScreenBackgroundNumber, info.LoadingScreenPath) = (4, 5, "Screen.mdx");
            (info.LoadingScreenTitle, info.LoadingScreenSubtitle, info.LoadingScreenText) = ("A title", "A subtitle", "A text");
            (info.PrologueScreenTitle, info.PrologueScreenSubtitle, info.PrologueScreenText) = ("Before", "Before it", "Before that");
            (info.PrologueScreenPath, info.GameDataSet, info.GlobalWeather) = ("Prologue.mdx", GameDataSet.Melee, (WeatherType)"SNbs".FromRawcode());
            (info.FogStyle, info.FogStartZ, info.FogEndZ, info.FogDensity) = (FogStyle.Exponential1, 101, 102, 0.25f);
            (info.FogColor, info.WaterTintingColor) = (Color.FromArgb(4, 1, 2, 3), Color.FromArgb(8, 5, 6, 7));
            (info.SoundEnvironment, info.LightEnvironment) = ("lake", Tileset.Ashenvale);
            info.Players[0].AllyHighPriorityFlags[3] = true;
        });
        var expected = FieldsOf(_map.Info);
        void Gets(string field, string value) => expected[field] = value;
        if (format == MapInfoFormatVersion.v18)
        {
            Gets(nameof(MapInfo.CampaignBackgroundNumber), "0");
            Gets(nameof(MapInfo.LoadingScreenBackgroundNumber), "4");
            Gets(nameof(MapInfo.FogStartZ), "3000");
            Gets(nameof(MapInfo.FogEndZ), "5000");
            Gets(nameof(MapInfo.FogDensity), "0.5");
            Gets(nameof(MapInfo.FogColor), "#ff000000");
            Gets(nameof(MapInfo.WaterTintingColor), "#ffffffff");
        }

        Gets(nameof(MapInfo.FormatVersion), "v39");
        Gets(nameof(MapInfo.EditorVersion), "7003");
        Gets(nameof(MapInfo.GameVersion), "3.0.1.24371");
        Gets(nameof(MapInfo.SupportedModes), "SD, HD");
        Gets(nameof(MapInfo.GameDataVersion), "TFT");
        Gets(nameof(MapInfo.ForceDefaultCameraZoom), "1250");
        Gets(nameof(MapInfo.ForceMinCameraZoom), "1250");
        Gets(nameof(MapInfo.ForceMaxCameraZoom), "1250");
        Gets(nameof(MapInfo.FogLinearStart), "10000");
        Gets(nameof(MapInfo.FogLinearEnd), "10000");
        Gets(nameof(MapInfo.FogMaxOpacity), "1");
        Gets(nameof(MapInfo.HDWaterMaxOpacity), "100");
        Gets(nameof(MapInfo.HDWaterReflectivity), "10");
        Gets(nameof(MapInfo.HDWaterEdgeSoftness), "50");
        Gets(nameof(MapInfo.HDWaterWavesVertexDisplacement), "20");
        Gets(nameof(MapInfo.HDWaterWavesNormalMapStrength), "100");
        Gets(nameof(MapInfo.HDWaterEnvmapReflectivity), "100");
        Gets(nameof(MapInfo.AlphaTileMinimapColor), "#ffffffff");
        Gets(nameof(MapInfo.RaceHud), "Selectable");
        Gets(nameof(MapInfo.Players), expected[nameof(MapInfo.Players)].Replace("RaceHud 0", "RaceHud Selectable", StringComparison.Ordinal));

        // The one that raises it goes back to what such a map has.
        _map.Set(SettingSheet.Water, "waterEdge", "40");
        _map.Set(SettingSheet.Water, "waterEdge", "50");
        _map.Save();

        Assert.Equal(expected.Select(field => $"{field.Key}: {field.Value}"), FieldsOf(_map.Info).Select(field => $"{field.Key}: {field.Value}"));
    }

    private static string Hex(Color color) => $"#{color.R:x2}{color.G:x2}{color.B:x2}";

    private static Dictionary<string, string> FieldsOf(object info) => info.GetType().GetProperties()
        .Where(property => property.GetIndexParameters().Length == 0)
        .ToDictionary(property => property.Name, property => Said(property.GetValue(info)));

    private static string Said(object? value) => value switch
    {
        null => "",
        string text => text,
        Color color => $"#{color.ToArgb():x8}",
        Bitmask32 mask => $"#{(int)mask:x8}",
        IEnumerable all => string.Join("; ", all.Cast<object>().Select(Said)),
        IFormattable number => number.ToString(null, CultureInfo.InvariantCulture),
        _ when value.GetType().Namespace!.StartsWith("War3Net", StringComparison.Ordinal) =>
            string.Join(", ", FieldsOf(value).Select(field => $"{field.Key} {field.Value}")),
        _ => value.ToString()!,
    };
}
