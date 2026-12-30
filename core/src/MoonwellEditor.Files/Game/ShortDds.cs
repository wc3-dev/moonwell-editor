using System.Buffers.Binary;

namespace MoonwellEditor.Files.Game;

/// <summary>
/// A DDS texture without its largest images, which the page shows until the whole of it is there. They are nearly all of a file:
/// a texture of 2048 by 2048 has 5.6 MB, of which the images up to 512 by 512 take a sixteenth.
/// </summary>
internal static class ShortDds
{
    /// <summary>How long a DDS's header is.</summary>
    public const int Header = 128;

    // The side of a block.
    private const int Block = 4;

    // As many as the largest texture there can be has.
    private const int MostImages = 16;

    /// <summary>
    /// The file's header as it is, by which the page knows what is left out, and after it the images that are no longer than
    /// <paramref name="side"/> either way. A graphics card takes such a texture only when the sides of its largest image are whole
    /// blocks of 4, so more images are kept until that is so. The whole file when it has no larger ones, and when it is no DDS of
    /// blocks that the page reads.
    /// </summary>
    public static byte[] Of(byte[] file, int side) =>
        Kept(file.AsSpan(0, Math.Min(Header, file.Length)), file.Length, side) is var (from, end)
            ? [.. file.AsSpan(0, Header), .. file.AsSpan((int)from, (int)(end - from))]
            : file;

    /// <summary>Where in a file the images begin and end that are kept of it besides its header; null when all of it is.</summary>
    /// <param name="header">The file's header, or as much as there is.</param>
    /// <param name="length">How long the file is.</param>
    /// <param name="side">The longest side of the images that are kept.</param>
    public static (long From, long End)? Kept(ReadOnlySpan<byte> header, long length, int side)
    {
        if (header.Length < Header || !header[..4].SequenceEqual("DDS "u8) || BytesOfBlock(header[84..88]) is not { } block)
        {
            return null;
        }

        var (height, width) = (At(header, 12), At(header, 16));
        var isMipmapped = (At(header, 8) & 0x20000) != 0;
        var images = isMipmapped ? At(header, 28) : 1;
        if (width <= 0 || height <= 0 || images is <= 1 or > MostImages)
        {
            return null;
        }

        long from = Header, end = Header;
        for (var level = 0; level < images; level++)
        {
            var (across, down) = (Math.Max(width >> level, 1), Math.Max(height >> level, 1));
            end += (across + 3L) / 4 * ((down + 3L) / 4) * block;
            if (Math.Max(across, down) <= side)
            {
                continue;
            }

            // The next image can be the first one only when its sides are whole blocks.
            if (Math.Max(width >> (level + 1), 1) % Block == 0 && Math.Max(height >> (level + 1), 1) % Block == 0)
            {
                from = end;
            }
        }

        return from > Header && from < end && end <= length ? (from, end) : null;

        static int At(ReadOnlySpan<byte> header, int place) => BinaryPrimitives.ReadInt32LittleEndian(header[place..]);
    }

    private static int? BytesOfBlock(ReadOnlySpan<byte> kind)
    {
        if (kind.SequenceEqual("DXT1"u8))
        {
            return 8;
        }

        return kind.SequenceEqual("DXT3"u8) || kind.SequenceEqual("DXT5"u8) || kind.SequenceEqual("ATI2"u8) ? 16 : null;
    }
}
