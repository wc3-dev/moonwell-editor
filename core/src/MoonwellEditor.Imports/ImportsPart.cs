using System.Collections.Immutable;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Session;

namespace MoonwellEditor.Imports;

/// <summary>
/// The files the open map has besides its own, which World Editor calls imported: those in its list (<c>war3map.imp</c>), and any
/// others that lie in it, as World Editor takes them too when it opens a map that is a folder.
/// <para>
/// Another part that brings files into the map, as a sound does, uses <see cref="Put"/>, <see cref="Move"/> and
/// <see cref="Remove"/> inside its own <see cref="OpenMap.Do"/>: one undo then takes back both. It never touches the files' list
/// itself.
/// </para>
/// </summary>
/// <param name="map">The open map.</param>
public sealed class ImportsPart(OpenMap map) : IMapPart, IMapImports
{
    // How many files are in the memory at once when they are looked through.
    private const int AtOnce = 50;

    // One of the map's own files, which this editor listed as an import before 0.5 was finished. World Editor's list never has it.
    private const string WronglyListed = "war3mapPostProcessing.txt";

    // What a model and a picture can be in the map that the data name by another extension or by none.
    private static readonly string[] ModelFiles = [".mdx", ".mdl"];
    private static readonly string[] PictureFiles = [".blp", ".dds", ".tga"];

    private static readonly IReadOnlyDictionary<string, string> NoMoves = ImmutableDictionary<string, string>.Empty;

    private readonly Spool _spool = new();

    // Null until the files are first asked for. Other threads read it (ReadImport).
    private volatile State? _state;
    private readonly HashSet<string> _touched = new(StringComparer.OrdinalIgnoreCase);
    private byte[]? _list;
    private string? _problem;

    // Whether that is only because another program had the list just then. It is read again with the next question.
    private bool _unread;
    private bool _held;

    // What another program has put in the map's folder since the map was opened, and which of that a step of the history has taken the
    // place of: a step knows only what was there when its edit was made.
    private readonly HashSet<Content> _found = [];
    private readonly HashSet<Content> _displaced = [];

    // What the save that is being made takes from the map, and so has kept outside it, with what the map calls it.
    private readonly Dictionary<Content, string> _taken = [];

    // The save that is being made.
    private SaveFiles? _save;

    // What the parts have put into the last save of the map itself: what comes into the map by that, no other program has put there.
    private IReadOnlyList<string> _put = [];

    // The files that the map had on disk when it was last looked through.
    private HashSet<string>? _onDisk;

    /// <inheritdoc/>
    public string Name => "imports";

    /// <summary>None: the page shows <see cref="Problem"/> where the files are.</summary>
    public IReadOnlyList<string> Problems => [];

    /// <inheritdoc/>
    public bool ChangedBySave { get; private set; }

    /// <summary>Why the files cannot be edited, for the user; null when they can.</summary>
    public string? Problem
    {
        get
        {
            ReadAgain();
            return _problem;
        }
    }

    /// <inheritdoc/>
    public bool MissedUses { get; private set; }

    /// <summary>The files as they are now, by their paths.</summary>
    internal ImmutableDictionary<string, Import> Files => Current.Now;

    private State Current
    {
        get
        {
            if (_state == null)
            {
                ReadFiles();
            }

            return _state!;
        }
    }

    /// <summary>
    /// Reads the map's list of imports again when another program had it the last time. That can be over a moment later.
    /// </summary>
    internal void ReadAgain()
    {
        if (_state == null)
        {
            ReadFiles();
        }
        else if (_unread)
        {
            ReadFiles();
            if (!_unread)
            {
                map.Found(this);
            }
        }
    }

    /// <summary>
    /// The files that edits, undo and redo have changed since this was asked last, by the paths that the map's data name them by.
    /// </summary>
    public IReadOnlyList<string> TakeTouched()
    {
        var touched = _touched.ToList();
        _touched.Clear();
        return touched;
    }

    /// <summary>Whether the map has a file at a path now, one of its own or an imported one. Either slash.</summary>
    public bool Has(string path)
    {
        var name = ImportPath.Normal(path);
        return Files.ContainsKey(name) || (!Knows(Current, name) && map.Store.Has(name));
    }

