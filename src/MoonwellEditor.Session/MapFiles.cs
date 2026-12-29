using MoonwellEditor.Bridge;
using MoonwellEditor.Files;

namespace MoonwellEditor.Session;

/// <summary>
/// The open map's files as they were read or last saved, which a save compares with the disk, and writing new ones over
/// them after a backup beside the map: for a folder, the previous bytes of the files it replaces; for an archive, the whole
/// previous archive.
/// </summary>
internal sealed class MapFiles(IMapStore store)
{
    // How many backups are kept: an archive's each hold the whole archive.
    private const int FolderBackups = 10;
    private const int ArchiveBackups = 5;

    private readonly Dictionary<string, FileRead> _held = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// True after a folder's save that failed and could not put every file back, until one writes everything: the map on disk is then
    /// partly old and partly new, so it is unsaved whatever is undone.
    /// </summary>
    public bool PartlySaved { get; private set; }

    /// <summary>
    /// A file's bytes as they were when it was first asked for, or last saved; null when the map has none. From then on the
    /// file is held: a save is refused once it is another one on disk.
    /// </summary>
    /// <exception cref="RefusedException"><see cref="MapError.MapFile"/>: it cannot be read.</exception>
    public byte[]? Read(string name)
    {
        if (!_held.TryGetValue(name, out var file))
        {
            _held[name] = file = FromDisk(name);
        }

        return file.Bytes;
    }

    /// <summary>A file as it is held, else as it is on disk now, which is then not held.</summary>
    /// <exception cref="RefusedException"><see cref="MapError.MapFile"/>: it cannot be read.</exception>
    public FileRead Now(string name) => _held.GetValueOrDefault(name) ?? FromDisk(name);

    /// <summary>
    /// Several files at once (see <see cref="Now"/>), by their names. A damaged one of an archive is among them without its bytes
    /// (<see cref="FileRead.Damaged"/>). One of a folder that cannot be read, as another program has it, is not.
    /// </summary>
    /// <exception cref="RefusedException"><see cref="MapError.MapFile"/>: the map cannot be read.</exception>
    public IReadOnlyDictionary<string, FileRead> NowAll(IReadOnlyCollection<string> names) => OnDisk(() =>
    {
        var stamps = names.ToDictionary(name => name, store.Stamp, StringComparer.OrdinalIgnoreCase);
        var read = store.ReadReadable(names);
        return stamps.Where(file => store.IsArchive || read.ContainsKey(file.Key) || _held.ContainsKey(file.Key)).ToDictionary(
            file => file.Key,
            file => _held.GetValueOrDefault(file.Key)
                ?? new FileRead(read.GetValueOrDefault(file.Key), file.Value) { Damaged = !read.ContainsKey(file.Key) },
            StringComparer.OrdinalIgnoreCase);
    });

    /// <summary>The names of the files that the map has on disk now.</summary>
    /// <exception cref="RefusedException"><see cref="MapError.MapFile"/>: it cannot be read.</exception>
    public IEnumerable<string> Names() => OnDisk(store.Sizes).Keys;

    /// <summary>
    /// Refuses a save when a file held changed on disk since it was read or last saved. One written again with the same bytes,
    /// as a copy or a sync does, did not change.
    /// </summary>
    /// <exception cref="RefusedException">
    /// <see cref="MapError.ChangedOnDisk"/>, or <see cref="MapError.MapFile"/> when the map cannot be read.
    /// </exception>
    public void RefuseChanged()
    {
        foreach (var (name, file) in _held.ToList())
        {
            // Taken before the file is read, as in FromDisk.
            var stamp = OnDisk(() => store.Stamp(name));
            if (stamp == file.Stamp)
            {
                continue;
            }

            if (!Path.Exists(store.Path) || !FileBytes.Same(OnDisk(() => store.Read(name)), file.Bytes))
            {
                throw ChangedOnDisk();
            }

            _held[name] = file with { Stamp = stamp };
        }
    }

    /// <summary>
    /// Writes files over the map's, and takes away those without bytes: all of them, or none (see <see cref="MapFolder.Write"/> and
    /// <see cref="MapArchive.Write"/>).
    /// </summary>
    /// <exception cref="RefusedException">
    /// <see cref="MapError.ChangedOnDisk"/>: a file is not the one read; nothing was written. <see cref="MapError.MapFile"/>:
    /// the map could not be read or written, or no backup could be made. The map is as it was then, or the message says which files of a
    /// folder are not.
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

        var report = changes.Count == 0 ? new SaveReport([], [], "", "")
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

