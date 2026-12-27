using System.Buffers.Binary;

namespace MoonwellEditor.Files.Sounds;

/// <summary>What a sound's file says of itself, read from its headers alone.</summary>
/// <param name="Format">What it is.</param>
/// <param name="Milliseconds">How long it plays, as the game has it; 0 when the file does not say.</param>
public sealed record SoundFile(SoundFormat Format, int Milliseconds)
{
    // Kilobits a second, by an MPEG frame's number for them: of layer 3 in MPEG 1, and in MPEG 2 and 2.5.
    private static readonly int[] Rates1 = [0, 32, 40, 48, 56, 64, 80, 96, 112, 128, 160, 192, 224, 256, 320];
    private static readonly int[] Rates2 = [0, 8, 16, 24, 32, 40, 48, 56, 64, 80, 96, 112, 128, 144, 160];

    // Samples a second in MPEG 1; the other versions have a half and a quarter.
    private static readonly int[] Frequencies = [44100, 48000, 32000];

    /// <summary>What a sound's file can be called, as World Editor imports them.</summary>
    public static IReadOnlyList<string> Extensions { get; } = [".wav", ".mp3", ".ogg", ".flac"];

    /// <summary>A file that is no sound, or that is not there.</summary>
    public static SoundFile None { get; } = new(SoundFormat.Unknown, 0);

    /// <summary>Whether a path is called as a sound's file is.</summary>
    public static bool IsNamedSo(string path) => Extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    /// <summary>Reads a file.</summary>
    /// <param name="bytes">The file, whole; null for one that is not there.</param>
    public static SoundFile Read(byte[]? bytes)
    {
        ReadOnlySpan<byte> file = bytes;
        var tag = TagOf(file);
        var sound = file[tag..];
        var (format, seconds) = true switch
        {
            _ when file.StartsWith("RIFF"u8) => (SoundFormat.Wav, Wav(file)),
            _ when file.StartsWith("OggS"u8) => (SoundFormat.Ogg, Ogg(file)),
            _ when sound.StartsWith("fLaC"u8) => (SoundFormat.Flac, Flac(sound)),
            _ => Mp3(sound) is { } length ? (SoundFormat.Mp3, length) : (SoundFormat.Unknown, 0),
        };
        return seconds is > 0 and < int.MaxValue / 1000 ? new SoundFile(format, (int)(seconds * 1000)) : new SoundFile(format, 0);
    }

    // An ID3 tag comes before some files, and says how long it is.
    private static int TagOf(ReadOnlySpan<byte> file)
    {
        if (file.Length < 10 || !file.StartsWith("ID3"u8))
        {
            return 0;
        }

        var size = 10 + ((file[6] & 0x7F) << 21 | (file[7] & 0x7F) << 14 | (file[8] & 0x7F) << 7 | (file[9] & 0x7F));
        return Math.Min(size, file.Length);
    }

    private static double Wav(ReadOnlySpan<byte> file)
    {
        var bytesPerSecond = 0u;
        for (var at = 12; at + 8 <= file.Length;)
        {
            var size = BinaryPrimitives.ReadUInt32LittleEndian(file[(at + 4)..]);
            var body = file[(at + 8)..];
            if (file[at..].StartsWith("fmt "u8) && body.Length >= 16)
            {
                bytesPerSecond = BinaryPrimitives.ReadUInt32LittleEndian(body[8..]);
            }
            else if (file[at..].StartsWith("data"u8))
            {
                return bytesPerSecond == 0 ? 0 : Math.Min(size, body.Length) / (double)bytesPerSecond;
            }

            // A chunk of an odd size has a byte more, to be even.
            var next = at + 8L + size + (size & 1);
            if (next > file.Length)
            {
                break;
            }

            at = (int)next;
        }

        return 0;
    }

    // The last page says how many samples there are up to its end, and the first what a second has.
    private static double Ogg(ReadOnlySpan<byte> file)
    {
        var head = file.IndexOf("\u0001vorbis"u8);
        var last = file.LastIndexOf("OggS"u8);
        if (head < 0 || head + 16 > file.Length || last + 14 > file.Length)
        {
            return 0;
        }

        var rate = BinaryPrimitives.ReadUInt32LittleEndian(file[(head + 12)..]);
        var samples = BinaryPrimitives.ReadInt64LittleEndian(file[(last + 6)..]);
        return rate == 0 ? 0 : samples / (double)rate;
    }

