using System.Drawing;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using War3Net.Build.Common;
using War3Net.Build.Info;
using War3Net.Common.Extensions;
using static MoonwellEditor.MapSettings.SettingValues;
using MapInfo = War3Net.Build.Info.MapInfo;
using MapSetting = MoonwellEditor.MapSettings.InfoSetting<War3Net.Build.Info.MapInfo, War3Net.Build.Info.MapInfoFormatVersion>;

namespace MoonwellEditor.MapSettings;

/// <summary>
/// The settings in the map's info that are single values: all that World Editor has on the pages Description, Options, Water and Loading
/// Screen of its map properties (3.0.1), and the prologue that older maps have.
/// </summary>
internal static class InfoSettings
{
    /// <summary>The number of a map's loading screen that has none of the game's: the common one, or a file.</summary>
    public const int NoScreen = -1;

    /// <summary>What the choice of a loading screen is for one from a file.</summary>
    public const string ScreenFile = "file";

    /// <summary>The camera's zoom that World Editor has in each box for one, and the least it takes there.</summary>
    public const int Zoom = 1250;

    /// <summary>Where linear fog starts and ends in World Editor's boxes.</summary>
    public const float LinearFog = 10000;

    // How far away or up World Editor lets the fog be.
    private const double Far = 100000;

    private const string None = "";
    private const string White = "#ffffff";
    private const string Black = "#000000";

    private const MapInfoFormatVersion WithEnvironment = MapInfoFormatVersion.v23;
    private const MapInfoFormatVersion WithWeather = MapInfoFormatVersion.v25;
    private const MapInfoFormatVersion WithLanguage = MapInfoFormatVersion.v28;
    private const MapInfoFormatVersion WithModes = MapInfoFormatVersion.v31;
    private const MapInfoFormatVersion WithZoom = MapInfoFormatVersion.v32;
    private const MapInfoFormatVersion WithLeastZoom = MapInfoFormatVersion.v33;

    /// <summary>The description that the players see before the game.</summary>
    public static IReadOnlyList<MapSetting> Description { get; } = In(
        Texts.Get("mapSettings.description"),
        Text("name", Texts.Get("mapSettings.name"), 36, info => info.MapName, (info, text) => info.MapName = text) with
        {
            Default = Texts.Get("mapSettings.defaultName"),
        },
        Text("players", Texts.Get("mapSettings.players"), 16, info => info.RecommendedPlayers, (info, text) => info.RecommendedPlayers = text) with
        {
            Default = Texts.Get("mapSettings.defaultPlayers"),
        },
        Text("description", Texts.Get("mapSettings.description"), 256, info => info.MapDescription, (info, text) => info.MapDescription = text) with
        {
            Default = Texts.Get("mapSettings.defaultDescription"), Meta = Lines,
        },
        Text("author", Texts.Get("mapSettings.author"), 32, info => info.MapAuthor, (info, text) => info.MapAuthor = text) with
        {
            Default = Texts.Get("mapSettings.defaultAuthor"),
        });

