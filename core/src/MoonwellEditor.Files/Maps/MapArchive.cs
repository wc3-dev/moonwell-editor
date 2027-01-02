using War3Net.IO.Mpq;

namespace MoonwellEditor.Files;

/// <summary>
/// A map stored as an MPQ archive, a <c>.w3x</c> or <c>.w3m</c>, read with War3Net. Opening reads what the app needs
/// into memory (the bytes before the MPQ header, the names of the files, the object files and <c>war3map.wts</c>) and
/// closes the file, so World Editor is never kept from the map by the app.
/// </summary>
public sealed class MapArchive : IMapStore
{
    /// <summary>
    /// Every file name the app knows a map may have: the object and strings files, the map's other standard files and
    /// the archive's own. War3Net is told them all, so a file missing from the archive's <c>(listfile)</c> still has
    /// its name.
    /// </summary>
    internal static readonly IReadOnlyList<string> KnownNames =
    [
        .. MapStore.ObjectAndStringFiles,
        "war3map.w3i", "war3map.w3e", "war3map.wpm", "war3map.doo", "war3mapUnits.doo", "war3map.shd",
        "war3map.mmp", "war3map.w3l", "war3map.w3r", "war3map.w3c", "war3map.w3s", "war3map.wtg", "war3map.wct", "war3map.j",
        "scripts\\war3map.j", "war3map.lua", "scripts\\war3map.lua", "war3map.imp", "war3mapMap.blp", "war3mapMap.tga",
        "war3mapPreview.tga", "war3mapPath.tga", "war3mapMisc.txt", "war3mapSkin.txt", "war3mapExtra.txt",
        "war3mapPostProcessing.txt", "war3map.w3o", "war3map.w3grp", "war3map.triggerlayout.json", "conversation.json",
        "(listfile)", "(attributes)", "(signature)",
        .. CampaignStore.KnownNames,
    ];

    private ArchiveContents _contents;

    private MapArchive(string path, ArchiveContents contents)
    {
        Path = path;
        _contents = contents;
    }

    /// <summary>The archive file's full path.</summary>
    public string Path { get; }

    /// <summary>True: this is an archive.</summary>
    public bool IsArchive => true;

    /// <summary>
    /// The bytes before the MPQ header (World Editor's 512-byte <c>HM3W</c> header); empty when there are none.
    /// </summary>
    internal byte[] PreArchive => _contents.PreArchive;

    /// <summary>
    /// The names of the archive's files that have one (from its <c>(listfile)</c> or <see cref="KnownNames"/>).
    /// </summary>
    internal IReadOnlyCollection<string> Names => [.. _contents.Sizes.Keys];

    /// <summary>How many files it has with no known name.</summary>
    internal int Unnamed => _contents.Unnamed;

    /// <summary>For tests: runs on the new archive's file after it is written and before the check reads it.</summary>
    internal Action<string>? BeforeCheck { get; set; }

    /// <summary>
    /// <see cref="File.Replace(string, string, string?)"/>, which puts the new archive in the map's place (the old one
    /// kept under the backup name); tests make it fail half way.
    /// </summary>
    internal Action<string, string, string?> ReplaceFile { get; set; } = File.Replace;

    // As it is on disk: read again once its stamp is another one than it was read with.
    private ArchiveContents Now =>
        MapFolder.StampOf(Path) == _contents.Stamp ? _contents : _contents = ContentsOf(Path);

    /// <summary>
    /// Opens a map archive and reads what the app needs from it, then closes it. Throws
    /// <see cref="MapArchiveException"/> (naming the file and the reason) when War3Net cannot read it, or when several
    /// of its hash entries share one file's data (a protector's trick: a save would lose the extra names). A file in it that is
    /// damaged keeps none of the others from being read: only who asks for that one hears of it (<see cref="Read"/>).
    /// </summary>
    public static MapArchive Open(string path)
    {
        var full = System.IO.Path.GetFullPath(path);
        return new MapArchive(full, ContentsOf(full));
    }

    /// <inheritdoc />
    public byte[]? ReadImport(string path)
    {
        var name = ImportList.Normal(path);
        return name.Length == 0 ? null : Read(name);
    }

