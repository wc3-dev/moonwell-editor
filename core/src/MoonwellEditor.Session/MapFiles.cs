using MoonwellEditor.Bridge;
using MoonwellEditor.Files;

namespace MoonwellEditor.Session;

/// <summary>
/// The open map's files as they were read or last saved, which a save compares with the disk, and writing new ones over
/// them.
/// </summary>
internal sealed class MapFiles(IMapStore store)
{
    private readonly Dictionary<string, FileRead> _held = new(StringComparer.OrdinalIgnoreCase);

    // The map's own files and the names of all others, as they were when the map was opened or last saved, for a copy of it once another
    // program has changed it. Null while nobody asked for that, and when they could not be had.
    private Dictionary<string, FileRead>? _opened;
    private HashSet<string> _imported = [];
    private bool _remembers;
    private volatile MapAsOpened? _asOpened;

    /// <summary>The map: on disk, or as it was opened while a copy is made of that (<see cref="AsOpened"/>).</summary>
    public IMapStore Store => _asOpened ?? store;

    /// <summary>Whether the map's own files are kept as they were opened (<see cref="Remember"/>).</summary>
    public bool Remembers => _opened != null;

    /// <summary>
    /// True after a folder's save that failed and could not put every file back, until one writes everything: the map on disk is then
    /// partly old and partly new, so it is unsaved whatever is undone.
    /// </summary>
    public bool PartlySaved { get; private set; }

    /// <summary>
    /// A file's bytes as they were when it was first asked for, or last saved; null when the map has none. From then on the
    /// file is held: a save is refused once it is another one on disk. Once another program has changed the map, so that no save goes
    /// into it any more, one that is asked for first is as it was when the map was opened, like those that were read then.
    /// </summary>
    /// <exception cref="RefusedException"><see cref="MapError.MapFile"/>: it cannot be read.</exception>
    public byte[]? Read(string name) => Hold(name, isToEdit: false);

    /// <summary>
    /// The same for a part that is about to make its first edit: it is refused when another program has changed the map and the file, as no
    /// save could go into the map.
    /// </summary>
    /// <exception cref="RefusedException"><see cref="MapError.MapFile"/>, or <see cref="MapError.ChangedOnDisk"/>.</exception>
    public byte[]? ReadToEdit(string name) => Hold(name, isToEdit: true);

    /// <summary>Holds a file no more, as the editor has written it anew by another way.</summary>
    public void LetGo(string name) => _held.Remove(name);

    /// <summary>
    /// A file as it is held, else as it is on disk now, which is then not held. A damaged one of an archive is without its bytes
    /// (<see cref="FileRead.Damaged"/>).
    /// </summary>
    /// <exception cref="RefusedException"><see cref="MapError.MapFile"/>: it cannot be read.</exception>
    public FileRead Now(string name)
    {
        if (_held.TryGetValue(name, out var file))
        {
            return file;
        }

        var stamp = OnDisk(() => Store.Stamp(name));
        try
        {
            return FromDisk(name);
        }
        catch (RefusedException refused) when (IsDamage(refused))
        {
            return new FileRead(null, stamp) { Damaged = true };
        }
    }

    /// <summary>What a file has in it as it is held, else as it is on disk now, which is then not held; null when the map has none.</summary>
    /// <exception cref="RefusedException"><see cref="MapError.MapFile"/>: it cannot be read, also when it is damaged.</exception>
    public byte[]? ReadNow(string name) => (_held.GetValueOrDefault(name) ?? FromDisk(name)).Bytes;

    /// <summary>
    /// Several files at once (see <see cref="Now"/>), by their names. A damaged one of an archive is among them without its bytes
    /// (<see cref="FileRead.Damaged"/>). One of a folder that cannot be read, as another program has it, is not.
    /// </summary>
    /// <exception cref="RefusedException"><see cref="MapError.MapFile"/>: the map cannot be read.</exception>
    public IReadOnlyDictionary<string, FileRead> NowAll(IReadOnlyCollection<string> names) => OnDisk(() =>
    {
        var stamps = names.ToDictionary(name => name, Store.Stamp, StringComparer.OrdinalIgnoreCase);
        var read = Store.ReadReadable(names);
        return stamps.Where(file => store.IsArchive || read.ContainsKey(file.Key) || _held.ContainsKey(file.Key)).ToDictionary(
            file => file.Key,
            file => _held.GetValueOrDefault(file.Key)
                ?? new FileRead(read.GetValueOrDefault(file.Key), file.Value) { Damaged = !read.ContainsKey(file.Key) },
            StringComparer.OrdinalIgnoreCase);
    });

    /// <summary>The names of the files that the map has on disk now.</summary>
    /// <exception cref="RefusedException"><see cref="MapError.MapFile"/>: it cannot be read.</exception>
    public IEnumerable<string> Names() => OnDisk(Store.Sizes).Keys;

