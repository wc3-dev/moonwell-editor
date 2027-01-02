using Moonwell.GameData;
using MoonwellEditor.Ai;
using MoonwellEditor.Bridge;
using MoonwellEditor.Campaigns;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Files.Sounds;
using MoonwellEditor.Imports;
using MoonwellEditor.Light;
using MoonwellEditor.MapSettings;
using MoonwellEditor.MapTriggers;
using MoonwellEditor.Objects;
using MoonwellEditor.Play;
using MoonwellEditor.Session;
using MoonwellEditor.Settings;
using MoonwellEditor.Sounds;
using MoonwellEditor.Terminal;
using MoonwellEditor.Terrain;
using MoonwellEditor.Triggers;
using GameData = MoonwellEditor.Files.Game.GameData;

namespace MoonwellEditor.Core;

/// <summary>
/// The whole core: the open map with all its subjects, behind the messages of the bridge. A program makes one, listens to
/// <see cref="Told"/>, starts it, and passes on what the page sends. It is the one place that lists the subjects.
/// </summary>
public sealed class EditorCore : IDisposable
{
    // How long after a map was opened its files are kept as they are, and it is made ready for the other graphics modes.
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(1.5);

    private readonly EditorHost _host;
    private readonly SettingsFolder _settings;
    private readonly GameAssets _assets;
    private readonly GameDataSubject _game;
    private readonly GameFunctions _functions;
    private readonly GameFunctions _aiFunctions;
    private readonly MapSubject _map;
    private readonly TerrainSubject _terrain;
    private readonly TerminalSubject _terminal;
    private readonly MessageRunner _runner;
    private volatile KnownSounds? _sounds;

    /// <summary>Makes the core. It loads nothing of the game or a map before <see cref="Start"/>.</summary>
    public EditorCore(EditorHost host)
    {
        _host = host;
        // A map in a campaign counts as there while the campaign is: to look into that takes too long for a list.
        _settings = new SettingsFolder(host.SettingsFolder, path => CutOffSave.AttributesOf(MapInCampaign.Parted(path)?.Campaign ?? path));
        _settings.GameFolderChanged += ChangeGame;
        _assets = new GameAssets(FilesOfMap);
        _game = new GameDataSubject(LoadGame, _assets, host.Dialogs);
        _functions = new GameFunctions(_game.Need, () => new TriggerCatalog(_assets.OfGame));
        _aiFunctions = new GameFunctions(_game.Need, () => TriggerCatalog.ForAi(_assets.OfGame));
        _map = new MapSubject(map => PartsOf(map, _ => _assets), host.Dialogs, FirstMap);
        _map.Opened += _assets.MapChanged;
        _map.Turned += _assets.MapChanged;
        _map.Opened += Remember;
        _map.Opened += () => InBackground("keeping the map's files", Remember(_map.Need()));
        _map.Opened += () => InBackground("drawing ahead", DrawAhead(_map.Need()));
        _map.Changed += Follow;
        _game.Replaced += () => InBackground("reading the map for another game folder", _runner!.Do(_map.ReadForGame));
        _game.Broke += exception => _host.Log?.Write("loading the game's data", exception);
        _terrain = new TerrainSubject(_map, map => PartsOf(map, _assets.With), _assets.Game);
        _terminal = new TerminalSubject(host.Console, () => _map.Current?.Store);
        Subjects =
        [
            new SettingsSubject(_settings, host.OpenPath),
            new WindowSubject(host.Window, AboutOf(host), host.Log, host.OpenPath),
            new UpdatesSubject(_settings, AboutOf(host).Version, host.LatestRelease),
            _game,
            new AssetsSubject(_assets),
            _map,
            new NewMapSubject(map => PartsOf(map, _assets.With), _assets.Game, host.Dialogs),
            new ObjectsSubject(_map),
            _terrain,
            new MapSettingsSubject(_map),
            new CampaignSubject(_map, host.Dialogs),
            new LightSubject(_map, _assets, host.Dialogs),
            new ImportsSubject(_map, _assets.Game, host.Dialogs),
            new SoundsSubject(_map),
            new TriggersSubject(_map, _functions),
            new AiSubject(_map, _aiFunctions, host.Dialogs),
            _terminal,
            new PlaySubject(_map, () => _game.State.Folder, host.Warcraft, host.PlayFolder),
        ];
        _runner = new MessageRunner(Subjects);
        _runner.Broke += (where, exception) => _host.Log?.Write(where, exception);
    }

    /// <summary>Raised with each text the core tells the page on its own (see <see cref="MessageRunner.Told"/>).</summary>
    public event Action<string>? Told
    {
        add => _runner.Told += value;
        remove => _runner.Told -= value;
    }

    /// <summary>The subjects, which the bridge package is written from.</summary>
    public IReadOnlyList<Subject> Subjects { get; }

