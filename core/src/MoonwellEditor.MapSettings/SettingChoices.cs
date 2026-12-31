using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using War3Net.Build.Common;
using War3Net.Build.Info;
using War3Net.Common.Extensions;

namespace MoonwellEditor.MapSettings;

/// <summary>The lists that the settings of a map are chosen from, by their keys. Those of the game's tables have what the game adds.</summary>
internal static class SettingChoices
{
    public const string DataSet = "mapDataSet";
    public const string DataVersion = "mapDataVersion";
    public const string Language = "mapLanguage";
    public const string Modes = "mapModes";
    public const string Weather = "mapWeather";
    public const string SoundEnvironment = "mapSoundEnvironment";
    public const string LightEnvironment = "mapLightEnvironment";
    public const string FogStyle = "mapFogStyle";
    public const string LoadingScreen = "mapLoadingScreen";
    public const string Crest = "mapCrest";
    public const string Sky = "mapSky";
    public const string TimeOfDay = "mapTimeOfDay";

    private const string AllTilesets = "*";

    /// <summary>All of them.</summary>
    /// <param name="game">The game's own lists, by their keys.</param>
    /// <param name="screenFile">Whether the map's loading screen is a file, which is one more to choose.</param>
    public static IReadOnlyDictionary<string, ChoiceList> Of(IReadOnlyDictionary<string, ChoiceList> game, bool screenFile)
    {
        var none = Entry("", Texts.Get("mapSettings.none"));
        var preference = Entry("", Texts.Get("mapSettings.preference"));
        return new Dictionary<string, ChoiceList>
        {
            [DataSet] = List(
                Entry(GameDataSet.Default, Texts.Get("mapSettings.dataSetDefault")),
                Entry(GameDataSet.Custom, Texts.Get("mapSettings.dataSetCustom")),
                Entry(GameDataSet.Melee, Texts.Get("mapSettings.dataSetMelee"))),
            [DataVersion] = List(
                Entry(GameDataVersion.RoC, Texts.Get("options.reignOfChaos")),
                Entry(GameDataVersion.TFT, Texts.Get("options.frozenThrone")),
                Entry(GameDataVersion.ForsakenKingdom, Texts.Get("options.forsakenKingdom"))),
            [Language] = List(Entry(ScriptLanguage.Jass, Texts.Get("mapSettings.jass")), Entry(ScriptLanguage.Lua, Texts.Get("mapSettings.lua"))),
            [Modes] = new ChoiceList(true, FieldStore.Int,
            [
                Entry(SupportedModes.SD, Texts.Get("mapSettings.modeSd")),
                Entry(SupportedModes.HD, Texts.Get("mapSettings.modeHd")),
                Entry(SupportedModes.DE, Texts.Get("mapSettings.modeDe")),
            ]),
            [Weather] = List([none, .. OfGame(SettingLists.Weather).Where(entry => IsRead(entry.Value))]),
            [SoundEnvironment] = List([none, .. OfGame(SettingLists.SoundEnvironment)]),
            [LightEnvironment] = List(
            [
                none,
                .. OfGame(SettingLists.Tilesets).Where(entry => entry.Value != AllTilesets).OrderBy(entry => entry.Label, StringComparer.Ordinal),
                Entry(((char)Tileset.Misc).ToString(), Texts.Get("mapSettings.misc")),
            ]),
            [FogStyle] = List(
                Entry(War3Net.Build.Info.FogStyle.Linear, Texts.Get("mapSettings.fogStyleLinear")),
                Entry(War3Net.Build.Info.FogStyle.Exponential1, Texts.Get("mapSettings.fogStyleExponential", ("number", 1))),
                Entry(War3Net.Build.Info.FogStyle.Exponential2, Texts.Get("mapSettings.fogStyleExponential", ("number", 2))),
                Entry(War3Net.Build.Info.FogStyle.Height, Texts.Get("mapSettings.fogStyleHeight")),
                Entry(War3Net.Build.Info.FogStyle.NewExponential1, Texts.Get("mapSettings.fogStyleNewExponential", ("number", 1))),
                Entry(War3Net.Build.Info.FogStyle.NewExponential2, Texts.Get("mapSettings.fogStyleNewExponential", ("number", 2)))),
            [LoadingScreen] = List(
            [
                Entry(SettingValues.Shown(InfoSettings.NoScreen), Texts.Get("mapSettings.screenDefault")),
                .. screenFile ? new[] { Entry(InfoSettings.ScreenFile, Texts.Get("mapSettings.screenFile")) } : [],
                .. OfGame(SettingLists.LoadingScreen),
            ]),
            [Crest] = List([Entry(PlayerRaceHud.Selectable, Texts.Get("mapSettings.none")), .. Races()]),
            [Sky] = List([preference, .. OfGame(SettingLists.Sky)]),
            [TimeOfDay] = List(
            [
                preference,
                .. new[]
                {
                    Texts.Get("mapSettings.timeNotFixed"),
                    Texts.Get("mapSettings.timeDawn"),
                    Texts.Get("mapSettings.timeNoon"),
                    Texts.Get("mapSettings.timeDusk"),
                    Texts.Get("mapSettings.timeMidnight"),
                }.Select((label, number) => Entry(SettingValues.Shown(number), label)),
            ]),
        };

        IEnumerable<ChoiceEntry> OfGame(string key) => game.TryGetValue(key, out var list) ? list.Entries : [];
    }

    /// <summary>
    /// Whether War3Net reads a map's info with a weather again: with one of the four rains with only a splash (<c>RAls</c>) it does not.
    /// </summary>
    private static bool IsRead(string weather) => Enum.IsDefined((WeatherType)weather.FromRawcode());

    private static IEnumerable<ChoiceEntry> Races() =>
    [
        Entry(PlayerRaceHud.Human, Texts.Get("mapSettings.human")),
        Entry(PlayerRaceHud.Orc, Texts.Get("mapSettings.orc")),
        Entry(PlayerRaceHud.NightElf, Texts.Get("mapSettings.nightElf")),
        Entry(PlayerRaceHud.Undead, Texts.Get("mapSettings.undead")),
        Entry(PlayerRaceHud.Forsaken, Texts.Get("mapSettings.forsaken")),
    ];

    private static ChoiceList List(params IReadOnlyList<ChoiceEntry> entries) => new(false, FieldStore.String, entries);

    private static ChoiceEntry Entry(string value, string label) => new(value, label, []);

    private static ChoiceEntry Entry<T>(T value, string label)
        where T : struct, Enum => new(SettingValues.Shown(Convert.ToInt32(value, System.Globalization.CultureInfo.InvariantCulture)), label, []);
}