    /// <summary>
    /// Refuses a save when a file held changed on disk since it was read or last saved. One written again with the same bytes,
    /// as a copy or a sync does, did not change.
    /// </summary>
    /// <exception cref="RefusedException">
    /// <see cref="MapError.ChangedOnDisk"/>, or <see cref="MapError.MapFile"/> when the map cannot be read.
    /// </exception>
    public void RefuseChanged()
    {
        if (HasChanged())
        {
            throw ChangedOnDisk();
        }
    }

    /// <summary>Whether that is so.</summary>
    /// <exception cref="RefusedException"><see cref="MapError.MapFile"/>: the map cannot be read.</exception>
    public bool HasChanged()
    {
        foreach (var (name, file) in _held.ToList())
        {
            // Taken before the file is read, as in FromDisk.
            var stamp = OnDisk(() => store.Stamp(name));
            if (stamp == file.Stamp)
            {
                continue;
            }

            if (!store.IsThere || !FileBytes.Same(OnDisk(() => store.Read(name)), file.Bytes))
            {
                return true;
            }

            _held[name] = file with { Stamp = stamp };
        }

        return false;
    }

    /// <summary>
    /// Keeps the map's own files as they are on disk now, unless another program has changed the map already. A copy of it can be made of
    /// them once one has (<see cref="AsOpened"/>). Of what is imported only the names are kept, as that can be large. It reads only what it
    /// does not have yet. A campaign and its maps are not kept.
    /// </summary>
    public void Remember()
    {
        _remembers = !store.IsCampaign && store.Campaign == null;
        if (!_remembers)
        {
            return;
        }

        try
        {
            var names = Names().ToLookup(MapAsOpened.IsOwn);
            var opened = new Dictionary<string, FileRead>(StringComparer.OrdinalIgnoreCase);
            foreach (var name in names[true].Where(name => _opened?.GetValueOrDefault(name)?.Stamp == OnDisk(() => store.Stamp(name))))
            {
                opened[name] = _opened![name];
            }

            var read = NowAll([.. names[true].Where(name => !opened.ContainsKey(name))]);
            foreach (var name in names[true].Where(name => !opened.ContainsKey(name)))
            {
                opened[name] = read.GetValueOrDefault(name) ?? new FileRead(null, OnDisk(() => store.Stamp(name))) { Damaged = true };
            }

            // What was read after another program changed the map is no part of it.
            _opened = HasChanged() ? null : opened;
            _imported = names[false].ToHashSet(StringComparer.OrdinalIgnoreCase);
        }
        catch (RefusedException)
        {
            _opened = null;
        }
    }

    /// <summary>The same once more before a save, for a map that is kept so: what no part holds can have been changed since.</summary>
    public void RememberAgain()
    {
        if (_remembers)
        {
            Remember();
        }
    }

    /// <summary>
    /// Refuses a copy of a map that another program has changed where that would not be whole: when its files were not kept, when the copy
    /// would go over the map itself, and when an imported file is gone that the map has still.
    /// </summary>
    /// <param name="place">Where the copy goes.</param>
    /// <param name="has">Whether the map has what is in an imported file still, which an edit can have taken out.</param>
    /// <exception cref="RefusedException"><see cref="MapError.ChangedOnDisk"/>, or <see cref="MapError.MapFile"/>.</exception>
    public void RefuseCopy(MapPlace place, Func<string, bool> has)
    {
        if (_opened == null || !store.IsThere
            || (store.IsArchive && !place.Folder && OnDisk(() => Disk.IsSameFile(place.Path, store.Path)))
            || _opened.Any(file => file.Value.Damaged && file.Value.Stamp != OnDisk(() => store.Stamp(file.Key))))
        {
            throw ChangedOnDisk();
        }

        var there = OnDisk(store.Sizes);
        if (_imported.Where(name => !there.ContainsKey(name) && has(name)).Order(StringComparer.OrdinalIgnoreCase).ToList() is { Count: > 0 } gone)
        {
            throw new RefusedException(
                MapError.ChangedOnDisk, Texts.Get("save.importsGone", ("folder", store.Path), ("names", string.Join(", ", gone))));
        }
    }

    /// <summary>Has the map read as it was opened, or last saved, while something is made of it.</summary>
    public T AsOpened<T>(Func<T> make)
    {
        _asOpened = new MapAsOpened(store, _opened!);
        try
        {
            return make();
        }
        finally
        {
            _asOpened = null;
        }
    }

