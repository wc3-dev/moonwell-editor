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

    private readonly Stream _stream;

    /// <summary>Opens the archive in a stream from <see cref="OpenRead"/>, which stays the caller's to close.</summary>
    /// <exception cref="Exception">War3Net cannot read it.</exception>
    public OpenArchive(Stream stream)
    {
        _stream = stream;
        Mpq = MpqArchive.Open(stream, loadListFile: true);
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
    /// neutral one's, which is for everybody. For an archive that is open for this one file, and so has no names.
    /// </summary>
    /// <exception cref="InvalidDataException">War3Net cannot read the file; the message names it.</exception>
    public static byte[]? ReadFile(MpqArchive archive, string name)
    {
        if (!MissingFiles.CanArchiveHold(name))
        {
            return null;
        }

        try
        {
            if (!archive.TryOpenFile(name, MpqLocale.Neutral, out var stream) && !archive.TryOpenFile(name, out stream))
            {
                return null;
            }

            using (stream)
            {
                return stream.CanRead ? BytesOf(stream) : throw new InvalidDataException(Texts.Get("archive.cannotDecompress"));
            }
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            throw new InvalidDataException(Texts.Get("archive.cannotReadFile", ("name", name), ("error", e.Message)), e);
        }
    }

    /// <inheritdoc cref="ReadFile(MpqArchive, string)"/>
    public byte[]? ReadFile(string name) => ReadFile(Mpq, name);

    /// <summary>An entry's bytes, decompressed; null when War3Net cannot read them.</summary>
    public byte[]? Decompressed(MpqEntry entry)
    {
        try
        {
            using var stream = Mpq.OpenFile(entry);
            return stream.CanRead ? BytesOf(stream) : null;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return null;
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
        var hashed = MissingFiles.HashOf(name);
        foreach (var hash in Mpq.EnumerateHashes())
        {
            if (hash.Name == hashed && hash.Locale == MpqLocale.Neutral && hash.BlockIndex < Mpq.Count)
            {
                return FlagsOf(Mpq[(int)hash.BlockIndex]);
            }
        }

        return null;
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

    private static byte[] BytesOf(Stream stream)
    {
        var memory = new MemoryStream();
        stream.CopyTo(memory);
        return memory.ToArray();
    }

    private void ReadStored(MpqEntry entry, long from, Span<byte> to)
    {
        _stream.Position = entry.FilePosition + from;
        _stream.ReadExactly(to);
    }

    // Tells War3Net the names of files it may not know: the ones every map can have, the map's list of imports, and those that the
    // archive's (listfile) has with forward slashes, as World Editor writes some. A name's hash is that with backslashes.
    private void AddNames()
    {
        Mpq.AddFileNames(MapArchive.KnownNames);
        Mpq.AddFileNames(ImportList.Paths(TryRead(ImportList.FileName)).Where(MissingFiles.CanArchiveHold));
        Mpq.AddFileNames(
            Encoding.UTF8.GetString(TryRead("(listfile)") ?? [])
                .Split(['\r', '\n', ';'], StringSplitOptions.RemoveEmptyEntries)
                .Where(name => name.Contains('/') && MissingFiles.CanArchiveHold(name))
                .Select(name => name.Replace('/', '\\')));
    }

    private byte[]? TryRead(string name)
    {
        try
        {
            return ReadFile(name);
        }
        catch (InvalidDataException)
        {
            return null;
        }
    }
}
