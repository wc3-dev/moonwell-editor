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

    /// <summary>The screens that a campaign's buttons can be on, by their numbers: those of the game's campaigns, then its loading screens.</summary>
    public const string CampaignScreen = "campaignScreen";

    /// <summary>The pictures that a campaign can have in the list of campaigns, by their paths.</summary>
    public const string CampaignImage = "campaignImage";

    /// <summary>The sounds that a campaign's screen can have, by their numbers.</summary>
    public const string AmbientSound = "ambientSound";

    /// <summary>The skies, by their numbers.</summary>
    public const string Sky = "skyModel";

    /// <summary>The tilesets, by their letters, with one entry for all.</summary>
    public const string Tilesets = "tilesetList";
}
