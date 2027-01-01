using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.MapSettings;
using War3Net.Build.Info;
using CampaignSetting = MoonwellEditor.MapSettings.InfoSetting<War3Net.Build.Info.CampaignInfo, War3Net.Build.Info.CampaignInfoFormatVersion>;
using static MoonwellEditor.MapSettings.SettingValues;

namespace MoonwellEditor.Campaigns;

/// <summary>
/// The settings of a campaign that are single values: what World Editor has on the pages General and Loading Screen of its Campaign Editor
/// (3.0.1).
/// </summary>
internal static class CampaignSettings
{
    /// <summary>What a choice is for something from a file.</summary>
    public const string File = "file";

    /// <summary>What the choice of a picture that is a map's starts with; the map's name goes on from it.</summary>
    public const string OfMap = "map:";

    /// <summary>What a choice is for nothing.</summary>
    public const string None = "";

    // The number of a screen or a sound of the game for none of them.
    private const int NoNumber = -1;

    /// <summary>Its texts and its picture.</summary>
    public static IReadOnlyList<CampaignSetting> General { get; } =
    [
        .. In(
            Texts.Get("campaign.description"),
            Text("name", Texts.Get("campaign.name"), info => info.CampaignName, (info, text) => info.CampaignName = text) with
            {
                Default = Texts.Get("campaign.defaultName"),
            },
            Text("difficulty", Texts.Get("campaign.difficulty"), info => info.CampaignDifficulty, (info, text) => info.CampaignDifficulty = text) with
            {
                Default = Texts.Get("campaign.defaultDifficulty"),
            },
            Text("author", Texts.Get("campaign.author"), info => info.CampaignAuthor, (info, text) => info.CampaignAuthor = text) with
            {
                Default = Texts.Get("campaign.defaultAuthor"),
            },
            Text("description", Texts.Get("campaign.description"), info => info.CampaignDescription, (info, text) => info.CampaignDescription = text) with
            {
                Default = Texts.Get("campaign.defaultDescription"), Meta = Lines,
            }),
        .. In(
            Texts.Get("campaign.options"),
            new CampaignSetting(
                "variableDifficulty",
                Texts.Get("campaign.variableDifficulty"),
                FieldType.Bool,
                info => info.CampaignFlags.HasFlag(CampaignFlags.VariableDifficultyLevels) ? "1" : "0",
                (info, value) => SetFlag(info, CampaignFlags.VariableDifficultyLevels, value == "1"))),
        .. In(
            Texts.Get("campaign.image"),
            new CampaignSetting("image", Texts.Get("campaign.image"), FieldType.Choice, ImageOf, SetImage)
            {
                Choice = CampaignChoices.Image, Default = None,
            },
            Of("imageFile", AssetKind.Texture, info => ImageOf(info) == File ? info.MinimapPath : "", (info, path) =>
            {
                SetFlag(info, CampaignFlags.UseMapMinimap, false);
                info.MinimapPath = path;
            }) with
            {
                Counts = info => ImageOf(info) is None or File,
            }),
    ];