    /// <summary>The options.</summary>
    public static IReadOnlyList<MapSetting> Options { get; } =
    [
        .. In(
            Texts.Get("mapSettings.gameData"),
            new MapSetting(
                "dataSet",
                Texts.Get("mapSettings.dataSet"),
                FieldType.Choice,
                info => Shown((int)(info.GameDataSet == GameDataSet.Unset ? GameDataSet.Default : info.GameDataSet)),
                (info, value) => info.GameDataSet = (GameDataSet)IntOf(value)) { Choice = SettingChoices.DataSet, From = WithEnvironment },
            new MapSetting(
                "dataVersion",
                Texts.Get("mapSettings.dataVersion"),
                FieldType.Choice,
                info => Shown((int)info.GameDataVersion),
                (info, value) => info.GameDataVersion = (GameDataVersion)IntOf(value))
            {
                Choice = SettingChoices.DataVersion, Default = Shown((int)GameDataVersion.ForsakenKingdom), From = WithModes,
            },
            new MapSetting(
                "language",
                Texts.Get("mapSettings.language"),
                FieldType.Choice,
                info => Shown((int)info.ScriptLanguage),
                (info, value) => info.ScriptLanguage = (ScriptLanguage)IntOf(value)) { Choice = SettingChoices.Language, From = WithLanguage },
            new MapSetting(
                "modes",
                Texts.Get("mapSettings.modes"),
                FieldType.Choice,
                info => Shown((int)Some(info.SupportedModes)),
                (info, value) => info.SupportedModes = Some((SupportedModes)IntOf(value)))
            {
                Choice = SettingChoices.Modes, Default = Shown((int)Some(0)), From = WithModes,
            }),
        .. In(
            Texts.Get("mapSettings.rules"),
            Flag("itemClassification", Texts.Get("mapSettings.itemClassification"), MapFlags.UseItemClassificationSystem) with { Default = "1" },
            Flag("accurateProbability", Texts.Get("mapSettings.accurateProbability"), MapFlags.AccurateProbabilityForCalculations),
            Flag("abilitySkin", Texts.Get("mapSettings.abilitySkin"), MapFlags.CustomAbilitySkin),
            Flag("noDenyIcon", Texts.Get("mapSettings.noDenyIcon"), MapFlags.DisableDenyIcon)),
        .. In(
            Texts.Get("mapSettings.minimap"),
            Flag("hideMinimap", Texts.Get("mapSettings.hideMinimap"), MapFlags.HideMinimapInPreviewScreens),
            Flag("maskedAreas", Texts.Get("mapSettings.maskedAreas"), MapFlags.MaskedAreasArePartiallyVisible) with { Default = "1" },
            Flag("dynamicMinimap", Texts.Get("mapSettings.dynamicMinimap"), MapFlags.DynamicMinimap) with { From = InfoFormat.Latest },
            Flag("alphaTileColor", Texts.Get("mapSettings.alphaTileColor"), MapFlags.HasAlphaTileDefaultMinimapColor) with { From = InfoFormat.Latest },
            Tint("alphaTileTint", Texts.Get("mapSettings.alphaTileTint"), info => info.AlphaTileMinimapColor, (info, color) => info.AlphaTileMinimapColor = color) with
            {
                Default = White, From = InfoFormat.Latest, Counts = info => info.MapFlags.HasFlag(MapFlags.HasAlphaTileDefaultMinimapColor),
            }),
        .. In(
            Texts.Get("mapSettings.environment"),
            new MapSetting(
                "weather",
                Texts.Get("mapSettings.weather"),
                FieldType.Choice,
                info => info.GlobalWeather == WeatherType.None ? None : ((int)info.GlobalWeather).ToRawcode(),
                (info, value) => info.GlobalWeather = value.Length == 0 ? WeatherType.None : (WeatherType)value.FromRawcode())
            {
                Choice = SettingChoices.Weather, Default = None, From = WithWeather,
            },
            new MapSetting(
                "soundEnvironment",
                Texts.Get("mapSettings.soundEnvironment"),
                FieldType.Choice,
                info => info.SoundEnvironment ?? None,
                (info, value) => info.SoundEnvironment = value) { Choice = SettingChoices.SoundEnvironment, Default = None, From = WithEnvironment },
            new MapSetting(
                "lightEnvironment",
                Texts.Get("mapSettings.lightEnvironment"),
                FieldType.Choice,
                info => info.LightEnvironment == Tileset.Unspecified ? None : ((char)info.LightEnvironment).ToString(),
                (info, value) => info.LightEnvironment = value.Length == 0 ? Tileset.Unspecified : (Tileset)value[0])
            {
                Choice = SettingChoices.LightEnvironment, Default = None, From = WithEnvironment,
            }),
        .. In(
            Texts.Get("mapSettings.fog"),
            Flag("fog", Texts.Get("mapSettings.useFog"), MapFlags.HasTerrainFog) with { From = WithEnvironment },
            OfFog(new MapSetting(
                "fogStyle",
                Texts.Get("mapSettings.fogStyle"),
                FieldType.Choice,
                info => Shown((int)info.FogStyle),
                (info, value) => info.FogStyle = (FogStyle)IntOf(value)) { Choice = SettingChoices.FogStyle }),
            OfFog(Tint("fogColor", Texts.Get("mapSettings.fogColor"), info => info.FogColor, (info, color) => info.FogColor = color)),
            OfFog(Real("fogStart", Texts.Get("mapSettings.fogStart"), 3000, info => info.FogStartZ, (info, value) => info.FogStartZ = value, 0, Far)),
            OfFog(Real("fogEnd", Texts.Get("mapSettings.fogEnd"), 5000, info => info.FogEndZ, (info, value) => info.FogEndZ = value, 0, Far)),
            OfFog(Real("fogDensity", Texts.Get("mapSettings.fogDensity"), 0.5f, info => info.FogDensity, (info, value) => info.FogDensity = value, 0, 100)),
            OfLateFog(new MapSetting(
                "fogOverSky",
                Texts.Get("mapSettings.fogOverSky"),
                FieldType.Bool,
                info => info.FogDrawFogOverSky == 0 ? "0" : "1",
                (info, value) => info.FogDrawFogOverSky = IntOf(value))),
            OfLateFog(Real("fogHeightStart", Texts.Get("mapSettings.fogHeightStart"), 0, info => info.FogHeightStart, (info, value) => info.FogHeightStart = value, -Far, Far)),
            OfLateFog(Real("fogHeightEnd", Texts.Get("mapSettings.fogHeightEnd"), 0, info => info.FogHeightEnd, (info, value) => info.FogHeightEnd = value, -Far, Far)),
            OfLateFog(Real("fogLinearStart", Texts.Get("mapSettings.fogLinearStart"), LinearFog, info => info.FogLinearStart, (info, value) => info.FogLinearStart = value, 0, Far)),
            OfLateFog(Real("fogLinearEnd", Texts.Get("mapSettings.fogLinearEnd"), LinearFog, info => info.FogLinearEnd, (info, value) => info.FogLinearEnd = value, 0, Far)),
            OfLateFog(Real("fogOpacity", Texts.Get("mapSettings.fogOpacity"), 1, info => info.FogMaxOpacity, (info, value) => info.FogMaxOpacity = value, 0, 1))),
        .. In(
            Texts.Get("mapSettings.camera"),
            Flag("defaultZoom", Texts.Get("mapSettings.defaultZoom"), MapFlags.ForceDefaultCameraZoom) with { From = WithZoom },
            ZoomOf("defaultZoomDistance", Texts.Get("mapSettings.defaultZoomDistance"), MapFlags.ForceDefaultCameraZoom, info => info.ForceDefaultCameraZoom, (info, value) => info.ForceDefaultCameraZoom = value),
            Flag("minZoom", Texts.Get("mapSettings.minZoom"), MapFlags.ForceMinCameraZoom) with { From = WithLeastZoom },
            ZoomOf("minZoomDistance", Texts.Get("mapSettings.minZoomDistance"), MapFlags.ForceMinCameraZoom, info => info.ForceMinCameraZoom, (info, value) => info.ForceMinCameraZoom = value) with
            {
                From = WithLeastZoom,
            },
            Flag("maxZoom", Texts.Get("mapSettings.maxZoom"), MapFlags.ForceMaxCameraZoom) with { From = WithZoom },
            ZoomOf("maxZoomDistance", Texts.Get("mapSettings.maxZoomDistance"), MapFlags.ForceMaxCameraZoom, info => info.ForceMaxCameraZoom, (info, value) => info.ForceMaxCameraZoom = value)),
    ];

