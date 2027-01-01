using War3Net.IO.Mpq;

namespace MoonwellEditor.Files;

/// <summary>
/// Compares the new archive of a save with the one it was made from, before it takes that one's place. Every file of the old archive
/// has to be found in the new one the way the game looks files up, with the same flags and the same stored bytes; each written file
/// holds its new bytes; the removed ones are gone; the bytes before the MPQ header are the same; and there are no other entries. Of
/// several files of one name and locale it has to be the one that the game reads (<see cref="OpenArchive.Unread"/>), and no other. One
/// that the old archive only listed (<see cref="OpenArchive.Hollow"/>) is not in the new one, unless the save writes it.
/// <c>(listfile)</c>, <c>(attributes)</c> and <c>(signature)</c> are left out: War3Net writes them anew.
/// </summary>
internal sealed class ArchiveCheck
{
    /// <summary>The names of the files that every archive has for itself.</summary>
    public static readonly IReadOnlySet<ulong> Specials = new HashSet<ulong>(
        new[] { "(listfile)", "(attributes)", "(signature)" }.Select(MpqHash.GetHashedFileName));

    private readonly string _path;
    private readonly OpenArchive _old;
    private readonly OpenArchive _new;
    private readonly IReadOnlyList<MpqHash> _oldTable;
    private readonly IReadOnlyList<MpqHash> _newTable;
    private readonly HashSet<ulong> _removed;
    private readonly Dictionary<ulong, (string Name, byte[] Bytes)> _written = [];

    private ArchiveCheck(string path, OpenArchive old, OpenArchive saved, ArchiveChanges changes)
    {
        _path = path;
        _old = old;
        _new = saved;
        _oldTable = old.Mpq.GetHashTable();
        _newTable = saved.Mpq.GetHashTable();
        _removed = [.. changes.Removed.Select(MissingFiles.HashOf).OfType<ulong>()];
        foreach (var file in changes.Written)
        {
            _written[MpqHash.GetHashedFileName(file.Name)] = file;
        }
    }

    /// <summary>Opens the new archive and checks it.</summary>
    /// <param name="path">The map's path, for the message.</param>
    /// <param name="old">The archive it was made from.</param>
    /// <param name="pre">The bytes before that one's MPQ header.</param>
    /// <param name="changes">What the save changes.</param>
    /// <param name="saving">The path of the new archive.</param>
    /// <exception cref="MapArchiveException">It is not as it should be. The message has the first difference.</exception>
    public static void Run(string path, OpenArchive old, byte[] pre, ArchiveChanges changes, string saving)
    {
        using var stream = OpenArchive.OpenRead(saving, FileShare.Read);
        using var saved = new OpenArchive(stream);
        saved.Mpq.AddFileNames(changes.Written.Select(file => file.Name));
        foreach (var name in Enumerable.Range(0, old.Mpq.Count).Select(index => old.Mpq[index].FileName).OfType<string>())
        {
            saved.Mpq.AddFileName(name);
        }

        var check = new ArchiveCheck(path, old, saved, changes);
        if (!saved.ReadPreArchive().AsSpan().SequenceEqual(pre))
        {
            throw check.Failed(Texts.Get("archive.checkBefore"));
        }

        check.CountIs(check.CheckKept() + check.CheckWritten());
    }

    // Checks each file of the old archive that the save leaves as it is, slot by slot in the hash table, as the file holds it: so
    // those with no known name count too. Gives how many of the old archive's files the new one has to have, with the replaced ones.
    private int CheckKept()
    {
        var count = 0;
        var unread = _old.Unread();
        var hollow = _old.Hollow();
        for (var slot = 0; slot < _oldTable.Count; slot++)
        {
            // A hash entry that points at no block is no file; War3Net leaves it out.
            var hash = _oldTable[slot];
            if (IsNoFile(hash) || hash.BlockIndex >= _old.Mpq.Count || _removed.Contains(hash.Name) || unread.Contains(slot))
            {
                continue;
            }

            var isWritten = hash.Locale == MpqLocale.Neutral && _written.ContainsKey(hash.Name);
            if (hollow.Contains(slot) && !isWritten)
            {
                continue;
            }

            count++;
            if (!isWritten)
            {
                CheckKept(slot);
            }
        }

        return count;
    }