    /// <summary>The screen that its buttons are on.</summary>
    public static IReadOnlyList<CampaignSetting> Screen { get; } =
    [
        .. In(
            Texts.Get("campaign.background"),
            new CampaignSetting(
                "background",
                Texts.Get("campaign.background"),
                FieldType.Choice,
                info => info.CampaignBackgroundNumber != NoNumber ? Shown(info.CampaignBackgroundNumber) : info.BackgroundScreenPath.Length > 0 ? File : None,
                (info, value) => (info.CampaignBackgroundNumber, info.BackgroundScreenPath) = value == File
                    ? (NoNumber, info.BackgroundScreenPath)
                    : (value == None ? NoNumber : IntOf(value), "")) { Choice = CampaignChoices.Background, Default = None },
            Of("backgroundFile", AssetKind.Model, info => info.BackgroundScreenPath, (info, path) =>
                (info.CampaignBackgroundNumber, info.BackgroundScreenPath) = (NoNumber, path)) with
            {
                Counts = info => info.CampaignBackgroundNumber == NoNumber,
            },
            new CampaignSetting(
                "backgroundVersion",
                Texts.Get("campaign.backgroundVersion"),
                FieldType.Choice,
                info => Shown((int)info.BackgroundVersion),
                (info, value) => info.BackgroundVersion = (CampaignBackgroundVersion)IntOf(value)) { Choice = CampaignChoices.Version, From = CampaignInfoFormatVersion.v2 },
            new CampaignSetting(
                "cursor",
                Texts.Get("campaign.cursor"),
                FieldType.Choice,
                info => Shown((int)info.Race),
                (info, value) => info.Race = (CampaignRace)IntOf(value)) { Choice = CampaignChoices.Cursor }),
        .. In(
            Texts.Get("campaign.sound"),
            new CampaignSetting(
                "sound",
                Texts.Get("campaign.sound"),
                FieldType.Choice,
                info => info.AmbientSoundNumber != NoNumber ? Shown(info.AmbientSoundNumber) : info.AmbientSoundPath.Length > 0 ? File : None,
                (info, value) => (info.AmbientSoundNumber, info.AmbientSoundPath) = value == File
                    ? (NoNumber, info.AmbientSoundPath)
                    : (value == None ? NoNumber : IntOf(value), "")) { Choice = CampaignChoices.Sound, Default = None },
            Of("soundFile", null, info => info.AmbientSoundPath, (info, path) => (info.AmbientSoundNumber, info.AmbientSoundPath) = (NoNumber, path)) with
            {
                Meta = "soundFile", Counts = info => info.AmbientSoundNumber == NoNumber,
            }),
        .. In(
            Texts.Get("mapSettings.fog"),
            new CampaignSetting("fog", Texts.Get("mapSettings.useFog"), FieldType.Bool, info => HasFog(info) ? "1" : "0", SetFog),
            OfFog(new CampaignSetting(
                "fogStyle",
                Texts.Get("mapSettings.fogStyle"),
                FieldType.Choice,
                info => Shown((int)info.FogStyle),
                (info, value) => info.FogStyle = (FogStyle)IntOf(value)) { Choice = SettingChoices.FogStyle }),
            OfFog(new CampaignSetting(
                "fogColor",
                Texts.Get("mapSettings.fogColor"),
                FieldType.String,
                info => Shown(info.FogColor),
                (info, value) => info.FogColor = ColorOf(value)) { Meta = Color, Default = "#000000" }),
            Real("fogStart", Texts.Get("mapSettings.fogStart"), 3000, info => info.FogStartZ, (info, value) => info.FogStartZ = value),
            Real("fogEnd", Texts.Get("mapSettings.fogEnd"), 5000, info => info.FogEndZ, (info, value) => info.FogEndZ = value),
            Real("fogDensity", Texts.Get("mapSettings.fogDensity"), 0.5f, info => info.FogDensity, (info, value) => info.FogDensity = value),
            OfLateFog(new CampaignSetting(
                "fogOverSky",
                Texts.Get("mapSettings.fogOverSky"),
                FieldType.Bool,
                info => info.FogDrawFogOverSky == 0 ? "0" : "1",
                (info, value) => info.FogDrawFogOverSky = IntOf(value))),
            OfLateFog(Real("fogHeightStart", Texts.Get("mapSettings.fogHeightStart"), 0, info => info.FogHeightStart, (info, value) => info.FogHeightStart = value)),
            OfLateFog(Real("fogHeightEnd", Texts.Get("mapSettings.fogHeightEnd"), 0, info => info.FogHeightEnd, (info, value) => info.FogHeightEnd = value)),
            OfLateFog(Real("fogLinearStart", Texts.Get("mapSettings.fogLinearStart"), LinearFog, info => info.FogLinearStart, (info, value) => info.FogLinearStart = value)),
            OfLateFog(Real("fogLinearEnd", Texts.Get("mapSettings.fogLinearEnd"), LinearFog, info => info.FogLinearEnd, (info, value) => info.FogLinearEnd = value)),
            OfLateFog(Real("fogOpacity", Texts.Get("mapSettings.fogOpacity"), 1, info => info.FogMaxOpacity, (info, value) => info.FogMaxOpacity = value) with
            {
                Min = 0, Max = 1,
            })),
    ];

    // Where linear fog starts and ends in World Editor's boxes for a map.
    internal const float LinearFog = 10000;

    private static bool HasFog(CampaignInfo info) => info.FogStyle != FogStyle.Unspecified;

    // One that never was on has whatever World Editor left there.
    private static void SetFog(CampaignInfo info, string value)
    {
        if (value != "1" || HasFog(info))
        {
            info.FogStyle = value == "1" ? info.FogStyle : FogStyle.Unspecified;
            return;
        }

        info.FogStyle = FogStyle.Linear;
        (info.FogStartZ, info.FogEndZ, info.FogDensity) = (3000, 5000, 0.5f);
        (info.FogHeightStart, info.FogHeightEnd, info.FogLinearStart, info.FogLinearEnd, info.FogMaxOpacity) = (0, 0, LinearFog, LinearFog, 1);
        info.FogDrawFogOverSky = 0;
    }

    private static string ImageOf(CampaignInfo info) => info.MinimapPath.Length == 0 ? None
        : info.CampaignFlags.HasFlag(CampaignFlags.UseMapMinimap) ? OfMap + info.MinimapPath
        : CampaignChoices.IsPreset(info.MinimapPath) ? info.MinimapPath
        : File;

    private static void SetImage(CampaignInfo info, string value)
    {
        if (value == File)
        {
            // It is offered only where the campaign has one, which the next setting says.
            return;
        }

        var ofMap = value.StartsWith(OfMap, StringComparison.Ordinal);
        SetFlag(info, CampaignFlags.UseMapMinimap, ofMap);
        info.MinimapPath = ofMap ? value[OfMap.Length..] : value;
    }

    private static void SetFlag(CampaignInfo info, CampaignFlags flag, bool on) =>
        info.CampaignFlags = on ? info.CampaignFlags | flag : info.CampaignFlags & ~flag;

    private static CampaignSetting[] In(string category, params CampaignSetting[] settings) =>
        [.. settings.Select(setting => setting with { Category = category })];

    private static CampaignSetting Text(string id, string label, Func<CampaignInfo, string> get, Action<CampaignInfo, string> set) =>
        new(id, label, FieldType.String, get, set) { InStrings = true, Default = "" };

    private static CampaignSetting Of(string id, AssetKind? asset, Func<CampaignInfo, string> get, Action<CampaignInfo, string> set) =>
        new(id, Texts.Get("campaign.file"), FieldType.String, get, set) { Asset = asset, Default = "" };

    private static CampaignSetting Real(
        string id, string label, float standard, Func<CampaignInfo, float> get, Action<CampaignInfo, float> set) =>
        OfFog(new(id, label, FieldType.Float, info => Shown(get(info)), (info, value) => set(info, FloatOf(value))) { Default = Shown(standard) });

    private static CampaignSetting OfFog(CampaignSetting setting) => setting with { Counts = HasFog };

    private static CampaignSetting OfLateFog(CampaignSetting setting) => OfFog(setting) with { From = CampaignInfoFormatVersion.v3 };
}
