using System.Text;
using War3Net.IO.Mpq;

namespace MoonwellEditor.Files;

/// <summary>An archive that is open for reading, whose files War3Net knows the names of as far as anybody can tell them.</summary>
internal sealed class OpenArchive : IDisposable
{
    // The MPQ header's id, "MPQ\x1A", and its size; the header starts at a multiple of 512 bytes.
    private static readonly byte[] HeaderId = [(byte)'M', (byte)'P', (byte)'Q', 0x1A];
    private const int HeaderSize = 32;
    private const int HeaderAlign = 512;

    // The size of a file's blocks is this, doubled as often as the header says.
    internal const int SmallestBlock = 512;

    // Bounds decompression so a crafted archive cannot exhaust memory. A campaign's archive has whole maps in it, with all their files.
    internal const int MostFileBytes = 256 * 1024 * 1024;
    internal const int MostMapBytes = 1024 * 1024 * 1024;
    internal const int MostListBytes = 32 * 1024 * 1024;

    private readonly Stream _stream;

    /// <summary>Opens the archive in a stream from <see cref="OpenRead"/>, which stays the caller's to close.</summary>
    /// <exception cref="Exception">War3Net cannot read it.</exception>
    public OpenArchive(Stream stream)
    {
        _stream = stream;
        Mpq = MpqArchive.Open(stream);
        AddNames();
    }

    /// <summary>The archive as War3Net has it.</summary>
    public MpqArchive Mpq { get; }

    /// <summary>
    /// Opens an archive's file. War3Net memory-maps an archive it is given as a FileStream, and a view it leaves behind (after a
    /// failed open, or a file it cannot read) keeps the map from other programs. Through a BufferedStream it reads the file plainly.
    /// </summary>
    public static BufferedStream OpenRead(string path, FileShare share) =>
        new(new FileStream(path, FileMode.Open, FileAccess.Read, share), 64 * 1024);

    /// <summary>
    /// A file's bytes, decompressed, or null when the archive has no file of that name. Of several under different locales it is the
    /// neutral one's, which is for everybody, and of several of those the one that the game reads (<see cref="Unread"/>). For an archive
    /// that is open for this one file, and so has no names.
    /// </summary>
    /// <param name="archive">The archive.</param>
    /// <param name="stored">The stream that it was opened in.</param>
    /// <param name="name">The file's name.</param>
    /// <param name="limit">The most bytes to decompress before failing; null for what a file of that name can have.</param>
    /// <exception cref="InvalidDataException">War3Net cannot read the file; the message names it.</exception>
    public static byte[]? ReadFile(MpqArchive archive, Stream stored, string name, int? limit = null)
    {
        if (!MissingFiles.CanArchiveHold(name))
        {
            return null;
        }

        try
        {
            archive.MoveMisplacedFiles([name]);
            var entry = archive.GetMpqEntries(name, MpqLocale.Neutral, orderByBlockIndex: false).LastOrDefault()
                ?? archive.GetMpqEntries(name).FirstOrDefault();
            if (entry == null)
            {
                return null;
            }

            var most = limit ?? MostOf(name);
            if (entry.FileSize > most)
            {
                throw new InvalidDataException(Texts.Get("archive.tooLarge", ("most", most / (1024 * 1024))));
            }

            using var stream = OpenFile(archive, stored, entry);
            return stream.CanRead ? BytesOf(stream) : throw new InvalidDataException(Texts.Get("archive.cannotDecompress"));
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            throw new InvalidDataException(Texts.Get("archive.cannotReadFile", ("name", name), ("error", e.Message)), e);
        }
    }

    /// <inheritdoc cref="ReadFile(MpqArchive, Stream, string, int?)"/>
    public byte[]? ReadFile(string name, int? limit = null) => ReadFile(Mpq, _stream, name, limit);

    /// <summary>The most bytes that a file of this name is read with.</summary>
    internal static int MostOf(string name) => CampaignStore.IsMapName(name) ? MostMapBytes : MostFileBytes;

    /// <summary>An entry's bytes, decompressed; null when War3Net cannot read them, or they are more than <paramref name="limit"/>.</summary>
    public byte[]? Decompressed(MpqEntry entry, int limit = MostFileBytes)
    {
        try
        {
            if (entry.FileSize > limit)
            {
                return null;
            }

            using var stream = OpenFile(Mpq, _stream, entry);
            return stream.CanRead ? BytesOf(stream) : null;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return null;
        }
    }