    /// <summary>The look of the water.</summary>
    public static IReadOnlyList<MapSetting> Water { get; } =
    [
        .. In(
            Texts.Get("mapSettings.waves"),
            Flag("cliffWaves", Texts.Get("mapSettings.cliffWaves"), MapFlags.ShowWaterWavesOnCliffShores) with { Default = "1" },
            Flag("rollingWaves", Texts.Get("mapSettings.rollingWaves"), MapFlags.ShowWaterWavesOnRollingShores) with { Default = "1" }),
        .. In(
            Texts.Get("mapSettings.waterColor"),

            // Each of the two colors turns the other off.
            Flag("waterTint", Texts.Get("mapSettings.waterTint"), MapFlags.HasWaterTintingColor, MapFlags.HasWaterColorHD) with { From = WithEnvironment },
            Tint("waterTintColor", Texts.Get("mapSettings.waterTintColor"), info => info.WaterTintingColor, (info, color) => info.WaterTintingColor = color) with
            {
                Default = White, From = WithEnvironment, Counts = info => info.MapFlags.HasFlag(MapFlags.HasWaterTintingColor),
            },
            Flag("waterOverride", Texts.Get("mapSettings.waterOverride"), MapFlags.HasWaterColorHD, MapFlags.HasWaterTintingColor) with { From = InfoFormat.Latest },
            Tint("waterOverrideColor", Texts.Get("mapSettings.waterOverrideColor"), info => info.HDWaterOverrideColor, (info, color) => info.HDWaterOverrideColor = OfFlag(info, MapFlags.HasWaterColorHD, color)) with
            {
                From = InfoFormat.Latest, Counts = info => info.MapFlags.HasFlag(MapFlags.HasWaterColorHD),
            }),
        .. In(
            Texts.Get("mapSettings.waterHd"),
            Percent("waterMinOpacity", Texts.Get("mapSettings.waterMinOpacity"), 0, info => info.HDWaterMinOpacity, (info, value) => info.HDWaterMinOpacity = value),
            Percent("waterMaxOpacity", Texts.Get("mapSettings.waterMaxOpacity"), 100, info => info.HDWaterMaxOpacity, (info, value) => info.HDWaterMaxOpacity = value),
            Percent("waterReflectivity", Texts.Get("mapSettings.waterReflectivity"), 10, info => info.HDWaterReflectivity, (info, value) => info.HDWaterReflectivity = value),
            Percent("waterEnvmap", Texts.Get("mapSettings.waterEnvmap"), 100, info => info.HDWaterEnvmapReflectivity, (info, value) => info.HDWaterEnvmapReflectivity = value),
            Percent("waterEmissivity", Texts.Get("mapSettings.waterEmissivity"), 0, info => info.HDWaterEmissivity, (info, value) => info.HDWaterEmissivity = value),
            Percent("waterEdge", Texts.Get("mapSettings.waterEdge"), 50, info => info.HDWaterEdgeSoftness, (info, value) => info.HDWaterEdgeSoftness = value),
            Percent("waterDisplacement", Texts.Get("mapSettings.waterDisplacement"), 20, info => info.HDWaterWavesVertexDisplacement, (info, value) => info.HDWaterWavesVertexDisplacement = value),
            Percent("waterNormals", Texts.Get("mapSettings.waterNormals"), 100, info => info.HDWaterWavesNormalMapStrength, (info, value) => info.HDWaterWavesNormalMapStrength = value)),
    ];

