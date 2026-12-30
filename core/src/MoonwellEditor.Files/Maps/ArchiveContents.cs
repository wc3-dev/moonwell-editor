using War3Net.IO.Mpq;

namespace MoonwellEditor.Files;

/// <summary>What is read from a map archive at once, before it is closed again.</summary>
/// <param name="Stamp">The archive's <see cref="MapArchive.Stamp"/> before reading.</param>
/// <param name="PreArchive">The bytes before the MPQ header.</param>
/// <param name="Sizes">The sizes of the files that have a name, by that (letter case ignored).</param>
/// <param name="Unnamed">How many files it has with no known name.</param>
/// <param name="Files">The files read, by name (letter case ignored); null for one the archive does not have.</param>
/// <param name="Localized">
/// The locales other than the neutral one that files are under, by the hash of their names. A save writes a file under the neutral locale,
/// so it would add a second copy beside that one.
/// </param>
/// <param name="Several">The hashes of the names that more than one file has, each under another locale.</param>
/// <param name="Hashed">The name hashes of the archive's entries: a file with none is not looked for.</param>
/// <param name="Hollow">What a message calls the files that the archive only lists (<see cref="OpenArchive.Hollow"/>).</param>
internal sealed record ArchiveContents(
    string Stamp,
    byte[] PreArchive,
    IReadOnlyDictionary<string, long> Sizes,
    int Unnamed,
    Dictionary<string, byte[]?> Files,
    Dictionary<ulong, string> Localized,
    HashSet<ulong> Several,
    HashSet<ulong> Hashed,
    IReadOnlyList<string> Hollow)
{
    /// <summary>Why a file may not be written; null when it may.</summary>
    public string? ProblemOf(string name) =>
        Localized.Count > 0 && MissingFiles.HashOf(name) is { } hash && Localized.TryGetValue(hash, out var locales)
            ? Texts.Get("archive.locale", ("name", name), ("locales", locales))
            : null;

    /// <summary>Whether the archive has a file by a name.</summary>
    public bool Has(string name) => MissingFiles.HashOf(name) is { } hash && Hashed.Contains(hash);

    /// <summary>Whether the archive has more than one file by a name.</summary>
    public bool HasSeveral(string name) => Several.Count > 0 && MissingFiles.HashOf(name) is { } hash && Several.Contains(hash);

    /// <summary>Reads the archive at <paramref name="path"/>, and the bytes of the files named.</summary>
    /// <param name="path">The archive.</param>
    /// <param name="names">The names of the files.</param>
    /// <param name="withoutDamaged">Whether a file that cannot be unpacked is left out, in place of an error for all of them.</param>
    /// <exception cref="MapArchiveException">It cannot be read, or several of its names share one file's data.</exception>
    public static ArchiveContents Load(string path, IReadOnlyCollection<string> names, bool withoutDamaged = false)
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
                try
                {
                    files[name] = archive.ReadFile(name);
                }
                catch (InvalidDataException) when (withoutDamaged)
                {
                }
            }

            var table = archive.Mpq.GetHashTable();
            var unread = archive.Unread();
            List<MpqHash> hashes = [.. table.Where((hash, slot) => hash.BlockIndex < archive.Mpq.Count && !unread.Contains(slot))];
            var (sizes, unnamed) = SizesIn(archive.Mpq, hashes);
            var several = hashes.GroupBy(hash => hash.Name).Where(name => name.Count() > 1).Select(name => name.Key).ToHashSet();
            return new ArchiveContents(
                stamp, archive.ReadPreArchive(), sizes, unnamed, files, LocalizedIn(hashes), several, [.. hashes.Select(hash => hash.Name)],
                [.. archive.Hollow().Except(unread).Select(archive.LabelOf)]);
        }
        catch (Exception e) when (e is not MapArchiveException)
        {
            throw new MapArchiveException(path, e.Message, e);
        }
    }

    /// <summary>One file of an archive, without all else: a map can have thousands of imports, each read by itself.</summary>
    /// <exception cref="MapArchiveException">
    /// The archive cannot be read, or the file alone (<see cref="MapArchiveException.OfFile"/>).
    /// </exception>
    public static byte[]? LoadFile(string path, string name)
    {
        using var stream = OpenArchive.OpenRead(path, FileShare.ReadWrite | FileShare.Delete);
        try
        {
            using var archive = MpqArchive.Open(stream);
            try
            {
                return OpenArchive.ReadFile(archive, stream, name);
            }
            catch (InvalidDataException e)
            {
                throw MapArchiveException.Damaged(path, name, (e.InnerException ?? e).Message, e);
            }
        }
        catch (Exception e) when (e is not MapArchiveException)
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

    // The sizes of the files that have a name, and how many have none. Of several by one name it is the neutral locale's, which is read.
    // The hashes are those of the files that anything reads.
    private static (Dictionary<string, long> Sizes, int Unnamed) SizesIn(MpqArchive archive, List<MpqHash> hashes)
    {
        var sizes = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        var unnamed = 0;

        // Nothing finds a block that no entry of the hash table points at, and a save drops it: that is no file.
        var found = hashes.Select(hash => hash.BlockIndex).ToHashSet();
        var neutral = hashes.Where(hash => hash.Locale == MpqLocale.Neutral).Select(hash => hash.BlockIndex).ToHashSet();
        for (var i = 0; i < archive.Count; i++)
        {
            if (!found.Contains((uint)i))
            {
                continue;
            }

            if (archive[i].FileName is { } name)
            {
                if (neutral.Contains((uint)i) || !sizes.ContainsKey(name))
                {
                    sizes[name] = archive[i].FileSize;
                }
            }
            else if (archive[i].Flags.HasFlag(MpqFileFlags.Exists))
            {
                unnamed++;
            }
        }

        return (sizes, unnamed);
    }

    private static Dictionary<ulong, string> LocalizedIn(List<MpqHash> hashes) => hashes
        .Where(hash => hash.Locale != MpqLocale.Neutral)
        .GroupBy(hash => hash.Name, hash => $"0x{(uint)hash.Locale:X4}")
        .ToDictionary(file => file.Key, file => string.Join(Texts.Get("archive.and"), file));
}
