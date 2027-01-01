using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.MapSettings;
using War3Net.Build.Info;

namespace MoonwellEditor.Campaigns;

/// <summary>The lists that the settings of a campaign are chosen from, by their keys.</summary>
internal static class CampaignChoices
{
    public const string Image = "campaignImage";
    public const string Background = "campaignBackground";
    public const string Version = "campaignBackgroundVersion";
    public const string Cursor = "campaignCursor";
    public const string Sound = "campaignSound";

    // The folder of the game's pictures for campaigns.
    private const string Presets = @"UI\Widgets\Glues\Minimap-";

    /// <summary>Whether a picture is one of the game's for campaigns.</summary>
    public static bool IsPreset(string path) => path.StartsWith(Presets, StringComparison.OrdinalIgnoreCase);

    /// <summary>All of them.</summary>
    /// <param name="game">The game's own lists, by their keys.</param>
    /// <param name="info">The campaign's info.</param>
    /// <param name="maps">The names of its maps.</param>
    public static IReadOnlyDictionary<string, ChoiceList> Of(
        IReadOnlyDictionary<string, ChoiceList> game, CampaignInfo info, IEnumerable<string> maps)
    {
        var none = new ChoiceEntry(CampaignSettings.None, Texts.Get("mapSettings.none"), []);
        var ofGame = SettingChoices.Of(game, screenFile: false);
        return new Dictionary<string, ChoiceList>
        {
            [Image] = List(
            [
                none,
                .. FileIf(info.MinimapPath.Length > 0 && !IsPreset(info.MinimapPath) && !info.CampaignFlags.HasFlag(CampaignFlags.UseMapMinimap)),
                .. OfGame(SettingLists.CampaignImage),
                .. maps.Append(info.CampaignFlags.HasFlag(CampaignFlags.UseMapMinimap) ? info.MinimapPath : "")
                    .Where(map => map.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)
                    .Select(map => new ChoiceEntry(CampaignSettings.OfMap + map, Texts.Get("campaign.mapImage", ("map", map)), [])),
            ]),
            [Background] = List([none, .. FileIf(info.BackgroundScreenPath.Length > 0), .. OfGame(SettingLists.CampaignScreen)]),
            [Version] = List(
            [
                Entry(CampaignBackgroundVersion.Default, Texts.Get("campaign.versionDefault")),
                Entry(CampaignBackgroundVersion.Classic, Texts.Get("campaign.versionClassic")),
                Entry(CampaignBackgroundVersion.Reforged, Texts.Get("campaign.versionReforged")),
            ]),
            [Cursor] = List(
            [
                Entry(CampaignRace.Human, Texts.Get("mapSettings.human")),
                Entry(CampaignRace.Orc, Texts.Get("mapSettings.orc")),
                Entry(CampaignRace.Undead, Texts.Get("mapSettings.undead")),
                Entry(CampaignRace.NightElf, Texts.Get("mapSettings.nightElf")),
                Entry(CampaignRace.Forsaken, Texts.Get("mapSettings.forsaken")),
            ]),
            [Sound] = List([none, .. FileIf(info.AmbientSoundPath.Length > 0), .. OfGame(SettingLists.AmbientSound)]),
            [SettingChoices.FogStyle] = ofGame[SettingChoices.FogStyle],
        };

        IEnumerable<ChoiceEntry> OfGame(string key) => game.TryGetValue(key, out var list) ? list.Entries : [];
    }

    private static IEnumerable<ChoiceEntry> FileIf(bool has) =>
        has ? [new ChoiceEntry(CampaignSettings.File, Texts.Get("campaign.file"), [])] : [];

    private static ChoiceList List(IReadOnlyList<ChoiceEntry> entries) => new(false, FieldStore.String, entries);

    private static ChoiceEntry Entry<T>(T value, string label)
        where T : struct, Enum => new(SettingValues.Shown(Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture)), label, []);
}