    // The first block of a FLAC file has 20 bits of samples a second, and 36 of samples in all.
    private static double Flac(ReadOnlySpan<byte> file)
    {
        if (file.Length < 26)
        {
            return 0;
        }

        var packed = BinaryPrimitives.ReadUInt64BigEndian(file[18..]);
        var rate = packed >> 44;
        return rate == 0 ? 0 : (packed & 0xF_FFFF_FFFF) / (double)rate;
    }

    // An MP3 does not say how long it is. The game and World Editor 3.0.1 take what a "Xing" header says, or work it out from the size of
    // the first frame, which is wrong for a file whose frames differ. The script has to have the same. Null for no MP3.
    private static double? Mp3(ReadOnlySpan<byte> file)
    {
        var at = 0;
        while (at + 4 <= file.Length && !IsFirstFrame(file, at))
        {
            // Some files have zeros or a broken frame first.
            if (++at > 64 * 1024)
            {
                return null;
            }
        }

        if (at + 4 > file.Length)
        {
            return null;
        }

        var first = FrameAt(file, at)!.Value;
        if (FramesIn(file[at..], first) is { } known)
        {
            // They take each frame for one of MPEG 1 here, so a file of another version counts as twice as long.
            return known * 1152.0 / first.Frequency;
        }

        // What comes before the first frame counts too, but not the tag.
        var size = first.Size + (first.Size & 1);
        var frames = ((file.Length + size - 1) / size) + 1;
        return frames * (double)first.Samples / first.Frequency;
    }

    // Whether the frames begin at a place. Further on in a file, any four bytes can look like a frame: there it counts only when one of
    // the same kind follows, or nothing.
    private static bool IsFirstFrame(ReadOnlySpan<byte> file, int at)
    {
        if (FrameAt(file, at) is not { } frame)
        {
            return false;
        }

        var end = at + frame.Size;
        return at == 0 || end == file.Length
            || (end + 4 <= file.Length && FrameAt(file, end) is { } next && (next.Samples, next.Frequency) == (frame.Samples, frame.Frequency));
    }

    // Xing's header comes after the side information, whose size goes by the version and the channels. A file whose frames are all of
    // one size has "Info" there instead, which does not count.
    private static uint? FramesIn(ReadOnlySpan<byte> frame, Frame first)
    {
        var xing = 4 + first.SideSize;
        return frame.Length >= xing + 12 && frame[xing..].StartsWith("Xing"u8) && (frame[xing + 7] & 1) != 0
            ? BinaryPrimitives.ReadUInt32BigEndian(frame[(xing + 8)..])
            : null;
    }

    private static Frame? FrameAt(ReadOnlySpan<byte> file, int at)
    {
        // Eleven bits that are set, the version (1 is none), the layer (1 is the third).
        if (file[at] != 0xFF || (file[at + 1] & 0xE0) != 0xE0 || (file[at + 1] & 0x06) != 0x02)
        {
            return null;
        }

        var version = (file[at + 1] >> 3) & 3;
        var rate = file[at + 2] >> 4;
        var frequency = (file[at + 2] >> 2) & 3;
        if (version == 1 || rate is 0 or 15 || frequency == 3)
        {
            return null;
        }

        var mpeg1 = version == 3;
        var mono = file[at + 3] >> 6 == 3;
        var perSecond = Frequencies[frequency] >> (mpeg1 ? 0 : version == 2 ? 1 : 2);
        var samples = mpeg1 ? 1152 : 576;
        var padding = (file[at + 2] >> 1) & 1;
        var size = (samples / 8 * (mpeg1 ? Rates1 : Rates2)[rate] * 1000 / perSecond) + padding;
        return new Frame(size, samples, perSecond, mpeg1 ? (mono ? 17 : 32) : mono ? 9 : 17);
    }

    // One frame of an MP3: its bytes, its samples, the samples a second, and the bytes of its side information.
    private readonly record struct Frame(int Size, int Samples, int Frequency, int SideSize);
}
