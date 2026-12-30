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
    private readonly Event<OtherGame> _otherGame = new("otherGame");
    private OpenMap? _map;

    // What the page was told of the open map last.
    private MapInfo? _info;
    private Func<string?>? _startup = startup;

    // The map to open first while it is read ahead, until another is open.
    private Ahead? _ahead;
    private int _version;

    /// <summary>Raised after another map was opened, or the open one was read again, on the thread it ran on.</summary>
    public event Action? Opened;

    /// <summary>Raised with where the map stands whenever the page is told, on the thread it ran on.</summary>
    public event Action<MapState>? Changed;

    /// <summary>The open map; null until one is opened. It may be asked for on any thread.</summary>
    public OpenMap? Current => Volatile.Read(ref _map);

    /// <summary>
    /// The map whose files count: the open one, and until there is one that which <see cref="ReadAhead"/> read. It may be asked for
    /// on any thread.
    /// </summary>
    public OpenMap? Nearest => Current ?? Volatile.Read(ref _ahead)?.Map;

    /// <inheritdoc/>
    public override IReadOnlyList<Command> Commands =>
    [
        Command.Of<OpenArgs, MapInfo>("open", args => Open(args.Path, args.Discard)),
        Command.OfNullable<AskArgs, string>("ask", args => Ask(args.Archive)),
        Command.OfNullable("startup", TakeStartup),
        Command.OfNullable("current", () => Current is { } map ? new CurrentMap(InfoNow(map), map.State()) : null),
        Command.Of("undo", () => Need().Undo()),
        Command.Of("redo", () => Need().Redo()),
        Command.Of("save", () => Need().Save()),
        Command.OfNullable<SaveAsArgs, SavedAs>("saveAs", args => SaveAs(args.Path)),
        Command.Of<ReloadArgs, MapInfo>("reload", args => Reload(args.Discard)),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<Event> Events => [_changed, _otherGame];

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
        _ahead?.Done.Wait();
        return Use(_ahead is { Map: { } map } ahead && ahead.Path == path && IsAsRead(ahead, map) ? map : Read(StoreAt(path)));
    }

    /// <summary>
    /// Reads the map to open first before a page asks for it, as the page takes about as long to load. It returns at once: the map
    /// is read beside the messages, none of which reaches it before <see cref="Open"/>, and that waits for it. One that cannot be
    /// read is left: the page is told why once it opens it.
    /// </summary>
    /// <param name="prepare">Makes ready of the map what will be asked of it. It must not throw.</param>
    public void ReadAhead(Action<OpenMap> prepare)
    {
        if (Current != null || _startup?.Invoke() is not { } path)
        {
            return;
        }

        var ahead = new Ahead(path);
        Volatile.Write(ref _ahead, ahead);
        ahead.Done = Task.Run(() =>
        {
            try
            {
                var store = StoreAt(path);
                ahead.Stamp = StampOf(store);
                prepare(ahead.Map = Read(store));
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                // As above.
            }
        });
    }

    /// <summary>Reads the open map again: the edits that were not saved are dropped, and so is the undo history.</summary>
    /// <exception cref="RefusedException">
    /// <see cref="MapError.Unsaved"/>, or <see cref="MapError.MapFile"/> when it cannot be read; it is then as it was.
    /// </exception>
    public MapInfo Reload(bool discard)
    {
        var map = Need();
        RefuseUnsaved(discard, () => Texts.Get("error.unsavedReload"));
        return Use(ReadAnew(map));
    }

    /// <summary>
    /// Reads the open map again for the data of another game, as it goes on with the data it was read with. One that has unsaved edits,
    /// or that cannot be read, stays as it is until the page has it read again. The page is told which it is.
    /// </summary>
    public void ReadForGame()
    {
        // One that was read ahead has the data of the game before.
        Volatile.Write(ref _ahead, null);
        if (Current is not { } map)
        {
            return;
        }

        if (!map.State().Dirty)
        {
            try
            {
                Use(ReadAnew(map), read => _otherGame.Send(new OtherGame(read)));
                return;
            }
            catch (RefusedException)
            {
                // As above.
            }
        }

        _otherGame.Send(new OtherGame(null));
    }

    // The other map is read as any that is opened, so the undo history ends here. Null when the user did not say where it goes.
    private SavedAs? SaveAs(string? typed)
    {
        var map = Need();
        if (PlaceFor(map.Store, map.Extension, typed) is not { } place)
        {
            return null;
        }

        if (IsAt(map.Store, place))
        {
            // The save can give the map other options, as the mark of a melee map is part of them.
            var done = map.Save().Note;
            return new SavedAs(InfoNow(map), done);
        }

        var note = map.SaveAs(place);
        var saved = Read(StoreAt(place.Path));
        saved.TakeOver(map);
        saved.KeepOpen(map);
        if (saved.Options?.DataVersion is { } version && version != map.Options?.DataVersion)
        {
            note = $"{note}\n{Texts.Get("map.otherVersion", ("version", version))}".TrimStart();
        }

        return new SavedAs(Use(saved), note);
    }

    // Windows asks before a map is replaced, by the name the user gave it. Where the user types the path, none is.
    private MapPlace? PlaceFor(IMapStore store, string extension, string? typed)
    {
        MapPlace? asked = null;
        MapPlace place;
        if (typed == null)
        {
            asked = Window.AskNewMap(Texts.Get("choose.saveAs"), new MapPlace(store.Path, !store.IsArchive), extension);
            if (asked == null)
            {
                return null;
            }

            place = asked.Named(extension);
        }
        else
        {
            place = new MapPlace(MapFiles.OnDisk(() => FullPath(typed)), !store.IsArchive).Named(extension);
        }

        return place != asked && !IsAt(store, place) && Path.Exists(place.Path)
            ? throw new RefusedException(MapError.PlaceTaken, Texts.Get("map.taken", ("path", place.Path)))
            : place;
    }

    private static string FullPath(string typed)
    {
        try
        {
            return Path.GetFullPath(typed);
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException)
        {
            throw new IOException(e.Message, e);
        }
    }

    private static bool IsAt(IMapStore store, MapPlace place) =>
        place.Folder != store.IsArchive && PlainPath(place.Path).Equals(PlainPath(store.Path), StringComparison.OrdinalIgnoreCase);

    private static string PlainPath(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

    private static IMapStore StoreAt(string path)
    {
        try
        {
            return MapStore.Open(path);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException
            or MapArchiveException or ArgumentException or NotSupportedException)
        {
            throw new RefusedException(MapError.MapFile, e.Message, e);
        }
    }

    // An archive has one for all its files. In a folder this is the one that World Editor always writes.
    private static string StampOf(IMapStore store) => store.Stamp("war3map.w3i");

    // One whose stamp cannot be had is read again, which says why.
    private static bool IsAsRead(Ahead ahead, OpenMap map)
    {
        try
        {
            return ahead.Stamp == StampOf(map.Store);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    // The new map is made before the old one is dropped, so one that cannot be read leaves the old one open.
    private OpenMap Read(IMapStore store) => new(store, parts, () => ++_version);

    private OpenMap ReadAnew(OpenMap map)
    {
        // A map can lack any file, so a folder that is gone would be read as a map with nothing in it.
        if (!IsThere(map.Store))
        {
            throw new RefusedException(MapError.MapFile, Texts.Get("map.nothingAt", ("path", map.Store.Path)));
        }

        var read = Read(map.Store);
        read.KeepOpen(map);
        return read;
    }

    // What is to be told of it goes before where it stands: a page takes both at once.
    private MapInfo Use(OpenMap map, Action<CurrentMap>? tell = null)
    {
        // It reads the disk too.
        var info = _info = InfoOf(map);
        map.Changed += () => Tell(map);
        Volatile.Write(ref _map, map);
        Volatile.Write(ref _ahead, null);
        Opened?.Invoke();
        tell?.Invoke(new CurrentMap(info, map.State()));
        Tell(map);
        return info;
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

    private IDialogs Window => dialogs ?? throw new RefusedException(DialogError.NoDialogs, Texts.Get("choose.noDialogs"));

    private string? Ask(bool archive) =>
        archive ? Window.AskArchive(Texts.Get("choose.archive")) : Window.AskFolder(Texts.Get("choose.folder"));

    // Given once, so a page that is loaded again does not open it again.
    private string? TakeStartup()
    {
        var first = _startup;
        _startup = null;
        return first?.Invoke();
    }

    private static bool IsThere(IMapStore store) => store.IsArchive ? File.Exists(store.Path) : Directory.Exists(store.Path);

    // The map stays open when its file is gone or another program has it, and a page that is loaded again has to show it then too.
    private MapInfo InfoNow(OpenMap map)
    {
        try
        {
            if (IsThere(map.Store))
            {
                return _info = InfoOf(map);
            }
        }
        catch (RefusedException)
        {
            // As below.
        }

        // A save can have given it others since.
        return _info! with { Options = map.Options };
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

    // A map that is read before it is asked for.
    private sealed class Ahead(string path)
    {
        private volatile OpenMap? _map;

        // The path it is asked for by.
        public string Path { get; } = path;

        // Its stamp before it was read.
        public string? Stamp { get; set; }

        // The map once it is read; null for one that cannot be.
        public OpenMap? Map
        {
            get => _map;
            set => _map = value;
        }

        public Task Done { get; set; } = Task.CompletedTask;
    }
}

/// <summary>What <c>map.open</c> takes.</summary>
/// <param name="Path">The map: a folder, a Moonwell project's folder, or an archive file.</param>
/// <param name="Discard">True to drop the open map's unsaved edits.</param>
public sealed record OpenArgs(string Path, bool Discard = false);

/// <summary>What <c>map.ask</c> takes.</summary>
/// <param name="Archive">True to ask for an archive, false for a folder.</param>
public sealed record AskArgs(bool Archive);

/// <summary>What <c>map.saveAs</c> takes.</summary>
/// <param name="Path">
/// Where the map goes, for a page with no window to ask in; null to ask the user. It is kept as the open one is, as an archive or a folder.
/// </param>
public sealed record SaveAsArgs(string? Path = null);

/// <summary>The map that another was saved as, which is open now in its place.</summary>
/// <param name="Map">It, as <c>map.open</c> gives it.</param>
/// <param name="Note">What the user should know about the save, as that of <c>map.save</c>; empty for nothing.</param>
public sealed record SavedAs(MapInfo Map, string Note);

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

/// <summary>The data of another game is in use, which the open map is to be read again for.</summary>
/// <param name="Map">
/// The map, once it was read again; null when it was not, as it has unsaved edits or cannot be read. It still has the data of the game
/// before then.
/// </param>
public sealed record OtherGame(CurrentMap? Map);

/// <summary>The open map and where it stands, for a page that was loaded again.</summary>
/// <param name="Map">The open map, as <c>map.open</c> gave it.</param>
/// <param name="State">Where it stands.</param>
public sealed record CurrentMap(MapInfo Map, MapState State);
