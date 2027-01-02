using MoonwellEditor.Bridge;
using MoonwellEditor.Files;

namespace MoonwellEditor.Session;

/// <summary>
/// An open map, a folder or an archive: one undo history, one save and what changed, for all the subjects that have a part
/// of it. It knows none of them.
/// </summary>
public sealed class OpenMap
{
    private readonly MapFiles _files;
    private readonly History _history = new();
    private readonly Dictionary<IMapPart, int> _versions = [];

    // What each part last counted as changed, and the versions it and the strings had then: its texts can be in those. A brush
    // asks at each step, and to count takes long on a map with much object data.
    private readonly Dictionary<IMapPart, (int Version, int Strings, int Changes)> _counted = [];
    private readonly Func<int> _nextVersion;

    // The parts that found something on disk while an edit is made, which are told of once that is over.
    private readonly HashSet<IMapPart> _found = [];
    private bool _editing;

    // The one edit that those being made are parts of (Together); null for edits of their own.
    private Edit? _together;

    // The map's name as its info has it, a TRIGSTR_n for most maps; null when it has no info file the editor can read.
    private string? _name;

    // Whether the map is marked as a melee map, which its options go by too. Only a save changes that, and no edit, undo or redo.
    private bool _melee;

    // Whether a save that failed wrote files outside the map before that: what the edits left of those is unsaved again once the
    // edits are undone.
    private bool _wroteOutside;

    /// <summary>Opens a map. Any of its files may be missing.</summary>
    /// <param name="store">The map.</param>
    /// <param name="parts">
    /// Makes its parts, which read their files, in the order a save writes them; <see cref="Strings"/> is one of them.
    /// </param>
    /// <param name="nextVersion">Gives a number higher than any before; null for numbers of the map's own.</param>
    /// <exception cref="RefusedException">
    /// <see cref="MapError.MapFile"/>: a file cannot be read. A damaged one of an archive keeps none of the others from being shown.
    /// </exception>
    public OpenMap(IMapStore store, Func<OpenMap, IReadOnlyList<IMapPart>> parts, Func<int>? nextVersion = null)
    {
        var own = 0;
        _nextVersion = nextVersion ?? (() => ++own);
        _files = new MapFiles(store);
        (Options, _melee) = MapFiles.OnDisk(() => (MapOptions.Read(store), MapOptions.IsMelee(store)));
        var header = MapFiles.OnDisk(() => MapOptions.Header(store));
        _name = header?.Name;
        Expansion = header?.Expansion;
        Strings = new MapStrings(this);
        Parts = parts(this);
        Problems =
        [
            .. IsMoonwellBuildOutput(store.Path) ? [Texts.Get("map.buildOutput")] : Array.Empty<string>(),
            .. MapFiles.OnDisk(() => CutOffSave.Problem(store)) is { } cutOff ? [cutOff] : Array.Empty<string>(),
            .. Parts.SelectMany(part => part.Problems),
        ];
        NewVersions(Parts);
    }

    /// <summary>Raised after every edit, undo, redo and save that changed something, on the thread it ran on.</summary>
    public event Action? Changed;

    /// <summary>Where the map's files are.</summary>
    public IMapStore Store => _files.Store;

    /// <summary>
    /// The map's game data option; null when it has no info file the editor can read. An edit of the info can change it, and so can a
    /// save, as the mark of a melee map is part of it (<see cref="MeleeMark"/>).
    /// </summary>
    public MapOptions? Options { get; private set; }

    /// <summary>The map's name as it is now, for the user; null when it has no info file the editor can read.</summary>
    public string? Title => _name is { } name ? Strings.Shown(name) : null;

    /// <summary>Whether it is a Frozen Throne map; null when it has no info file the editor can read.</summary>
    public bool? Expansion { get; }

    /// <summary>The extension with which an archive of the map keeps its data version (<see cref="MapOptions.ExtensionOf"/>).</summary>
    /// <exception cref="RefusedException"><see cref="MapError.MapFile"/>: the map cannot be read.</exception>
    public string Extension => MapFiles.OnDisk(() => MapOptions.ExtensionOf(Store));

    /// <summary>The files outside the map that its parts edit.</summary>
    public OutsideFiles Outside { get; } = new();