    /// <summary>The loading screen, and the prologue where a map has one: World Editor has no page for it any more.</summary>
    public static IReadOnlyList<MapSetting> LoadingScreen { get; } =
    [
        .. In(
            Texts.Get("mapSettings.loadingScreen"),
            new MapSetting("screen", Texts.Get("mapSettings.screen"), FieldType.Choice, ScreenOf, SetScreen)
            {
                Choice = SettingChoices.LoadingScreen, Default = Shown(NoScreen),
            },
            new MapSetting(
                "screenFile",
                Texts.Get("mapSettings.screenFile"),
                FieldType.String,
                info => info.LoadingScreenPath ?? "",
                (info, path) => SetScreen(info, path.Length > 0 ? NoScreen : info.LoadingScreenBackgroundNumber, path)) { Asset = AssetKind.Model, Default = "", From = WithEnvironment },
            Text("screenTitle", Texts.Get("mapSettings.screenTitle"), 32, info => info.LoadingScreenTitle, (info, text) => info.LoadingScreenTitle = text),
            Text("screenSubtitle", Texts.Get("mapSettings.screenSubtitle"), 48, info => info.LoadingScreenSubtitle, (info, text) => info.LoadingScreenSubtitle = text),
            Text("screenText", Texts.Get("mapSettings.screenText"), 2048, info => info.LoadingScreenText, (info, text) => info.LoadingScreenText = text) with { Meta = Lines },
            new MapSetting(
                "crest",
                Texts.Get("mapSettings.crest"),
                FieldType.Choice,
                info => Shown((int)info.RaceHud),
                (info, value) => info.RaceHud = HasCommonScreen(info) ? info.RaceHud : (PlayerRaceHud)IntOf(value))
            {
                Choice = SettingChoices.Crest,
                Default = Shown((int)PlayerRaceHud.Selectable),
                From = InfoFormat.Latest,

                // The game's common screen has none.
                Counts = info => !HasCommonScreen(info),
            }),
        .. In(
            Texts.Get("mapSettings.prologue"),
            OfPrologue(new MapSetting(
                "prologueFile",
                Texts.Get("mapSettings.screenFile"),
                FieldType.String,
                info => info.PrologueScreenPath ?? "",
                (info, path) => info.PrologueScreenPath = path) { Asset = AssetKind.Model, Default = "", From = WithEnvironment }),
            OfPrologue(Text("prologueTitle", Texts.Get("mapSettings.screenTitle"), 32, info => info.PrologueScreenTitle, (info, text) => info.PrologueScreenTitle = text)),
            OfPrologue(Text("prologueSubtitle", Texts.Get("mapSettings.screenSubtitle"), 48, info => info.PrologueScreenSubtitle, (info, text) => info.PrologueScreenSubtitle = text)),
            OfPrologue(Text("prologueText", Texts.Get("mapSettings.screenText"), 2048, info => info.PrologueScreenText, (info, text) => info.PrologueScreenText = text) with { Meta = Lines })),
    ];

