using Moonwell.GameData;
using MoonwellEditor.Bridge;

namespace MoonwellEditor.Files.Game;

/// <summary>
/// The game's standard data, loaded in the background from the Warcraft III folder. A map can be opened once it is there. While another
/// folder loads, the data in use stays, and for good when that folder has none.
/// </summary>
/// <param name="load">Loads the data of a folder.</param>
/// <param name="assets">Takes the files of each folder whose data was loaded.</param>
/// <param name="dialogs">Asks the user for the folder; null where there is no window.</param>
public sealed class GameDataSubject(Func<string, LoadedGame> load, GameAssets assets, IDialogs? dialogs = null)
    : Subject("gameData")
{
    private readonly Event<GameDataState> _changed = new("changed");
    private readonly Lock _lock = new();
    private GameDataState _state = new(null, false, null, null, 0);
    private GameData? _data;

    // The build and language of the data in use.
    private string? _build;

    /// <summary>Raised once other data has taken the place of the data in use, on the thread that loaded it.</summary>
    public event Action? Replaced;

    /// <summary>Raised with why the data of a folder could not be loaded, for a log. The page has the message alone.</summary>
    public event Action<Exception>? Broke;

    /// <inheritdoc/>
    public override bool TouchesMap => false;

    /// <inheritdoc/>
    public override IReadOnlyList<Command> Commands =>
    [
        Command.Of("state", () => State),
        Command.Of("choose", Choose),
        Command.Of("choices", () => Need().Choices),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<Event> Events => [_changed];

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Errors => [typeof(GameDataError), typeof(DialogError)];

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Rules => [typeof(PlayerRules)];

    /// <summary>Where the game's data stands.</summary>
    public GameDataState State
    {
        get
        {
            lock (_lock)
            {
                return _state;
            }
        }
    }

    /// <summary>The load that is running or ran last. Awaiting it never throws.</summary>
    public Task Loading { get; private set; } = Task.CompletedTask;

    /// <summary>The loaded data, for the subjects that need it.</summary>
    /// <exception cref="RefusedException">A <see cref="GameDataError"/>: it is not there, or not yet.</exception>
    public GameData Need()
    {
        lock (_lock)
        {
            return _data ?? throw _state switch
            {
                { Folder: null } => new RefusedException(GameDataError.GameDataMissing, Texts.Get("error.gameDataMissing")),
                { Error: { } error } => new RefusedException(
                    GameDataError.GameDataFailed, Texts.Get("error.gameDataFailed", ("error", error))),
                _ => new RefusedException(GameDataError.GameDataLoading, Texts.Get("error.gameDataLoading")),
            };
        }
    }

    /// <summary>
    /// Starts loading the data of a folder. A newer load makes an older one that is still running count for nothing. The data in use
    /// stays until this one is there, and after that too when it is of the same folder, build and language: then nothing is replaced.
    /// </summary>
    public void Load(string folder)
    {
        int started;
        lock (_lock)
        {
            started = Tell(folder, null).Version;
        }

        Loading = Task.Run(() =>
        {
            LoadedGame? game = null;
            string? error = null;
            try
            {
                game = load(folder);
            }
            catch (Exception exception)
            {
                error = exception.Message;
                Broke?.Invoke(exception);
            }

            bool replaced;
            lock (_lock)
            {
                if (_state.Version != started)
                {
                    game?.Files?.Dispose();
                    return;
                }

                if (game is { Files: { } files })
                {
                    assets.Use(files);
                }
                else
                {
                    assets.UseNone();
                }

                replaced = game != null && _data != null
                    && !(IsInUse(folder) && (game.Build, game.Data.GameVersion) == (_build, _data.GameVersion));
                if (game != null && (replaced || _data == null))
                {
                    (_data, _build) = (game.Data, game.Build);
                }

                Tell(folder, error, game != null);
            }

            if (replaced)
            {
                Replaced?.Invoke();
            }
        });
    }

    // Whether the data in use is a folder's.
    private bool IsInUse(string folder)
    {
        static string Plain(string? path) => Path.TrimEndingDirectorySeparator(path ?? "");
        return Plain(folder).Equals(Plain(_state.Folder), StringComparison.OrdinalIgnoreCase);
    }

    // Says where the load of a folder stands: it runs, or it is over with the data there or an error.
    private GameDataState Tell(string folder, string? error, bool loaded = false)
    {
        _state = _data == null || loaded
            ? new GameDataState(folder, loaded, null, error, _state.Version + 1, _data?.GameVersion)
            : _state with { Next = folder, Error = error, Version = _state.Version + 1 };
        _changed.Send(_state);
        return _state;
    }

    private GameDataState Choose()
    {
        if (dialogs == null)
        {
            throw new RefusedException(DialogError.NoDialogs, Texts.Get("choose.noDialogs"));
        }

        if (dialogs.AskFolder(Texts.Get("choose.game")) is { Length: > 0 } folder)
        {
            Load(folder);
        }

        return State;
    }
}

/// <summary>The game of a folder.</summary>
/// <param name="Data">Its standard data.</param>
/// <param name="Files">Its files; null when only the data was read.</param>
/// <param name="Build">Its build and language; null when only the data was read.</param>
public sealed record LoadedGame(GameData Data, GameFiles? Files, string? Build = null)
{
    /// <summary>
    /// Reads a Warcraft III install, its data from the cache in <paramref name="cacheFolder"/> when that is of the same
    /// build of the game.
    /// </summary>
    /// <exception cref="DirectoryNotFoundException">The folder holds no install.</exception>
    /// <exception cref="IOException">The install's storage cannot be read.</exception>
    public static LoadedGame FromInstall(string folder, string cacheFolder)
    {
        GameData.RequireInstall(folder);
        // Most often the data is in the cache, and to read that takes as long as to open the files.
        var build = GameInstall.Build(folder);
        var cached = Task.Run(() => GameData.Cached(folder, build, cacheFolder));
        var files = GameFiles.Open(folder);
        try
        {
            return new LoadedGame(cached.GetAwaiter().GetResult() ?? GameData.Load(files, cacheFolder), files, Cache.Stamp(build));
        }
        catch
        {
            files.Dispose();
            throw;
        }
    }
}

/// <summary>Why what needs the game's data is refused.</summary>
public enum GameDataError
{
    /// <summary>No Warcraft III folder is chosen or found.</summary>
    GameDataMissing,

    /// <summary>It is still loading.</summary>
    GameDataLoading,

    /// <summary>It could not be loaded.</summary>
    GameDataFailed,
}

/// <summary>Where the game's data stands.</summary>
/// <param name="Folder">The folder it is read from; null when none is chosen or found.</param>
/// <param name="Loaded">True once it is there for what needs it.</param>
/// <param name="Next">
/// Another folder that was asked for while the data of <paramref name="Folder"/> is there, which stays in use until that one has loaded.
/// Null for none, and once it has.
/// </param>
/// <param name="Error">Why the folder asked for last could not be loaded; null when it was, or while it loads.</param>
/// <param name="Version">Goes up with every change, so the page can drop a state older than the one it has.</param>
/// <param name="Game">The game's version once loaded (<c>3.0.1.24371</c>); null before.</param>
public sealed record GameDataState(string? Folder, bool Loaded, string? Next, string? Error, int Version, string? Game = null);
