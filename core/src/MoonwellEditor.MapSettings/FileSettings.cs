using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;

namespace MoonwellEditor.MapSettings;

/// <summary>
/// The settings in the text files that the game has no table for: how World Editor shows the map, and how the finished picture is worked
/// over. The names and limits are those of World Editor's dialogs (3.0.1).
/// </summary>
internal static class FileSettings
{
    /// <summary>World Editor's own type for a yes or no that it writes as <c>true</c>.</summary>
    public const string TrueOrFalse = "trueOrFalse";

    private const string Extra = "MapExtraInfo";

    /// <summary>How World Editor shows the map.</summary>
    public static IReadOnlyList<SettingField> Preferences { get; } =
    [
        Of(Extra, "SkyModel", Texts.Get("mapSettings.sky"), Texts.Get("mapSettings.preferences"), FieldType.Choice, "", "") with { Choice = SettingChoices.Sky },
        Of(Extra, "TimeOfDay", Texts.Get("mapSettings.timeOfDay"), Texts.Get("mapSettings.preferences"), FieldType.Choice, "", "") with
        {
            Choice = SettingChoices.TimeOfDay,
        },
        Of(Extra, "EnforceTerrainLimits", Texts.Get("mapSettings.terrainLimits"), Texts.Get("mapSettings.preferences"), FieldType.Bool, TrueOrFalse, "0"),
        Of(Extra, "ExternalCustomData", Texts.Get("mapSettings.customData"), Texts.Get("mapSettings.preferences"), FieldType.String, SettingValues.ObjectFile, ""),
    ];

    /// <summary>How the finished picture is worked over.</summary>
    /// <param name="standard">The game's own values, by section and key.</param>
    public static IReadOnlyList<SettingField> PostProcessing(IReadOnlyDictionary<string, string> standard)
    {
        var (bloom, portrait, tone, occlusion) = (
            Texts.Get("mapSettings.bloom"), Texts.Get("mapSettings.portraitBloom"), Texts.Get("mapSettings.tonemap"), Texts.Get("mapSettings.occlusion"));
        return
        [
            On("Bloom", bloom),
            Real("Bloom", "BaseIntensity", Texts.Get("mapSettings.baseIntensity"), bloom, "1", 0, 20),
            Real("Bloom", "BaseSaturation", Texts.Get("mapSettings.baseSaturation"), bloom, "1", 0, 20),
            Real("Bloom", "BloomIntensity", Texts.Get("mapSettings.intensity"), bloom, "0.9", 0, 20),
            Real("Bloom", "BloomSaturation", Texts.Get("mapSettings.saturation"), bloom, "1", 0, 20),
            Real("Bloom", "BloomThreshold", Texts.Get("mapSettings.threshold"), bloom, "0.72", 0, 5),
            Real("Bloom", "BlurAmount", Texts.Get("mapSettings.blurAmount"), bloom, "3.75", 0, 20),
            Whole("Bloom", "BlurSampleCount", Texts.Get("mapSettings.blurSamples"), bloom, "12", 0, 15),
            Real("PortraitBloom", "BaseIntensity", Texts.Get("mapSettings.baseIntensity"), portrait, "1", 0, 20),
            Real("PortraitBloom", "BaseSaturation", Texts.Get("mapSettings.baseSaturation"), portrait, "1", 0, 20),
            Real("PortraitBloom", "BloomIntensity", Texts.Get("mapSettings.intensity"), portrait, "1.18", 0, 20),
            Real("PortraitBloom", "BloomSaturation", Texts.Get("mapSettings.saturation"), portrait, "1.3", 0, 20),
            Real("PortraitBloom", "BloomThreshold", Texts.Get("mapSettings.threshold"), portrait, "0.71", 0, 5),
            Real("PortraitBloom", "BlurAmount", Texts.Get("mapSettings.blurAmount"), portrait, "1.5", 0, 20),
            On("Tonemap", tone),
            Real("Tonemap", "Exposure", Texts.Get("mapSettings.exposure"), tone, "1", 0, 5),
            On("ASSAO", occlusion) with { Value = Standard("ASSAO", "Enabled", "1") },
            Real("ASSAO", "Radius", Texts.Get("mapSettings.radius"), occlusion, "40", 0),
            Real("ASSAO", "ShadowMultiplier", Texts.Get("mapSettings.shadowMultiplier"), occlusion, "1.2", 0, 5),
            Real("ASSAO", "ShadowPower", Texts.Get("mapSettings.shadowPower"), occlusion, "5", 0.5, 5),
            Real("ASSAO", "ShadowClamp", Texts.Get("mapSettings.shadowClamp"), occlusion, "1", 0, 1),
            Real("ASSAO", "HorizonAngleThreshold", Texts.Get("mapSettings.horizonAngle"), occlusion, "0.5", 0, 0.8),
            Real("ASSAO", "FadeOutFrom", Texts.Get("mapSettings.fadeOutFrom"), occlusion, "1300", 0),
            Real("ASSAO", "FadeOutTo", Texts.Get("mapSettings.fadeOutTo"), occlusion, "0", 0),
            Real("ASSAO", "AdaptiveQualityLimit", Texts.Get("mapSettings.adaptiveQuality"), occlusion, "0.45", 0, 1),
            Real("ASSAO", "Sharpness", Texts.Get("mapSettings.sharpness"), occlusion, "1", 0, 1),
            Real("ASSAO", "TemporalSupersamplingAngleOffset", Texts.Get("mapSettings.samplingAngle"), occlusion, "0", 0, 3.14),
            Real("ASSAO", "TemporalSupersamplingRadiusOffset", Texts.Get("mapSettings.samplingRadius"), occlusion, "0.5", 0, 2),
            Real("ASSAO", "DetailShadowStrength", Texts.Get("mapSettings.detailShadow"), occlusion, "1", 0, 5),
            Real("ASSAO", "PortraitDetailShadowStrength", Texts.Get("mapSettings.portraitDetailShadow"), occlusion, "5", 0, 5),
            Whole("ASSAO", "BlurPassCount", Texts.Get("mapSettings.blurPasses"), occlusion, "2", 0, 6),
            Whole("ASSAO", "QualityLevel", Texts.Get("mapSettings.quality"), occlusion, "3", -1, 3),
        ];

        string Standard(string section, string key, string known) => standard.GetValueOrDefault($"{section}.{key}", known);

        SettingField On(string section, string category) =>
            Of(section, "Enabled", Texts.Get("mapSettings.on"), category, FieldType.Bool, "", Standard(section, "Enabled", "0"));

        SettingField Whole(string section, string key, string label, string category, string known, double least, double? most = null) =>
            Of(section, key, label, category, FieldType.Int, "int", Standard(section, key, known)) with { Min = least, Max = most };

        SettingField Real(string section, string key, string label, string category, string known, double least, double? most = null) =>
            Of(section, key, label, category, FieldType.Float, "real", Standard(section, key, known)) with { Min = least, Max = most };
    }

    private static SettingField Of(string section, string key, string label, string category, FieldType type, string meta, string standard) => new(
        section == Extra ? key : $"{section}.{key}",
        section,
        key,
        label,
        category,
        type,
        meta,
        null,
        null,
        null,
        null,
        null,
        null,
        InStrings: false,
        standard,
        new Dictionary<string, string>());
}