    private void CheckKept(int slot)
    {
        var hash = _oldTable[slot];
        var old = _old.Mpq[(int)hash.BlockIndex];
        var label = _old.LabelOf(slot);
        if (old.FileName == null && _newTable.Count != _oldTable.Count)
        {
            throw Failed(Texts.Get("archive.checkSlots", ("now", _newTable.Count), ("old", _oldTable.Count), ("file", label)));
        }

        var now = EntryAt(old.FileName is { } name ? _new.SlotOf(name, hash.Locale) : FindUnnamed(slot), label);
        if (OpenArchive.FlagsOf(old) != OpenArchive.FlagsOf(now))
        {
            throw Failed(Texts.Get("archive.checkFlags", ("file", label)));
        }

        if (!IsSame(old, now))
        {
            throw Failed(Texts.Get("archive.checkNotSame", ("file", label)));
        }
    }

    // Checks the files that the save writes, and gives how many of them the old archive did not have.
    private int CheckWritten()
    {
        var added = 0;
        foreach (var (name, bytes) in _written.Values)
        {
            if (_old.FlagsOf(name) == null)
            {
                added++;
            }

            var now = EntryAt(_new.SlotOf(name, MpqLocale.Neutral), name);
            if (_new.Decompressed(now, bytes.Length) is not { } after || !after.AsSpan().SequenceEqual(bytes))
            {
                throw Failed(Texts.Get("archive.checkBytes", ("file", name)));
            }
        }

        return added;
    }

    private void CountIs(int expected)
    {
        var count = _newTable.Count(hash => !IsNoFile(hash));
        if (count != expected)
        {
            throw Failed(Texts.Get("archive.checkCount", ("count", count), ("expected", expected)));
        }
    }

    private static bool IsNoFile(MpqHash hash) => hash.IsEmpty || hash.IsDeleted || Specials.Contains(hash.Name);

    // The file at a slot of the new archive; none is at one below 0.
    private MpqEntry EntryAt(int slot, string label) => slot < 0
        ? throw Failed(Texts.Get("archive.checkNotFound", ("file", label)))
        : _new.Mpq[(int)_newTable[slot].BlockIndex];

    // Whether a file is the same as it was: as it is stored, but unpacked for one encrypted by its position, which moves.
    private bool IsSame(MpqEntry old, MpqEntry now)
    {
        if (!old.Flags.HasFlag(MpqFileFlags.Encrypted | MpqFileFlags.BlockOffsetAdjustedKey))
        {
            return _old.HasSameStored(old, _new, now);
        }

        // One War3Net cannot decrypt (its key unknown) on both sides was kept where it was: compare it as stored.
        return (_old.Decompressed(old), _new.Decompressed(now)) switch
        {
            (null, null) => _old.HasSameStored(old, _new, now),
            ({ } before, { } after) => before.AsSpan().SequenceEqual(after),
            _ => false,
        };
    }

    // The slot the game finds a file with no known name in, in the new archive, where the old one had it at slot; -1 when it might
    // not be found. Its home slot (where its name hashes to) is not known, but the game found it in the old table, so the home
    // is in the run of non-empty slots that ends at its old slot. From the start of that run the new table must lead
    // over non-empty slots to the same name and locale, at its old slot or after it, with no entry of that name and
    // locale before it: then the game finds it from whichever slot of the run its home is. The new archive has no other one of them.
    private int FindUnnamed(int slot)
    {
        var size = _oldTable.Count;
        var back = 0;
        while (back < size - 1 && !_oldTable[(slot - back - 1 + size) % size].IsEmpty)
        {
            back++;
        }

        var old = _oldTable[slot];
        var start = (slot - back + size) % size;
        for (var step = 0; step < size; step++)
        {
            var i = (start + step) % size;
            var hash = _newTable[i];
            if (hash.IsEmpty)
            {
                break;
            }

            if (hash.Name == old.Name && hash.Locale == old.Locale && hash.BlockIndex < (uint)_new.Mpq.Count)
            {
                return step >= back ? i : -1;
            }
        }

        return -1;
    }

    private MapArchiveException Failed(string reason) =>
        MapArchiveException.NotSaved(_path, Texts.Get("archive.checkFailed", ("reason", reason)));
}