    /// <summary>The map's strings file.</summary>
    public MapStrings Strings { get; }

    /// <summary>The subjects' parts of the map, in the order a save writes them.</summary>
    public IReadOnlyList<IMapPart> Parts { get; }

    /// <summary>What was wrong with the map's files, and a note when it is a Moonwell project's build output.</summary>
    public IReadOnlyList<string> Problems { get; }

    /// <summary>
    /// True after a folder's save that failed and could not put every file back, until one writes everything: the map on disk then has
    /// some of what that save wrote, which the user may have undone since.
    /// </summary>
    public bool PartlySaved => _files.PartlySaved;

    /// <summary>The number a part has in <see cref="State"/>: another one after every change to it.</summary>
    public int VersionOf(IMapPart part) => _versions[part];

    /// <summary>The same number of the files that the map has besides its own; 0 in a map that nobody edits those of.</summary>
    public int ImportsVersion => Parts.FirstOrDefault(part => part is IMapImports) is { } part ? _versions[part] : 0;

    /// <summary>How many of those files differ from the map as it was opened or last saved.</summary>
    public int ImportsChanges => Parts.FirstOrDefault(part => part is IMapImports) is { } part ? ChangesOf(part) : 0;

    private IMapImports Imports => Parts.OfType<IMapImports>().SingleOrDefault() ?? Store;

    /// <summary>A subject's part of the map.</summary>
    public T Part<T>()
        where T : IMapPart =>
        Parts.OfType<T>().Single();

    /// <summary>
    /// A map file's bytes as they were when a part first asked for it, or last saved; null when the map has none. From then
    /// on a save is refused once the file is another one on disk.
    /// </summary>
    /// <exception cref="RefusedException"><see cref="MapError.MapFile"/>: it cannot be read.</exception>
    public byte[]? Read(string name) => _files.Read(name);

    /// <summary>
    /// The same for a part that is about to make its first edit, and compares the file with what it has shown of it: a file that another
    /// program has changed is refused.
    /// </summary>
    /// <exception cref="RefusedException"><see cref="MapError.ChangedOnDisk"/>, or as in <see cref="Read"/>.</exception>
    public byte[]? ReadToEdit(string name) => _files.ReadToEdit(name);

    /// <summary>
    /// The same for a part that does without a damaged file of an archive, and leaves that as it is; false for such a one, which is
    /// not held.
    /// </summary>
    /// <param name="name">The file's name.</param>
    /// <param name="bytes">What <see cref="Read"/> gives; null for a damaged one too.</param>
    /// <exception cref="RefusedException"><see cref="MapError.MapFile"/>: it cannot be read, but not as it is damaged.</exception>
    public bool TryRead(string name, out byte[]? bytes)
    {
        try
        {
            bytes = Read(name);
            return true;
        }
        catch (RefusedException refused) when (MapFiles.IsDamage(refused))
        {
            bytes = null;
            return false;
        }
    }

    /// <summary>Whether the map has a file that cannot be read, as it is damaged in the archive.</summary>
    /// <exception cref="RefusedException"><see cref="MapError.MapFile"/>: the map cannot be read.</exception>
    public bool IsDamaged(string name) => _files.Now(name).Damaged;

    /// <summary>
    /// A map file as the map is now, with the edits of the part it belongs to (<see cref="IMapPart.Now"/>); null when the map
    /// has none.
    /// </summary>
    /// <exception cref="RefusedException"><see cref="MapError.MapFile"/>: it cannot be read.</exception>
    public byte[]? Now(string name) =>
        Parts.Select(part => part.Now(name)).FirstOrDefault(bytes => bytes != null) ?? _files.ReadNow(name);