    private static MapSetting[] In(string category, params MapSetting[] settings) => [.. settings.Select(setting => setting with { Category = category })];

    private static MapSetting Text(string id, string label, int most, Func<MapInfo, string?> get, Action<MapInfo, string> set) =>
        new(id, label, FieldType.String, info => get(info) ?? "", set) { InStrings = true, MaxLength = most, Default = "" };

    // World Editor has a map with none for one with the first two.
    private static SupportedModes Some(SupportedModes modes) => modes == 0 ? SupportedModes.SD | SupportedModes.HD : modes;

    private static MapSetting Flag(string id, string label, MapFlags flag, MapFlags off = 0) => new(
        id,
        label,
        FieldType.Bool,
        info => info.MapFlags.HasFlag(flag) ? "1" : "0",
        (info, value) => info.MapFlags = value == "1" ? (info.MapFlags | flag) & ~off : info.MapFlags & ~flag);

    private static MapSetting Real(string id, string label, float standard, Func<MapInfo, float> get, Action<MapInfo, float> set, double least, double most) =>
        new(id, label, FieldType.Float, info => Shown(get(info)), (info, value) => set(info, FloatOf(value)))
        {
            Default = Shown(standard), Min = least, Max = most,
        };

    private static MapSetting Tint(string id, string label, Func<MapInfo, Color> get, Action<MapInfo, Color> set) =>
        new(id, label, FieldType.String, info => Shown(get(info)), (info, value) => set(info, ColorOf(value))) { Default = Black, Meta = SettingValues.Color };

    // World Editor has the standard color of one that is off as one that lets all through.
    private static Color OfFlag(MapInfo info, MapFlags flag, Color color) =>
        info.MapFlags.HasFlag(flag) ? color : System.Drawing.Color.FromArgb(0, color);

    private static MapSetting Percent(string id, string label, int standard, Func<MapInfo, int> get, Action<MapInfo, int> set) =>
        new(id, label, FieldType.Int, info => Shown(get(info)), (info, value) => set(info, IntOf(value)))
        {
            Default = Shown(standard), Min = 0, Max = 100, From = InfoFormat.Latest,
        };

    private static MapSetting ZoomOf(string id, string label, MapFlags flag, Func<MapInfo, int> get, Action<MapInfo, int> set) =>
        new(id, label, FieldType.Int, info => Shown(get(info)), (info, value) => set(info, IntOf(value)))
        {
            Default = Shown(Zoom), Min = Zoom, Max = 3000, From = WithZoom, Counts = info => info.MapFlags.HasFlag(flag),
        };

    private static MapSetting OfFog(MapSetting setting) =>
        setting with { From = WithEnvironment, Counts = info => info.MapFlags.HasFlag(MapFlags.HasTerrainFog) };

    private static MapSetting OfLateFog(MapSetting setting) => OfFog(setting) with { From = InfoFormat.Latest };

    private static MapSetting OfPrologue(MapSetting setting) => setting with
    {
        Counts = info => new[] { info.PrologueScreenPath, info.PrologueScreenTitle, info.PrologueScreenSubtitle, info.PrologueScreenText }
            .Any(value => !string.IsNullOrEmpty(value)),
    };

    // Which of the game's screens a map has. One of Reign of Chaos has it in a place of its own.
    private static string ScreenOf(MapInfo info) =>
        info.FormatVersion < WithEnvironment ? Shown(info.CampaignBackgroundNumber)
        : string.IsNullOrEmpty(info.LoadingScreenPath) ? Shown(info.LoadingScreenBackgroundNumber)
        : ScreenFile;

    private static void SetScreen(MapInfo info, string value)
    {
        if (value == ScreenFile)
        {
            // It is offered only where the map has one, which the next setting says.
            return;
        }

        if (info.FormatVersion < WithEnvironment)
        {
            info.CampaignBackgroundNumber = IntOf(value);
            return;
        }

        SetScreen(info, IntOf(value), "");
    }

    // World Editor gives a map with the common screen the last of the crests, which none then shows. Another screen starts without one.
    private static void SetScreen(MapInfo info, int number, string path)
    {
        var had = HasCommonScreen(info);
        (info.LoadingScreenBackgroundNumber, info.LoadingScreenPath) = (number, path);
        info.RaceHud = HasCommonScreen(info) ? PlayerRaceHud.Forsaken : had ? PlayerRaceHud.Selectable : info.RaceHud;
    }

    private static bool HasCommonScreen(MapInfo info) => ScreenOf(info) == Shown(NoScreen);
}
