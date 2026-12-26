using System.Text;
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
        "scripts\\war3map.j", "war3map.lua", "war3map.imp", "war3mapMap.blp", "war3mapMap.tga", "war3mapPreview.tga",
        "war3mapPath.tga", "war3mapMisc.txt", "war3mapSkin.txt", "war3mapExtra.txt", "war3map.w3o",
        "war3map.triggerlayout.json", "conversation.json", "(listfile)", "(attributes)", "(signature)",
    ];

    // The MPQ header's id, "MPQ\x1A", and its size; the header starts at a multiple of 512 bytes.
    private static readonly byte[] HeaderId = [(byte)'M', (byte)'P', (byte)'Q', 0x1A];
    private const int HeaderSize = 32;
    private const int HeaderAlign = 512;

    private Contents _contents;

    private MapArchive(string path, Contents contents)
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

    /// <summary>
    /// Opens a map archive and reads what the app needs from it, then closes it. Throws
    /// <see cref="MapArchiveException"/> (naming the file and the reason) when War3Net cannot read it, or when several
    /// of its hash entries share one file's data (a protector's trick: a save would lose the extra names).
    /// </summary>
    public static MapArchive Open(string path)
    {
        var full = System.IO.Path.GetFullPath(path);
        return new MapArchive(full, Load(full, MapStore.ObjectAndStringFiles));
    }

    /// <inheritdoc />
    public byte[]? ReadImport(string path)
    {
        var name = path.Trim().Replace('/', '\\').TrimStart('\\');
        return name.Length == 0 ? null : Read(name);
    }

    /// <summary>
    /// A file's bytes as the archive on disk holds them, or null when it has no such file. The object and strings
    /// files come from memory while the archive's <see cref="Stamp"/> is the one they were read with; when it changed,
    /// the archive is read again. Any other file is read from the archive when asked for.
    /// </summary>
    public byte[]? Read(string name)
    {
        if (MapFolder.StampOf(Path) != _contents.Stamp)
        {
            _contents = Load(Path, MapStore.ObjectAndStringFiles);
        }

        if (_contents.Files.TryGetValue(name, out var bytes))
        {
            return bytes;
        }

        return _contents.Hashed.Contains(MpqHash.GetHashedFileName(name)) ? ReadAlone(Path, name) : null;
    }

    /// <inheritdoc />
    public IReadOnlyDictionary<string, byte[]?> ReadAll(IReadOnlyCollection<string> names) =>
        names.Count == 0 ? new Dictionary<string, byte[]?>() : Load(Path, names).Files;

    /// <inheritdoc />
    public IReadOnlyDictionary<string, long> Sizes()
    {
        if (MapFolder.StampOf(Path) != _contents.Stamp)
        {
            _contents = Load(Path, MapStore.ObjectAndStringFiles);
        }

        return _contents.Sizes;
    }

    /// <summary>
    /// Why the object or strings file <paramref name="name"/> may not be written, or null when it may: the archive
    /// holds it under a locale other than the neutral one (a save, which writes the neutral one, would add a second
    /// copy beside it). As read with the files (see <see cref="Read"/>).
    /// </summary>
    public string? WriteProblem(string name) => _contents.Problems.GetValueOrDefault(name);

    /// <summary>
    /// Saves files into the archive. A new archive is built from the one on disk with War3Net's
    /// <see cref="MpqArchiveBuilder"/>: each given file replaced (with the flags its old entry had; a new file with
    /// War3Net's default), every other file carried over as it is stored, the bytes before the MPQ header written
    /// first. It is written to <c>&lt;archive&gt;.saving</c> beside the map, opened again and checked against the old
    /// one, and only then replaces the map (the old one kept as <c>&lt;archive&gt;.replacing</c> until that is done).
    /// A failure leaves the map as it was, deletes the new file and throws <see cref="MapArchiveException"/> saying
    /// why; when the replace fails half way, the map's path is never left empty, and the message says whether the old
    /// map or the new one is there (<see cref="MapArchiveException.Saved"/> is true for the new one). A
    /// <c>&lt;archive&gt;.replacing</c> left by an earlier save cut short that cannot be deleted refuses the save
    /// before anything is written. A file with null bytes is not carried over. War3Net writes <c>(listfile)</c> and <c>(attributes)</c> anew and drops <c>(signature)</c> and any bytes after the
    /// archive (a signature cannot stay valid after an edit); an archive with a file that is damaged gets no
    /// <c>(attributes)</c>, whose checksums are of the unpacked files; a hash-table slot that held something in the old archive
    /// keeps a deleted entry where War3Net left it empty, so the game finds every file as before. With
    /// <paramref name="stamp"/>, a map whose <see cref="Stamp"/> is another one once the save holds it (World Editor
    /// saved it after the caller checked) is not saved (<see cref="MapArchiveException.ChangedOnDisk"/>).
    /// </summary>
    public void Write(IReadOnlyList<(string Name, byte[]? Bytes)> files, string? stamp = null)
    {
        var written = files.Where(file => file.Bytes != null).Select(file => (file.Name, Bytes: file.Bytes!)).ToList();
        var removed = files.Where(file => file.Bytes == null).Select(file => file.Name).ToList();
        var saving = Path + ".saving";
        var replacing = Path + ".replacing";

        // A backup left by an earlier save cut short is stale: the map itself was just read. One that cannot be
        // deleted would make the replace fail, so the save is refused before anything is written.
        if (File.Exists(replacing))
        {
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

        try
        {
            try
            {
                Save(written, removed, saving, stamp, checksums: true);
            }
            catch (Exception e) when (e is not MapArchiveException && !IsLocked(e))
            {
                // For the checksums War3Net unpacks every file, and one that is damaged stops it. Without them each is carried
                // over as it is stored.
                Save(written, removed, saving, stamp, checksums: false);
            }
        }
        catch (Exception e)
        {
            Delete(saving);
            if (e is MapArchiveException)
            {
                throw;
            }

            throw IsLocked(e) ? MapArchiveException.Locked(Path, e) : MapArchiveException.NotSaved(Path, e.Message, e);
        }

        // Held while it was read, the map could still have its time set; and it is not held between the check and
        // the replace. Its stamp is taken once more, just before.
        if (stamp is not null && MapFolder.StampOf(Path) != stamp)
        {
            Delete(saving);
            throw MapArchiveException.Changed(Path);
        }

        Delete(replacing);
        try
        {
            ReplaceFile(saving, Path, replacing);
        }
        catch (Exception e)
        {
            throw AfterFailedReplace(e, saving, replacing);
        }

        Delete(replacing);
    }

    // File.Replace can fail half way (Win32 error 1177: the map moved to the backup name, the new archive not moved
    // in; or, as without a backup, the map gone and the new archive still under its own name). The map's path is
    // never left empty: the old map is put back from the backup, or else the new (checked) archive is moved in. Only
    // then are the leftovers deleted. The exception says which of the two the map now is.
    private MapArchiveException AfterFailedReplace(Exception e, string saving, string replacing)
    {
        bool saved;
        if (File.Exists(Path))
        {
            // The new archive gone from its own name means it is the map now.
            saved = !File.Exists(saving);
        }
        else
        {
            try
            {
                if (File.Exists(replacing))
                {
                    File.Move(replacing, Path);
                    saved = false;
                }
                else if (File.Exists(saving))
                {
                    File.Move(saving, Path);
                    saved = true;
                }
                else
                {
                    return MapArchiveException.WithMessage(Path, e, Texts.Get(
                        "archive.missing",
                        ("path", Path), ("error", e.Message), ("replacing", replacing), ("saving", saving)));
                }
            }
            catch (Exception moving) when (moving is IOException or UnauthorizedAccessException)
            {
                return MapArchiveException.WithMessage(Path, e, Texts.Get(
                    "archive.missingPutBack",
                    ("path", Path), ("error", e.Message), ("moving", moving.Message), ("replacing", replacing),
                    ("saving", saving)));
            }
        }

        Delete(saving);
        Delete(replacing);
        if (saved)
        {
            return MapArchiveException.SavedWithError(
                Path, e, Texts.Get("archive.savedWithError", ("path", Path), ("error", e.Message)));
        }

        return IsLocked(e) ? MapArchiveException.Locked(Path, e) : MapArchiveException.NotSaved(Path, e.Message, e);
    }

    /// <summary>
    /// The archive file's own stamp, the same for every file in it (see <see cref="MapFolder.StampOf"/>): a save writes
    /// the archive anew, so a change to any of it counts.
    /// </summary>
    public string Stamp(string name) => MapFolder.StampOf(Path);

    // Deletes a file when it can; a failed save reports why it failed, not that its new file could not be deleted.
    private static void Delete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    // Writes the new archive to saving, with (attributes) or without, and checks it against the archive at Path (see Write).
    private void Save(
        List<(string Name, byte[] Bytes)> written, List<string> removed, string saving, string? stamp, bool checksums)
    {
        // Read only, and nobody may write the map while it is read; from here on its stamp cannot change.
        using var source = OpenRead(Path, FileShare.Read);
        if (stamp is not null && MapFolder.StampOf(Path) != stamp)
        {
            throw MapArchiveException.Changed(Path);
        }

        using var original = MpqArchive.Open(source, loadListFile: true);
        MpqArchiveBuilder? builder = null;
        try
        {
            AddNames(original);
            original.AddFileNames(written.Select(file => file.Name));
            var pre = ReadPreArchive(source);

            builder = new MpqArchiveBuilder(original);
            foreach (var (name, bytes) in written)
            {
                // AddFile alone, with no RemoveFile first: the builder's remove list would filter out the new file too.
                var file = MpqFile.New(new MemoryStream(bytes), name);
                if (OldFlags(original, name) is { } flags)
                {
                    builder.AddFile(file, flags);
                }
                else
                {
                    builder.AddFile(file);
                }
            }

            foreach (var name in removed)
            {
                builder.RemoveFile(name);
            }

            using (var target = new FileStream(saving, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            {
                target.Write(pre);

                // The original's block size (SaveTo would write War3Net's default, and compress files again); the
                // builder keeps the hash table's size, and every slot the original used, so the game's lookups still
                // reach a file with no known name, kept at its old slot.
                var options = new MpqArchiveCreateOptions
                {
                    BlockSize = original.Header.BlockSize,
                    HashTableSize = HashTableSize(original, written),
                    AttributesFlags = AttributesFlags.Crc32,
                    AttributesCreateMode = checksums ? MpqFileCreateMode.Overwrite : MpqFileCreateMode.Prune,
                };
                builder.SaveTo(target, options, leaveOpen: true);
            }

            BeforeCheck?.Invoke(saving);
            Check(original, source, pre, written, removed, saving);
        }
        finally
        {
            // The builder disposes the files it wrote, not the ones it left out (each replaced file's old entry).
            if (builder is not null)
            {
                foreach (var file in builder.OriginalFiles)
                {
                    file.Dispose();
                }
            }
        }
    }

    // How many slots the new hash table has: as many as the old one, whose files with no known name can only stay in one of that
    // size, unless files come that would fill it. The game looks through a run of full slots for each file that a map does not
    // have, so a quarter stays empty. Null is War3Net's own choice, the old size or what the files need.
    private static ushort? HashTableSize(MpqArchive original, List<(string Name, byte[] Bytes)> written)
    {
        var added = written.Count(file => OldFlags(original, file.Name) == null);
        if (added == 0 || Enumerable.Range(0, original.Count).Any(i => original[i].FileName == null))
        {
            return null;
        }

        // With a new (listfile) and (attributes).
        var files = original.Count + added + 2;
        var size = original.GetHashTable().Count;
        while (files > size / 4 * 3)
        {
            size *= 2;
        }

        return size <= ushort.MaxValue ? (ushort)size : null;
    }

    // The flags of a file's entry in the archive (the neutral locale's, as a new file is written), or null when the
    // archive has no such file.
    private static MpqFileFlags? OldFlags(MpqArchive archive, string name)
    {
        var hashed = MpqHash.GetHashedFileName(name);
        foreach (var hash in archive.EnumerateHashes())
        {
            if (hash.Name == hashed && hash.Locale == MpqLocale.Neutral && hash.BlockIndex < archive.Count)
            {
                return archive[(int)hash.BlockIndex].Flags & ~MpqFileFlags.Garbage;
            }
        }

        return null;
    }

    // The slot the game finds a file with no known name in, in now, where old had it at slot; -1 when it might not be
    // found. Its home slot (where its name hashes to) is not known, but the game found it in the old table, so the home
    // is in the run of non-empty slots that ends at its old slot. From the start of that run the new table must lead
    // over non-empty slots to the same name and locale, at its old slot or after it, with no entry of that name and
    // locale before it: then the game finds it from whichever slot of the run its home is.
    private static int FindUnnamed(IReadOnlyList<MpqHash> old, IReadOnlyList<MpqHash> now, int slot, int blocks)
    {
        var size = old.Count;
        var back = 0;
        while (back < size - 1 && !old[(slot - back - 1 + size) % size].IsEmpty)
        {
            back++;
        }

        var entry = old[slot];
        var start = (slot - back + size) % size;
        for (var step = 0; step < size; step++)
        {
            var i = (start + step) % size;
            var hash = now[i];
            if (hash.IsEmpty)
            {
                break;
            }

            if (hash.Name == entry.Name && hash.Locale == entry.Locale && hash.BlockIndex < (uint)blocks)
            {
                return step >= back ? i : -1;
            }
        }

        return -1;
    }

    // Opens the new archive at saving and compares it with the original, slot by slot in the original's hash table
    // (so files with no known name count too), read as the file holds it. Every file of the original is found in the
    // new archive the way the game looks files up (a named file from the slot its name hashes to, one with no known
    // name from wherever the game may have started for it, see FindUnnamed) with the same flags and the same stored
    // bytes (decompressed bytes for a file encrypted by its position, which moves); each written file holds its new
    // bytes; the removed ones are gone; the bytes before the MPQ header are the same; and there are no other entries. (listfile), (attributes)
    // and (signature) are left out: War3Net writes them anew. Throws MapArchiveException on the first difference.
    private void Check(
        MpqArchive original,
        Stream originalStream,
        byte[] pre,
        List<(string Name, byte[] Bytes)> written,
        List<string> removed,
        string saving)
    {
        using var stream = OpenRead(saving, FileShare.Read);
        using var saved = MpqArchive.Open(stream, loadListFile: true);
        AddNames(saved);
        saved.AddFileNames(written.Select(file => file.Name));
        for (var i = 0; i < original.Count; i++)
        {
            if (original[i].FileName is { } name)
            {
                saved.AddFileName(name);
            }
        }

        if (!ReadPreArchive(stream).AsSpan().SequenceEqual(pre))
        {
            throw CheckFailed(Texts.Get("archive.checkBefore"));
        }

        var oldTable = original.GetHashTable();
        var newTable = saved.GetHashTable();
        var specials = new[] { "(listfile)", "(attributes)", "(signature)" }
            .Select(MpqHash.GetHashedFileName)
            .ToHashSet();
        var gone = removed.Select(MpqHash.GetHashedFileName).ToHashSet();
        var writtenBytes = new Dictionary<ulong, (string Name, byte[] Bytes)>();
        foreach (var file in written)
        {
            writtenBytes[MpqHash.GetHashedFileName(file.Name)] = file;
        }

        var expectedCount = 0;
        for (var slot = 0; slot < oldTable.Count; slot++)
        {
            // A hash entry that points at no block is no file; War3Net leaves it out.
            var entry = oldTable[slot];
            if (entry.IsEmpty || entry.IsDeleted || entry.BlockIndex >= original.Count || specials.Contains(entry.Name)
                || gone.Contains(entry.Name))
            {
                continue;
            }

            expectedCount++;
            if (entry.Locale == MpqLocale.Neutral && writtenBytes.ContainsKey(entry.Name))
            {
                continue;   // checked below, with the written files
            }

            var old = original[(int)entry.BlockIndex];
            var label = old.FileName ?? Texts.Get("archive.unnamed", ("hash", entry.Name.ToString("X16")));
            int found;
            if (old.FileName is { } name)
            {
                found = saved.FindHashIndex(name, entry.Locale);
            }
            else if (newTable.Count != oldTable.Count)
            {
                throw CheckFailed(Texts.Get(
                    "archive.checkSlots", ("now", newTable.Count), ("old", oldTable.Count), ("file", label)));
            }
            else
            {
                found = FindUnnamed(oldTable, newTable, slot, saved.Count);
            }

            if (found < 0)
            {
                throw CheckFailed(Texts.Get("archive.checkNotFound", ("file", label)));
            }

            var now = saved[(int)newTable[found].BlockIndex];
            if ((old.Flags & ~MpqFileFlags.Garbage) != (now.Flags & ~MpqFileFlags.Garbage))
            {
                throw CheckFailed(Texts.Get("archive.checkFlags", ("file", label)));
            }

            bool same;
            if (old.Flags.HasFlag(MpqFileFlags.Encrypted | MpqFileFlags.BlockOffsetAdjustedKey))
            {
                // One War3Net cannot decrypt (its key unknown) on both sides was kept where it was: compare it as
                // stored.
                var before = Decompressed(original, old);
                var after = Decompressed(saved, now);
                same = before is null && after is null
                    ? SameStored(originalStream, old, stream, now)
                    : before is not null && after is not null && before.AsSpan().SequenceEqual(after);
            }
            else
            {
                same = SameStored(originalStream, old, stream, now);
            }

            if (!same)
            {
                throw CheckFailed(Texts.Get("archive.checkNotSame", ("file", label)));
            }
        }

        foreach (var (name, bytes) in writtenBytes.Values)
        {
            if (!OldFlags(original, name).HasValue)
            {
                expectedCount++;
            }

            var found = saved.FindHashIndex(name, MpqLocale.Neutral);
            if (found < 0)
            {
                throw CheckFailed(Texts.Get("archive.checkNotFound", ("file", name)));
            }

            if (Decompressed(saved, saved[(int)newTable[found].BlockIndex]) is not { } after
                || !after.AsSpan().SequenceEqual(bytes))
            {
                throw CheckFailed(Texts.Get("archive.checkBytes", ("file", name)));
            }
        }

        var savedCount = newTable.Count(entry => !entry.IsEmpty && !entry.IsDeleted && !specials.Contains(entry.Name));
        if (savedCount != expectedCount)
        {
            throw CheckFailed(Texts.Get("archive.checkCount", ("count", savedCount), ("expected", expectedCount)));
        }
    }

    private MapArchiveException CheckFailed(string reason) =>
        MapArchiveException.NotSaved(Path, Texts.Get("archive.checkFailed", ("reason", reason)));

    // A file's bytes, decompressed; null when War3Net cannot read them.
    private static byte[]? Decompressed(MpqArchive archive, MpqEntry entry)
    {
        try
        {
            using var stream = archive.OpenFile(entry);
            if (!stream.CanRead)
            {
                return null;
            }

            var memory = new MemoryStream();
            stream.CopyTo(memory);
            return memory.ToArray();
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return null;
        }
    }

    // Whether two entries' stored bytes (their blocks as the files hold them) are the same, read a piece at a time.
    private static bool SameStored(Stream oldStream, MpqEntry old, Stream newStream, MpqEntry now)
    {
        if (old.CompressedSize != now.CompressedSize)
        {
            return false;
        }

        var oldPiece = new byte[64 * 1024];
        var newPiece = new byte[oldPiece.Length];
        long left = old.CompressedSize;
        long done = 0;
        while (left > 0)
        {
            var size = (int)Math.Min(left, oldPiece.Length);
            oldStream.Position = old.FilePosition + done;
            oldStream.ReadExactly(oldPiece, 0, size);
            newStream.Position = now.FilePosition + done;
            newStream.ReadExactly(newPiece, 0, size);
            if (!oldPiece.AsSpan(0, size).SequenceEqual(newPiece.AsSpan(0, size)))
            {
                return false;
            }

            done += size;
            left -= size;
        }

        return true;
    }

    // Whether an exception says another program holds the file: a sharing or lock violation, a mapped view, or
    // File.Replace unable to remove the map (which leaves both files as they were).
    private static bool IsLocked(Exception e)
    {
        const int SharingViolation = 32, LockViolation = 33, CannotRemoveReplaced = 1175, UserMappedFile = 1224;
        return e is IOException
            && (e.HResult & 0xFFFF) is SharingViolation or LockViolation or CannotRemoveReplaced or UserMappedFile;
    }

    // War3Net memory-maps an archive it is given as a FileStream, and a view it leaves behind (after a failed open, or
    // a file it cannot read) keeps the map from other programs. Through a BufferedStream it reads the file plainly.
    private static BufferedStream OpenRead(string path, FileShare share) =>
        new(new FileStream(path, FileMode.Open, FileAccess.Read, share), 64 * 1024);

    // One file of the archive at path, without what else Load reads: a map can have thousands of imports, each read by itself.
    private static byte[]? ReadAlone(string path, string name)
    {
        using var stream = OpenRead(path, FileShare.ReadWrite | FileShare.Delete);
        try
        {
            using var archive = MpqArchive.Open(stream);
            return ReadFile(archive, name);
        }
        catch (Exception e)
        {
            throw new MapArchiveException(path, e.Message, e);
        }
    }

    // Reads the archive at path: its stamp (taken first, so a change made while reading is seen later), the bytes
    // before the MPQ header, the names of its files, and the bytes of the files named (null for one it does not have).
    private static Contents Load(string path, IReadOnlyCollection<string> names)
    {
        var stamp = MapFolder.StampOf(path);
        using var stream = OpenRead(path, FileShare.ReadWrite | FileShare.Delete);
        try
        {
            using var archive = MpqArchive.Open(stream, loadListFile: true);
            AddNames(archive);

            var shared = archive.EnumerateHashes().GroupBy(hash => hash.BlockIndex).Count(block => block.Count() > 1);
            if (shared > 0)
            {
                throw new MapArchiveException(path, Texts.Get("archive.shared", ("count", shared)));
            }

            var files = new Dictionary<string, byte[]?>(StringComparer.OrdinalIgnoreCase);
            foreach (var name in names)
            {
                files[name] = ReadFile(archive, name);
            }

            var sizes = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            var unnamed = 0;
            for (var i = 0; i < archive.Count; i++)
            {
                if (archive[i].FileName is { } name)
                {
                    sizes[name] = archive[i].FileSize;
                }
                else if (archive[i].Flags.HasFlag(MpqFileFlags.Exists))
                {
                    unnamed++;
                }
            }

            var hashed = archive.EnumerateHashes().Select(hash => hash.Name).ToHashSet();
            return new Contents(stamp, ReadPreArchive(stream), sizes, unnamed, files, Localized(archive), hashed);
        }
        catch (Exception e) when (e is not MapArchiveException)
        {
            throw new MapArchiveException(path, e.Message, e);
        }
    }

    // Tells War3Net the names of files it may not know: the ones every map can have, the map's list of imports, and those that the
    // archive's (listfile) has with forward slashes, as World Editor writes some. A name's hash is that with backslashes.
    private static void AddNames(MpqArchive archive)
    {
        archive.AddFileNames(KnownNames);
        archive.AddFileNames(ImportList.Paths(BytesOf(ImportList.FileName)).Where(IsPlain));
        archive.AddFileNames(
            Encoding.UTF8.GetString(BytesOf("(listfile)") ?? [])
                .Split(['\r', '\n', ';'], StringSplitOptions.RemoveEmptyEntries)
                .Where(name => name.Contains('/') && IsPlain(name))
                .Select(name => name.Replace('/', '\\')));

        byte[]? BytesOf(string file)
        {
            try
            {
                return ReadFile(archive, file);
            }
            catch (InvalidDataException)
            {
                return null;
            }
        }

        // War3Net knows no hash of another.
        static bool IsPlain(string name) => !name.Any(letter => letter >= 0x200);
    }

    // The known files the archive holds under a locale other than the neutral one, each with why it may not be
    // written: a save writes a file under the neutral locale, so it would add a second copy beside that one.
    private static Dictionary<string, string> Localized(MpqArchive archive)
    {
        var problems = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in KnownNames)
        {
            var hashed = MpqHash.GetHashedFileName(name);
            var locales = archive.EnumerateHashes()
                .Where(hash => hash.Name == hashed && hash.Locale != MpqLocale.Neutral)
                .Where(hash => hash.BlockIndex < archive.Count)
                .Select(hash => $"0x{(uint)hash.Locale:X4}")
                .ToList();
            if (locales.Count > 0)
            {
                problems[name] = Texts.Get(
                    "archive.locale",
                    ("name", name), ("locales", string.Join(Texts.Get("archive.and"), locales)));
            }
        }

        return problems;
    }

    // A file's bytes, decompressed, or null when the archive has no file of that name. A file War3Net cannot read
    // throws an exception that names it.
    private static byte[]? ReadFile(MpqArchive archive, string name)
    {
        try
        {
            if (!archive.TryOpenFile(name, out var stream))
            {
                return null;
            }

            using (stream)
            {
                if (!stream.CanRead)
                {
                    throw new InvalidDataException(Texts.Get("archive.cannotDecompress"));
                }

                var memory = new MemoryStream();
                stream.CopyTo(memory);
                return memory.ToArray();
            }
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            throw new InvalidDataException(Texts.Get("archive.cannotReadFile", ("name", name), ("error", e.Message)), e);
        }
    }

    // The bytes before the MPQ header, found the way War3Net finds it: the first multiple of 512 that holds its id.
    private static byte[] ReadPreArchive(Stream stream)
    {
        var id = new byte[HeaderId.Length];
        for (long offset = 0; offset + HeaderSize <= stream.Length; offset += HeaderAlign)
        {
            stream.Position = offset;
            stream.ReadExactly(id);
            if (id.AsSpan().SequenceEqual(HeaderId))
            {
                var bytes = new byte[offset];
                stream.Position = 0;
                stream.ReadExactly(bytes);
                return bytes;
            }
        }

        throw new InvalidDataException(Texts.Get("archive.noHeader"));
    }

    /// <summary>What <see cref="Load"/> read from the archive.</summary>
    /// <param name="Stamp">The archive's <see cref="MapArchive.Stamp"/> before reading.</param>
    /// <param name="PreArchive">The bytes before the MPQ header.</param>
    /// <param name="Sizes">The sizes of the files that have a name, by that (letter case ignored).</param>
    /// <param name="Files">
    /// The files read, by name (letter case ignored); null for one the archive does not have.
    /// </param>
    /// <param name="Unnamed">How many files it has with no known name.</param>
    /// <param name="Problems">Why a known file may not be written, by name (letter case ignored).</param>
    /// <param name="Hashed">The name hashes of the archive's entries: a file with none is not looked for.</param>
    private sealed record Contents(
        string Stamp,
        byte[] PreArchive,
        IReadOnlyDictionary<string, long> Sizes,
        int Unnamed,
        Dictionary<string, byte[]?> Files,
        Dictionary<string, string> Problems,
        HashSet<ulong> Hashed);
}

/// <summary>
/// A map archive the app cannot open (War3Net cannot read it, a damaged or protected map, or it is a protected map a
/// save would damage), or a save of one that failed and left the map as it was; or, with <see cref="Saved"/>, a save
/// that put the new archive in place but reported an error on the way. The message says why.
/// </summary>
public sealed class MapArchiveException : Exception
{
    /// <summary>The archive at <paramref name="path"/> cannot be opened, for <paramref name="reason"/>.</summary>
    public MapArchiveException(string path, string reason, Exception? inner = null)
        : this(path, inner, Texts.Get("archive.cannotOpen", ("path", path), ("reason", reason)))
    {
    }

    private MapArchiveException(
        string path, Exception? inner, string message, bool saved = false, bool changedOnDisk = false)
        : base(message, inner)
    {
        Path = path;
        Saved = saved;
        ChangedOnDisk = changedOnDisk;
    }

    /// <summary>The archive file's path.</summary>
    public string Path { get; }

    /// <summary>
    /// True only for a save whose new archive passed the check and ended up at the map's path although replacing the
    /// old one reported an error: the map is saved. False for every other failure (the map is as it was).
    /// </summary>
    public bool Saved { get; }

    /// <summary>
    /// True for a save refused because the map's stamp was not the one the caller checked once the save held the map
    /// (another program wrote it meanwhile); the map is as that program left it.
    /// </summary>
    public bool ChangedOnDisk { get; }

    /// <summary>A save of the archive at <paramref name="path"/> failed, for <paramref name="reason"/>.</summary>
    internal static MapArchiveException NotSaved(string path, string reason, Exception? inner = null) =>
        new(path, inner, Texts.Get("archive.notSaved", ("path", path), ("reason", reason)));

    /// <summary>A save refused because the map changed on disk (<see cref="ChangedOnDisk"/> is true).</summary>
    internal static MapArchiveException Changed(string path) =>
        new(path, null, Texts.Get("archive.changed", ("path", path)), changedOnDisk: true);

    /// <summary>A save that ended otherwise, with a message that says how.</summary>
    internal static MapArchiveException WithMessage(string path, Exception inner, string message) =>
        new(path, inner, message);

    /// <summary>
    /// A save whose checked new archive is in the map's place, although replacing the old one reported an error
    /// (<see cref="Saved"/> is true).
    /// </summary>
    internal static MapArchiveException SavedWithError(string path, Exception inner, string message) =>
        new(path, inner, message, saved: true);

    /// <summary>A save failed because another program holds the archive.</summary>
    internal static MapArchiveException Locked(string path, Exception inner) =>
        new(path, inner, Texts.Get("archive.locked"));
}