    /// <summary>Whether an entry has these bytes, decompressed. It is read piece by piece: there can be hundreds of MB of them.</summary>
    public bool Holds(MpqEntry entry, ReadOnlySpan<byte> bytes)
    {
        if (entry.FileSize != bytes.Length)
        {
            return false;
        }

        try
        {
            using var stream = OpenFile(Mpq, _stream, entry);
            var piece = new byte[Math.Min(bytes.Length, 1 << 20)];
            while (stream.CanRead && bytes.Length > 0)
            {
                var read = stream.ReadAtLeast(piece, Math.Min(piece.Length, bytes.Length), throwOnEndOfStream: false);
                if (read == 0 || !bytes.StartsWith(piece.AsSpan(0, read)))
                {
                    return false;
                }

                bytes = bytes[read..];
            }

            return bytes.Length == 0;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return false;
        }
    }

    /// <summary>Whether an entry's stored bytes, its blocks as the file holds them, are the same as another's in another archive.</summary>
    public bool HasSameStored(MpqEntry entry, OpenArchive other, MpqEntry otherEntry)
    {
        if (entry.CompressedSize != otherEntry.CompressedSize)
        {
            return false;
        }

        // A piece at a time.
        var piece = new byte[64 * 1024];
        var otherPiece = new byte[piece.Length];
        long left = entry.CompressedSize;
        long done = 0;
        while (left > 0)
        {
            var size = (int)Math.Min(left, piece.Length);
            ReadStored(entry, done, piece.AsSpan(0, size));
            other.ReadStored(otherEntry, done, otherPiece.AsSpan(0, size));
            if (!piece.AsSpan(0, size).SequenceEqual(otherPiece.AsSpan(0, size)))
            {
                return false;
            }

            done += size;
            left -= size;
        }

        return true;
    }

    /// <summary>
    /// The flags of a file's entry (the neutral locale's, as a new file is written), or null when the archive has no such file.
    /// </summary>
    public MpqFileFlags? FlagsOf(string name)
    {
        var slot = MissingFiles.CanArchiveHold(name) ? SlotOf(name, MpqLocale.Neutral) : -1;
        return slot < 0 ? null : FlagsOf(Mpq[(int)Mpq.GetHashTable()[slot].BlockIndex]);
    }

    /// <summary>
    /// The slot of the hash table whose file the game reads by a name: of several of one locale it is the last, from the slot that the
    /// name hashes to forward to the first empty one (the game 3.0.1, 2026-12-29). -1 when there is none.
    /// </summary>
    public int SlotOf(string name, MpqLocale locale)
    {
        var first = Mpq.FindHashIndex(name, locale);
        return first < 0 ? first : LastOf(Mpq.GetHashTable(), first);
    }

    /// <summary>
    /// The slots whose files nothing reads, as another one of the same name and locale comes after them. Protected maps have such files,
    /// which are not what the game shows.
    /// </summary>
    public IReadOnlySet<int> Unread()
    {
        var table = Mpq.GetHashTable();
        var unread = new HashSet<int>();
        var several = Enumerable.Range(0, table.Count).Where(slot => table[slot].BlockIndex < Mpq.Count)
            .GroupBy(slot => (table[slot].Name, table[slot].Locale)).Where(same => same.Count() > 1);
        foreach (var slot in several.SelectMany(same => same))
        {
            // Where the name is not known, neither is the slot it hashes to. In a table with no empty slot each could be the last.
            var name = Mpq[(int)table[slot].BlockIndex].FileName;
            var read = name != null ? SlotOf(name, table[slot].Locale) : LastOf(table, slot);
            if (read != slot && (name != null || LastOf(table, read) == read))
            {
                unread.Add(slot);
            }
        }

        return unread;
    }

    /// <summary>
    /// The slots whose files do not lie within the archive, as protected maps list some: there is nothing of what is in them, for the
    /// game neither.
    /// </summary>
    public IReadOnlySet<int> Hollow()
    {
        var table = Mpq.GetHashTable();
        return Enumerable.Range(0, table.Count)
            .Where(slot => table[slot].BlockIndex < Mpq.Count && Mpq[(int)table[slot].BlockIndex] is var entry
                && entry.Flags.HasFlag(MpqFileFlags.Exists) && (long)entry.FilePosition + entry.CompressedSize > _stream.Length)
            .ToHashSet();
    }

    /// <summary>What a message calls the file at a slot.</summary>
    public string LabelOf(int slot)
    {
        var hash = Mpq.GetHashTable()[slot];
        return Mpq[(int)hash.BlockIndex].FileName ?? Texts.Get("archive.unnamed", ("hash", hash.Name.ToString("X16")));
    }

    /// <summary>An entry's flags, without the bits that mean nothing.</summary>
    public static MpqFileFlags FlagsOf(MpqEntry entry) => entry.Flags & ~MpqFileFlags.Garbage;

