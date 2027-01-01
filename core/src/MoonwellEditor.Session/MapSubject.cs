using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;

namespace MoonwellEditor.Session;

/// <summary>
/// The open map itself: opening, saving, undo and redo. What is in the map belongs to the other subjects.
/// <para>
/// A campaign can be open beside a map, each with its own edits and undo history. One of the two is in front: that is the open map
/// (<see cref="Current"/>) to every other subject, and the other one waits as it is until it comes to the front (<see cref="Show"/>).
/// </para>
/// </summary>
/// <param name="parts">Makes a map's parts, in the order a save writes them (see <see cref="OpenMap(IMapStore, Func{OpenMap, IReadOnlyList{IMapPart}}, Func{int}?)"/>).</param>
/// <param name="dialogs">Asks the user for a map; null where there is no window.</param>
/// <param name="startup">Finds the map to open first, once a page asks; null for none.</param>
public sealed class MapSubject(
    Func<OpenMap, IReadOnlyList<IMapPart>> parts, IDialogs? dialogs = null, Func<string?>? startup = null) : Subject("map")
{
    private static string OlderCampaign => Texts.Get("map.olderCampaign");
    private static string OlderGame => Texts.Get("map.olderGame");

    private readonly Event<MapState> _changed = new("changed");
    private readonly Event<OtherGame> _otherGame = new("otherGame");

    // The one in front, which is one of the two below; null for none.
    private OpenMap? _front;
    private OpenMap? _map;
    private OpenMap? _campaign;

    // Those of the two that have data of before, another game's or the campaign's from before it was saved, with the text that says so.
    private readonly Dictionary<OpenMap, string> _behind = [];
    private volatile bool _dirty;

    private Func<string?>? _startup = startup;

    // The map to open first while it is read ahead, until another is open.
    private Ahead? _ahead;
    private int _version;

    /// <summary>Raised after another map was opened, or the open one was read again, on the thread it ran on.</summary>
    public event Action? Opened;

    /// <summary>Raised after another of the two that are open came to the front, or the one there was closed, on the thread it ran on.</summary>
    public event Action? Turned;

    /// <summary>Raised whenever the page is told where the map stands, on the thread it ran on.</summary>
    public event Action<MapState>? Changed;

    /// <summary>The open map: the one in front; null until one is opened. It may be asked for on any thread.</summary>
    public OpenMap? Current => Volatile.Read(ref _front);

    /// <summary>What is open beside it: the campaign behind a map, or the map behind a campaign; null for none.</summary>
    public OpenMap? Beside => Current == _campaign ? _map : _campaign;

    /// <summary>Whether one of the two has edits that are not saved. It may be asked for on any thread.</summary>
    public bool Dirty => _dirty;

    /// <summary>
    /// The map whose files count: the open one, and until there is one that which <see cref="ReadAhead"/> read. It may be asked for
    /// on any thread.
    /// </summary>
    public OpenMap? Nearest => Current ?? Volatile.Read(ref _ahead)?.Map;

    /// <inheritdoc/>
    public override IReadOnlyList<Command> Commands =>
    [
        Command.Of<OpenArgs, MapInfo>("open", args => Open(args.Path, args.Discard)),
        Command.OfNullable<AskArgs, string>("ask", args => Ask(args.Kind)),
        Command.OfNullable("startup", TakeStartup),
        Command.OfNullable("current", () => Current is { } map ? NowOf(map) with { Beside = Beside is { } beside ? NowOf(beside) : null } : null),
        Command.Of<ShowMapArgs, ShownMap>("show", args => Show(args.Campaign)),
        Command.Do<CloseArgs>("close", args => Close(args.Discard)),
        Command.Of("undo", () => Need().Undo()),
        Command.Of("redo", () => Need().Redo()),
        Command.Of("save", () => Save(Need())),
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
    /// Opens the map at a path (see <see cref="MapStore.Open"/>) in place of the open one, or the campaign there in place of the open
    /// campaign, and brings it to the front. Unsaved edits are dropped only when the page says so, as its dialog asked the user: a page
    /// that was loaded again, and so does not know about them, cannot drop them by mistake.
    /// </summary>
    /// <exception cref="RefusedException">
    /// <see cref="MapError.Unsaved"/>, or <see cref="MapError.MapFile"/> when it cannot be opened; the map open before stays.
    /// </exception>
    public MapInfo Open(string path, bool discard)
    {
        RefuseUnsaved(CampaignStore.IsAt(path) ? _campaign : _map, discard, () => Texts.Get("error.unsavedOpen"));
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

    /// <summary>
    /// Brings the open map or the open campaign to the front. When it has data of before, it is read again: the undo history ends here
    /// then. One with unsaved edits stays as it is, and the page is told why.
    /// </summary>
    /// <param name="campaign">Whether it is the campaign.</param>
    /// <exception cref="RefusedException"><see cref="MapError.NoMap"/>: there is none.</exception>
    public ShownMap Show(bool campaign)
    {
        var map = (campaign ? _campaign : _map) ?? throw new RefusedException(MapError.NoMap, Texts.Get("error.noMap"));
        var behind = _behind.GetValueOrDefault(map) ?? (map.Store.HasOlderObjects ? OlderCampaign : null);
        if (behind != null && !map.State().Dirty)
        {
            try
            {
                CurrentMap? read = null;
                Use(ReadAnew(map), now => read = now);
                return new ShownMap(read, "");
            }
            catch (RefusedException)
            {
                // It stays as it is, and a save says why.
            }
        }

        Volatile.Write(ref _front, map);
        Turned?.Invoke();
        Tell(map);
        return new ShownMap(null, behind ?? "");
    }

    /// <summary>Closes the one in front. The other one stays open, and comes to the front once it is asked for (<see cref="Show"/>).</summary>
    /// <exception cref="RefusedException"><see cref="MapError.NoMap"/> or <see cref="MapError.Unsaved"/>.</exception>
    public void Close(bool discard)
    {
        var map = Need();
        RefuseUnsaved(map, discard, () => Texts.Get("error.unsavedClose"));
        if (map == _campaign)
        {
            _campaign = null;
        }
        else
        {
            _map = null;
        }

        _behind.Remove(map);
        Volatile.Write(ref _front, null);
        _dirty = Beside?.State().Dirty == true;
        Turned?.Invoke();
    }

    /// <summary>Whether what is at a path is open, in front or beside that.</summary>
    public bool IsOpen(string path) => new[] { _map, _campaign }.Any(map => map != null && IsSame(map.Store.Path, path));

    /// <summary>
    /// Saves a map or a campaign that is open. The other one follows: a campaign's map lies in its archive, and has its objects and files.
    /// </summary>
    /// <exception cref="RefusedException">
    /// <see cref="MapError.OpenBeside"/>: an undo or a redo has left the campaign without the map that is open, or with another one in its
    /// place. Else as in <see cref="OpenMap.Save"/>.
    /// </exception>
    public SaveReport Save(OpenMap map)
    {
        if (map == _campaign && _map is { } inside && IsIn(inside, map))
        {
            RefuseToLose(inside, map);
            var report = map.Save();
            if (report.Written.Concat(report.Removed).Any(name => IsForMaps(map.Store, name)))
            {
                _behind.TryAdd(inside, OlderCampaign);
            }

            return report;
        }

        var saved = map.Save();
        if (map == _map && _campaign is { } campaign && IsIn(map, campaign))
        {
            campaign.WroteBeside(Path.GetFileName(map.Store.Path));
        }

        return saved;
    }

    /// <summary>Reads the open map again: the edits that were not saved are dropped, and so is the undo history.</summary>
    /// <exception cref="RefusedException">
    /// <see cref="MapError.Unsaved"/>, or <see cref="MapError.MapFile"/> when it cannot be read; it is then as it was.
    /// </exception>
    public MapInfo Reload(bool discard)
    {
        var map = Need();
        RefuseUnsaved(map, discard, () => Texts.Get("error.unsavedReload"));
        return Use(ReadAnew(map));
    }

    /// <summary>
    /// Reads the open map again for the data of another game, as it goes on with the data it was read with. One that has unsaved edits,
    /// or that cannot be read, stays as it is until the page has it read again. The page is told which it is. What is open beside it is
    /// read again once it comes to the front.
    /// </summary>
    public void ReadForGame()
    {
        // One that was read ahead has the data of the game before.
        Volatile.Write(ref _ahead, null);
        foreach (var open in new[] { _map, _campaign }.OfType<OpenMap>())
        {
            _behind[open] = OlderGame;
        }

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
            var done = Save(map).Note;
            return new SavedAs(InfoOf(map), done);
        }

        var note = map.SaveAs(place);
        var saved = Read(StoreAt(place.Path));
        saved.TakeOver(map);
        saved.KeepOpen(map);
        if (saved.Options?.DataVersion is { } version && version != map.Options?.DataVersion)
        {
            note = $"{note}\n{Texts.Get("map.otherVersion", ("version", version))}".TrimStart();
        }

        if (map.Store.Campaign != null)
        {
            note = $"{note}\n{Texts.Get("campaign.savedAlone")}".TrimStart();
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
            // A map in a campaign goes beside that, as nothing but the campaign's own page puts one into it.
            var like = store.Campaign is { } campaign
                ? Path.Combine(Path.GetDirectoryName(campaign.Path)!, Path.GetFileName(store.Path))
                : store.Path;
            asked = Window.AskNewMap(store.IsCampaign ? Texts.Get("choose.saveCampaignAs") : Texts.Get("choose.saveAs"), new MapPlace(like, !store.IsArchive), extension);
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

    private static bool IsAt(IMapStore store, MapPlace place) => place.Folder != store.IsArchive && IsSame(place.Path, store.Path);

    private static bool IsSame(string path, string other) => PlainPath(path).Equals(PlainPath(other), StringComparison.OrdinalIgnoreCase);

    private static string PlainPath(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

    /// <summary>The files of the map at a path (see <see cref="MapStore.Open"/>).</summary>
    /// <exception cref="RefusedException"><see cref="MapError.MapFile"/>: it cannot be opened.</exception>
    public static IMapStore StoreAt(string path)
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

    private static bool IsIn(OpenMap map, OpenMap campaign) => map.Store.Campaign is { } own && IsSame(own.Path, campaign.Store.Path);

    // Its maps have all but its own file, its texts, which its objects have in them, and the other maps.
    private static bool IsForMaps(IMapStore campaign, string name) =>
        !campaign.IsMap(name) && (!ImportPath.IsOwn(name) || CampaignStore.IsSetting(name));

    // Its edits leave a map that is open alone, but undo and redo go back to what was before that was opened.
    private static void RefuseToLose(OpenMap inside, OpenMap campaign)
    {
        var name = Path.GetFileName(inside.Store.Path);
        if (campaign.ImportsChanges > 0
            && !FileBytes.Same(campaign.ReadImport(name), MapFiles.OnDisk(() => campaign.Store.ReadImport(name))))
        {
            throw new RefusedException(MapError.OpenBeside, Texts.Get("campaign.mapIsOpen", ("map", name)));
        }
    }

    // The new map is made before the old one is dropped, so one that cannot be read leaves the old one open.
    private OpenMap Read(IMapStore store) => new(store, parts, () => ++_version);

    private OpenMap ReadAnew(OpenMap map)
    {
        // A map can lack any file, so a folder that is gone would be read as a map with nothing in it.
        if (!map.Store.IsThere)
        {
            throw new RefusedException(MapError.MapFile, CutOffSave.NothingAt(map.Store.Path));
        }

        // One in a campaign keeps the objects of that one which it was opened with.
        var read = Read(map.Store.Campaign == null ? map.Store : StoreAt(map.Store.Path));
        read.KeepOpen(map);
        return read;
    }

    // What is to be told of it goes before where it stands: a page takes both at once.
    private MapInfo Use(OpenMap map, Action<CurrentMap>? tell = null)
    {
        map.Changed += () => Tell(map);
        if (map.Store.IsCampaign)
        {
            _campaign = map;
        }
        else
        {
            _map = map;
        }

        foreach (var gone in _behind.Keys.Where(each => each != _map && each != _campaign).ToList())
        {
            _behind.Remove(gone);
        }

        Volatile.Write(ref _front, map);
        Volatile.Write(ref _ahead, null);
        Opened?.Invoke();
        var now = NowOf(map);
        tell?.Invoke(now);
        Tell(map);
        return now.Map;
    }

    // The page shows the one in front alone, and is told of the other one once that comes there.
    private void Tell(OpenMap map)
    {
        var state = map.State();
        var front = map == Current;
        _dirty = state.Dirty || (front ? Beside : Current)?.State().Dirty == true;
        if (front)
        {
            Changed?.Invoke(state);
            _changed.Send(state);
        }
    }

    private static void RefuseUnsaved(OpenMap? map, bool discard, Func<string> text)
    {
        if (!discard && map?.State().Dirty == true)
        {
            throw new RefusedException(MapError.Unsaved, text());
        }
    }

    private IDialogs Window => dialogs ?? throw new RefusedException(DialogError.NoDialogs, Texts.Get("choose.noDialogs"));

    private string? Ask(MapKind kind) => kind switch
    {
        MapKind.Archive => Window.AskArchive(Texts.Get("choose.archive")),
        MapKind.Campaign => Window.AskFile(Texts.Get("choose.campaign"), [CampaignStore.Extension]),
        _ => Window.AskFolder(Texts.Get("choose.folder")),
    };

    // Given once, so a page that is loaded again does not open it again.
    private string? TakeStartup()
    {
        var first = _startup;
        _startup = null;
        return first?.Invoke();
    }

    private static CurrentMap NowOf(OpenMap map) => new(InfoOf(map), map.State());

    // Nothing here is on the disk alone: the map stays open when its file is gone, and a page that is loaded again has to show it.
    private static MapInfo InfoOf(OpenMap map) => new(
        Path.GetFileName(Path.TrimEndingDirectorySeparator(map.Store.Path)),
        map.Store.Path,
        map.Store.IsArchive,
        map.Expansion,
        map.Problems,
        map.Store.IsCampaign,
        map.Store.Campaign?.Path);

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
/// <param name="Path">The map: a folder, a Moonwell project's folder, or an archive file, which can be a campaign's.</param>
/// <param name="Discard">True to drop the unsaved edits of the one it takes the place of: the open map, or for a campaign the open campaign.</param>
public sealed record OpenArgs(string Path, bool Discard = false);

/// <summary>What the user is asked for.</summary>
public enum MapKind
{
    /// <summary>A folder with a map's files.</summary>
    Folder,

    /// <summary>An archive: a map or a campaign.</summary>
    Archive,

    /// <summary>A campaign.</summary>
    Campaign,
}

/// <summary>What <c>map.ask</c> takes.</summary>
/// <param name="Kind">What to ask for.</param>
public sealed record AskArgs(MapKind Kind);

/// <summary>What <c>map.show</c> takes.</summary>
/// <param name="Campaign">True for the open campaign, false for the open map.</param>
public sealed record ShowMapArgs(bool Campaign);

/// <summary>What of the two that are open came to the front. Where it stands is told with <c>map.changed</c> before this.</summary>
/// <param name="ReadAgain">
/// It, once it was read again, as it had data of before; null when it is as the page had it last.
/// </param>
/// <param name="Note">What the user should know, such as that it still has data of before; empty for nothing.</param>
public sealed record ShownMap(CurrentMap? ReadAgain, string Note);

/// <summary>What <c>map.close</c> takes.</summary>
/// <param name="Discard">True to drop its unsaved edits.</param>
public sealed record CloseArgs(bool Discard = false);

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

/// <summary>The map that was opened or read again. What an edit can change of it is in <see cref="MapState"/>.</summary>
/// <param name="Name">The map folder's name, or the archive's file name (<c>Arena.w3x</c>).</param>
/// <param name="Path">The map folder's or the archive file's full path.</param>
/// <param name="Archive">True for an archive (<c>.w3x</c>, <c>.w3m</c>), false for a folder.</param>
/// <param name="Expansion">True for a Frozen Throne map, false for a Reign of Chaos one; null when its info file does not say.</param>
/// <param name="Problems">What was wrong with its files.</param>
/// <param name="IsCampaign">Whether it is a campaign (<c>.w3n</c>) and no map.</param>
/// <param name="Campaign">The path of the campaign that the map is in; null for a map of its own.</param>
public sealed record MapInfo(
    string Name, string Path, bool Archive, bool? Expansion, IReadOnlyList<string> Problems, bool IsCampaign = false, string? Campaign = null);

/// <summary>The data of another game is in use, which the open map is to be read again for.</summary>
/// <param name="Map">
/// The map, once it was read again; null when it was not, as it has unsaved edits or cannot be read. It still has the data of the game
/// before then.
/// </param>
public sealed record OtherGame(CurrentMap? Map);

/// <summary>The open map and where it stands, for a page that was loaded again.</summary>
/// <param name="Map">The open map, as <c>map.open</c> gave it.</param>
/// <param name="State">Where it stands.</param>
/// <param name="Beside">What is open beside it; null for nothing, and where only the one is asked for.</param>
public sealed record CurrentMap(MapInfo Map, MapState State, CurrentMap? Beside = null);