    /// <summary>
    /// Whether the map has an imported file at a path, which can be moved, replaced or removed. One that came into the map's folder since
    /// that was looked through is among them from now on.
    /// </summary>
    public bool Finds(string path)
    {
        var name = ImportPath.Normal(path);
        return Files.ContainsKey(name) || (!ImportPath.IsOwn(name) && IsFoundOnDisk(name));
    }

    /// <summary>
    /// Has the files that some names lead to among the imported ones from now on, where the map is an archive that does not say what they
    /// are called, as many have that are made so that nobody opens them.
    /// </summary>
    /// <param name="names">The names, as data have them (see <see cref="FilePaths"/>).</param>
    internal void FindNamed(IEnumerable<string> names)
    {
        if (!map.Store.IsArchive)
        {
            return;
        }

        foreach (var name in names.Select(ImportPath.Normal).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var extension = Path.GetExtension(name);
            string[] others =
                ModelFiles.Contains(extension, StringComparer.OrdinalIgnoreCase) ? ModelFiles
                : PictureFiles.Contains(extension, StringComparer.OrdinalIgnoreCase) ? PictureFiles
                : extension.Length == 0 ? [.. ModelFiles, .. PictureFiles] : [extension];
            foreach (var path in others.Select(each => name[..^extension.Length] + each))
            {
                foreach (var mode in Enum.GetValues<ImportMode>())
                {
                    Finds(new ImportPath(mode, Teen: false, "", path).ToString());
                }
            }
        }
    }

