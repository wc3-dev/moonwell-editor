using War3Net.IO.Mpq;

namespace MoonwellEditor.Files;

/// <summary>What is read from a map archive at once, before it is closed again.</summary>
/// <param name="Stamp">The archive's <see cref="MapArchive.Stamp"/> before reading.</param>
/// <param name="PreArchive">The bytes before the MPQ header.</param>
/// <param name="Sizes">The sizes of the files that have a name, by that (letter case ignored).</param>
/// <param name="Unnamed">How many files it has with no known name.</param>
/// <param name="Files">The files read, by name (letter case ignored); null for one the archive does not have.</param>
/// <param name="Problems">Why a known file may not be written, by name (letter case ignored).</param>
/// <param name="Hashed">The name hashes of the archive's entries: a file with none is not looked for.</param>
internal sealed record ArchiveContents(
    string Stamp,
    byte[] PreArchive,
    IReadOnlyDictionary<string, long> Sizes,
    int Unnamed,
    Dictionary<string, byte[]?> Files,
    Dictionary<string, string> Problems,
    HashSet<ulong> Hashed)
{
    /// <summary>Reads the archive at <paramref name="path"/>, and the bytes of the files named.</summary>
    /// <exception cref="MapArchiveException">It cannot be read, or several of its names share one file's data.</exception>
    public static ArchiveContents Load(string path, IReadOnlyCollection<string> names)
    {
        // Taken first, so a change made while reading is seen later.
        var stamp = MapFolder.StampOf(path);
        using var stream = OpenArchive.OpenRead(path, FileShare.ReadWrite | FileShare.Delete);
        try
        {
            using var archive = new OpenArchive(stream);
            RefuseShared(path, archive.Mpq);
            var files = new Dictionary<string, byte[]?>(StringComparer.OrdinalIgnoreCase);
            foreach (var name in names)
            {
                files[name] = archive.ReadFile(name);
            }

            var (sizes, unnamed) = SizesIn(archive.Mpq);
            var hashed = archive.Mpq.EnumerateHashes().Select(hash => hash.Name).ToHashSet();
            return new ArchiveContents(stamp, archive.ReadPreArchive(), sizes, unnamed, files, Localized(archive.Mpq), hashed);
        }
        catch (Exception e) when (e is not MapArchiveException)
        {
            throw new MapArchiveException(path, e.Message, e);
        }
    }

    /// <summary>One file of an archive, without all else: a map can have thousands of imports, each read by itself.</summary>
    /// <exception cref="MapArchiveException">It cannot be read.</exception>
    public static byte[]? LoadFile(string path, string name)
    {
        using var stream = OpenArchive.OpenRead(path, FileShare.ReadWrite | FileShare.Delete);
        try
        {
            using var archive = MpqArchive.Open(stream);
            return OpenArchive.ReadFile(archive, name);
        }
        catch (Exception e)
        {
            throw new MapArchiveException(path, e.Message, e);
        }
    }

    // A protector's trick: a save would lose the extra names.
    private static void RefuseShared(string path, MpqArchive archive)
    {
        var shared = archive.EnumerateHashes().GroupBy(hash => hash.BlockIndex).Count(block => block.Count() > 1);
        if (shared > 0)
        {
            throw new MapArchiveException(path, Texts.Get("archive.shared", ("count", shared)));
        }
    }

    // The sizes of the files that have a name, and how many have none.
    private static (Dictionary<string, long> Sizes, int Unnamed) SizesIn(MpqArchive archive)
    {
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

        return (sizes, unnamed);
    }

    // The known files the archive holds under a locale other than the neutral one, each with why it may not be
    // written: a save writes a file under the neutral locale, so it would add a second copy beside that one.
    private static Dictionary<string, string> Localized(MpqArchive archive)
    {
        var problems = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in MapArchive.KnownNames)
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
}