    /// <summary>
    /// What else a copy of the map on disk needs to be the one that was opened: the files that another program has changed since, each as it
    /// was. Those without bytes are ones that it has made.
    /// </summary>
    /// <param name="changes">The changes that the copy has already.</param>
    /// <exception cref="RefusedException"><see cref="MapError.MapFile"/>: the map cannot be read, or has a file that cannot be replaced.</exception>
    public IReadOnlyList<(string Name, byte[]? Bytes)> ChangedByOthers(IReadOnlyList<FileChange> changes)
    {
        var names = _opened!.Keys.Concat(_held.Keys).Concat(Names().Where(MapAsOpened.IsOwn))
            .Except(changes.Select(change => change.Name), StringComparer.OrdinalIgnoreCase).ToList();
        var now = OnDisk(() => store.ReadReadable(names));
        var changed = new List<(string, byte[]?)>();
        foreach (var name in names)
        {
            var opened = _held.GetValueOrDefault(name) ?? _opened.GetValueOrDefault(name);
            if (opened?.Damaged == true || (now.TryGetValue(name, out var bytes) && FileBytes.Same(bytes, opened?.Bytes)))
            {
                continue;
            }

            if (store.WriteProblem(name) is { } problem)
            {
                throw new RefusedException(MapError.MapFile, problem);
            }

            changed.Add((name, opened?.Bytes));
        }

        return changed;
    }

    /// <summary>
    /// Writes files over the map's, and takes away those without bytes: all of them, or none (see <see cref="MapFolder.Write"/> and
    /// <see cref="MapArchive.Write"/>).
    /// </summary>
    /// <exception cref="RefusedException">
    /// <see cref="MapError.ChangedOnDisk"/>: a file is not the one read; nothing was written. <see cref="MapError.MapFile"/>:
    /// the map could not be read or written. It is as it was then, or the message says which files of a folder are not.
    /// </exception>
    public SaveReport Write(IReadOnlyList<FileChange> changes)
    {
        // In a folder, a file whose bytes are not the ones read changed even if its time did not. An archive has one stamp for
        // all its files, which sees any change.
        foreach (var change in changes)
        {
            if (store.IsArchive
                ? OnDisk(() => store.Stamp(change.Name)) != change.Before.Stamp
                : !FileBytes.Same(OnDisk(() => store.Read(change.Name)), change.Before.Bytes))
            {
                throw ChangedOnDisk();
            }
        }

        var report = changes.Count == 0 ? new SaveReport([], [], "")
            : store.IsArchive ? WriteArchive(changes)
            : WriteFolder(changes);
        PartlySaved = false;
        return report;
    }

    /// <summary>Reads something of a map; what fails becomes a refusal.</summary>
    /// <exception cref="RefusedException"><see cref="MapError.MapFile"/>: it cannot be read.</exception>
    public static T OnDisk<T>(Func<T> read)
    {
        try
        {
            return read();
        }
        catch (Exception e) when (IsUnavailable(e))
        {
            throw new RefusedException(MapError.MapFile, Texts.Get("save.unavailable", ("error", e.Message)), e);
        }
    }

    /// <summary>Whether a file was refused as it is damaged in the archive (<see cref="MapArchiveException.OfFile"/>), whose others can be read.</summary>
    public static bool IsDamage(RefusedException refused) => refused.InnerException is MapArchiveException { OfFile: true };

    private SaveReport WriteFolder(IReadOnlyList<FileChange> changes)
    {
        try
        {
            store.Write([.. changes.Select(change => (change.Name, change.Bytes))]);
        }
        catch (MapFolderException e)
        {
            throw NotSaved(e, changes);
        }

        foreach (var (name, _, bytes) in changes)
        {
            Wrote(name, bytes);
        }

        return ReportOf(changes, "");
    }

    private RefusedException NotSaved(MapFolderException failed, IReadOnlyList<FileChange> changes)
    {
        if (failed.Left.Count == 0)
        {
            return new RefusedException(
                MapError.MapFile, Texts.Get("save.fileNotSaved", ("name", failed.Name), ("error", failed.Message)), failed);
        }

        // So that these are not taken for a change on disk.
        PartlySaved = true;
        foreach (var (name, _, bytes) in changes.Where(change => failed.Left.Contains(change.Name)))
        {
            Wrote(name, bytes);
        }

        return new RefusedException(
            MapError.MapFile,
            Texts.Get(
                "save.notPutBack",
                ("name", failed.Name), ("error", failed.Message), ("names", string.Join(", ", failed.Left))),
            failed);
    }