    /// <summary>
    /// The bytes of some imported files, by their paths: an archive is opened for them only once. One that cannot be read is not among them.
    /// </summary>
    internal IReadOnlyDictionary<string, byte[]> ReadReadable(IReadOnlyCollection<Import> files)
    {
        var inMap = OnDisk(() => map.Store.ReadReadable([.. files.Select(file => file.Content.InMapAt).OfType<string>().Where(map.Store.Has)]));
        return (
            from file in files
            let bytes = Edited(file) ?? (file.Content.InMapAt is { } path ? inMap.GetValueOrDefault(path) : null)
                ?? MissingFiles.OrNull(file.Content.Read)
            where bytes != null
            select (file.Path, bytes)).ToDictionary(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Why no file can be put at a path, be it in place of one that is there, for the user; null when one can.</summary>
    public string? ProblemAt(string path)
    {
        var name = ImportPath.Normal(path);
        return Files.TryGetValue(name, out var there)
            ? map.Store.WriteProblem(there.Path)
            : ImportPath.ProblemOf(name) ?? map.Store.WriteProblem(name);
    }

    /// <summary>
    /// An imported file as it is now, for an edit that is made of what is in it; null when the map has none. One that is on disk is held
    /// from then on: a save is refused once it is another one there (<see cref="OpenMap.Read"/>).
    /// </summary>
    /// <exception cref="RefusedException"><see cref="MapError.MapFile"/>: it cannot be read.</exception>
    public byte[]? ReadToEdit(string path)
    {
        var name = ImportPath.Normal(path);
        return Files.TryGetValue(name, out var file) ? file.Content.InMapAt is { } there ? map.Read(there) : file.Content.Read()
            : Knows(Current, name) ? null
            : map.Read(name);
    }

    /// <summary>The paths of the imported files, and of a campaign's maps, which are files of it too.</summary>
    public IEnumerable<string> Paths => Files.Keys;

    /// <summary>The size of such a file in bytes; null when the map has none by the path, or only lists it.</summary>
    public long? SizeOf(string path) => Files.TryGetValue(ImportPath.Normal(path), out var file) ? file.Content.SizeIn(OnDisk(map.Store.Sizes)) : null;

    /// <summary>
    /// The imported files with an extension (<c>.wai</c>), by their paths, in order. Each has something that is another one once the
    /// file has something else in it, for what is kept of it.
    /// </summary>
    public IReadOnlyList<(string Path, object Content)> With(string extension) =>
    [
        .. Files.Values.Where(file => file.Path.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
            .OrderBy(file => file.Path, StringComparer.OrdinalIgnoreCase)
            .Select(file => (file.Path, (object)file.Content)),
    ];

    /// <inheritdoc/>
    public IReadOnlyList<string> ImportsWith(string extension) => [.. With(extension).Select(file => file.Path)];

    /// <inheritdoc/>
    public bool Uses(string path) =>
        _state is not { } state || state.Now.Values.Any(file => path.Equals(file.Content.InMapAt, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// A file of the map's as it is now, saved or not, but for what another part has changed in it and not saved yet
    /// (<see cref="IMapPart.Now"/>). This may be called on any thread.
    /// </summary>
    /// <inheritdoc/>
    public byte[]? ReadImport(string path)
    {
        if (_state is not { } state)
        {
            return map.Store.ReadImport(path);
        }

        var name = ImportPath.Normal(path);
        return state.Now.TryGetValue(name, out var file) ? file.Content.Read()
            : Knows(state, name) ? null
            : map.Store.ReadImport(path);
    }

    /// <summary>Imports a file, as a step of an edit.</summary>
    /// <param name="edit">The edit, of this part or another one.</param>
    /// <param name="path">Its path in the map, with either slash.</param>
    /// <param name="bytes">What is in it.</param>
    /// <param name="replace">Whether it may take the place of an imported file that is there.</param>
    /// <returns>The path as the map has it.</returns>
    /// <exception cref="RefusedException">
    /// <see cref="ImportsError.BadPath"/>, <see cref="ImportsError.PathTaken"/> or <see cref="ImportsError.ListFile"/>.
    /// </exception>
    public string Put(Edit edit, string path, byte[] bytes, bool replace = false)
    {
        Hold();
        var name = ImportPath.Normal(path);
        if (Files.TryGetValue(name, out var there) && replace)
        {
            // One that cannot be read has something else in it.
            if (!FileBytes.Same(MissingFiles.OrNull(() => BytesOf(there)), bytes))
            {
                RefuseLocalized(there.Path);
                if (!FileBytes.Same(MissingFiles.OrNull(there.Content.Read), bytes))
                {
                    Change(edit, [new Import(there.Path, New(bytes))]);
                }

                map.FilesChanged(
                    edit, new FileChanges(NoMoves, [NameOf(there.Path)], IsIn(Files), places: [there.Path]));
            }

            return there.Path;
        }

        RefusePath(name, Files);
        Change(edit, [new Import(name, New(bytes))]);
        map.FilesChanged(edit, new FileChanges(NoMoves, [], places: [name]));
        return name;
    }

    /// <summary>Gives imported files other paths, as a step of an edit; all of them, or none when one cannot have its new one.</summary>
    /// <param name="edit">The edit, of this part or another one.</param>
    /// <param name="paths">The new paths, by those they have.</param>
    /// <exception cref="RefusedException">
    /// <see cref="ImportsError.NoFile"/>, <see cref="ImportsError.BadPath"/>, <see cref="ImportsError.PathTaken"/>,
    /// <see cref="ImportsError.ListFile"/>, or <see cref="ImportsError.Disk"/> for a damaged file of an archive.
    /// </exception>
    public void Move(Edit edit, IReadOnlyDictionary<string, string> paths)
    {
        Hold();
        var moves = paths
            .Select(path => (File: Need(path.Key), To: ImportPath.Normal(path.Value)))
            .Where(move => move.File.Path != move.To)
            .ToList();
        RefuseToLose([.. moves.Select(move => move.File)]);
        RefuseDamaged([.. moves.Select(move => move.File)]);

        // Two files can change places: a path is free once the file that had it has left.
        var rest = Files.RemoveRange(moves.Select(move => move.File.Path));
        foreach (var (file, to) in moves)
        {
            RefusePath(to, rest);
            rest = rest.Add(to, new Import(to, file.Content));
        }

        Change(edit, [.. moves.Select(move => rest[move.To])], [.. moves.Select(move => move.File.Path)]);

        // While another file has the name still, such as the one for another graphics mode or a language, it goes on standing for that.
        var stays = IsIn(Files.RemoveRange(moves.Select(move => move.To)));
        map.FilesChanged(edit, new FileChanges(
            moves.Select(move => (Before: ImportPath.Of(move.File.Path), Now: NameOf(move.To)))
                .Where(move => move.Before.Name != move.Now && !stays(move.Before.Name))
                .OrderBy(move => move.Before.Mode)
                .DistinctBy(move => move.Before.Name, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(move => move.Before.Name, move => move.Now, StringComparer.OrdinalIgnoreCase),
            [],
            stays,
            [.. moves.SelectMany(move => new[] { move.File.Path, move.To })]));
    }

    /// <summary>Takes imported files out of the map, as a step of an edit.</summary>
    /// <param name="edit">The edit, of this part or another one.</param>
    /// <param name="paths">Their paths.</param>
    /// <exception cref="RefusedException">
    /// <see cref="ImportsError.NoFile"/>, <see cref="ImportsError.BadPath"/> or <see cref="ImportsError.ListFile"/>.
    /// </exception>
    public void Remove(Edit edit, IReadOnlyCollection<string> paths)
    {
        Hold();
        RefuseToLose([.. paths.Select(Need)]);
        var files = paths.Select(path => Need(path).Path).ToList();
        Change(edit, [], files);
        map.FilesChanged(edit, new FileChanges(NoMoves, [], IsIn(Files), files));
    }

    /// <summary>
    /// What the imported models and texts name, and the texts that say how the game looks in this map. None of them follows a file.
    /// One that cannot be read names nothing, as far as anybody can tell.
    /// </summary>
    /// <inheritdoc/>
    public IEnumerable<FileUse> FileUses()
    {
        MissedUses = false;
        var files = Files.Values.Where(file => NamesFiles(file.Path)).ToList();
        var sizes = OnDisk(map.Store.Sizes);
        foreach (var some in files.Where(file => file.Content.Names == null).Chunk(AtOnce))
        {
            // An archive is opened once for all of them. The list can name what the map does not have, by names that no file can have.
            var inMap = OnDisk(() => map.Store.ReadReadable(
                [.. some.Select(file => file.Content.InMapAt).OfType<string>().Where(sizes.ContainsKey)]));
            foreach (var file in some)
            {
                file.Content.Names = NamesOf(() =>
                    (file.Content.InMapAt is { } path ? inMap.GetValueOrDefault(path) : null) ?? file.Content.Read());
            }
        }

        return
            from text in files.Select(file => (file.Path, file.Content.Names))
            where text.Names != null
            from name in text.Names
            where !name.Equals(NameOf(text.Path), StringComparison.OrdinalIgnoreCase)
            select new FileUse(FileUser.File, name, text.Path) { Follows = false };

        // Null for one that could not be read, which is asked again the next time. A damaged one of an archive stays so.
        IReadOnlyCollection<string>? NamesOf(Func<byte[]?> read)
        {
            var isRead = MissingFiles.TryRead(read, out var bytes);
            MissedUses |= !isRead && !map.Store.IsArchive;
            return isRead || map.Store.IsArchive ? FileNamesIn.Bytes(bytes) : null;
        }
    }

    /// <inheritdoc/>
    public int Changes()
    {
        if (_state is not { } state || state.Now == state.Saved)
        {
            return 0;
        }

        // A file that was moved is one change, not one that went and one that came.
        var come = Others(state.Now, state.Saved);
        var moved = come.Select(file => file.Content).ToHashSet();
        return come.Count + Others(state.Saved, state.Now)
            .Count(file => !moved.Contains(file.Content) && !state.Now.ContainsKey(file.Path));
    }

    /// <inheritdoc/>
    public void Write(SaveFiles save)
    {
        if (!save.Copies)
        {
            _save = save;
            _put = save.Written;
        }

        if (_held && _state is { } state)
        {
            WriteFiles(save, state);
        }

        if (save.Packs)
        {
            ListAll(save);
        }
    }

    private void WriteFiles(SaveFiles save, State state)
    {
        // After a save that failed part way the map has some of what that one wrote, which the user may have undone since. So what was
        // changed then is gone over again, whether it differs from the last save that worked or not.
        var gone = Others(state.Saved, state.Now);
        var changed = gone.Concat(Others(state.Now, state.Saved)).Select(file => file.Path).Concat(map.PartlySaved ? state.Changed : [])
            .ToImmutableSortedSet(StringComparer.OrdinalIgnoreCase);
        _state = state with { Changed = changed };
        if (changed.IsEmpty)
        {
            return;
        }

        save.ReadAhead(changed.Concat(changed.Select(state.StoredAs)));

        // A copy takes nothing from the map.
        foreach (var file in gone.Where(file => !save.Copies && !save.IsDamaged(state.StoredAs(file.Path))))
        {
            if (file.Content.InMapAt is { } there)
            {
                _taken[file.Content] = there;
            }

            file.Content.Keep(save.Before(state.StoredAs(file.Path)));
        }

        foreach (var path in changed)
        {
            // One that appeared on disk meanwhile must not be silently overwritten or taken away: a file can be new since the last save
            // (for instance after undo and redo), or a step of the history has taken the place of one that a save has found. A copy leaves it
            // where it is.
            if (!save.Copies && (state.Saved.TryGetValue(path, out var saved) ? _displaced.Contains(saved.Content) : !IsOfFailedSave(state, path))
                && (save.Before(state.StoredAs(path)) != null || save.IsDamaged(state.StoredAs(path))))
            {
                throw new RefusedException(MapError.ChangedOnDisk, Texts.Get("imports.fileChangedOnDisk", ("path", path)));
            }

            if (state.Now.TryGetValue(path, out var file))
            {
                var bytes = file.Content.Read();
                if (bytes != null)
                {
                    save.Put(file.Path, bytes);
                }

                if (bytes == null || state.StoredAs(path) != path)
                {
                    save.Remove(state.StoredAs(path));
                }
            }
            else
            {
                save.Remove(state.StoredAs(path));
            }
        }

        // World Editor drops what its list does not have, so a file that lay in the map without being in it is put there too.
        PutList(save, changed, state.Now.Keys);
    }

    // World Editor takes all that lies in a folder, but of an archive only what the list has. So a folder that goes into one has all its
    // files listed, those too that came since they were read, but for the ones that an archive cannot have.
    private void ListAll(SaveFiles save)
    {
        if (Problem != null)
        {
            return;
        }

        var since = save.NamesOnDisk().Select(ImportPath.Normal)
            .Where(path => path.Length > 0 && !ImportPath.IsOwn(path) && !Knows(Current, path));
        var files = Files.Keys.Concat(since).ToLookup(MapCopy.CanPack);
        PutList(save, files[false], files[true]);
    }

    private void PutList(SaveFiles save, IEnumerable<string> without, IEnumerable<string> with)
    {
        var list = ImportList.Changed(
            save.Read(ImportList.FileName),
            [.. without, WronglyListed],
            [.. with.Where(path => !map.Store.IsMap(path)).Order(StringComparer.OrdinalIgnoreCase)],
            map.Store.ImportFolder);
        if (list != null)
        {
            save.Put(ImportList.FileName, list);
        }
    }

    /// <inheritdoc/>
    public void Saved()
    {
        _taken.Clear();
        ChangedBySave = false;
        var save = _save!;
        _save = null;
        if (_state is not { } state)
        {
            return;
        }

        // Another part can have taken a file that it once brought, as an undone light's model.
        var takenByOthers = state.Now.Values
            .Where(file => (file.Content.InMapAt == null || save.Changed(file.Path)) && save.Read(file.Path) == null)
            .Select(file => (File: file, Bytes: save.Before(file.Path) ?? file.Content.Read())).ToList();

        // What was not kept, as it could not be read, is gone for good: its path can be another file's now.
        foreach (var file in Others(state.Saved, state.Now))
        {
            file.Content.Keep(null);
        }

        state = new State(state.Now, state.Now, state.Names.RemoveRange(state.Changed), State.None.Changed);
        foreach (var file in state.Now.Values)
        {
            file.Content.Saved(state.StoredAs(file.Path));
        }

        _displaced.Clear();

        // Another part may have brought files of its own, as a new light does.
        _state = state;
        ReadFiles();
        ChangedBySave = _state != state;

        // A step that moved it can still bring it back.
        foreach (var (file, bytes) in takenByOthers.Where(taken => taken.Bytes != null && !_state.Now.ContainsKey(taken.File.Path)))
        {
            file.Content.Keep(bytes);
        }
    }

    // What was to go is in the map still, where another program can change it until a save takes it. After a save that failed half way
    // nobody knows which of it is.
    void IMapPart.NotSaved()
    {
        foreach (var (content, there) in map.PartlySaved ? [] : _taken)
        {
            content.Saved(there);
        }

        _taken.Clear();
        _save = null;
    }

    /// <inheritdoc/>
    byte[]? IMapPart.Now(string name) =>
        _state is { } state && state.Now.TryGetValue(name, out var file) && state.Saved.GetValueOrDefault(name)?.Content != file.Content
            ? file.Content.Read()
            : null;

    /// <summary>An imported file.</summary>
    /// <exception cref="RefusedException"><see cref="ImportsError.NoFile"/>.</exception>
    internal Import Need(string path) => Files.GetValueOrDefault(ImportPath.Normal(path))
        ?? throw new RefusedException(ImportsError.NoFile, Texts.Get("imports.noFile", ("path", path)));

    /// <summary>Keeps bytes for later outside the memory.</summary>
    internal Kept Keep(byte[] bytes) => OnDisk(() => _spool.Keep(bytes));

    /// <summary>Bytes that were kept.</summary>
    internal byte[] Read(Kept kept) => OnDisk(() => _spool.Read(kept));

    /// <summary>The bytes of an imported file as the map is now; null when it does not have it.</summary>
    /// <exception cref="RefusedException"><see cref="ImportsError.Disk"/>: they cannot be read.</exception>
    internal byte[]? Read(Import file) => OnDisk(() => BytesOf(file));

    private byte[]? BytesOf(Import file) => Edited(file) ?? file.Content.Read();

    // Another part can have a file with changes that are not saved, as the lights do with their models.
    private byte[]? Edited(Import file) =>
        map.Parts.Where(part => part != this).Select(part => part.Now(file.Path)).FirstOrDefault(bytes => bytes != null);

    /// <summary>The path that the map's data name a file by.</summary>
    internal static string NameOf(string path) => ImportPath.Of(path).Name;

    /// <summary>The keys (<see cref="FilePaths.Key"/>) of the paths that the map's data name files by.</summary>
    internal static HashSet<string> NamesIn(ImmutableDictionary<string, Import> files) =>
        [.. files.Keys.Select(path => FilePaths.Key(NameOf(path), null))];

    // Whether one of some files has a path that the map's data name. Their names are gone through when that is first asked: of many files
    // that are replaced, each has its own question, and hardly any is asked.
    private static Func<string, bool> IsIn(ImmutableDictionary<string, Import> files)
    {
        var names = new Lazy<HashSet<string>>(() => NamesIn(files));
        return path => names.Value.Contains(FilePaths.Key(path, null));
    }

    /// <summary>Whether a file is of a kind that names others: a model or a text.</summary>
    internal static bool NamesFiles(string path) => ImportedFile.KindOf(path) is ImportKind.Model or ImportKind.Text or ImportKind.AiScript;

    // Those of some files that are not among others, or are other ones there.
    private static List<Import> Others(ImmutableDictionary<string, Import> files, ImmutableDictionary<string, Import> others) =>
        [.. files.Values.Where(file => others.GetValueOrDefault(file.Path) != file)];

    private static T OnDisk<T>(Func<T> get)
    {
        try
        {
            return get();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or MapArchiveException)
        {
            throw new RefusedException(ImportsError.Disk, exception.Message, exception);
        }
    }

    private Content New(byte[] bytes) => OnDisk(() => Content.New(map.Store, _spool, bytes));

    // An archive can have a file for one language only, beside which a save would put another one.
    private void RefuseLocalized(string path)
    {
        if (map.Store.WriteProblem(path) is { } problem)
        {
            throw new RefusedException(ImportsError.BadPath, problem);
        }
    }

    // An archive can have a file for several languages by one name. All of them would go, and only one could come back.
    private void RefuseToLose(IReadOnlyList<Import> files)
    {
        if (files.Select(file => map.Store.RemoveProblem(Current.StoredAs(file.Path))).FirstOrDefault(each => each != null) is { } problem)
        {
            throw new RefusedException(ImportsError.BadPath, problem);
        }
    }

    // A save carries a damaged file of an archive over as it is stored, but only under its own name: a renamed one is written anew,
    // for which it has to be read. The game may still read what War3Net cannot.
    private void RefuseDamaged(IReadOnlyList<Import> files)
    {
        if (!map.Store.IsArchive)
        {
            return;
        }

        foreach (var some in files.Where(file => file.Content.InMapAt is { } path && OnDisk(() => map.Store.Has(path))).Chunk(AtOnce))
        {
            var read = OnDisk(() => map.Store.ReadReadable([.. some.Select(file => file.Content.InMapAt).OfType<string>()]));
            if (some.FirstOrDefault(file => file.Content.InMapAt is { } path && !read.ContainsKey(path)) is { } damaged)
            {
                throw new RefusedException(ImportsError.Disk, Texts.Get("imports.damaged", ("path", damaged.Path)));
            }
        }
    }

    // A file can have come into a folder since that was looked through. It is among the map's files from then on.
    private bool IsFoundOnDisk(string path)
    {
        if (Knows(Current, path) || !map.Store.Has(path))
        {
            return false;
        }

        var file = new Import(path, Content.InMap(map.Store, _spool, path));
        _state = Current with { Now = Files.Add(path, file), Saved = Current.Saved.Add(path, file) };
        _found.Add(file.Content);
        _touched.Add(NameOf(path));
        _onDisk?.Add(path);
        map.Found(this);
        return true;
    }

    private void RefusePath(string path, ImmutableDictionary<string, Import> files)
    {
        if (ImportPath.ProblemOf(path) is { } problem)
        {
            throw new RefusedException(ImportsError.BadPath, problem);
        }

        RefuseLocalized(path);

        // A folder on disk cannot have the name of a file beside it.
        var inFile = Enumerable.Range(0, path.Length).Any(i => path[i] == '\\' && files.ContainsKey(path[..i]));
        if (files.ContainsKey(path) || inFile || files.Keys.Any(other => other.StartsWith(path + '\\', StringComparison.OrdinalIgnoreCase))
            || IsFoundOnDisk(path))
        {
            throw new RefusedException(ImportsError.PathTaken, Texts.Get("imports.taken", ("path", path)));
        }
    }

    // Takes files out and puts others in. A step has only what it changed, as a save can bring files that no step knows.
    private void Change(Edit edit, IReadOnlyList<Import> come, IReadOnlyList<string>? gone = null)
    {
        var after = (gone ?? []).ToDictionary(path => path, _ => (Import?)null, StringComparer.OrdinalIgnoreCase);
        foreach (var file in come)
        {
            after[file.Path] = file;
        }

        if (after.Count == 0)
        {
            return;
        }

        var before = after.Keys.ToDictionary(path => path, path => Files.GetValueOrDefault(path), StringComparer.OrdinalIgnoreCase);
        var displaced = new Dictionary<string, Import>(StringComparer.OrdinalIgnoreCase);
        Set(after);
        edit.Did(() => Walk(before, after), () => Walk(after, before));
        edit.Touch(this);

        // Undo and redo can find another program's file where the step left something else, or nothing. It goes, but comes back when
        // the step is walked the other way, and no save writes over it (WriteFiles).
        void Walk(Dictionary<string, Import?> from, Dictionary<string, Import?> to)
        {
            var files = new Dictionary<string, Import?>(to, StringComparer.OrdinalIgnoreCase);
            foreach (var (path, left) in from)
            {
                if (displaced.Remove(path, out var others))
                {
                    if (_displaced.Remove(others.Content))
                    {
                        files[path] = others;
                    }
                }
                else if (Files.GetValueOrDefault(path) is { } there && there != left && _found.Contains(there.Content))
                {
                    displaced[path] = there;
                    _displaced.Add(there.Content);
                }
            }

            Set(files);
        }

        void Set(IReadOnlyDictionary<string, Import?> files)
        {
            _touched.UnionWith(files.Keys.Select(NameOf));
            var state = _state!;
            _state = state with
            {
                Now = state.Now.RemoveRange(files.Keys)
                    .AddRange(files.Values.OfType<Import>().Select(file => KeyValuePair.Create(file.Path, file))),
            };
        }
    }

    // From now on a save is refused once the list is another one on disk; and it may be one already.
    private void Hold()
    {
        if (_held)
        {
            return;
        }

        if (Problem is { } problem)
        {
            throw new RefusedException(ImportsError.ListFile, problem);
        }

        if (!map.ReadToEdit(ImportList.FileName).AsSpan().SequenceEqual(_list))
        {
            throw new RefusedException(MapError.ChangedOnDisk, Texts.Get("imports.changedOnDisk"));
        }

        _held = true;
    }

    // Looks through the map on disk, and takes in the files that are not known yet. A list that cannot be read names none.
    private void ReadFiles()
    {
        IReadOnlyDictionary<string, long> sizes = new Dictionary<string, long>();
        byte[]? list = null;
        var isRead = false;
        try
        {
            sizes = map.Store.Sizes();
            _list = list = map.Store.Read(ImportList.FileName);
            _problem = map.Store.WriteProblem(ImportList.FileName)
                ?? (ImportList.IsKnown(_list) ? null : Texts.Get("imports.unreadable"));
            _unread = false;
            isRead = true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or MapArchiveException)
        {
            _problem = exception.Message;
            _unread = exception is not MapArchiveException;
        }

        // An archive from elsewhere can have a file by a name that is no tidy path. Beside one that is, that one counts.
        var names = sizes.Keys.OrderBy(name => ImportPath.Normal(name) != name)
            .DistinctBy(ImportPath.Normal, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(ImportPath.Normal, StringComparer.OrdinalIgnoreCase);

        // Another part can have taken a file with the save that it brought, as an undone light's. One that was moved since is in the map
        // by its other path yet, until the next save. An archive can have a file that nobody knew the name of before it was asked for.
        var state = _state ?? State.None;
        var listed = ImportList.Paths(list, map.Store.ImportFolder);
        bool IsGone(Import file) => file.Content.InMapAt is { } there && !names.ContainsKey(file.Path)
            && there.Equals(state.StoredAs(file.Path), StringComparison.OrdinalIgnoreCase) && !map.Store.Has(there)
            && !listed.Contains(file.Path, StringComparer.OrdinalIgnoreCase);
        if (isRead && state.Now.Values.Where(IsGone).Select(file => file.Path).ToList() is { Count: > 0 } gone)
        {
            _state = state = state with { Now = state.Now.RemoveRange(gone), Saved = state.Saved.RemoveRange(gone) };
        }

        // The list has the names as the user typed them.
        var files = listed.Concat(names.Keys)
            .Where(path => path.Length > 0 && !ImportPath.IsOwn(path) && !Knows(state, path))
            .DistinctBy(path => path, StringComparer.OrdinalIgnoreCase)
            .Select(path => KeyValuePair.Create(path, new Import(path, Content.InMap(map.Store, _spool, names.GetValueOrDefault(path, path)))))
            .ToList();
        if (isRead)
        {
            // What another program put there or took away. An edit has told of its own.
            var onDisk = names.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (_onDisk is { } others)
            {
                others.SymmetricExceptWith(onDisk);
                others.ExceptWith(_put);
                _touched.UnionWith(others.Where(path => !ImportPath.IsOwn(path)).Select(NameOf));
            }

            _onDisk = onDisk;
        }

        if (_state != null)
        {
            _found.UnionWith(files.Where(file => names.ContainsKey(file.Key) && !_put.Contains(file.Key, StringComparer.OrdinalIgnoreCase))
                .Select(file => file.Value.Content));
        }

        if (_state == null || files.Count > 0)
        {
            _state = state with
            {
                Now = state.Now.AddRange(files),
                Saved = state.Saved.AddRange(files),
                Names = state.Names.AddRange(
                    from file in files
                    let name = file.Value.Content.InMapAt!
                    where !name.Equals(file.Key, StringComparison.OrdinalIgnoreCase)
                    select KeyValuePair.Create(file.Key, name)),
            };
        }
    }

    // Whether what the map has on disk at a path is a file that is known, or was put there by a save that failed.
    private bool Knows(State state, string path) =>
        state.Now.ContainsKey(path) || state.Saved.ContainsKey(path) || IsOfFailedSave(state, path);

    // A copy of the map and a save that was refused have changed nothing on disk.
    private bool IsOfFailedSave(State state, string path) => map.PartlySaved && state.Changed.Contains(path);

    /// <summary>The files, and what a save has to know of the map on disk.</summary>
    /// <param name="Now">The files now.</param>
    /// <param name="Saved">The files as they were when the map was opened or last saved.</param>
    /// <param name="Names">What the map on disk calls those that it does not have by their tidy paths.</param>
    /// <param name="Changed">
    /// The paths that the last save or copy of the map was to put or take away. Only one that failed half way has done some of it
    /// (<see cref="OpenMap.PartlySaved"/>).
    /// </param>
    private sealed record State(
        ImmutableDictionary<string, Import> Now,
        ImmutableDictionary<string, Import> Saved,
        ImmutableDictionary<string, string> Names,
        ImmutableSortedSet<string> Changed)
    {
        private static readonly ImmutableDictionary<string, Import> NoFiles =
            ImmutableDictionary.Create<string, Import>(StringComparer.OrdinalIgnoreCase);

        /// <summary>No files.</summary>
        public static State None { get; } = new(
            NoFiles,
            NoFiles,
            ImmutableDictionary.Create<string, string>(StringComparer.OrdinalIgnoreCase),
            ImmutableSortedSet.Create<string>(StringComparer.OrdinalIgnoreCase));

        /// <summary>What the map on disk calls the file at a path.</summary>
        public string StoredAs(string path) => Names.GetValueOrDefault(path, path);
    }
}
