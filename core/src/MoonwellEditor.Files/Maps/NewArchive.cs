using War3Net.IO.Mpq;

namespace MoonwellEditor.Files;

/// <summary>What a save changes in an archive.</summary>
/// <param name="Written">The files that are new or other ones.</param>
/// <param name="Removed">The names of those that go.</param>
internal sealed record ArchiveChanges(IReadOnlyList<(string Name, byte[] Bytes)> Written, IReadOnlyList<string> Removed)
{
    /// <summary>The changes as a map's store is given them: null bytes delete a file.</summary>
    public static ArchiveChanges Of(IReadOnlyList<(string Name, byte[]? Bytes)> files) => new(
        [.. files.Where(file => file.Bytes != null).Select(file => (file.Name, file.Bytes!))],
        [.. files.Where(file => file.Bytes == null).Select(file => file.Name)]);
}

/// <summary>
/// The archive that a save puts in a map's place, built from the one there with War3Net's <see cref="MpqArchiveBuilder"/>: each
/// written file replaced (packed as its old entry was, where War3Net can do that; a new file with its default), every other file
/// carried over as it is stored, the bytes before the MPQ header written first. Of several files of one name and locale only the one
/// that the game reads is carried over (<see cref="OpenArchive.Unread"/>), and none that the old archive has nothing of
/// (<see cref="OpenArchive.Hollow"/>). War3Net writes <c>(listfile)</c> and
/// <c>(attributes)</c> anew and drops <c>(signature)</c> and any bytes after the archive (a signature cannot stay valid after an
/// edit). A hash-table slot that held something in the old archive keeps a deleted entry where War3Net left it empty, so the game
/// finds every file as before.
/// </summary>
/// <param name="path">The map's archive.</param>
/// <param name="changes">What the save changes in it.</param>
internal sealed class NewArchive(string path, ArchiveChanges changes)
{
    /// <summary>For tests: runs on the new archive's file after it is written and before it is checked.</summary>
    public Action<string>? BeforeCheck { get; init; }