    /// <summary>
    /// Makes an edit of <paramref name="part"/>, which adds its steps as it goes; one with no steps changed nothing and is
    /// not kept. When it throws, the steps it took so far are taken back: a refused edit changes nothing.
    /// </summary>
    /// <param name="part">The part that makes it.</param>
    /// <param name="make">Makes the edit.</param>
    /// <param name="joins">
    /// For what the user does as one edit but the page sends bit by bit, such as a brush's stroke: the same for each bit.
    /// They are undone together, unless something was done, undone or saved between them. Null for an edit of its own.
    /// </param>
    /// <param name="about">The object that it is about; null for any other edit.</param>
    public void Do(IMapPart part, Action<Edit> make, object? joins = null, EditedObject? about = null)
    {
        var edit = new Edit(part, joins);
        var others = Parts.Where(other => other != part).ToList();
        _editing = true;
        try
        {
            others.ForEach(other => other.Before(part, about));
            make(edit);
            if (!edit.Empty)
            {
                others.ForEach(other => other.After(edit, part, about));
            }
        }
        catch
        {
            edit.Undo();
            _editing = false;
            if (_together == null)
            {
                TellFound([]);
            }

            throw;
        }

        _editing = false;
        if (_together is { } all)
        {
            if (!edit.Empty)
            {
                all.Join(edit);
                NewVersions(edit.Parts);
            }

            return;
        }

        if (!edit.Empty)
        {
            _history.Add(edit);
        }

        TellFound(edit.Empty ? [] : edit.Parts);
    }

    /// <summary>
    /// Makes the edits that <paramref name="make"/> makes, of whichever parts, one that the user undoes at once, and tells of them once.
    /// When it throws, all of them are taken back.
    /// </summary>
    /// <param name="part">The part that the whole is about.</param>
    /// <param name="make">Makes the edits.</param>
    public void Together(IMapPart part, Action make)
    {
        if (_together != null)
        {
            make();
            return;
        }

        var all = _together = new Edit(part);
        try
        {
            make();
        }
        catch
        {
            _together = null;
            all.Undo();
            TellFound(all.Empty ? [] : all.Parts);
            throw;
        }

        _together = null;
        if (!all.Empty)
        {
            _history.Add(all);
        }

        TellFound(all.Empty ? [] : all.Parts);
    }

    /// <summary>
    /// Has each part follow, in the same edit, the game data option that the edit gives the map. Each is asked for by whether the map is marked
    /// as a melee map, as a save between the edit and its undo can change that (<see cref="MeleeMark"/>).
    /// </summary>
    /// <param name="edit">The edit that is being made.</param>
    /// <param name="before">Gives the option before.</param>
    /// <param name="after">Gives the option now, which can be the same.</param>
    public void SetOptions(Edit edit, Func<bool, MapOptions> before, Func<bool, MapOptions> after)
    {
        if (before(_melee) == after(_melee))
        {
            return;
        }

        Put(after);
        edit.Did(() => Put(after), () => Put(before));

        void Put(Func<bool, MapOptions> options)
        {
            Options = options(_melee);
            foreach (var part in Parts.Where(part => part.OptionsChanged()))
            {
                edit.Touch(part);
            }
        }
    }

    /// <summary>Follows, in the same edit, the name that the edit gives the map in its info (<see cref="Title"/>).</summary>
    /// <param name="edit">The edit that is being made.</param>
    /// <param name="after">The name now, which can be the same, and a <c>TRIGSTR_n</c>.</param>
    public void SetName(Edit edit, string after)
    {
        var before = _name;
        if (before != after)
        {
            _name = after;
            edit.Did(() => _name = after, () => _name = before);
        }
    }

    /// <summary>
    /// Has each part follow, in the same edit, the things on the map that the edit gave other names in the script.
    /// </summary>
    /// <param name="edit">The edit that is being made.</param>
    /// <param name="names">The names now, by those before.</param>
    public void Renamed(Edit edit, IReadOnlyDictionary<string, string> names)
    {
        foreach (var part in Parts)
        {
            part.Follow(edit, names);
        }
    }

    /// <summary>Has each part forget, in the same edit, the things that the edit takes from the map.</summary>
    /// <param name="edit">The edit that is being made.</param>
    /// <param name="names">The names they had in the script.</param>
    public void Removed(Edit edit, IReadOnlySet<string> names)
    {
        foreach (var part in Parts)
        {
            part.Forget(edit, names);
        }
    }

    /// <summary>
    /// A file the map has besides its own, as it is now, saved or not, by its path with either slash; null when it has none.
    /// </summary>
    public byte[]? ReadImport(string path) => Imports.ReadImport(path);