    /// <summary>The bytes before the MPQ header, found the way War3Net finds it: the first multiple of 512 that holds its id.</summary>
    /// <exception cref="InvalidDataException">There is no header.</exception>
    public byte[] ReadPreArchive()
    {
        var id = new byte[HeaderId.Length];
        for (long offset = 0; offset + HeaderSize <= _stream.Length; offset += HeaderAlign)
        {
            _stream.Position = offset;
            _stream.ReadExactly(id);
            if (id.AsSpan().SequenceEqual(HeaderId))
            {
                var bytes = new byte[offset];
                _stream.Position = 0;
                _stream.ReadExactly(bytes);
                return bytes;
            }
        }

        throw new InvalidDataException(Texts.Get("archive.noHeader"));
    }

    /// <inheritdoc/>
    public void Dispose() => Mpq.Dispose();

    // The last slot with the name and locale of the one given, from that forward to the first empty one.
    private int LastOf(IReadOnlyList<MpqHash> table, int first)
    {
        var last = first;
        for (var step = 1; step < table.Count; step++)
        {
            var slot = (first + step) % table.Count;
            var hash = table[slot];
            if (hash.IsEmpty)
            {
                break;
            }

            if (hash.Name == table[first].Name && hash.Locale == table[first].Locale && hash.BlockIndex < Mpq.Count)
            {
                last = slot;
            }
        }

        return last;
    }

    // A tool can put checksums of a file's blocks behind them, as one block more. War3Net looks at that one as if it were the file's,
    // and finds nearly all such files damaged. So it is given the file without a word of it, and never comes to where it is.
    private static MpqStream OpenFile(MpqArchive archive, Stream stored, MpqEntry entry)
    {
        const MpqFileFlags checksums = MpqFileFlags.CompressedMulti | MpqFileFlags.FileHasMetadata;
        if ((entry.Flags & (checksums | MpqFileFlags.CompressedPK | MpqFileFlags.SingleUnit)) != checksums
            || (long)entry.FilePosition + entry.CompressedSize > stored.Length)
        {
            return archive.OpenFile(entry);
        }

        var bytes = new byte[entry.CompressedSize];
        stored.Position = entry.FilePosition;
        stored.ReadExactly(bytes);
        return MpqStreamFactory.FromStream(
            new MemoryStream(bytes),
            entry.FileName,
            entry.FileSize,
            SmallestBlock << archive.Header.BlockSize,
            entry.IsEncrypted,
            entry.Flags.HasFlag(MpqFileFlags.BlockOffsetAdjustedKey) ? entry.FileOffset : null);
    }

    // At its own size from the start: a campaign's maps can have hundreds of MB, which a stream that grows takes three times.
    private static byte[] BytesOf(Stream stream)
    {
        var bytes = new byte[stream.Length];
        var read = stream.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false);
        return read == bytes.Length ? bytes : bytes[..read];
    }

    private void ReadStored(MpqEntry entry, long from, Span<byte> to)
    {
        _stream.Position = entry.FilePosition + from;
        _stream.ReadExactly(to);
    }

    // Tells War3Net the names of the files: those that the archive's (listfile) has, the ones every map can have, and the map's list of
    // imports. War3Net can read the (listfile) itself, but opens no archive then in which that is damaged or has a name with no hash.
    // World Editor writes some names in it with forward slashes, and a name's hash is that with backslashes. It writes a file whose name is
    // not ASCII under another hash than the one that it looks for, so it does not find that again. Such a file is put right as the archive
    // is read, and with the next save.
    private void AddNames()
    {
        using var list = new StreamReader(new MemoryStream(TryRead("(listfile)", MostListBytes) ?? []), Encoding.UTF8);
        var listed = list.ReadToEnd().Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries).Where(MissingFiles.CanArchiveHold).ToList();
        List<string> imported =
        [
            .. ImportList.Paths(TryRead(ImportList.FileName, MostListBytes))
                .Concat(ImportList.Paths(TryRead(CampaignStore.ImportList, MostListBytes), CampaignStore.Imports))
                .Where(MissingFiles.CanArchiveHold),
        ];
        Mpq.MoveMisplacedFiles(listed.Concat(imported));
        Mpq.AddFileNames(listed);
        Mpq.AddFileNames(MapArchive.KnownNames);
        Mpq.AddFileNames(imported);
        Mpq.AddFileNames(listed.SelectMany(line => line.Split(';')).Where(name => name.Contains('/')).Select(name => name.Replace('/', '\\')));
    }

    private byte[]? TryRead(string name, int limit = MostFileBytes)
    {
        try
        {
            return ReadFile(name, limit);
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }
}
