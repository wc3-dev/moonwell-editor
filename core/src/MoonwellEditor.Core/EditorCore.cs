using Moonwell.GameData;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Light;
using MoonwellEditor.MapTriggers;
using MoonwellEditor.Objects;
using MoonwellEditor.Play;
using MoonwellEditor.Session;
using MoonwellEditor.Settings;
using MoonwellEditor.Terminal;
using MoonwellEditor.Terrain;
using GameData = MoonwellEditor.Files.Game.GameData;

namespace MoonwellEditor.Core;

/// <summary>
/// The whole core: the open map with all its subjects, behind the messages of the bridge. A program makes one, listens to
/// <see cref="Told"/>, starts it, and passes on what the page sends. It is the one place that lists the subjects.
/// </summary>
public sealed class EditorCore : IDisposable
{
    private readonly EditorHost _host;
    private readonly SettingsFolder _settings;
    private readonly GameAssets _assets;
    private readonly GameDataSubject _game;
    private readonly GameFunctions _functions;
    private readonly MapSubject _map;
    private readonly TerminalSubject _terminal;
    private readonly MessageRunner _runner;
    private volatile bool _dirty;

    /// <summary>Makes the core. It loads nothing of the game or a map before <see cref="Start"/>.</summary>
    public EditorCore(EditorHost host)
    {
        _host = host;
        _settings = new SettingsFolder(host.SettingsFolder);
        _settings.GameFolderChanged += ChangeGame;
        _assets = new GameAssets(() => _map!.Current?.Store);
        _game = new GameDataSubject(LoadGame, _assets, host.Dialogs);
        _functions = new GameFunctions(_game.Need, _assets.OfGame);
        _map = new MapSubject(map => PartsOf(map, _assets), host.Dialogs, FirstMap);
        _map.Opened += _assets.MapChanged;
        _map.Opened += Remember;
        _map.Changed += state => _dirty = state.Dirty;
        _terminal = new TerminalSubject(host.Console, () => _map.Current?.Store);
        Subjects =
        [
            new SettingsSubject(_settings, host.OpenPath),
            new WindowSubject(host.Window, AboutOf(host)),
            _game,
            new AssetsSubject(_assets),
            _map,
            new NewMapSubject(map => PartsOf(map, _assets.Game), _assets.Game, host.Dialogs),
            new ObjectsSubject(_map),
            new TerrainSubject(_map),
            new LightSubject(_map, _assets, host.Dialogs),
            new TriggersSubject(_map, _functions),
            _terminal,
            new PlaySubject(_map, () => _game.State.Folder, host.Warcraft, host.PlayFolder),
        ];
        _runner = new MessageRunner(Subjects);
    }

    /// <summary>Raised with each text the core tells the page on its own (see <see cref="MessageRunner.Told"/>).</summary>
    public event Action<string>? Told
    {
        add => _runner.Told += value;
        remove => _runner.Told -= value;
    }

    /// <summary>The subjects, which the bridge package is written from.</summary>
    public IReadOnlyList<Subject> Subjects { get; }

    /// <summary>True when the open map has edits that are not saved. It may be asked for on any thread.</summary>
    public bool Dirty => _dirty;

    /// <summary>How the page looked when the editor closed, for the window to start as.</summary>
    public WindowLook LastLook => new(_settings.LastColors ?? SettingsRules.DefaultColors, _settings.Scale);

    /// <summary>
    /// Starts to follow the settings and loads the game's data; with no folder given and none found, the page asks for it.
    /// </summary>
    /// <returns>A task that ends once it is loaded or has failed, and never throws.</returns>
    public Task Start()
    {
        _settings.Watch();
        if ((_host.GameExport ?? _host.GameFolder ?? _settings.GameFolder ?? GameInstall.Find()) is { } folder)
        {
            _game.Load(folder);
        }

        return _game.Loading;
    }

    /// <summary>Takes a message from the page and returns at once (see <see cref="MessageRunner.Receive"/>).</summary>
    /// <param name="message">The message, as the page sent it.</param>
    /// <param name="reply">Takes the reply, on another thread.</param>
    public void Receive(string message, Action<string> reply) => _runner.Receive(message, reply);

    /// <summary>The file at an address of the page's; null when there is none (see <see cref="MessageRunner.File"/>).</summary>
    public Task<PageFile?> File(string path, string query) => _runner.File(path, query);

    /// <summary>
    /// Saves the open map, with every edit received so far, for a program whose page cannot ask for it any more.
    /// </summary>
    /// <exception cref="RefusedException">It was not saved, or not all of it; the message says why.</exception>
    public Task Save() => _runner.Do(() => _map.Need().Save());

    /// <summary>Ends once everything received so far has run.</summary>
    public Task Idle() => _runner.Idle();

    /// <summary>Takes no more messages, ends the terminal's shells, and closes the game's files.</summary>
    public void Dispose()
    {
        _settings.Dispose();
        _runner.Dispose();
        _terminal.Dispose();
        _assets.Dispose();
    }

    private static About AboutOf(EditorHost host)
    {
        static string VersionOf(Type type) => type.Assembly.GetName().Version!.ToString(3);
        return new About(
            host.Version ?? VersionOf(typeof(EditorCore)), VersionOf(typeof(GameInstall)), Environment.Version.ToString(), host.Browser);
    }

    // The map the program was started with, else the last one when the user wants that and it is still there.
    private string? FirstMap() =>
        _host.Map ?? (_settings.ReopenLastMap ? _settings.RecentMaps.Take(1).FirstOrDefault(Path.Exists) : null);

    private void Remember()
    {
        try
        {
            _settings.RememberMap(_map.Need().Store.Path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // The map is open all the same.
        }
    }

    // settings.json names another game folder, or none for the install found. With nothing to load, the data in use stays.
    private void ChangeGame(string? folder)
    {
        static string Plain(string? path) => Path.TrimEndingDirectorySeparator(path ?? "");
        if (_host is { GameExport: null, GameFolder: null }
            && (folder ?? GameInstall.Find()) is { } target
            && !Plain(target).Equals(Plain(_game.State.Folder), StringComparison.OrdinalIgnoreCase))
        {
            _game.Load(target);
        }
    }

    private LoadedGame LoadGame(string folder) => _host.GameExport != null
        ? new LoadedGame(GameData.FromExport(folder), null)
        : LoadedGame.FromInstall(folder, _host.CacheFolder);

    // A map's parts, in the order a save writes them (docs/dev.md, "A save").
    private IReadOnlyList<IMapPart> PartsOf(OpenMap map, IGameFiles files) =>
    [
        new ObjectsPart(map, _game.Need()), map.Strings, new TerrainPart(map, files), new LightPart(map, files),
        new TriggersPart(map, _game.Need(), _functions),
    ];
}

/// <summary>What of the page's look the window shares.</summary>
/// <param name="Colors">The colours of its theme.</param>
/// <param name="Scale">Its size in percent.</param>
public sealed record WindowLook(WindowColors Colors, int Scale);
