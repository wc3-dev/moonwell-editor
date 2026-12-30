using War3Net.IO.Mpq;

namespace MoonwellEditor.TestSupport;

/// <summary>Damages files of an archive.</summary>
public static class DamagedFile
{
    /// <summary>
    /// Spoils all the packed bytes of a file in an archive, so that nothing can unpack it. All else in the archive stays as it is.
    /// </summary>
    /// <param name="archive">The archive's path.</param>
    /// <param name="name">The file's name, which has something in it.</param>
    public static void In(string archive, string name)
    {
        var bytes = File.ReadAllBytes(archive);
        using (var mpq = MpqArchive.Open(new MemoryStream(bytes), loadListFile: true))
        {
            var entry = mpq.GetMpqEntries(name).First();
            for (var at = 0; at < entry.CompressedSize; at++)
            {
                bytes[entry.FilePosition + at] ^= 0x5A;
            }
        }

        File.WriteAllBytes(archive, bytes);
    }

    /// <summary>A file's bytes as an archive has them stored.</summary>
    /// <param name="archive">The archive's path.</param>
    /// <param name="name">The file's name.</param>
    public static byte[] Stored(string archive, string name)
    {
        var bytes = File.ReadAllBytes(archive);
        using var mpq = MpqArchive.Open(new MemoryStream(bytes), loadListFile: true);
        var entry = mpq.GetMpqEntries(name).First();
        return bytes[(int)entry.FilePosition..(int)(entry.FilePosition + entry.CompressedSize)];
    }

    /// <summary>Has a file's entry point past the end of its archive, as a protected map can have some: there is nothing of it.</summary>
    /// <inheritdoc cref="In"/>
    public static void PastTheEnd(string archive, string name)
    {
        var bytes = File.ReadAllBytes(archive);
        int table;
        int count;
        int index;
        using (var mpq = MpqArchive.Open(new MemoryStream(bytes), loadListFile: true))
        {
            var start = Enumerable.Range(0, bytes.Length / 512).Select(at => at * 512).First(at => bytes.AsSpan(at, 4).SequenceEqual("MPQ\x1A"u8));
            table = start + BitConverter.ToInt32(bytes, start + 20);
            count = BitConverter.ToInt32(bytes, start + 28);
            index = Enumerable.Range(0, mpq.Count).First(at => string.Equals(mpq[at].FileName, name, StringComparison.OrdinalIgnoreCase));
        }

        // Four numbers for each file, packed as one text by the name that every archive has for them. The first is where the file is.
        var numbers = new uint[count * 4];
        Buffer.BlockCopy(bytes, table, numbers, 0, numbers.Length * 4);
        Crypt(numbers, decrypt: true);
        numbers[index * 4] = 0x7FFFFFF0;
        Crypt(numbers, decrypt: false);
        Buffer.BlockCopy(numbers, 0, bytes, table, numbers.Length * 4);
        File.WriteAllBytes(archive, bytes);
    }

    // The encryption of an MPQ's tables, with the key of the block table: the hash of "(block table)".
    private static void Crypt(uint[] numbers, bool decrypt)
    {
        var table = new uint[0x500];
        uint seed = 0x00100001;
        for (var column = 0; column < 0x100; column++)
        {
            for (var row = 0; row < 5; row++)
            {
                seed = ((seed * 125) + 3) % 0x2AAAAB;
                var high = (seed & 0xFFFF) << 16;
                seed = ((seed * 125) + 3) % 0x2AAAAB;
                table[(row * 0x100) + column] = high | (seed & 0xFFFF);
            }
        }

        const uint BlockTable = 0xEC83B3A3;
        var (key, state) = (BlockTable, 0xEEEEEEEEu);
        for (var at = 0; at < numbers.Length; at++)
        {
            state += table[0x400 + (key & 0xFF)];
            var other = numbers[at] ^ (key + state);
            var plain = decrypt ? other : numbers[at];
            numbers[at] = other;
            key = ((~key << 21) + 0x11111111) | (key >> 11);
            state = plain + state + (state << 5) + 3;
        }
    }
}