    /// <summary>
    /// A file's bytes as the archive on disk holds them, or null when it has no such file. The object and strings
    /// files come from memory while the archive's <see cref="Stamp"/> is the one they were read with; when it changed,
    /// the archive is read again. Any other file is read from the archive when asked for.
    /// </summary>
    /// <exception cref="MapArchiveException">
    /// It is damaged (<see cref="MapArchiveException.OfFile"/>), or the archive cannot be read any more.
    /// </exception>
    public byte[]? Read(string name)
    {
        var contents = Now;
        return contents.Files.TryGetValue(name, out var bytes) ? bytes
            : contents.Has(name) ? ArchiveContents.LoadFile(Path, name)
            : null;
    }

    /// <inheritdoc />
    public IReadOnlyDictionary<string, byte[]?> ReadAll(IReadOnlyCollection<string> names) =>
        names.Count == 0 ? new Dictionary<string, byte[]?>() : ArchiveContents.Load(Path, names).Files;

    /// <inheritdoc />
    public IReadOnlyDictionary<string, byte[]?> ReadReadable(IReadOnlyCollection<string> names) =>
        names.Count == 0 ? new Dictionary<string, byte[]?>() : ArchiveContents.Load(Path, names, withoutDamaged: true).Files;

    /// <inheritdoc />
    public IReadOnlyDictionary<string, long> Sizes() => Now.Sizes;

    /// <summary>Whether the archive has a file by a name, be it one that nobody knew the name of (see <see cref="Read"/>).</summary>
    public bool Has(string name) => Now.Has(name);

    /// <summary>
    /// Why the file <paramref name="name"/> may not be written, or null when it may: the archive
    /// holds it under a locale other than the neutral one (a save, which writes the neutral one, would add a second
    /// copy beside it). As read with the files (see <see cref="Read"/>).
    /// </summary>
    public string? WriteProblem(string name) => _contents.ProblemOf(name);

    /// <inheritdoc />
    public string? RemoveProblem(string name) => _contents.HasSeveral(name) ? _contents.ProblemOf(name) : null;

