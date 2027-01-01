using System.Buffers.Binary;
using System.IO.Compression;
using JpegLibrary;
using Pfim;
using War3Net.Drawing.Blp;

namespace MoonwellEditor.Files.Game;

/// <summary>An image as rows of RGBA bytes, top row first.</summary>
public sealed record Rgba(int Width, int Height, byte[] Pixels);

/// <summary>
/// Turns the game's textures into images: BLP (through War3Net's reader) and DDS (through Pfim's), the two kinds its
/// icons are stored as, and TGA, as pathing maps are; and writes them as PNG for the page.
/// </summary>
public static class Textures
{
    /// <summary>
    /// The most pixels of a picture that is decoded: twice as many as the largest of the game has (4096 by 2048, seen in 3.0.1). Those of
    /// the maps that were looked at have no more than 2048 by 1024. A JPEG of many more can be a small file.
    /// </summary>
    internal const int MostPixels = 4096 * 4096;

    // The most pixels in one run of a TGA.
    private const int LongestRun = 128;

    // How long a BLP's header is.
    private const int BlpHeader = 160;

    /// <summary>
    /// The texture's largest image; null when it is of no kind the editor reads, damaged, or too large (<see cref="MostPixels"/>).
    /// </summary>
    public static Rgba? Decode(byte[] bytes) =>
        SizeOf(bytes) == null ? null
        : IsBlp(bytes) ? OfBlp(bytes)
        : IsDds(bytes) ? OfDds(bytes)
        : OfTga(bytes);

    /// <summary>How large the image is that <see cref="Decode"/> gives, by the file's header; null when it does not even try.</summary>
    internal static (int Width, int Height)? SizeOf(byte[] bytes)
    {
        // A TGA has no mark: its third byte is its image type, 2 or 10 for colour, 3 or 11 for grey (the pathing maps).
        var (width, height) = IsBlp(bytes) ? SizeOfBlp(bytes)
            : IsDds(bytes) ? SizeOfDds(bytes)
            : bytes.Length >= 18 && bytes[1] == 0 && bytes[2] is 2 or 3 or 10 or 11 ? SizeOfTga(bytes)
            : default;
        return width > 0 && height > 0 && width <= MostPixels / height ? ((int)width, (int)height) : null;
    }

    private static bool IsBlp(byte[] bytes) => bytes.Length >= BlpHeader && bytes[0] == 'B' && bytes[1] == 'L' && bytes[2] == 'P';

    private static bool IsDds(byte[] bytes) =>
        bytes.Length >= 128 && bytes[0] == 'D' && bytes[1] == 'D' && bytes[2] == 'S' && bytes[3] == ' ';

    // The size that a file's header has, if the file is long enough for it. A damaged one would take much memory and time. A JPEG
    // apart, no picture has less than half a byte for each pixel.
    private static (long Width, long Height) Held(byte[] bytes, uint width, uint height) =>
        height > 0 && width <= bytes.Length * 2L / height ? (width, height) : default;

    private static bool IsJpeg(byte[] blp) => BitConverter.ToUInt32(blp, 4) == 0;

    private static (long Width, long Height) SizeOfBlp(byte[] bytes)
    {
        // The header has where 16 images are and then how long each is, and for JPEGs how long the part is that they share. War3Net
        // makes room for as much as it says.
        uint At(int place) => BitConverter.ToUInt32(bytes, place);
        var lengths = bytes[3] == '2' ? 84 : 92;
        return At(lengths) > bytes.Length ? default
            : !IsJpeg(bytes) ? Held(bytes, At(12), At(16))
            : At(lengths + 64) > bytes.Length ? default
            : SizeOfJpeg([.. Part(BlpHeader, At(lengths + 64)), .. Part(At(lengths - 64), At(lengths))]);

        ReadOnlySpan<byte> Part(uint from, uint length) =>
            from < bytes.Length ? bytes.AsSpan((int)from, (int)Math.Min(length, bytes.Length - from)) : [];
    }

