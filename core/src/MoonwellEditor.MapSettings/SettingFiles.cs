namespace MoonwellEditor.MapSettings;

/// <summary>The map's text files with settings, by their places in <see cref="Names"/>. They never change themselves.</summary>
internal sealed class SettingFiles
{
    /// <summary>The gameplay constants.</summary>
    public const string Constants = "war3mapMisc.txt";

    /// <summary>What the game's interface has.</summary>
    public const string Interface = "war3mapSkin.txt";

    /// <summary>How World Editor shows the map.</summary>
    public const string Preferences = "war3mapExtra.txt";

    /// <summary>How the finished picture is worked over.</summary>
    public const string PostProcessing = "war3mapPostProcessing.txt";

    private readonly SettingsText[] _files;

    /// <summary>Those of a map.</summary>
    /// <param name="read">Reads one by its name.</param>
    public SettingFiles(Func<string, SettingsText> read)
        : this([.. Names.Select(read)])
    {
    }

    private SettingFiles(SettingsText[] files) => _files = files;

    /// <summary>The files' names.</summary>
    public static IReadOnlyList<string> Names { get; } = [Constants, Interface, Preferences, PostProcessing];

    /// <summary>One of the files.</summary>
    public SettingsText this[string name] => _files[PlaceOf(name)];

    /// <summary>The same with another file. One that is the same gives the same again.</summary>
    public SettingFiles With(string name, SettingsText file) =>
        file == this[name] ? this : new SettingFiles([.. _files.Select((each, place) => place == PlaceOf(name) ? file : each)]);

    private static int PlaceOf(string name) => Names.TakeWhile(each => !each.Equals(name, StringComparison.OrdinalIgnoreCase)).Count();
}