    /// <inheritdoc/>
    public string LeftOut(IEnumerable<string> written) =>
        Now.Hollow.Except(written, StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToList() is { Count: > 0 } names
            ? Texts.Get("archive.leftOut", ("names", string.Join(", ", names)))
            : "";

    /// <summary>
    /// The archive file's own stamp, the same for every file in it (see <see cref="MapFolder.StampOf"/>): a save writes
    /// the archive anew, so a change to any of it counts.
    /// </summary>
    public string Stamp(string name) => MapFolder.StampOf(Path);

    /// <summary>
    /// Saves files into the archive. A new archive is built from the one on disk (<see cref="NewArchive"/>). It is written to
    /// <c>&lt;archive&gt;.saving</c> beside the map, opened again and checked against the old
    /// one, and only then replaces the map (the old one kept as <c>&lt;archive&gt;.replacing</c> until that is done).
    /// A failure leaves the map as it was, deletes the new file and throws <see cref="MapArchiveException"/> saying
    /// why; when the replace fails half way, the map's path is not left empty, and the message says whether the old
    /// map or the new one is there (<see cref="MapArchiveException.Saved"/> is true for the new one). Only a program that is
    /// killed right then leaves it empty, with both beside it (<see cref="CutOffSave"/>). A
    /// <c>&lt;archive&gt;.replacing</c> left by an earlier save cut short that cannot be deleted refuses the save
    /// before anything is written. A file with null bytes is not carried over. An archive with a file that is damaged gets no
    /// <c>(attributes)</c>, whose checksums are of the unpacked files. With
    /// <paramref name="stamp"/>, a map whose <see cref="Stamp"/> is another one once the save holds it (World Editor
    /// saved it after the caller checked) is not saved (<see cref="MapArchiveException.ChangedOnDisk"/>).
    /// </summary>
    public void Write(IReadOnlyList<(string Name, byte[]? Bytes)> files, string? stamp = null)
    {
        var saving = Path + CutOffSave.Saving;
        var replacing = Path + CutOffSave.Replacing;
        DeleteStaleBackup(replacing);
        WriteNew(ArchiveChanges.Of(files), saving, stamp);

        // Held while it was read, the map could still have its time set; and it is not held between the check and
        // the replace. Its stamp is taken once more, just before.
        if (stamp is not null && MapFolder.StampOf(Path) != stamp)
        {
            Disk.TryDelete(saving);
            throw MapArchiveException.Changed(Path);
        }

        Disk.TryDelete(replacing);
        try
        {
            ReplaceFile(saving, Path, replacing);
        }
        catch (Exception e)
        {
            throw AfterFailedReplace(e, saving, replacing);
        }

        Disk.TryDelete(replacing);
    }

    private static ArchiveContents ContentsOf(string path) =>
        ArchiveContents.Load(path, MapStore.ObjectAndStringFiles, withoutDamaged: true);

    // A backup left by an earlier save cut short is stale: the map itself was just read. One that cannot be
    // deleted would make the replace fail, so the save is refused before anything is written.
    private void DeleteStaleBackup(string replacing)
    {
        if (!File.Exists(replacing))
        {
            return;
        }

        try
        {
            File.Delete(replacing);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw MapArchiveException.NotSaved(
                Path, Texts.Get("archive.staleBackup", ("file", replacing), ("error", e.Message)), e);
        }
    }

    // Writes and checks the new archive beside the map. What fails leaves no file behind.
    private void WriteNew(ArchiveChanges changes, string saving, string? stamp)
    {
        var archive = new NewArchive(Path, changes) { BeforeCheck = BeforeCheck };
        try
        {
            try
            {
                archive.Write(saving, stamp, checksums: true);
            }
            catch (Exception e) when (e is not MapArchiveException && !IsLocked(e))
            {
                // For the checksums War3Net unpacks every file, and one that is damaged stops it. Without them each is carried
                // over as it is stored.
                archive.Write(saving, stamp, checksums: false);
            }
        }
        catch (MapArchiveException)
        {
            Disk.TryDelete(saving);
            throw;
        }
        catch (Exception e)
        {
            Disk.TryDelete(saving);
            throw NotSaved(e);
        }
    }

    // File.Replace can fail half way (Win32 error 1177: the map moved to the backup name, the new archive not moved
    // in; or, as without a backup, the map gone and the new archive still under its own name). The map's path is
    // filled again, and only then are the leftovers deleted. The exception says which of the two the map now is.
    private MapArchiveException AfterFailedReplace(Exception e, string saving, string replacing)
    {
        bool? saved;
        try
        {
            // The new archive gone from its own name means it is the map now.
            saved = File.Exists(Path) ? !File.Exists(saving) : FillEmptyPlace(saving, replacing);
        }
        catch (Exception moving) when (moving is IOException or UnauthorizedAccessException)
        {
            return MapArchiveException.WithMessage(Path, e, Texts.Get(
                "archive.missingPutBack",
                ("path", Path), ("error", e.Message), ("moving", moving.Message), ("replacing", replacing),
                ("saving", saving)));
        }

        if (saved == null)
        {
            return MapArchiveException.WithMessage(Path, e, Texts.Get(
                "archive.missing",
                ("path", Path), ("error", e.Message), ("replacing", replacing), ("saving", saving)));
        }

        Disk.TryDelete(saving);
        Disk.TryDelete(replacing);
        return saved == true
            ? MapArchiveException.SavedWithError(
                Path, e, Texts.Get("archive.savedWithError", ("path", Path), ("error", e.Message)))
            : NotSaved(e);
    }

    // Puts the old map back from the backup, or else moves the new (checked) archive in. Whether the map is the new one now; null
    // when neither is there.
    private bool? FillEmptyPlace(string saving, string replacing)
    {
        if (File.Exists(replacing))
        {
            File.Move(replacing, Path);
            return false;
        }

        if (File.Exists(saving))
        {
            File.Move(saving, Path);
            return true;
        }

        return null;
    }

    private MapArchiveException NotSaved(Exception e) =>
        IsLocked(e) ? MapArchiveException.Locked(Path, e)
            : MapArchiveException.NotSaved(Path, e is OutOfMemoryException ? Texts.Get("archive.noMemory") : e.Message, e);

    // Whether an exception says another program holds the file: a sharing or lock violation, a mapped view, or
    // File.Replace unable to remove the map (which leaves both files as they were).
    private static bool IsLocked(Exception e)
    {
        const int SharingViolation = 32, LockViolation = 33, CannotRemoveReplaced = 1175, UserMappedFile = 1224;
        return e is IOException
            && (e.HResult & 0xFFFF) is SharingViolation or LockViolation or CannotRemoveReplaced or UserMappedFile;
    }
}