    /// <summary>True when the open map or campaign has edits that are not saved. It may be asked for on any thread.</summary>
    public bool Dirty => _map.Dirty;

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
            // Not on the thread this is called on: the window's may have ended once the data is there.
            InBackground("reading the first map ahead", Task.Run(ReadAhead));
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
    /// Saves the open map, and the campaign that is open beside it, with every edit received so far, for a program whose page cannot ask
    /// for it any more.
    /// </summary>
    /// <returns>What the user should know about the save (see <see cref="SaveReport.Note"/>); empty for nothing.</returns>
    /// <exception cref="RefusedException">It was not saved, or not all of it; the message says why.</exception>
    public async Task<string> Save()
    {
        var note = "";
        try
        {
            await _runner.Do(() =>
            {
                var notes = new List<string> { _map.Save(_map.Current ?? _map.Beside ?? _map.Need()).Note };
                if (_map is { Current: not null, Beside: { } beside } && beside.State().Dirty)
                {
                    notes.Add(_map.Save(beside).Note);
                }

                note = string.Join('\n', notes.Where(each => each.Length > 0));
            });
        }
        catch (Exception exception) when (exception is not RefusedException)
        {
            _host.Log?.Write("saving for the window", exception);
            throw;
        }

        return note;
    }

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
        var version = host.Version ?? typeof(EditorCore).Assembly.GetName().Version!.ToString(3);
        return new About(version, Environment.Version.ToString(), host.Browser, host.Log != null);
    }

    // Nobody waits for it, so what goes wrong in it is only in the log. What is refused, the page is told of when it asks for the same.
    private async void InBackground(string what, Task work)
    {
        try
        {
            await work.ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is RefusedException or ObjectDisposedException)
        {
            // Or the editor closes.
        }
        catch (Exception exception)
        {
            _host.Log?.Write(what, exception);
        }
    }

    // The page takes about as long to load as the first map to be read and drawn, so neither waits for the other.
    private async Task ReadAhead()
    {
        await _game.Loading;
        await _runner.Do(() =>
        {
            if (_game.State.Loaded)
            {
                _map.ReadAhead(map => map.Part<TerrainPart>().DrawAhead(Mode));
            }
        });
    }

    // Makes what the page needs to draw a map before it asks: as soon as the map is open, and for the other graphics modes once
    // the page is likely done with this one. Each is a turn of its own, so messages that come meanwhile wait for one at most.
    private async Task DrawAhead(OpenMap map)
    {
        var mode = Mode;
        await Draw(mode);
        await Task.Delay(Pause);

        // Definitive Edition first, which has most to load once it is switched to.
        foreach (var other in Enum.GetValues<GraphicsMode>().OrderDescending().Where(other => other != mode))
        {
            await Draw(other);
        }

        Task Draw(GraphicsMode of) => _runner.Do(() =>
        {
            if (_map.Current == map)
            {
                map.Part<TerrainPart>().DrawAhead(of);
            }
        });
    }

    // Not while the map opens: to read all files of a large one takes up to half a second.
    private async Task Remember(OpenMap map)
    {
        await Task.Delay(Pause);
        await _runner.Do(() =>
        {
            if (map == _map.Current || map == _map.Beside)
            {
                map.Remember();
            }
        });
    }

    // The mode the page shows maps in, as far as is known before it asks for one.
    private GraphicsMode Mode => _terrain.Mode
        ?? (Enum.TryParse<GraphicsMode>(_settings.GraphicsMode, ignoreCase: true, out var chosen) ? chosen : GraphicsMode.De);

    // While the campaign is in front, the page can still be loading what it draws of the map behind it.
    private IMapImports? FilesOfMap()
    {
        IMapImports? front = _map.Nearest?.Part<ImportsPart>();
        return front != null && _map is { Current.Store.IsCampaign: true, Beside: { } map } ? new Both(front, map.Part<ImportsPart>()) : front;
    }

    // The map the program was started with, else the last one when the user wants that and it is still there.
    private string? FirstMap() => _host.Map ?? (_settings.ReopenLastMap ? _settings.LastMap : null);

    private void Follow(MapState state)
    {
        // What was made of a file before can be wrong now.
        if (_map.Current?.Part<ImportsPart>().TakeTouched() is { Count: > 0 } touched)
        {
            _assets.MapFilesChanged(touched);
        }
    }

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
            && !Plain(target).Equals(Plain(_game.State.Next ?? _game.State.Folder), StringComparison.OrdinalIgnoreCase))
        {
            _game.Load(target);
        }
    }

    private LoadedGame LoadGame(string folder) => _host.GameExport != null
        ? new LoadedGame(GameData.FromExport(folder), null)
        : LoadedGame.FromInstall(folder, _host.CacheFolder);

    // A map's parts, in the order a save writes them (docs/dev.md, "A save").
    private IReadOnlyList<IMapPart> PartsOf(OpenMap map, Func<IMapImports, IGameFiles> filesWith)
    {
        var game = _game.Need();
        var sounds = SoundsOf(game);
        var imports = new ImportsPart(map);
        var files = filesWith(imports);
        return
        [
            new ObjectsPart(map, game), map.Strings, imports, new TerrainPart(map, files), new MapSettingsPart(map, game),
            new LightPart(map, files), new SoundPart(map, sounds), new TriggersPart(map, game, sounds, _functions), new AiPart(map, _aiFunctions),
            new CampaignPart(map, game),
        ];
    }

    // To read them takes a second, so every map has the same ones for as long as the game's data is the same.
    private GameSounds SoundsOf(GameData game)
    {
        // The map to open first is read on a thread of its own. Two that ask at once only make them twice.
        if (_sounds is not { } known || known.Game != game)
        {
            _sounds = known = new KnownSounds(game, new GameSounds(_assets.Game));
        }

        return known.Sounds;
    }

    private sealed record KnownSounds(GameData Game, GameSounds Sounds);

    private sealed record Both(IMapImports First, IMapImports Second) : IMapImports
    {
        public byte[]? ReadImport(string path) => First.ReadImport(path) ?? Second.ReadImport(path);
    }
}

/// <summary>What of the page's look the window shares.</summary>
/// <param name="Colors">The colours of its theme.</param>
/// <param name="Scale">Its size in percent.</param>
public sealed record WindowLook(WindowColors Colors, int Scale);