    /// <summary>The paths of the files the map has besides its own, as they are now, with an extension (<c>.ai</c>).</summary>
    public IReadOnlyList<string> ImportsWith(string extension) => Imports.ImportsWith(extension);

    /// <summary>Has each part follow, in the same edit, what the edit did to files of the map that its data may name.</summary>
    /// <param name="edit">The edit that is being made.</param>
    /// <param name="files">What became of the files.</param>
    public void FilesChanged(Edit edit, FileChanges files)
    {
        foreach (var part in Parts)
        {
            part.FollowFiles(edit, files);
        }
    }

    /// <summary>
    /// Says that a part has found something else on disk than it showed, which is no edit: whoever shows it has to ask again.
    /// </summary>
    public void Found(IMapPart part)
    {
        _found.Add(part);
        if (!_editing && _together == null)
        {
            TellFound([]);
        }
    }

    /// <summary>
    /// Says that the editor has saved a file of this one's itself: a map of the campaign, which was open beside it. It is no change that
    /// a save would be refused for.
    /// </summary>
    /// <param name="name">The file's name.</param>
    public void WroteBeside(string name)
    {
        _files.LetGo(name);
        if (Parts.FirstOrDefault(part => part is IMapImports) is { } part)
        {
            Found(part);
        }
    }

    /// <summary>Undoes the last edit; false when there is none.</summary>
    public bool Undo() => Walked(_history.Undo());

    /// <summary>Makes the last undone edit again; false when there is none.</summary>
    public bool Redo() => Walked(_history.Redo());

    /// <summary>
    /// Saves the edits: writes each file the parts put that differs from the map's, and takes away those
    /// that they removed (<see cref="SaveFiles.Remove"/>). Afterwards nothing is unsaved, and undo still works.
    /// </summary>
    /// <exception cref="RefusedException">
    /// <see cref="MapError.ChangedOnDisk"/>: a file a part read is another one on disk; nothing was written.
    /// <see cref="MapError.MapFile"/>: the map could not be read or written, and all of it stays unsaved.
    /// <see cref="MapError.OutsideChanged"/> or <see cref="MapError.OutsideFile"/>: a file outside it was not saved, nor the map.
    /// </exception>
    public SaveReport Save()
    {
        _files.RefuseChanged();
        _files.RememberAgain();

        // Also a save that fails can have written some of what a part counts by.
        _counted.Clear();
        var writes = Outside.Writes;
        SaveFiles save;
        IReadOnlyList<string> outside;
        SaveReport report;
        try
        {
            save = ToSave();

            // Before the map's own: when one fails, the map is as it was, and the next save finds those that were written saved.
            outside = Outside.Write(save.Outside);
            report = _files.Write(save.Changes);
        }
        catch
        {
            foreach (var part in Parts)
            {
                part.NotSaved();
            }

            if (_files.PartlySaved || Outside.Writes > writes)
            {
                _wroteOutside |= Outside.Writes > writes;
                Tell([]);
            }

            throw;
        }

        _wroteOutside = false;
        _history.Saved();
        if (report.Written.Contains(MeleeInfo.FileName, StringComparer.OrdinalIgnoreCase))
        {
            // From what was written: another program can have the map open by now, though the save is done.
            var info = MeleeInfo.Read(save.Read(MeleeInfo.FileName));
            (Options, _melee) = (info?.OptionsOf(Store), info?.Marked == true);
        }

        foreach (var part in Parts)
        {
            part.Saved();
        }

        Tell(Parts.Where(part => part.ChangedBySave));

        return report with { Written = [.. report.Written, .. outside], Note = NoteOf(save.Notes.Prepend(report.Note)) };
    }

    /// <summary>
    /// Settles in a save whether the map is marked as a melee map (<see cref="MeleeMark"/>). It comes after all the parts, or before what
    /// one of them makes by the standard values that the mark decides, as the script is.
    /// </summary>
    public void Mark(SaveFiles save) => MeleeMark.Write(save, Parts, Store.WriteProblem);