    // A JPEG is as large as its own header says, whatever the BLP's does. Each has four channels.
    private static (long Width, long Height) SizeOfJpeg(byte[] jpeg)
    {
        try
        {
            var decoder = new JpegDecoder();
            decoder.SetInput(jpeg);
            decoder.Identify();
            return decoder.NumberOfComponents == 4 ? (decoder.Width, decoder.Height) : default;
        }
        catch (Exception)
        {
            // It throws whatever a damaged file makes it throw.
            return default;
        }
    }

    // Pfim makes room for all the smaller images that the header counts. Not even the largest picture has more than 32.
    private static (long Width, long Height) SizeOfDds(byte[] bytes) =>
        BitConverter.ToUInt32(bytes, 28) > 32 ? default : Held(bytes, BitConverter.ToUInt32(bytes, 16), BitConverter.ToUInt32(bytes, 12));

    // No more memory is taken than the file can fill, whatever its header says.
    private static (long Width, long Height) SizeOfTga(byte[] bytes)
    {
        var (width, height) = ((long)BitConverter.ToUInt16(bytes, 12), (long)BitConverter.ToUInt16(bytes, 14));
        var (size, stored) = (bytes[16] / 8, PixelsOfTga(bytes).Length);
        return bytes[16] is 8 or 24 or 32 && width * height <= (bytes[2] >= 10 ? stored / (1 + size) * (long)LongestRun : stored / size)
            ? (width, height)
            : default;
    }

    private static ReadOnlySpan<byte> PixelsOfTga(byte[] bytes) => bytes.AsSpan(Math.Min(18 + bytes[0], bytes.Length));

    private static Rgba? OfBlp(byte[] bytes)
    {
        try
        {
            using var stream = new MemoryStream(bytes);
            var pixels = new BlpFile(stream).GetPixels(0, out var width, out var height, bgra: false);
            if (width <= 0 || height <= 0 || pixels.Length != (long)width * height * 4)
            {
                return null;
            }

            // War3Net gives a JPEG as the file has it, whatever it is asked for: blue first. When the header says that there is no
            // alpha, a JPEG's fourth channel means nothing, as in World Editor's minimaps and many icons (seen in 267 pictures of
            // real maps, 2026-12-25).
            if (IsJpeg(bytes))
            {
                var hasAlpha = BitConverter.ToUInt32(bytes, 8) != 0;
                for (var at = 0; at < pixels.Length; at += 4)
                {
                    (pixels[at], pixels[at + 2]) = (pixels[at + 2], pixels[at]);
                    pixels[at + 3] = hasAlpha ? pixels[at + 3] : (byte)255;
                }
            }

            return new Rgba(width, height, pixels);
        }
        catch (Exception)
        {
            // War3Net and its JPEG reader throw whatever a damaged file makes them throw.
            return null;
        }
    }

    // Read with Pfim (mdlsvensson, 2026-10-28).
    private static Rgba? OfDds(byte[] bytes)
    {
        try
        {
            using var image = Dds.Create(bytes, new PfimConfig());
            if (image.Compressed)
            {
                image.Decompress();
            }

            var size = image.Format switch
            {
                ImageFormat.Rgba32 => 4,
                ImageFormat.Rgb24 => 3,
                ImageFormat.Rgb8 => 1,
                _ => 0,
            };
            return size == 0 || image.Width <= 0 || image.Height <= 0 || image.DataLen < image.Stride * image.Height
                ? null
                : Of(image.Data, image.Stride, size, image.Width, image.Height, bottomFirst: false);
        }
        catch (Exception)
        {
            // Pfim says a file is damaged with a plain Exception ("Not a valid header size"), so any is caught.
            return null;
        }
    }

