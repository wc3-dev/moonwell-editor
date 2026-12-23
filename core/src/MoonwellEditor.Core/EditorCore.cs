using Moonwell.GameData;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Objects;
using MoonwellEditor.Session;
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
    private readonly GameAssets _assets;
    private readonly GameDataSubject _game;
    private readonly MapSubject _map;
    private readonly MessageRunner _runner;
    private volatile bool _dirty;

    /// <summary>Makes the core; nothing is read before <see cref="Start"/>.</summary>
    public EditorCore(EditorHost host)
    {
        _host = host;
        _assets = new GameAssets(() => _map!.Current?.Store);
        _game = new GameDataSubject(LoadGame, _assets, host.Dialogs);
        _map = new MapSubject(PartsOf, host.Dialogs, host.Map);
        _map.Opened += _assets.MapChanged;
        _map.Changed += state => _dirty = state.Dirty;
        Subjects =
        [
            _game,
            new AssetsSubject(_assets),
            _map,
            new ObjectsSubject(_map),
            new TerrainSubject(_map, _assets),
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

    /// <summary>Starts loading the game's data; with no folder given and none found, the page asks for it.</summary>
    /// <returns>A task that ends once it is loaded or has failed, and never throws.</returns>
    public Task Start()
    {
        if ((_host.GameExport ?? _host.GameFolder ?? GameInstall.Find()) is { } folder)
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

    /// <summary>Ends once everything received so far has run.</summary>
    public Task Idle() => _runner.Idle();

    /// <summary>Takes no more messages, and closes the game's files.</summary>
    public void Dispose()
    {
        _runner.Dispose();
        _assets.Dispose();
    }

    private LoadedGame LoadGame(string folder) => _host.GameExport != null
        ? new LoadedGame(GameData.FromExport(folder), null)
        : LoadedGame.FromInstall(folder, _host.CacheFolder);

    // A map's parts, in the order a save writes them (docs/dev.md, "A save").
    private IReadOnlyList<IMapPart> PartsOf(OpenMap map) =>
        [new ObjectsPart(map, _game.Need()), map.Strings, new TerrainPart(map)];
}