    /// <summary>
    /// What a save would write now, for a copy of the map elsewhere. Nothing is written, and its edits stay unsaved.
    /// </summary>
    /// <exception cref="RefusedException">
    /// <see cref="MapError.ChangedOnDisk"/>: a file a part read is another one on disk, so the edits do not fit the map there.
    /// <see cref="MapError.MapFile"/>: the map cannot be read.
    /// </exception>
    public CopyFiles Copy()
    {
        _files.RefuseChanged();
        var save = ToSave(copies: true);
        return new CopyFiles([.. save.Changes.Select(change => (change.Name, change.Bytes))], NoteOf(save.Notes));
    }

    /// <summary>
    /// Saves the map with its edits as another one, and the files outside it that are edited with it where they are. This one's own
    /// stay as they were, and its edits unsaved: the other one is there to be opened in its place.
    /// <para>
    /// This goes also once another program has changed this one. The other one then has none of those changes: its files are as they were
    /// opened here (<see cref="Remember"/>), with the edits. Only those imported are as they are on disk now.
    /// </para>
    /// </summary>
    /// <param name="place">Where the other one goes (see <see cref="MapCopy.Write"/>).</param>
    /// <returns>What the user should know, as <see cref="SaveReport.Note"/> has it.</returns>
    /// <exception cref="RefusedException">
    /// As in <see cref="Save"/>, with <see cref="MapError.ChangedOnDisk"/> only where the other one would not be whole, or would go over this one.
    /// </exception>
    public string SaveAs(MapPlace place)
    {
        var changed = _files.HasChanged();
        if (changed)
        {
            _files.RefuseCopy(place, Imports.Uses);
        }

        SaveFiles Make() => ToSave(copies: true, packs: !Store.IsArchive && !place.Folder);
        var save = changed ? _files.AsOpened(Make) : Make();
        IReadOnlyList<(string, byte[]?)> files =
            [.. save.Changes.Select(change => (change.Name, change.Bytes)), .. changed ? _files.ChangedByOthers(save.Changes) : []];
        var writes = Outside.Writes;
        string note;
        try
        {
            Outside.Write(save.Outside);
            note = MapCopy.Write(Store, files, place);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or MapArchiveException)
        {
            throw new RefusedException(MapError.MapFile, e.Message, e);
        }
        finally
        {
            // Those are saved, whatever became of the map.
            if (Outside.Writes > writes)
            {
                _wroteOutside = true;
                _counted.Clear();
                Tell([]);
            }
        }

        return NoteOf([.. save.Notes, note, changed ? Texts.Get("save.withoutChanges", ("folder", Store.Path)) : ""]);
    }

    /// <summary>
    /// Keeps the map's own files as they are on disk now, so that <see cref="SaveAs"/> can go by them once another program has changed the
    /// map. It is for a map that the user has open, and takes a moment with a large one.
    /// </summary>
    public void Remember() => _files.Remember();

    /// <summary>Whether they are kept.</summary>
    public bool Remembers => _files.Remembers;

    /// <summary>
    /// Has each part of this map, which <see cref="SaveAs"/> has just written, take over what that one's part knows and no file says.
    /// </summary>
    /// <param name="from">The map that was saved as this one.</param>
    public void TakeOver(OpenMap from)
    {
        foreach (var (part, other) in Parts.Zip(from.Parts))
        {
            part.TakeOver(other);
        }
    }

    /// <summary>
    /// Has each part of this map, which is about to take the place of another in the editor, keep open what the user has open in that
    /// one's part and no file of the map says.
    /// </summary>
    /// <param name="from">The map that was open: the same one before it was read again, or the one that was saved as this.</param>
    public void KeepOpen(OpenMap from)
    {
        foreach (var (part, other) in Parts.Zip(from.Parts))
        {
            part.KeepOpen(other);
        }
    }

    /// <summary>
    /// The files that a save would write now, for a map that is only opened to make another one of it. Nothing is written, and
    /// its edits stay unsaved.
    /// </summary>
    public IReadOnlyList<(string Name, byte[]? Bytes)> Edited() => [.. ToSave(copies: true).Changes.Select(change => (change.Name, change.Bytes))];

