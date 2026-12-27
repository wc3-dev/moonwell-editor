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

    // The map's own files that can name imported ones, and that no part has: how its interface looks, and its rules.
    private static readonly string[] OwnTexts = ["war3mapSkin.txt", "war3mapMisc.txt", "war3mapExtra.txt"];

    private static readonly IReadOnlyDictionary<string, string> NoMoves = ImmutableDictionary<string, string>.Empty;

    private static readonly ImmutableDictionary<string, Import> None =
        ImmutableDictionary.Create<string, Import>(StringComparer.OrdinalIgnoreCase);

    private readonly Spool _spool = new();

    // Null until the files are first asked for. Other threads read it (ReadImport).
    private volatile State? _state;
    private readonly HashSet<string> _touched = new(StringComparer.OrdinalIgnoreCase);
    private byte[]? _list;
    private string? _problem;
    private bool _held;

    /// <inheritdoc/>
    public string Name => "imports";

    /// <summary>None: the page shows <see cref="Problem"/> where the files are.</summary>
    public IReadOnlyList<string> Problems => [];

    /// <inheritdoc/>
    public bool ChangedBySave { get; private set; }

    /// <summary>Why the files cannot be edited, for the user; null when they can.</summary>
    public string? Problem => Files.Count >= 0 ? _problem : null;

    /// <summary>The files as they are now, by their paths.</summary>
    internal ImmutableDictionary<string, Import> Files => (_state ??= ReadFiles()).Now;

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
        return Files.ContainsKey(name) || (!_state!.Saved.ContainsKey(name) && map.Store.Sizes().ContainsKey(name));
    }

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

    /// <summary>
    /// A file of the map's as it is now, saved or not. This may be called on any thread.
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
            : state.Saved.ContainsKey(name) ? null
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
            if (!bytes.AsSpan().SequenceEqual(Read(there)))
            {
                RefuseLocalized(there.Path);
                Change(edit, [new Import(there.Path, New(bytes))]);
                map.FilesChanged(edit, new FileChanges(NoMoves, [], [NameOf(there.Path)], Has));
            }

            return there.Path;
        }

        RefusePath(name, Files);
        Change(edit, [new Import(name, New(bytes))]);
        return name;
    }

    /// <summary>Gives imported files other paths, as a step of an edit; all of them, or none when one cannot have its new one.</summary>
    /// <param name="edit">The edit, of this part or another one.</param>
    /// <param name="paths">The new paths, by those they have.</param>
    /// <exception cref="RefusedException">
    /// <see cref="ImportsError.NoFile"/>, <see cref="ImportsError.BadPath"/>, <see cref="ImportsError.PathTaken"/> or
    /// <see cref="ImportsError.ListFile"/>.
    /// </exception>
    public void Move(Edit edit, IReadOnlyDictionary<string, string> paths)
    {
        Hold();
        var moves = paths
            .Select(path => (File: Need(path.Key), To: ImportPath.Normal(path.Value)))
            .Where(move => move.File.Path != move.To)
            .ToList();

        // Two files can change places: a path is free once the file that had it has left.
        var rest = Files.RemoveRange(moves.Select(move => move.File.Path));
        foreach (var (file, to) in moves)
        {
            RefusePath(to, rest);
            rest = rest.Add(to, new Import(to, file.Content));
        }

        Change(edit, [.. moves.Select(move => rest[move.To])], [.. moves.Select(move => move.File.Path)]);

        // While another file has the name still, such as the one for another graphics mode, it goes on standing for that.
        var stay = NamesIn(Files.RemoveRange(moves.Select(move => move.To)));
        map.FilesChanged(edit, new FileChanges(
            moves.Select(move => (Before: ImportPath.Of(move.File.Path), Now: NameOf(move.To)))
                .Where(move => move.Before.Name != move.Now && !stay.Contains(FilePaths.Key(move.Before.Name, null)))
                .OrderBy(move => move.Before.Mode)
                .DistinctBy(move => move.Before.Name, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(move => move.Before.Name, move => move.Now, StringComparer.OrdinalIgnoreCase),
            [],
            [],
            Has));
    }

    /// <summary>Takes imported files out of the map, as a step of an edit.</summary>
    /// <param name="edit">The edit, of this part or another one.</param>
    /// <param name="paths">Their paths.</param>
    /// <exception cref="RefusedException"><see cref="ImportsError.NoFile"/> or <see cref="ImportsError.ListFile"/>.</exception>
    public void Remove(Edit edit, IReadOnlyCollection<string> paths)
    {
        Hold();
        var files = paths.Select(path => Need(path).Path).ToList();
        Change(edit, [], files);
        var stay = NamesIn(Files);
        map.FilesChanged(
            edit, new FileChanges(NoMoves, [.. files.Select(NameOf).Where(name => !stay.Contains(FilePaths.Key(name, null)))], [], Has));
    }

    /// <summary>
    /// What the imported models and texts name, and the texts that say how the game looks in this map. None of them follows a file.
    /// </summary>
    /// <inheritdoc/>
    public IEnumerable<FileUse> FileUses()
    {
        var files = Files.Values.Where(file => NamesFiles(file.Path)).ToList();
        var sizes = OnDisk(map.Store.Sizes);
        foreach (var some in files.Where(file => file.Content.Names == null).Chunk(AtOnce))
        {
            // An archive is opened once for all of them. The list can name what the map does not have, by names that no file can have.
            var inMap = OnDisk(() => map.Store.ReadAll([.. some.Select(file => file.Content.InMapAt).OfType<string>().Where(sizes.ContainsKey)]));
            foreach (var file in some)
            {
                file.Content.Names = FileNamesIn.Bytes(
                    (file.Content.InMapAt is { } path ? inMap.GetValueOrDefault(path) : null) ?? OnDisk(file.Content.Read));
            }
        }

        return
            from text in files.Select(file => (file.Path, Names: file.Content.Names!))
                .Concat(OwnTexts.Select(name => (Path: name, Names: FileNamesIn.Bytes(OnDisk(() => map.Store.Read(name))))))
            from name in text.Names
            where !name.Equals(NameOf(text.Path), StringComparison.OrdinalIgnoreCase)
            select new FileUse(FileUser.File, name, text.Path) { Follows = false };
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
        if (_held && _state is { } state)
        {
            WriteFiles(save, state);
        }

        if (save.Packs)
        {
            ListAll(save);
        }
    }

    private static void WriteFiles(SaveFiles save, State state)
    {
        var (gone, come) = (Others(state.Saved, state.Now), Others(state.Now, state.Saved));
        if (gone.Count + come.Count == 0)
        {
            return;
        }

        save.ReadAhead(gone.Concat(come).Select(file => file.Path));
        foreach (var file in gone)
        {
            if (save.Before(file.Path) is { } bytes)
            {
                file.Content.Keep(bytes);
            }
        }

        foreach (var file in come)
        {
            if (file.Content.Read() is { } bytes)
            {
                save.Put(file.Path, bytes);
            }
        }

        foreach (var file in gone.Where(file => !state.Now.ContainsKey(file.Path)))
        {
            save.Remove(file.Path);
        }

        // World Editor drops what its list does not have, so a file that lay in the map without being in it is put there too.
        PutList(save, gone.Select(file => file.Path), state.Now.Keys);
    }

    // World Editor takes all that lies in a folder, but of an archive only what the list has. So a folder that goes into one has all its
    // files listed, those too that came since they were read, but for the ones that an archive cannot have.
    private void ListAll(SaveFiles save)
    {
        if (Problem != null)
        {
            return;
        }

        var (now, saved) = _state!;
        var since = save.NamesOnDisk().Select(ImportPath.Normal)
            .Where(path => path.Length > 0 && !ImportPath.IsOwn(path) && !saved.ContainsKey(path));
        var files = now.Keys.Concat(since).ToLookup(MapCopy.CanPack);
        PutList(save, files[false], files[true]);
    }

    private static void PutList(SaveFiles save, IEnumerable<string> without, IEnumerable<string> with)
    {
        var list = ImportList.Changed(
            save.Read(ImportList.FileName), [.. without], [.. with.Order(StringComparer.OrdinalIgnoreCase)]);
        if (list != null)
        {
            save.Put(ImportList.FileName, list);
        }
    }

    /// <inheritdoc/>
    public void Saved()
    {
        ChangedBySave = false;
        if (_state is not { } state)
        {
            return;
        }

        foreach (var file in state.Now.Values)
        {
            file.Content.Saved(file.Path);
        }

        // Another part may have brought files of its own, as a new light does.
        var others = ReadFiles().Now.Values.Where(file => !state.Now.ContainsKey(file.Path)).ToList();
        var now = state.Now.AddRange(others.Select(file => KeyValuePair.Create(file.Path, file)));
        ChangedBySave = others.Count > 0;
        _state = new State(now, now);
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

    /// <summary>The bytes of an imported file; null when the map does not have it.</summary>
    /// <exception cref="RefusedException"><see cref="ImportsError.Disk"/>: they cannot be read.</exception>
    internal static byte[]? Read(Import file) => OnDisk(file.Content.Read);

    // The path that the map's data name a file by.
    private static string NameOf(string path) => ImportPath.Of(path).Name;

    private static HashSet<string> NamesIn(ImmutableDictionary<string, Import> files) =>
        [.. files.Keys.Select(path => FilePaths.Key(NameOf(path), null))];

    private static bool NamesFiles(string path) => ImportedFile.KindOf(path) is ImportKind.Model or ImportKind.Text or ImportKind.AiScript;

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

    private void RefusePath(string path, ImmutableDictionary<string, Import> files)
    {
        if (ImportPath.ProblemOf(path) is { } problem)
        {
            throw new RefusedException(ImportsError.BadPath, problem);
        }

        RefuseLocalized(path);

        // A folder on disk cannot have the name of a file beside it.
        var inFile = Enumerable.Range(0, path.Length).Any(i => path[i] == '\\' && files.ContainsKey(path[..i]));
        if (files.ContainsKey(path) || inFile || files.Keys.Any(other => other.StartsWith(path + '\\', StringComparison.OrdinalIgnoreCase)))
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

        var before = after.Keys.ToDictionary(path => path, path => Files.GetValueOrDefault(path));
        Set(after);
        edit.Did(() => Set(after), () => Set(before));
        edit.Touch(this);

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

        if (!map.Read(ImportList.FileName).AsSpan().SequenceEqual(_list))
        {
            throw new RefusedException(MapError.ChangedOnDisk, Texts.Get("imports.changedOnDisk"));
        }

        _held = true;
    }

    private State ReadFiles()
    {
        IReadOnlyDictionary<string, long> sizes = new Dictionary<string, long>();
        try
        {
            _list = map.Store.Read(ImportList.FileName);
            sizes = map.Store.Sizes();
            _problem = map.Store.WriteProblem(ImportList.FileName)
                ?? (ImportList.IsKnown(_list) ? null : Texts.Get("imports.unreadable"));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or MapArchiveException)
        {
            _problem = exception.Message;
        }

        // The list has the names as the user typed them.
        var files = ImportList.Paths(_list).Concat(sizes.Keys.Select(ImportPath.Normal))
            .Where(path => path.Length > 0 && !ImportPath.IsOwn(path))
            .DistinctBy(path => path, StringComparer.OrdinalIgnoreCase)
            .Select(path => KeyValuePair.Create(path, new Import(path, Content.InMap(map.Store, _spool, path))));
        var read = None.AddRange(files);
        return new State(read, read);
    }

    // The files now, and as they were when the map was opened or last saved.
    private sealed record State(ImmutableDictionary<string, Import> Now, ImmutableDictionary<string, Import> Saved);
}
