using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using Microsoft.Win32.SafeHandles;
using Moonwell.GameData;

namespace MoonwellEditor.Files.Game;

/// <summary>
/// Unpacks files of an install's storage, or only what is asked for of them: they are packed in pieces of 256 KB, each by itself.
/// Moonwell's reader knows where they are, but unpacks a file whole, and has room for it made three times over. A map in
/// Definitive Edition has a thousand megabytes of textures, of which the images that show first are a fifth. Where a file is not
/// as this knows them, Moonwell reads it.
/// </summary>
/// <param name="storage">The storage, open for as long as this is used.</param>
internal sealed class PackedFiles(CascStorage storage) : IDisposable
{
    // What each file in an archive has before it: its key, how long it is, and sums.
    private const int Before = 30;

    // The header of a packed file, and what that says of each piece: how long it is packed and unpacked, and a sum.
    private const int Header = 12;
    private const int PieceEntry = 24;

    private readonly ConcurrentDictionary<int, Lazy<SafeFileHandle>> _archives = new();
    private int _left;

    /// <summary>How many times a file was left to Moonwell's reader.</summary>
    public int Left => _left;

    /// <summary>A file by the path the storage has it at; null for none.</summary>
    public byte[]? Read(string path)
    {
        try
        {
            if (Open(path) is { } file)
            {
                return Unpacked(file, [], 0, file.Length);
            }
        }
        catch (Exception exception) when (IsUnknown(exception))
        {
            // Moonwell reads it, or says what is wrong with it.
        }

        return Leave(path);
    }

    /// <summary>A file as <see cref="ShortDds.Of"/> makes it; null for none.</summary>
    public byte[]? ReadShort(string path, int side)
    {
        try
        {
            if (Open(path) is { } file)
            {
                var header = file.Length < ShortDds.Header ? [] : Unpacked(file, [], 0, ShortDds.Header);
                return ShortDds.Kept(header, file.Length, side) is var (from, end)
                    ? Unpacked(file, header, from, end)
                    : Unpacked(file, [], 0, file.Length);
            }
        }
        catch (Exception exception) when (IsUnknown(exception))
        {
            // As above.
        }

        return Leave(path) is { } whole ? ShortDds.Of(whole, side) : null;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        foreach (var archive in _archives.Values.Where(archive => archive.IsValueCreated))
        {
            archive.Value.Dispose();
        }

        _archives.Clear();
    }

    private byte[]? Leave(string path)
    {
        Interlocked.Increment(ref _left);
        return storage.Read(path);
    }

    private static bool IsUnknown(Exception exception) =>
        exception is MissingFieldException or InvalidDataException or IOException or ArgumentException;

    // Where a file is and what pieces it has; null for one that the storage does not have, or that is not in pieces.
    private Packed? Open(string path)
    {
        if (!Contents(storage).TryGetValue(path, out var content)
            || !Keys(storage).TryGetValue(content, out var key)
            || !Places(storage).TryGetValue((BinaryPrimitives.ReadUInt64BigEndian(key), key[8]), out var place))
        {
            return null;
        }

        var archive = _archives.GetOrAdd(place.Archive, number => new Lazy<SafeFileHandle>(() => File.OpenHandle(
            Path.Combine(storage.Folder, "Data", "data", $"data.{number:D3}"),
            FileMode.Open,
            FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete,
            FileOptions.RandomAccess))).Value;
        var start = place.Offset + Before;
        Span<byte> header = stackalloc byte[Header];
        Fill(archive, header, start);
        var length = BinaryPrimitives.ReadInt32BigEndian(header[4..]);
        if (!header[..4].SequenceEqual("BLTE"u8) || length == 0)
        {
            return null;
        }

        var count = (header[9] << 16) | (header[10] << 8) | header[11];
        if (Header + (count * (long)PieceEntry) > Math.Min(length, place.Size - Before))
        {
            throw new InvalidDataException("A packed file's header is too short.");
        }

        var table = new byte[count * PieceEntry];
        Fill(archive, table, start + Header);
        var pieces = new Piece[count];
        var (at, to) = (start + length, 0);
        for (var i = 0; i < count; i++)
        {
            var entry = table.AsSpan(i * PieceEntry);
            pieces[i] = new Piece(at, BinaryPrimitives.ReadInt32BigEndian(entry), to, BinaryPrimitives.ReadInt32BigEndian(entry[4..]));
            at += pieces[i].Packed;
            to = checked(to + pieces[i].Unpacked);
        }

        return new Packed(archive, pieces, to);
    }

    // What of a file is between two places in it, after what is to come before that.
    private static byte[] Unpacked(Packed file, byte[] before, long from, long end)
    {
        var made = GC.AllocateUninitializedArray<byte>(before.Length + (int)(end - from));
        before.CopyTo(made, 0);
        foreach (var piece in file.Pieces)
        {
            var (first, last) = (Math.Max(from, piece.To), Math.Min(end, piece.To + piece.Unpacked));
            if (first < last)
            {
                Unpack(file.Archive, piece, (int)(first - piece.To), made.AsSpan(before.Length + (int)(first - from), (int)(last - first)));
            }
        }

        return made;
    }

    // What of a piece follows its first `skipped` bytes, as much as there is room for.
    private static void Unpack(SafeFileHandle archive, Piece piece, int skipped, Span<byte> into)
    {
        var packed = ArrayPool<byte>.Shared.Rent(piece.Packed);
        try
        {
            Fill(archive, packed.AsSpan(0, piece.Packed), piece.At);
            switch ((char)packed[0])
            {
                case 'N':
                    packed.AsSpan(1 + skipped, into.Length).CopyTo(into);
                    break;
                case 'Z':
                    using (var stream = new ZLibStream(new MemoryStream(packed, 1, piece.Packed - 1), CompressionMode.Decompress))
                    {
                        Skip(stream, skipped);
                        stream.ReadExactly(into);
                    }

                    break;
                default:
                    throw new InvalidDataException("A piece of a file is packed in an unknown way.");
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(packed);
        }
    }

    private static void Skip(Stream stream, int count)
    {
        if (count == 0)
        {
            return;
        }

        var skipped = ArrayPool<byte>.Shared.Rent(count);
        try
        {
            stream.ReadExactly(skipped, 0, count);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(skipped);
        }
    }

    private static void Fill(SafeFileHandle archive, Span<byte> into, long at)
    {
        for (var read = 0; into.Length > 0; at += read, into = into[read..])
        {
            read = RandomAccess.Read(archive, into, at);
            if (read == 0)
            {
                throw new EndOfStreamException();
            }
        }
    }

    // What Moonwell's reader keeps to itself: each path's content, that content's key, and where that is. Its next version may tell.
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_root")]
    private static extern ref Dictionary<string, UInt128> Contents(CascStorage storage);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_encodingKeys")]
    private static extern ref Dictionary<UInt128, byte[]> Keys(CascStorage storage);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_index")]
    private static extern ref Dictionary<(ulong, byte), (int Archive, long Offset, int Size)> Places(CascStorage storage);

    private readonly record struct Piece(long At, int Packed, int To, int Unpacked);

    private readonly record struct Packed(SafeFileHandle Archive, Piece[] Pieces, long Length);
}