    /// <summary>
    /// Where the map stands. It has unsaved edits when edits were made since it was opened or last saved and they left
    /// something changed: one made and then undone, or changed back, leaves nothing unsaved (mdlsvensson, 2026-10-27). One that is
    /// undone after a save wrote it to a file outside the map, and nothing else, leaves that file unsaved.
    /// </summary>
    public MapState State()
    {
        var parts = Parts.ToDictionary(part => part.Name, part => new PartState(_versions[part], ChangesOf(part)));
        var dirty = _files.PartlySaved || ((_history.Dirty || _wroteOutside) && parts.Values.Any(part => part.Changes > 0));
        return new MapState(dirty, _history.CanUndo, _history.CanRedo, Title, Options, parts);
    }

    // A reason in one can come from Windows or a library, with line ends of its own.
    private static string NoteOf(IEnumerable<string> notes) =>
        string.Join('\n', notes.Where(note => note.Length > 0).Select(note => note.ReplaceLineEndings(" ")));

    private SaveFiles ToSave(bool copies = false, bool packs = false)
    {
        var save = new SaveFiles(_files) { Copies = copies, Packs = packs };
        foreach (var part in Parts)
        {
            part.Write(save);
        }

        Mark(save);
        return save;
    }

    private int ChangesOf(IMapPart part)
    {
        var (version, strings) = (Math.Max(_versions[part], part.CountsWith is { } other ? _versions[other] : 0), _versions[Strings]);
        if (!_counted.TryGetValue(part, out var known) || (known.Version, known.Strings) != (version, strings))
        {
            _counted[part] = known = (version, strings, part.Changes());
        }

        return known.Changes;
    }

    private bool Walked(Edit? edit)
    {
        if (edit == null)
        {
            return false;
        }

        Tell(edit.Parts);
        return true;
    }

    private void TellFound(IEnumerable<IMapPart> changed)
    {
        List<IMapPart> parts = [.. changed.Union(_found)];
        _found.Clear();
        if (parts.Count > 0)
        {
            Tell(parts);
        }
    }

    private void Tell(IEnumerable<IMapPart> changed)
    {
        NewVersions(changed);
        Changed?.Invoke();
    }

    private void NewVersions(IEnumerable<IMapPart> parts)
    {
        foreach (var part in parts)
        {
            _versions[part] = _nextVersion();
        }
    }

    // Whether the map is what a Moonwell project's build makes: the folder it is in is called build, and a .csproj sits
    // beside that, in the project's own folder.
    private static bool IsMoonwellBuildOutput(string path)
    {
        var parent = Directory.GetParent(Path.TrimEndingDirectorySeparator(path));
        return parent?.Parent is { } project
            && string.Equals(parent.Name, "build", StringComparison.OrdinalIgnoreCase)
            && Directory.EnumerateFiles(project.FullName, "*.csproj").Any();
    }
}

/// <summary>What a copy of the map has in place of what is on disk.</summary>
/// <param name="Files">The files that are other ones in it; those without bytes are not in it.</param>
/// <param name="Note">What the user should know, as <see cref="SaveReport.Note"/> has it.</param>
public sealed record CopyFiles(IReadOnlyList<(string Name, byte[]? Bytes)> Files, string Note);

/// <summary>Where the open map stands.</summary>
/// <param name="Dirty">True when there are edits that are not saved.</param>
/// <param name="CanUndo">True when there is an edit to undo.</param>
/// <param name="CanRedo">True when there is an undone edit to make again.</param>
/// <param name="Title">The map's name from its info file (Scenario > Map Description); null when it has none.</param>
/// <param name="Options">Its game data option; null when its info file does not say.</param>
/// <param name="Parts">Each subject's part of the map, by the subject's name (<c>objects</c>).</param>
public sealed record MapState(
    bool Dirty, bool CanUndo, bool CanRedo, string? Title, MapOptions? Options, IReadOnlyDictionary<string, PartState> Parts);

/// <summary>Where one subject's part of the open map stands.</summary>
/// <param name="Version">
/// Goes up with every change to it, an undo's and a redo's too, and is never one a part had before, whatever map was open: a
/// page that shows it reads it again when this is another one than it read.
/// </param>
/// <param name="Changes">How many of its things (objects) differ from the map as opened or last saved.</param>
public sealed record PartState(int Version, int Changes);