    /// <summary>Writes it, and checks it against the map's archive (<see cref="ArchiveCheck"/>).</summary>
    /// <param name="saving">The path of the new archive's file.</param>
    /// <param name="stamp">The stamp the map's archive has to have; null for any.</param>
    /// <param name="checksums">Whether it has <c>(attributes)</c>, with the files' checksums.</param>
    /// <exception cref="MapArchiveException">The map has another stamp, or the new archive is not as it should be.</exception>
    public void Write(string saving, string? stamp, bool checksums)
    {
        // Read only, and nobody may write the map while it is read; from here on its stamp cannot change.
        using var source = OpenArchive.OpenRead(path, FileShare.Read);
        if (stamp is not null && MapFolder.StampOf(path) != stamp)
        {
            throw MapArchiveException.Changed(path);
        }

        // War3Net looks at the beginning of every file before any can be left out, also of those that there is nothing of.
        using var original = new OpenArchive(new EndlessStream(source));
        original.Mpq.AddFileNames(changes.Written.Select(file => file.Name));
        var pre = original.ReadPreArchive();
        var builder = new Builder(original);
        try
        {
            Change(builder, original);
            RefuseUnfit(original, builder, checksums);
            using (var target = new FileStream(saving, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            {
                target.Write(pre);
                builder.SaveTo(target, OptionsFor(original, checksums), leaveOpen: true);
            }

            BeforeCheck?.Invoke(saving);
            ArchiveCheck.Run(path, original, pre, changes, saving);
        }
        finally
        {
            // The builder disposes the files it wrote, not the ones it left out (each replaced file's old entry).
            foreach (var file in builder.OriginalFiles)
            {
                file.Dispose();
            }
        }
    }

    private void Change(MpqArchiveBuilder builder, OpenArchive original)
    {
        foreach (var (name, bytes) in changes.Written)
        {
            // AddFile alone, with no RemoveFile first: the builder's remove list would filter out the new file too.
            if (CampaignStore.IsMapName(name))
            {
                // World Editor and the game open an archive inside another only as it is. As a file of blocks like the archive's War3Net
                // copies it straight from these bytes; of any other it makes copies in the memory first, of hundreds of MB.
                var blocks = MpqStreamFactory.FromStream(new MemoryStream(bytes), name, null, OpenArchive.SmallestBlock << original.Mpq.Header.BlockSize, false, null);
                builder.AddFile(MpqFile.New(blocks, name), MpqFileFlags.Exists);
                continue;
            }

            var file = MpqFile.New(new MemoryStream(bytes), name);
            if (original.FlagsOf(name) is { } flags)
            {
                builder.AddFile(file, Packed(flags));
            }
            else
            {
                builder.AddFile(file);
            }
        }

        foreach (var name in changes.Removed.Where(MissingFiles.CanArchiveHold))
        {
            builder.RemoveFile(name);
        }
    }

    // The flags that War3Net can write a file with as every reader expects it: it packs with zlib whatever they say, not in PKWARE's
    // way, and writes no checksums of the blocks.
    private static MpqFileFlags Packed(MpqFileFlags flags)
    {
        flags &= ~MpqFileFlags.FileHasMetadata;
        return flags.HasFlag(MpqFileFlags.CompressedPK) ? (flags & ~MpqFileFlags.CompressedPK) | MpqFileFlags.CompressedMulti : flags;
    }

    // With more files than slots War3Net makes a larger hash table, where a file with no known name cannot be found
    // (ArchiveCheck). It would put each of those into every slot that it may belong to, and with many of them that never ends.
    private void RefuseUnfit(OpenArchive original, MpqArchiveBuilder builder, bool checksums)
    {
        if (!HasUnnamed(original.Mpq))
        {
            return;
        }

        // War3Net leaves out the archive's own files, and makes a new (listfile) and (attributes).
        var files = builder.Where(file => file is not MpqOrphanedFile && !ArchiveCheck.Specials.Contains(file.Name))
            .Distinct(MpqFileComparer.Default).Count() + (checksums ? 2 : 1);
        var slots = original.Mpq.GetHashTable().Count;
        if (files > slots)
        {
            throw MapArchiveException.NotSaved(path, Texts.Get("archive.full", ("files", files), ("slots", slots)));
        }
    }

    private static bool HasUnnamed(MpqArchive archive) => archive.EnumerateHashes().Any(hash => archive[(int)hash.BlockIndex].FileName == null);

    // The original's block size (SaveTo would write War3Net's default, and compress files again); the builder keeps the hash table's
    // size, and every slot the original used, so the game's lookups still reach a file with no known name, kept at its old slot.
    private MpqArchiveCreateOptions OptionsFor(OpenArchive original, bool checksums) => new()
    {
        BlockSize = original.Mpq.Header.BlockSize,
        HashTableSize = HashTableSize(original),
        AttributesFlags = AttributesFlags.Crc32,
        AttributesCreateMode = checksums ? MpqFileCreateMode.Overwrite : MpqFileCreateMode.Prune,
    };

    // How many slots the new hash table has: as many as the old one, whose files with no known name can only stay in one of that
    // size, unless files come that would fill it. The game looks through a run of full slots for each file that a map does not
    // have, so a quarter stays empty.
    private ushort HashTableSize(OpenArchive original)
    {
        var archive = original.Mpq;
        var size = archive.GetHashTable().Count;
        var added = changes.Written.Count(file => original.FlagsOf(file.Name) == null);
        if (added > 0 && !HasUnnamed(archive))
        {
            // With a new (listfile) and (attributes).
            var files = archive.Count + added + 2;
            while (files > size / 4 * 3)
            {
                size *= 2;
            }
        }

        // The largest table there can be has one slot more than fits in here. War3Net rounds up to it.
        return (ushort)Math.Min(size, ushort.MaxValue);
    }

    // An archive's file that goes on with nothing but zeros behind its end, for whoever reads there.
    private sealed class EndlessStream(Stream file) : Stream
    {
        public override bool CanRead => true;

        public override bool CanSeek => true;

        public override bool CanWrite => false;

        public override long Length => file.Length;

        public override long Position { get; set; }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override int Read(Span<byte> buffer)
        {
            int read;
            if (Position < Length)
            {
                file.Position = Position;
                read = file.Read(buffer);
            }
            else
            {
                buffer.Clear();
                read = buffer.Length;
            }

            Position += read;
            return read;
        }

        public override long Seek(long offset, SeekOrigin origin) =>
            Position = offset + (origin switch { SeekOrigin.Begin => 0, SeekOrigin.Current => Position, _ => Length });

        public override void Flush()
        {
        }

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }

    // War3Net writes one file of each name and locale, the first it has: that one has to be the one that the game reads. And it copies
    // what is stored of each, which there has to be.
    private sealed class Builder : MpqArchiveBuilder
    {
        private readonly HashSet<MpqFile> _left;

        public Builder(OpenArchive original)
            : base(original.Mpq)
        {
            // Its files are in the order of their blocks.
            var table = original.Mpq.GetHashTable();
            _left = new(original.Unread().Union(original.Hollow()).Select(slot => OriginalFiles[(int)table[slot].BlockIndex]), ReferenceEqualityComparer.Instance);
        }

        protected override IEnumerable<MpqFile> GetMpqFiles() => base.GetMpqFiles().Where(file => !_left.Contains(file));
    }
}
