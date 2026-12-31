using Moonwell.GameData;

namespace MoonwellEditor.Files.Game;

/// <summary>
/// The game's standard data: every kind's fields and standard objects and the values World Editor offers for its
/// choice types, worked out by Moonwell's game-data reader from the Warcraft III install, and only from the install: an
/// export of its files may be incomplete (mdlsvensson, 2026-10-28).
/// </summary>
public sealed class GameData
{
    private readonly Dictionary<ObjectKind, KindData> _kinds;
    private readonly Lazy<FileNames> _fileNames;

    internal GameData(
        string source,
        string? gameVersion,
        Dictionary<ObjectKind, KindData> kinds,
        IReadOnlyDictionary<string, ChoiceList> choices,
        SettingData settings)
    {
        Source = source;
        GameVersion = gameVersion;
        _kinds = kinds;
        Choices = choices;
        Settings = settings;
        _fileNames = new Lazy<FileNames>(() => new FileNames(this));
    }

    /// <summary>The install's folder the data was read from.</summary>
    public string Source { get; }

    /// <summary>The install's game version (<c>3.0.1.24371</c>).</summary>
    public string? GameVersion { get; }

    /// <summary>The values World Editor offers, by metadata type (<c>attackType</c>, <c>targetList</c>).</summary>
    public IReadOnlyDictionary<string, ChoiceList> Choices { get; }

    /// <summary>The gameplay constants and what the game's interface has.</summary>
    public SettingData Settings { get; }

    /// <summary>The names World Editor shows the game's files by.</summary>
    public FileNames FileNames => _fileNames.Value;

    /// <summary>
    /// Checks that <paramref name="folder"/> holds a Warcraft III install: it has <c>.build.info</c>, as the game's
    /// folder does and an export does not.
    /// </summary>
    /// <exception cref="DirectoryNotFoundException">It does not.</exception>
    public static void RequireInstall(string folder)
    {
        if (!GameInstall.IsInstall(folder))
        {
            throw new DirectoryNotFoundException(
                Texts.Get("gameData.notInstall", ("folder", folder)));
        }
    }

    /// <summary>Reads the game data of the install in <paramref name="folder"/>, as <see cref="Load(GameFiles, string)"/> does.</summary>
    /// <exception cref="DirectoryNotFoundException">The folder holds no install.</exception>
    /// <exception cref="IOException">The install's storage cannot be read.</exception>
    public static GameData Load(string folder, string cacheFolder)
    {
        RequireInstall(folder);
        using var files = GameFiles.Open(folder);
        return Load(files, cacheFolder);
    }

    /// <summary>
    /// Reads the game data of an open install with Moonwell's game-data reader, or reads the cache in
    /// <paramref name="cacheFolder"/> when it was written for the same build of the game (the app passes
    /// <c>%LOCALAPPDATA%\MoonwellEditor\gamedata</c>). A build writes the cache; an update of the game is a new build.
    /// </summary>
    /// <exception cref="FileNotFoundException">The installed locale's files are not stored on this computer.</exception>
    public static GameData Load(GameFiles files, string cacheFolder)
    {
        var folder = files.Storage.Folder;
        if (Cached(folder, files.Build, cacheFolder) is { } cached)
        {
            return cached;
        }

        using var tables = GameTables.OpenInstall(files);
        var data = Builder.Build(tables, folder, (path, set) => set == null ? files.Read(path) : files.Storage.Read($"War3.w3mod:_Balance/{set}.w3mod:{path}"));
        Cache.Write(Cache.PathOf(folder, cacheFolder), data, Cache.Stamp(files.Build));
        return data;
    }

    /// <summary>The data of a build of the install in a folder, from the cache; null when it is not there.</summary>
    internal static GameData? Cached(string folder, GameBuild build, string cacheFolder) =>
        Cache.Read(Cache.PathOf(folder, cacheFolder), folder, Cache.Stamp(build));

    /// <summary>
    /// The game data of an exported folder (<c>war3.w3mod</c>), for the tests, the samples and the development host only:
    /// an export may be incomplete, so the editor itself takes an install.
    /// </summary>
    public static GameData FromExport(string folder)
    {
        using var tables = GameTables.OpenExport(folder);
        return Builder.Build(tables, folder, (path, set) => set == null
            ? OrNull(Path.Combine(folder, "_locales", "enus.w3mod", path)) ?? OrNull(Path.Combine(folder, path))
            : OrNull(Path.Combine(folder, "_balance", $"{set}.w3mod", path)));

        static byte[]? OrNull(string path) => File.Exists(path) ? File.ReadAllBytes(path) : null;
    }

    /// <summary>The fields and standard objects of one kind.</summary>
    public KindData Kind(ObjectKind kind) => _kinds[kind];
}
