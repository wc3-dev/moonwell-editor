using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;

namespace MoonwellEditor.Session;

/// <summary>
/// The open map itself: opening, saving, undo and redo. What is in the map belongs to the other subjects.
/// </summary>
/// <param name="parts">Makes a map's parts, in the order a save writes them (see <see cref="OpenMap(IMapStore, Func{OpenMap, IReadOnlyList{IMapPart}}, Func{int}?)"/>).</param>
/// <param name="dialogs">Asks the user for a map; null where there is no window.</param>
/// <param name="startup">Finds the map to open first, once a page asks; null for none.</param>
public sealed class MapSubject(
    Func<OpenMap, IReadOnlyList<IMapPart>> parts, IDialogs? dialogs = null, Func<string?>? startup = null) : Subject("map")
{
    private readonly Event<MapState> _changed = new("changed");
    private OpenMap? _map;
    private Func<string?>? _startup = startup;
    private int _version;

    /// <summary>Raised after another map was opened, or the open one was read again, on the thread it ran on.</summary>
    public event Action? Opened;

    /// <summary>Raised with where the map stands whenever the page is told, on the thread it ran on.</summary>
    public event Action<MapState>? Changed;

    /// <summary>The open map; null until one is opened. It may be asked for on any thread.</summary>
    public OpenMap? Current => Volatile.Read(ref _map);

    /// <inheritdoc/>
    public override IReadOnlyList<Command> Commands =>
    [
        Command.Of<OpenArgs, MapInfo>("open", args => Open(args.Path, args.Discard)),
        Command.OfNullable<AskArgs, string>("ask", args => Ask(args.Archive)),
        Command.OfNullable("startup", TakeStartup),
        Command.OfNullable("current", () => Current is { } map ? new CurrentMap(InfoOf(map), map.State()) : null),
        Command.Of("undo", () => Need().Undo()),
        Command.Of("redo", () => Need().Redo()),
        Command.Of("save", () => Need().Save()),
        Command.Of<ReloadArgs, MapInfo>("reload", args => Reload(args.Discard)),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<Event> Events => [_changed];

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Errors => [typeof(MapError), typeof(DialogError), typeof(GameDataError)];

    /// <summary>The open map.</summary>
    /// <exception cref="RefusedException"><see cref="MapError.NoMap"/>: there is none.</exception>
    public OpenMap Need() => Current ?? throw new RefusedException(MapError.NoMap, Texts.Get("error.noMap"));

    /// <summary>
    /// Opens the map at a path (see <see cref="MapStore.Open"/>) in place of the open one. Unsaved edits are dropped only
    /// when the page says so, as its dialog asked the user: a page that was loaded again, and so does not know about them,
    /// cannot drop them by mistake.
    /// </summary>
    /// <exception cref="RefusedException">
    /// <see cref="MapError.Unsaved"/>, or <see cref="MapError.MapFile"/> when it cannot be opened; the map open before stays.
    /// </exception>
    public MapInfo Open(string path, bool discard)
    {
        RefuseUnsaved(discard, () => Texts.Get("error.unsavedOpen"));
        IMapStore store;
        try
        {
            store = MapStore.Open(path);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException
            or MapArchiveException or ArgumentException or NotSupportedException)
        {
            throw new RefusedException(MapError.MapFile, e.Message, e);
        }

        return Use(store);
    }

    /// <summary>Reads the open map again: the edits that were not saved are dropped, and so is the undo history.</summary>
    /// <exception cref="RefusedException">
    /// <see cref="MapError.Unsaved"/>, or <see cref="MapError.MapFile"/> when it cannot be read; it is then as it was.
    /// </exception>
    public MapInfo Reload(bool discard)
    {
        var map = Need();
        RefuseUnsaved(discard, () => Texts.Get("error.unsavedReload"));
        return Use(map.Store);
    }

    // The new map is made before the old one is dropped, so one that cannot be read leaves the old one open.
    private MapInfo Use(IMapStore store)
    {
        var map = new OpenMap(store, parts, () => ++_version);
        map.Changed += () => Tell(map);
        Volatile.Write(ref _map, map);
        Opened?.Invoke();
        Tell(map);
        return InfoOf(map);
    }

    private void Tell(OpenMap map)
    {
        var state = map.State();
        Changed?.Invoke(state);
        _changed.Send(state);
    }

    private void RefuseUnsaved(bool discard, Func<string> text)
    {
        if (!discard && Current?.State().Dirty == true)
        {
            throw new RefusedException(MapError.Unsaved, text());
        }
    }

    private string? Ask(bool archive)
    {
        if (dialogs == null)
        {
            throw new RefusedException(DialogError.NoDialogs, Texts.Get("choose.noDialogs"));
        }

        return archive
            ? dialogs.AskArchive(Texts.Get("choose.archive"))
            : dialogs.AskFolder(Texts.Get("choose.folder"));
    }

    // Given once, so a page that is loaded again does not open it again.
    private string? TakeStartup()
    {
        var first = _startup;
        _startup = null;
        return first?.Invoke();
    }

    private static MapInfo InfoOf(OpenMap map)
    {
        var store = map.Store;
        var (header, options) = MapFiles.OnDisk(() => (MapOptions.Header(store), MapOptions.Read(store)));
        return new MapInfo(
            Path.GetFileName(Path.TrimEndingDirectorySeparator(store.Path)),
            store.Path,
            store.IsArchive,
            header is { } known ? map.Strings.Shown(known.Name) : null,
            header?.Expansion,
            options,
            map.Problems);
    }
}

/// <summary>What <c>map.open</c> takes.</summary>
/// <param name="Path">The map: a folder, a Moonwell project's folder, or an archive file.</param>
/// <param name="Discard">True to drop the open map's unsaved edits.</param>
public sealed record OpenArgs(string Path, bool Discard = false);

/// <summary>What <c>map.ask</c> takes.</summary>
/// <param name="Archive">True to ask for an archive, false for a folder.</param>
public sealed record AskArgs(bool Archive);

/// <summary>What <c>map.reload</c> takes.</summary>
/// <param name="Discard">True to drop its unsaved edits.</param>
public sealed record ReloadArgs(bool Discard = false);

/// <summary>The map that was opened or read again.</summary>
/// <param name="Name">The map folder's name, or the archive's file name (<c>Arena.w3x</c>).</param>
/// <param name="Path">The map folder's or the archive file's full path.</param>
/// <param name="Archive">True for an archive (<c>.w3x</c>, <c>.w3m</c>), false for a folder.</param>
/// <param name="Title">The map's name from its info file (Scenario > Map Properties); null when it has none.</param>
/// <param name="Expansion">True for a Frozen Throne map, false for a Reign of Chaos one; null when its info file does not say.</param>
/// <param name="Options">Its game data option; null when its info file does not say.</param>
/// <param name="Problems">What was wrong with its files.</param>
public sealed record MapInfo(
    string Name, string Path, bool Archive, string? Title, bool? Expansion, MapOptions? Options, IReadOnlyList<string> Problems);

/// <summary>The open map and where it stands, for a page that was loaded again.</summary>
/// <param name="Map">The open map, as <c>map.open</c> gave it.</param>
/// <param name="State">Where it stands.</param>
public sealed record CurrentMap(MapInfo Map, MapState State);