    private SaveReport WriteFolder(IReadOnlyList<FileChange> changes)
    {
        var replaced = changes.Where(change => change.Before.Bytes != null).ToList();
        var backup = replaced.Count == 0 ? "" : Backups.Make(store.Path, folder =>
        {
            foreach (var change in replaced)
            {
                var file = Path.Combine(folder, change.Name);
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                File.WriteAllBytes(file, change.Before.Bytes!);
            }
        });

        try
        {
            store.Write([.. changes.Select(change => (change.Name, change.Bytes))]);
        }
        catch (MapFolderException e)
        {
            throw NotSaved(e, changes, backup);
        }

        foreach (var (name, _, bytes) in changes)
        {
            Wrote(name, bytes);
        }

        if (backup != "")
        {
            Backups.Prune(backup, FolderBackups);
        }

        return ReportOf(changes, backup, "");
    }

    private RefusedException NotSaved(MapFolderException failed, IReadOnlyList<FileChange> changes, string backup)
    {
        if (failed.Left.Count == 0)
        {
            if (backup != "")
            {
                // The map is as it was: its backup would only push out an older one.
                Backups.Delete(backup);
            }

            return new RefusedException(
                MapError.MapFile, Texts.Get("save.fileNotSaved", ("name", failed.Name), ("error", failed.Message)), failed);
        }

        // So that these are not taken for a change on disk.
        PartlySaved = true;
        foreach (var (name, _, bytes) in changes.Where(change => failed.Left.Contains(change.Name)))
        {
            Wrote(name, bytes);
        }

        var before = backup == "" ? "" : Texts.Get("save.before", ("backup", backup));
        return new RefusedException(
            MapError.MapFile,
            Texts.Get(
                "save.notPutBack",
                ("name", failed.Name), ("error", failed.Message), ("names", string.Join(", ", failed.Left)), ("before", before)),
            failed);
    }

    private SaveReport WriteArchive(IReadOnlyList<FileChange> changes)
    {
        // Every file of an archive has the archive's stamp, and RefuseChanged found it to be the held files'.
        var stamp = _held.Values.FirstOrDefault()?.Stamp ?? changes[0].Before.Stamp;
        var map = store.Path;
        var backup = Backups.Make(map, folder =>
        {
            // A copy is read-only when the map is, and could not be deleted then.
            var copy = Path.Combine(folder, Path.GetFileName(map) + ".bak");
            File.Copy(map, copy);
            File.SetAttributes(copy, FileAttributes.Normal);
        });
        var note = "";
        try
        {
            store.Write([.. changes.Select(change => (change.Name, change.Bytes))], stamp);
        }
        catch (MapArchiveException e) when (e.Saved)
        {
            note = e.Message;
        }
        catch (Exception e) when (IsUnavailable(e))
        {
            // The stamps are kept: a map that is not as it was is then a change on disk at the next save.
            if (TryStamp(changes[0].Name) == stamp)
            {
                // The map is as it was: its backup would only push out an older one.
                Backups.Delete(backup);
            }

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

        Backups.Prune(backup, ArchiveBackups);
        return ReportOf(changes, backup, note);
    }

    private static SaveReport ReportOf(IReadOnlyList<FileChange> changes, string backup, string note)
    {
        IReadOnlyList<string> Names(bool written) => [.. changes.Where(change => change.Bytes != null == written).Select(change => change.Name)];
        return new SaveReport(Names(written: true), Names(written: false), backup, note);
    }

    // A file held is now the one written. Where its new stamp cannot be read the old one stays: the next save then compares
    // its bytes.
    private void Wrote(string name, byte[]? bytes)
    {
        if (_held.TryGetValue(name, out var file))
        {
            _held[name] = new FileRead(bytes, TryStamp(name) ?? file.Stamp);
        }
    }

    // The stamp is taken first, so a change made while the file is read is seen at the next save.
    private FileRead FromDisk(string name) => OnDisk(() =>
    {
        var stamp = store.Stamp(name);
        return new FileRead(store.Read(name), stamp);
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
        new(MapError.ChangedOnDisk, Texts.Get("save.changedOnDisk", ("folder", store.Path)));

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
/// <param name="Removed">The imported files taken from the map, by path.</param>
/// <param name="Backup">
/// The backup folder: for a folder map it holds the previous bytes of the files written or taken away, for an archive the whole previous
/// archive (<c>&lt;archive name&gt;.bak</c>, so the game's map list does not show it). Empty when there is none: nothing was
/// written, or only files a folder map did not have.
/// </param>
/// <param name="Note">
/// What the user should know about a save that worked, each thing on a line of its own; empty for nothing. The map's script
/// being behind its files is told by every save until it is not.
/// </param>
public sealed record SaveReport(IReadOnlyList<string> Written, IReadOnlyList<string> Removed, string Backup, string Note);