    private SaveReport WriteArchive(IReadOnlyList<FileChange> changes)
    {
        // Every file of an archive has the archive's stamp, and RefuseChanged found it to be the held files'.
        var stamp = _held.Values.FirstOrDefault()?.Stamp ?? changes[0].Before.Stamp;
        var note = OnDisk(() => store.LeftOut(changes.Select(change => change.Name)));
        try
        {
            store.Write([.. changes.Select(change => (change.Name, change.Bytes))], stamp);
        }
        catch (MapArchiveException e) when (e.Saved)
        {
            note = note.Length > 0 ? $"{e.Message} {note}" : e.Message;
        }
        catch (Exception e) when (IsUnavailable(e))
        {
            // The stamps are kept: a map that is not as it was is then a change on disk at the next save.
            throw e is MapArchiveException { ChangedOnDisk: true }
                ? ChangedOnDisk()
                : new RefusedException(MapError.MapFile, e.Message, e);
        }

        foreach (var (name, _, bytes) in changes)
        {
            Wrote(name, bytes);
        }

        // The archive is a new one, so every file held has a new stamp.
        foreach (var (name, file) in _held.ToList())
        {
            _held[name] = file with { Stamp = TryStamp(name) ?? file.Stamp };
        }

        foreach (var (name, file) in _opened?.ToList() ?? [])
        {
            _opened![name] = file with { Stamp = TryStamp(name) ?? file.Stamp };
        }

        return ReportOf(changes, note);
    }

    private static SaveReport ReportOf(IReadOnlyList<FileChange> changes, string note)
    {
        IReadOnlyList<string> Names(bool written) => [.. changes.Where(change => change.Bytes != null == written).Select(change => change.Name)];
        return new SaveReport(Names(written: true), Names(written: false), note);
    }

    // A file held is now the one written. Where its new stamp cannot be read the old one stays: the next save then compares
    // its bytes.
    private void Wrote(string name, byte[]? bytes)
    {
        if (_held.TryGetValue(name, out var file))
        {
            _held[name] = new FileRead(bytes, TryStamp(name) ?? file.Stamp);
        }

        if (!MapAsOpened.IsOwn(name))
        {
            _ = bytes == null ? _imported.Remove(name) : _imported.Add(name);
        }
        else if (bytes == null)
        {
            _opened?.Remove(name);
        }
        else if (_opened != null)
        {
            _opened[name] = new FileRead(bytes, TryStamp(name) ?? "");
        }
    }

    private byte[]? Hold(string name, bool isToEdit)
    {
        if (_held.TryGetValue(name, out var file))
        {
            return file.Bytes;
        }

        var now = FromDisk(name);
        if (_asOpened == null && _opened != null && MapAsOpened.IsOwn(name) && _opened.GetValueOrDefault(name) is not { Damaged: true } and var opened
            && !FileBytes.Same(now.Bytes, opened?.Bytes))
        {
            if (!HasChanged())
            {
                // A save still goes into the map, which has the files that no part holds as they are now.
                Remember();
            }
            else if (isToEdit)
            {
                throw new RefusedException(MapError.ChangedOnDisk, Texts.Get("save.fileChanged", ("name", name)));
            }
            else
            {
                now = opened ?? new FileRead(null, "");
            }
        }

        _held[name] = now;
        return now.Bytes;
    }

    // The stamp is taken first, so a change made while the file is read is seen at the next save.
    private FileRead FromDisk(string name) => OnDisk(() =>
    {
        var stamp = Store.Stamp(name);
        return new FileRead(Store.Read(name), stamp);
    });

    private string? TryStamp(string name)
    {
        try
        {
            return store.Stamp(name);
        }
        catch (Exception e) when (IsUnavailable(e))
        {
            return null;
        }
    }

    private RefusedException ChangedOnDisk() =>
        new(MapError.ChangedOnDisk, _opened == null
            ? Texts.Get("save.changedOnDisk", ("folder", store.Path))
            : Texts.Get("save.changedOnDiskKept", ("folder", store.Path)));

    private static bool IsUnavailable(Exception e) =>
        e is IOException or UnauthorizedAccessException or MapArchiveException;
}

/// <summary>A map's file as it was read.</summary>
/// <param name="Bytes">Its bytes; null when the map had none.</param>
/// <param name="Stamp">Its <see cref="IMapStore.Stamp"/> before it was read.</param>
internal sealed record FileRead(byte[]? Bytes, string Stamp)
{
    /// <summary>Whether it is in the archive and cannot be unpacked. A save can still replace it or take it away.</summary>
    public bool Damaged { get; init; }
}

/// <summary>A file a save writes or takes away.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Before">The map's file it replaces.</param>
/// <param name="Bytes">Its new bytes; null when it goes.</param>
internal sealed record FileChange(string Name, FileRead Before, byte[]? Bytes);

/// <summary>What a save did.</summary>
/// <param name="Written">
/// The files written, by name (<c>war3map.w3u</c>), in the order written, then those outside the map by their paths; empty when
/// none changed.
/// </param>
/// <param name="Removed">The files taken from the map, by name or path.</param>
/// <param name="Note">
/// What the user should know about a save that worked, each thing on a line of its own; empty for nothing. The map's script
/// being behind its files is told by every save until it is not.
/// </param>
public sealed record SaveReport(IReadOnlyList<string> Written, IReadOnlyList<string> Removed, string Note);
