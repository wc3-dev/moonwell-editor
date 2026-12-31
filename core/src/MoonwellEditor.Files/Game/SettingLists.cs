namespace MoonwellEditor.Files.Game;

/// <summary>The keys that the game's lists for a map's settings have in <see cref="GameData.Choices"/>.</summary>
public static class SettingLists
{
    /// <summary>The kinds of weather, by their ids.</summary>
    public const string Weather = "globalWeather";

    /// <summary>The surroundings that sounds are heard in.</summary>
    public const string SoundEnvironment = "soundEnvironment";

    /// <summary>The loading screens of the campaigns, by their numbers.</summary>
    public const string LoadingScreen = "loadingScreen";

    /// <summary>The skies, by their numbers.</summary>
    public const string Sky = "skyModel";

    /// <summary>The tilesets, by their letters, with one entry for all.</summary>
    public const string Tilesets = "tilesetList";
}