    // One of 8, 24 or 32 bits a pixel. Not read with Pfim: that writes past the end of its memory when the height is 0, or when a
    // run goes on in the next row, as a file from before TGA 2.0 can have it. Nothing can catch what comes of that.
    private static Rgba? OfTga(byte[] bytes)
    {
        var (width, height) = ((int)BitConverter.ToUInt16(bytes, 12), (int)BitConverter.ToUInt16(bytes, 14));
        var (size, inRuns) = (bytes[16] / 8, bytes[2] >= 10);
        var data = PixelsOfTga(bytes);
        var pixels = inRuns ? Unpacked(data, size, width * height * size) : data.ToArray();
        return pixels == null ? null : Of(pixels, width * size, size, width, height, bottomFirst: (bytes[17] & 0x20) == 0);
    }

    // The pixels of a TGA's runs: a byte with the run's length, then one pixel for all of it, or each pixel. Null when they end
    // too soon.
    private static byte[]? Unpacked(ReadOnlySpan<byte> runs, int size, int length)
    {
        var pixels = new byte[length];
        for (int to = 0, at = 0; to < length;)
        {
            if (at == runs.Length)
            {
                return null;
            }

            var isOnePixel = runs[at] >= LongestRun;
            var run = pixels.AsSpan(to, Math.Min(((runs[at] % LongestRun) + 1) * size, length - to));
            var stored = isOnePixel ? size : run.Length;
            at++;
            if (runs.Length - at < stored)
            {
                return null;
            }

            for (var i = 0; i < run.Length; i += stored)
            {
                runs.Slice(at, stored).CopyTo(run[i..]);
            }

            at += stored;
            to += run.Length;
        }

        return pixels;
    }

    // An image of rows that are each stride bytes long, their pixels BGRA, BGR or grey.
    private static Rgba Of(byte[] data, int stride, int size, int width, int height, bool bottomFirst)
    {
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        {
            var row = (bottomFirst ? height - 1 - y : y) * stride;
            for (var x = 0; x < width; x++)
            {
                var (from, to) = (row + (x * size), ((y * width) + x) * 4);
                pixels[to] = data[from + (size == 1 ? 0 : 2)];
                pixels[to + 1] = data[from + (size == 1 ? 0 : 1)];
                pixels[to + 2] = data[from];
                pixels[to + 3] = size == 4 ? data[from + 3] : (byte)255;
            }
        }

        return new Rgba(width, height, pixels);
    }

    /// <summary>The image as a PNG file (8-bit RGBA, no filtering).</summary>
    public static byte[] Png(Rgba image)
    {
        using var output = new MemoryStream();
        output.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]);
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, image.Width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), image.Height);
        header[8] = 8; // bits per channel
        header[9] = 6; // RGBA
        Chunk(output, "IHDR", header);

        using var raw = new MemoryStream();
        using (var zlib = new ZLibStream(raw, CompressionLevel.Fastest, leaveOpen: true))
        {
            var row = image.Width * 4;
            for (var y = 0; y < image.Height; y++)
            {
                zlib.WriteByte(0); // no filter
                zlib.Write(image.Pixels, y * row, row);
            }
        }

        Chunk(output, "IDAT", raw.ToArray());
        Chunk(output, "IEND", []);
        return output.ToArray();
    }

    private static void Chunk(Stream output, string type, byte[] data)
    {
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
        output.Write(number);
        var typed = new byte[4 + data.Length];
        System.Text.Encoding.ASCII.GetBytes(type, typed);
        data.CopyTo(typed, 4);
        output.Write(typed);
        BinaryPrimitives.WriteUInt32BigEndian(number, Crc32(typed));
        output.Write(number);
    }

    private static readonly uint[] CrcTable = Enumerable.Range(0, 256).Select(n =>
    {
        var c = (uint)n;
        for (var k = 0; k < 8; k++)
        {
            c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
        }

        return c;
    }).ToArray();

    // PNG's CRC-32 of a chunk's type and data.
    private static uint Crc32(byte[] bytes)
    {
        var crc = 0xFFFFFFFF;
        foreach (var b in bytes)
        {
            crc = CrcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        }

        return crc ^ 0xFFFFFFFF;
    }
}
