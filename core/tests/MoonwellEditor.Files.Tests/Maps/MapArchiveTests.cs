using Moonwell.GameData;
using War3Net.IO.Mpq;

namespace MoonwellEditor.Files.Tests;

/// <summary>
/// Reading map archives (<c>.w3x</c>, <c>.w3m</c>), and the map store that opens folders and archives.
/// </summary>
public sealed class MapArchiveTests : IDisposable
{
    // A temporary folder for this test's copies; the fixtures themselves are never written.
    private readonly string _folder =
        Path.Combine(Path.GetTempPath(), "MoonwellEditor.Tests", "archives", Guid.NewGuid().ToString("N"));

    public MapArchiveTests()
    {
        Directory.CreateDirectory(_folder);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, true);
    }

    /// <summary>Moonwell's Sample.w3x, next to the test assembly.</summary>
    private static string Sample => Path.Combine(Fixtures.Root, "moonwell-sample", "Sample.w3x");

    /// <summary>The archive World Editor saved of the unedited template map (see its SOURCE.md).</summary>
    private static string WorldEditorArchive =>
        Path.Combine(Fixtures.Root, "we-heavy-archive", "ObjectEditorTest.w3x");

    [Fact]
    public void A_trigger_script_or_imports_file_under_another_locale_may_not_be_written()
    {
        // A save writes under the neutral locale, beside the German copy the game reads in German.
        var german = (MpqLocale)0x407;
        var path = Path.Combine(_folder, "localized.w3x");
        var names = new[] { "war3map.wtg", "war3map.wct", "war3map.j", @"scripts\war3map.j", "war3map.imp" };
        var files = names.Select(name => MpqFile.New(new MemoryStream([1, 2, 3]), name, german)).ToList();
        files.Add(MpqFile.New(new MemoryStream([1, 2, 3]), "war3map.w3i"));
        using (var archive = new MemoryStream())
        {
            MpqArchive.Create(archive, files, new MpqArchiveCreateOptions(), leaveOpen: true).Dispose();
            File.WriteAllBytes(path, archive.ToArray());
        }

        var map = MapArchive.Open(path);

        foreach (var name in names)
        {
            Assert.Contains("0x0407", map.WriteProblem(name));
        }

        Assert.Null(map.WriteProblem("war3map.w3i"));
    }

    [Fact]
    public void A_file_the_archive_has_no_entry_for_is_not_found_without_opening_it()
    {
        // The map view asks for hundreds of the game's files, which the map first is asked for.
        var path = Copy(Sample, "Sample.w3x");
        var map = MapArchive.Open(path);
        using var held = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);

        Assert.Null(map.ReadImport(@"Textures\Footman.blp"));
    }

    [Fact]
    public void Reads_stop_when_a_file_exceeds_its_limit()
    {
        var path = Path.Combine(_folder, "big-listfile.w3x");
        var hugeList = new byte[OpenArchive.MostListBytes + 1];
        Array.Fill(hugeList, (byte)'a');
        var listFile = MpqFile.New(new MemoryStream(hugeList), "(listfile)");
        listFile.TargetFlags = MpqFileFlags.Exists | MpqFileFlags.CompressedMulti | MpqFileFlags.SingleUnit;
        var files = new[]
        {
            listFile,
            MpqFile.New(new MemoryStream([1, 2, 3]), "war3map.w3i"),
        };
        using (var archive = new MemoryStream())
        {
            MpqArchive.Create(
                archive,
                files,
                new MpqArchiveCreateOptions { ListFileCreateMode = MpqFileCreateMode.None, AttributesCreateMode = MpqFileCreateMode.None },
                leaveOpen: true).Dispose();
            File.WriteAllBytes(path, archive.ToArray());
        }

        // Opening skips the oversized SingleUnit (listfile) without unpacking it.
        var map = MapArchive.Open(path);
        Assert.Equal([1, 2, 3], map.Read("war3map.w3i"));

        // Direct read refuses a SingleUnit file larger than the limit before unpacking.
        using var stream = OpenArchive.OpenRead(path, FileShare.Read);
        using var mpq = MpqArchive.Open(stream);
        Assert.Equal([1, 2, 3], OpenArchive.ReadFile(mpq, stream, "war3map.w3i", limit: 3));
        Assert.Throws<InvalidDataException>(() => OpenArchive.ReadFile(mpq, stream, "war3map.w3i", limit: 2));
        Assert.Throws<InvalidDataException>(() => OpenArchive.ReadFile(mpq, stream, "(listfile)", limit: OpenArchive.MostListBytes));
    }

    [Fact]
    public void Reads_the_files_of_an_archive()
    {
        var path = Copy(Sample, "Sample.w3x");
        var map = MapArchive.Open(path);

        Assert.Equal(path, map.Path);
        Assert.True(map.IsArchive);
        Assert.Equal(War3NetReads(path, "war3map.w3u"), map.Read("war3map.w3u"));
        Assert.Equal(32, map.Read("war3map.w3u")!.Length);
        Assert.Equal(War3NetReads(path, "war3map.wts"), map.Read("war3map.wts"));
        Assert.Equal(War3NetReads(path, "war3mapSkin.w3u"), map.Read("war3mapSkin.w3u"));
        Assert.Null(map.Read("war3map.w3o"));
        Assert.Null(map.Read("war3mapSkin.w3a"));

        // A file the app does not read at open is read when asked for.
        Assert.Equal(War3NetReads(path, "Moonwell\\hello.txt"), map.Read("Moonwell\\hello.txt"));
        Assert.Null(map.Read("no such file.txt"));

        // What was read at open: no bytes before the MPQ header, and the names of the files.
        Assert.Empty(map.PreArchive);
        Assert.Contains("war3map.lua", map.Names);
        Assert.Contains("Moonwell\\hello.txt", map.Names);

        // Behind a 512-byte header, as World Editor saves (the archive's offsets count from the MPQ header).
        var header = new byte[512];
        "HM3W"u8.CopyTo(header);
        var behind = Path.Combine(_folder, "behind.w3x");
        File.WriteAllBytes(behind, [.. header, .. File.ReadAllBytes(path)]);
        var behindMap = MapArchive.Open(behind);
        Assert.Equal(header, behindMap.PreArchive);
        Assert.Equal(map.Read("war3map.w3u"), behindMap.Read("war3map.w3u"));
    }

    [Fact]
    public void Store_opens_the_map_of_a_Moonwell_project_from_the_projects_own_folder()
    {
        var project = Path.Combine(_folder, "Project");
        var map = Path.Combine(project, "map");
        Directory.CreateDirectory(map);
        File.WriteAllText(Path.Combine(project, "Project.csproj"), "<Project />");
        File.WriteAllBytes(Path.Combine(map, "war3map.w3i"), [1]);

        var store = MapStore.Open(project);

        Assert.Equal(map, store.Path);
        Assert.Equal([1], store.Read("war3map.w3i"));
    }

    [Theory]
    [InlineData(true, false, "map.w3x")]
    [InlineData(false, true, "map")]
    [InlineData(true, true, "map.w3x")]
    public void Store_opens_a_projects_map_in_map_w3x_then_map(bool w3x, bool plain, string expected)
    {
        var project = Path.Combine(_folder, "Project");
        foreach (var (name, has) in new[] { ("map.w3x", w3x), ("map", plain) })
        {
            if (has)
            {
                Directory.CreateDirectory(Path.Combine(project, name));
                File.WriteAllText(Path.Combine(project, name, "war3map.w3i"), name);
            }
        }

        var store = MapStore.Open(project);

        Assert.Equal(Path.Combine(project, expected), store.Path);
        Assert.Equal(expected, System.Text.Encoding.UTF8.GetString(store.Read("war3map.w3i")!));
    }

    [Fact]
    public void Store_keeps_a_map_folder_that_has_a_folder_called_map_in_it()
    {
        var outer = Path.Combine(_folder, "Outer");
        var inner = Path.Combine(outer, "map");
        Directory.CreateDirectory(inner);
        File.WriteAllBytes(Path.Combine(outer, "war3map.w3i"), [1]);
        File.WriteAllBytes(Path.Combine(inner, "war3map.w3i"), [2]);

        Assert.Equal(outer, MapStore.Open(outer).Path);
    }

    [Fact]
    public void Store_opens_a_folder_with_no_map_in_a_map_folder_as_it_is()
    {
        var folder = Path.Combine(_folder, "Plain");
        Directory.CreateDirectory(Path.Combine(folder, "map"));

        Assert.Equal(folder, MapStore.Open(folder).Path);
    }

    [Fact]
    public void Store_opens_folders_and_archives()
    {
        var folder = MapStore.Open(Path.Combine(Fixtures.Root, "we-3.0"));
        Assert.IsType<MapFolder>(folder);
        Assert.False(folder.IsArchive);
        Assert.Equal(Fixtures.Bytes("we-3.0/war3map.w3u"), folder.Read("war3map.w3u"));

        var archive = MapStore.Open(Sample);
        Assert.IsType<MapArchive>(archive);
        Assert.True(archive.IsArchive);
        Assert.Equal(War3NetReads(Sample, "war3map.w3u"), archive.Read("war3map.w3u"));

        Assert.Throws<FileNotFoundException>(() => MapStore.Open(Path.Combine(_folder, "missing.w3x")));

        // A file is opened only when it ends .w3x, .w3m or .w3n (letter case ignored).
        Assert.IsType<MapArchive>(MapStore.Open(Copy(Sample, "UPPER.W3X")));
        Assert.IsType<MapArchive>(MapStore.Open(Copy(Sample, "melee.w3m")));
        foreach (var name in new[] { "Sample.w3x.bak", "Sample.zip", "Sample" })
        {
            var other = Copy(Sample, name);
            var problem = Assert.Throws<InvalidDataException>(() => MapStore.Open(other));
            Assert.Equal($"Not a map: {other} is a file, but no .w3x or .w3m map archive and no .w3n campaign.", problem.Message);
        }
    }

    [Fact]
    public void Unreadable_archive_is_a_problem()
    {
        var bytes = File.ReadAllBytes(Sample);
        var half = Path.Combine(_folder, "half.w3x");
        File.WriteAllBytes(half, bytes[..(bytes.Length / 2)]);
        var noise = Path.Combine(_folder, "noise.w3x");
        var random = new byte[1000];
        new Random(1).NextBytes(random);
        File.WriteAllBytes(noise, random);

        foreach (var path in new[] { half, noise })
        {
            var problem = Assert.Throws<MapArchiveException>(() => MapArchive.Open(path));
            Assert.Contains(path, problem.Message);
            Assert.Equal(path, problem.Path);
            Assert.Throws<MapArchiveException>(() => MapStore.Open(path));
            AssertFree(path);
        }
    }

    [Fact]
    public void The_file_is_free()
    {
        // After opening and reading: another program may take the file for itself, and even cut it short.
        var opened = Copy(Sample, "opened.w3x");
        var map = MapArchive.Open(opened);
        Assert.NotNull(map.Read("Moonwell\\hello.txt"));
        AssertFree(opened);

        // After a file that War3Net cannot read, which keeps no other from being read; the message names that file.
        var damaged = Copy(Sample, "damaged.w3x");
        Spoil(damaged, "war3map.wts", middle: true);
        map = MapArchive.Open(damaged);
        Assert.NotNull(map.Read("war3map.w3u"));
        var problem = Assert.Throws<MapArchiveException>(() => map.Read("war3map.wts"));
        Assert.True(problem.OfFile);
        Assert.Contains("war3map.wts", problem.Message);
        AssertFree(damaged);

        // After a save.
        var saved = Copy(Sample, "saved.w3x");
        MapArchive.Open(saved).Write([("war3map.w3u", [1, 2, 3])]);
        AssertFree(saved);
    }

    [Fact]
    public void Save_changes_only_the_written_files()
    {
        var path = Copy(Sample, "Sample.w3x");
        var before = Entries(path);
        var map = MapArchive.Open(path);
        byte[] w3u = [.. map.Read("war3map.w3u")!, .. "changed"u8];
        map.Write([("war3map.w3u", w3u)]);

        var after = Entries(path);
        AssertCarried(before, after, "war3map.w3u");
        var written = after.Single(entry => entry.FileName == "war3map.w3u");
        Assert.Equal(w3u, written.Data);
        Assert.Equal(before.Single(entry => entry.FileName == "war3map.w3u").Flags, written.Flags);
        Assert.Equal(w3u, map.Read("war3map.w3u"));
        Assert.False(File.Exists(path + ".saving"));
        Assert.False(File.Exists(path + ".replacing"));

        // The MPQ header's sizes: 32 bytes of header, and the archive is the whole file.
        var bytes = File.ReadAllBytes(path);
        Assert.Equal(32u, BitConverter.ToUInt32(bytes, 4));
        Assert.Equal((uint)bytes.Length, BitConverter.ToUInt32(bytes, 8));

        // A file the archive did not have is added, with War3Net's default flags.
        byte[] skin = [9, 8, 7];
        map.Write([("war3mapSkin.w3a", skin)]);
        var later = Entries(path);
        AssertCarried(after, later, "war3mapSkin.w3a");
        var added = later.Single(entry => entry.FileName == "war3mapSkin.w3a");
        Assert.Equal(skin, added.Data);
        Assert.Equal(MpqFileFlags.Exists | MpqFileFlags.CompressedMulti, added.Flags);
        Assert.Equal(skin, map.Read("war3mapSkin.w3a"));
    }

    [Fact]
    public void Replaced_file_keeps_its_flags()
    {
        // war3map.w3u stored as one unit and encrypted, not as War3Net would write a new file.
        var flags = MpqFileFlags.Exists | MpqFileFlags.CompressedMulti | MpqFileFlags.SingleUnit
            | MpqFileFlags.Encrypted;
        var path = Path.Combine(_folder, "flags.w3x");
        Rebuild(Sample, path, flags: ("war3map.w3u", flags));
        var before = Entries(path);
        Assert.Equal(flags, before.Single(entry => entry.FileName == "war3map.w3u").Flags);

        byte[] w3u = [1, 2, 3, 4];
        MapArchive.Open(path).Write([("war3map.w3u", w3u)]);

        var after = Entries(path);
        AssertCarried(before, after, "war3map.w3u");
        var written = after.Single(entry => entry.FileName == "war3map.w3u");
        Assert.Equal(flags, written.Flags);
        Assert.Equal(w3u, written.Data);
    }

    [Fact]
    public void Pre_archive_header_is_kept()
    {
        var header = new byte[512];
        "HM3W"u8.CopyTo(header);
        "Test Map\0"u8.CopyTo(header.AsSpan(8));
        header[511] = 0x5A;
        var path = Path.Combine(_folder, "behind.w3x");
        File.WriteAllBytes(path, [.. header, .. File.ReadAllBytes(Sample)]);
        var before = Entries(path);

        var map = MapArchive.Open(path);
        map.Write([("war3map.w3u", [1, 2, 3])]);

        var bytes = File.ReadAllBytes(path);
        Assert.Equal(header, bytes[..512]);
        Assert.Equal("MPQ\x1A"u8.ToArray(), bytes[512..516]);

        // War3Net writes these two fields wrong behind a header (32 - 512, and 512 too many): the save sets them again.
        Assert.Equal(32u, BitConverter.ToUInt32(bytes, 512 + 4));
        Assert.Equal((uint)(bytes.Length - 512), BitConverter.ToUInt32(bytes, 512 + 8));

        AssertCarried(before, Entries(path), "war3map.w3u");
        Assert.Equal(header, MapArchive.Open(path).PreArchive);
        Assert.Equal([1, 2, 3], map.Read("war3map.w3u"));
    }

    [Fact]
    public void Unnamed_files_survive()
    {
        // Moonwell\hello.txt left out of (listfile): a name nobody knows, so War3Net carries it by its hash alone.
        const string unlisted = "Moonwell\\hello.txt";
        var path = Path.Combine(_folder, "unlisted.w3x");
        Rebuild(Sample, path, unlisted: unlisted);
        var hash = MpqHash.GetHashedFileName(unlisted);
        var before = Entries(path);
        Assert.Null(before.Single(entry => entry.Name == hash).FileName);
        Assert.DoesNotContain(unlisted, MapArchive.Open(path).Names);

        MapArchive.Open(path).Write([("war3map.w3u", [1, 2, 3])]);

        var after = Entries(path);
        AssertCarried(before, after, "war3map.w3u");
        var kept = after.Single(entry => entry.Name == hash);
        Assert.Null(kept.FileName);
        Assert.Equal(before.Single(entry => entry.Name == hash).Stored, kept.Stored);
        Assert.Equal(War3NetReads(Sample, unlisted), War3NetReads(path, unlisted));
    }

    [Fact]
    public void A_folder_cannot_be_made_of_an_archive_with_an_unnamed_file_but_another_archive_can()
    {
        const string unlisted = "Moonwell\\hello.txt";
        var path = Path.Combine(_folder, "unlisted.w3x");
        var folder = Path.Combine(_folder, "Folder");
        Rebuild(Sample, path, unlisted: unlisted);
        var map = MapArchive.Open(path);

        var refused = Assert.Throws<IOException>(() => MapCopy.Write(map, [], new MapPlace(folder, Folder: true)));
        MapCopy.Write(map, [], new MapPlace(Path.Combine(_folder, "Copy.w3x"), Folder: false));

        Assert.StartsWith("Files of the map that a folder cannot hold: 1.", refused.Message, StringComparison.Ordinal);
        Assert.False(Directory.Exists(folder));
        Assert.Equal(War3NetReads(Sample, unlisted), War3NetReads(Path.Combine(_folder, "Copy.w3x"), unlisted));
        Assert.Equal(["Copy.w3x", "unlisted.w3x"], Directory.GetFileSystemEntries(_folder).Select(Path.GetFileName).Order());
    }

    [Fact]
    public void A_folder_has_the_script_at_the_top_wherever_the_archive_has_it()
    {
        var path = Path.Combine(_folder, "scripts.w3x");
        File.Copy(Sample, path);
        var map = MapArchive.Open(path);
        var script = map.Read("war3map.lua")!;
        var folder = Path.Combine(_folder, "Folder");

        MapCopy.Write(map, [("war3map.lua", null), (@"scripts\war3map.lua", script)], new MapPlace(folder, Folder: true));

        Assert.Equal(script, File.ReadAllBytes(Path.Combine(folder, "war3map.lua")));
        Assert.False(Directory.Exists(Path.Combine(folder, "scripts")));
    }

    [Fact]
    public void Unnamed_file_stays_where_the_game_finds_it()
    {
        // Moonwell\hello.txt unnamed, and found by the game (from the slot its name hashes to, forward to the first
        // empty slot) only past three entries War3Net leaves out of the table it writes: a deleted entry, a
        // (signature) and an entry that points at no block. War3Net puts the file back at its old slot.
        const string unlisted = "Moonwell\\hello.txt";
        var path = Path.Combine(_folder, "chain.w3x");
        Rebuild(Sample, path, unlisted: unlisted, signature: true);
        var dropped = ChainPastDroppedEntries(path, unlisted);
        var copy = Copy(path, "chain-copy.w3x");
        Assert.True(GameFinds(path, unlisted));
        var before = Entries(path);

        // The save keeps the chain (a deleted entry where each left-out one was), so the game still finds it.
        MapArchive.Open(path).Write([("war3map.w3u", [1, 2, 3])]);
        Assert.True(GameFinds(path, unlisted));
        AssertCarried(before, Entries(path), "war3map.w3u");
        Assert.Equal(War3NetReads(Sample, unlisted), War3NetReads(path, unlisted));

        // With those slots empty, as War3Net writes them, the game could not find it: the check refuses the save.
        var bytes = File.ReadAllBytes(copy);
        var map = MapArchive.Open(copy);
        map.BeforeCheck = saving => ChangeHashTable(saving, table =>
        {
            foreach (var slot in dropped.Where(slot => !table[slot].IsLive))
            {
                table[slot] = StormHashTable.Slot.Empty;
            }
        });
        var problem = Assert.Throws<MapArchiveException>(() => map.Write([("war3map.w3u", [1, 2, 3])]));
        Assert.Contains($"{MpqHash.GetHashedFileName(unlisted):X16}", problem.Message);
        Assert.Contains("the way the game looks files up", problem.Message);
        Assert.False(problem.Saved);
        Assert.Equal(bytes, File.ReadAllBytes(copy));
        Assert.False(File.Exists(copy + ".saving"));
    }

    [Fact]
    public void Failed_check_leaves_the_map()
    {
        // What the check is made to see in the new archive, and the file its message names.
        var spoilers = new (Action<string> Spoil, string Named)[]
        {
            (saving => Spoil(saving, "war3map.lua", middle: true), "war3map.lua"),
            (saving => Spoil(saving, "war3map.w3u", middle: false), "war3map.w3u"),
            (saving => Spoil(saving, "Moonwell\\hello.txt", middle: false), "Moonwell\\hello.txt"),
            (saving => AddFile(saving, "extra.txt"), "files where"),
            (saving => MoveOutOfReach(saving, "war3map.lua"), "war3map.lua"),
        };

        foreach (var (spoil, named) in spoilers)
        {
            var path = Path.Combine(_folder, "Sample.w3x");
            File.Copy(Sample, path, true);
            var time = new DateTime(2001, 1, 2, 3, 4, 5, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(path, time);
            var bytes = File.ReadAllBytes(path);

            var map = MapArchive.Open(path);
            map.BeforeCheck = spoil;
            var problem = Assert.Throws<MapArchiveException>(() => map.Write([("war3map.w3u", [1, 2, 3])]));

            Assert.Contains(path, problem.Message);
            Assert.Contains(named, problem.Message);
            Assert.False(problem.Saved);
            Assert.Equal(bytes, File.ReadAllBytes(path));
            Assert.Equal(time, File.GetLastWriteTimeUtc(path));
            Assert.False(File.Exists(path + ".saving"));
            Assert.False(File.Exists(path + ".replacing"));
            AssertFree(path);
        }
    }

    [Fact]
    public void A_save_without_memory_says_so()
    {
        var path = Copy(Sample, "large.w3x");
        var map = MapArchive.Open(path);
        map.BeforeCheck = _ => throw new OutOfMemoryException();

        var problem = Assert.Throws<MapArchiveException>(() => map.Write([("war3map.w3u", [1])]));

        Assert.Contains("is as it was: this computer has too little memory free for it", problem.Message);
        Assert.Equal(File.ReadAllBytes(Sample), File.ReadAllBytes(path));
    }

    [Fact]
    public void Failed_replace_never_loses_the_map()
    {
        // Win32's ReplaceFile can fail half way. 1177: the map was moved to the backup name and the new archive was
        // not moved in. 1176 (as without a backup name): the map is gone and the new archive kept its own name.
        var original = File.ReadAllBytes(Sample);
        byte[] w3u = [1, 2, 3];

        var path = Copy(Sample, "moved.w3x");
        var map = MapArchive.Open(path);
        map.ReplaceFile = (saving, target, backup) =>
        {
            File.Move(target, backup!);
            throw new IOException("Simulated", unchecked((int)0x80070499));
        };
        var problem = Assert.Throws<MapArchiveException>(() => map.Write([("war3map.w3u", w3u)]));
        Assert.Contains("is as it was", problem.Message);
        Assert.False(problem.Saved);
        Assert.Equal(original, File.ReadAllBytes(path));
        Assert.False(File.Exists(path + ".saving"));
        Assert.False(File.Exists(path + ".replacing"));
        Assert.Equal(War3NetReads(Sample, "war3map.w3u"), MapArchive.Open(path).Read("war3map.w3u"));

        path = Copy(Sample, "gone.w3x");
        var before = Entries(path);
        map = MapArchive.Open(path);
        map.ReplaceFile = (saving, target, backup) =>
        {
            File.Delete(target);
            throw new IOException("Simulated", unchecked((int)0x80070498));
        };
        problem = Assert.Throws<MapArchiveException>(() => map.Write([("war3map.w3u", w3u)]));
        Assert.Contains("was saved", problem.Message);
        Assert.True(problem.Saved);
        Assert.False(File.Exists(path + ".saving"));
        Assert.False(File.Exists(path + ".replacing"));
        AssertCarried(before, Entries(path), "war3map.w3u");
        Assert.Equal(w3u, MapArchive.Open(path).Read("war3map.w3u"));
    }

    [Fact]
    public void Undecryptable_file_is_checked_by_its_stored_bytes()
    {
        // Moonwell\hello.txt unnamed, stored whole and encrypted by its position: War3Net cannot find its key, so it
        // keeps the file where it is, and the check compares it as stored.
        const string unlisted = "Moonwell\\hello.txt";
        var path = Path.Combine(_folder, "undecryptable.w3x");
        var flags = MpqFileFlags.Exists | MpqFileFlags.Encrypted | MpqFileFlags.BlockOffsetAdjustedKey;
        Rebuild(Sample, path, unlisted: unlisted, flags: (unlisted, flags));
        var hash = MpqHash.GetHashedFileName(unlisted);
        var before = Entries(path);
        Assert.Null(before.Single(entry => entry.Name == hash).Data);

        MapArchive.Open(path).Write([("war3map.w3u", [1, 2, 3])]);

        AssertCarried(before, Entries(path), "war3map.w3u");
    }

    // The minimap's picture is damaged. The checksums in (attributes) are of the unpacked files, so there are none after it.
    [Fact]
    public void Damaged_file_is_carried_over_as_it_is_stored()
    {
        var path = Copy(Sample, "damaged.w3x");
        Spoil(path, "war3mapMap.blp", middle: true);
        var before = Entries(path);
        Assert.Null(before.Single(entry => entry.FileName == "war3mapMap.blp").Data);
        var map = MapArchive.Open(path);

        map.Write([("war3map.w3u", [1, 2, 3])]);
        map.Write([("war3map.w3u", [1, 2, 3, 4])]);

        var after = Entries(path);
        AssertCarried(before, after, "war3map.w3u");
        Assert.Equal([1, 2, 3, 4], MapArchive.Open(path).Read("war3map.w3u"));
        Assert.DoesNotContain(after, entry => entry.FileName == "(attributes)");
        Assert.False(File.Exists(path + ".saving"));
    }

    // As protected maps have them. The game finds nothing there either.
    [Fact]
    public void A_file_that_the_archive_only_lists_is_left_out_by_a_save()
    {
        const string Hello = "Moonwell\\hello.txt";
        var path = Copy(Sample, "hollow.w3x");
        var before = Entries(path);
        DamagedFile.PastTheEnd(path, Hello);
        var map = MapArchive.Open(path);
        Assert.True(Assert.Throws<MapArchiveException>(() => map.Read(Hello)).OfFile);
        Assert.Contains(Hello, map.LeftOut(["war3map.w3u"]));
        Assert.Equal("", map.LeftOut([Hello]));
        var copy = Path.Combine(_folder, "copy.w3x");
        Assert.Contains(Hello, MapCopy.Archive(map, [("war3map.w3u", [1])], copy));

        map.Write([("war3map.w3u", [1, 2, 3])]);

        AssertCarried([.. before.Where(entry => entry.FileName != Hello)], Entries(path), "war3map.w3u");
        Assert.Equal([1, 2, 3], map.Read("war3map.w3u"));
        Assert.False(map.Has(Hello));
        Assert.Equal("", map.LeftOut([]));

        // One that the save writes is there again.
        DamagedFile.PastTheEnd(copy, "war3map.w3u");
        map = MapArchive.Open(copy);
        map.Write([("war3map.w3u", [4])]);
        Assert.Equal([4], map.Read("war3map.w3u"));
    }

    [Fact]
    public void A_map_with_a_damaged_picture_can_be_copied_for_the_game()
    {
        var path = Copy(Sample, "damaged.w3x");
        Spoil(path, "war3mapMap.blp", middle: true);
        var copy = Path.Combine(Path.GetDirectoryName(path)!, "copy.w3x");

        Assert.Equal("", MapCopy.Archive(MapStore.Open(path), [], copy));

        Assert.Equal(MapStore.Open(path).Sizes().Keys.Order(), MapStore.Open(copy).Sizes().Keys.Order());
    }

    [Fact]
    public void Save_is_refused_when_the_map_changed_after_its_stamp_was_taken()
    {
        var path = Copy(Sample, "Sample.w3x");
        var map = MapArchive.Open(path);
        var stamp = map.Stamp("war3map.w3u");

        // World Editor saved the map after the stamp was taken, before the save held it.
        File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(1));
        var bytes = File.ReadAllBytes(path);
        var problem = Assert.Throws<MapArchiveException>(() => map.Write([("war3map.w3u", [1, 2, 3])], stamp));
        Assert.True(problem.ChangedOnDisk);
        Assert.False(problem.Saved);
        Assert.Contains("changed on disk", problem.Message);
        Assert.Equal(bytes, File.ReadAllBytes(path));
        Assert.False(File.Exists(path + ".saving"));

        // Its time changed while the new archive was checked (the save holds the map from writes, not from that): the
        // stamp is checked again just before the replace.
        map.BeforeCheck = _ => File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddMinutes(2));
        bytes = File.ReadAllBytes(path);
        problem = Assert.Throws<MapArchiveException>(() => map.Write([("war3map.w3u", [1, 2, 3])], map.Stamp("war3map.w3u")));
        Assert.True(problem.ChangedOnDisk);
        Assert.Equal(bytes, File.ReadAllBytes(path));
        Assert.False(File.Exists(path + ".saving"));
        map.BeforeCheck = null;

        // With the stamp it has now, the save goes through.
        map.Write([("war3map.w3u", [1, 2, 3])], map.Stamp("war3map.w3u"));
        Assert.Equal([1, 2, 3], War3NetReads(path, "war3map.w3u"));
    }

    [Fact]
    public void Locked_archive_refuses_the_save()
    {
        var path = Copy(Sample, "Sample.w3x");
        var bytes = File.ReadAllBytes(path);
        var map = MapArchive.Open(path);

        // Held with no sharing at all, and held for reading only (the map can be read, but not replaced).
        var holds = new[] { (FileAccess.ReadWrite, FileShare.None), (FileAccess.Read, FileShare.Read) };
        foreach (var (access, share) in holds)
        {
            using (new FileStream(path, FileMode.Open, access, share))
            {
                var problem = Assert.Throws<MapArchiveException>(() => map.Write([("war3map.w3u", [1, 2, 3])]));
                Assert.Equal(
                    "The map is open in another program (World Editor?): close it there and save again.",
                    problem.Message);
                Assert.False(problem.Saved);
                Assert.Equal(path, problem.Path);
                Assert.False(File.Exists(path + ".saving"));
                Assert.False(File.Exists(path + ".replacing"));
            }

            Assert.Equal(bytes, File.ReadAllBytes(path));
        }

        // Once it is closed there, the save goes through.
        map.Write([("war3map.w3u", [1, 2, 3])]);
        Assert.Equal([1, 2, 3], War3NetReads(path, "war3map.w3u"));
    }

    [Fact]
    public void Stale_backup_that_cannot_be_deleted_refuses_the_save()
    {
        // A <map>.replacing left by an earlier save cut short, which cannot be deleted now: held by another program,
        // or read only (File.Replace gives it the old map's attributes).
        var path = Copy(Sample, "Sample.w3x");
        var bytes = File.ReadAllBytes(path);
        var replacing = path + ".replacing";
        var map = MapArchive.Open(path);

        File.WriteAllBytes(replacing, [1, 2, 3]);
        using (new FileStream(replacing, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var problem = Assert.Throws<MapArchiveException>(() => map.Write([("war3map.w3u", [1, 2, 3])]));
            Assert.Contains(replacing, problem.Message);
            Assert.Contains("was not saved", problem.Message);
            Assert.False(problem.Saved);
        }

        File.SetAttributes(replacing, FileAttributes.ReadOnly);
        try
        {
            var problem = Assert.Throws<MapArchiveException>(() => map.Write([("war3map.w3u", [1, 2, 3])]));
            Assert.Contains(replacing, problem.Message);
        }
        finally
        {
            File.SetAttributes(replacing, FileAttributes.Normal);
        }

        Assert.Equal(bytes, File.ReadAllBytes(path));
        Assert.False(File.Exists(path + ".saving"));
        Assert.Equal([1, 2, 3], File.ReadAllBytes(replacing));

        // One that can be deleted is: it is stale, since the map itself was just read.
        map.Write([("war3map.w3u", [1, 2, 3])]);
        Assert.False(File.Exists(replacing));
        Assert.Equal([1, 2, 3], War3NetReads(path, "war3map.w3u"));
    }

    [Fact]
    public void A_file_can_be_taken_out_and_the_game_finds_every_other_one()
    {
        // One with no known name, which the game finds only by walking over the slots before it.
        const string unlisted = "Moonwell\\hello.txt";
        var path = Path.Combine(_folder, "unlisted.w3x");
        Rebuild(Sample, path, unlisted: unlisted);
        var before = Entries(path);
        var map = MapArchive.Open(path);
        Assert.Equal(map.Read("war3map.lua")!.Length, map.Sizes()["war3map.lua"]);
        Assert.False(map.Sizes().ContainsKey(unlisted));

        var gone = map.Names.Where(name => name != "war3map.w3i" && !Specials.Contains(name)).ToList();
        map.Write([("war3map.w3a", [1, 2, 3]), ("war3map.w3q", null), .. gone.Select(name => (name, (byte[]?)null))]);

        Assert.All(gone, name => Assert.Null(map.Read(name)));
        AssertCarried([.. before.Where(entry => !gone.Contains(entry.FileName!))], Entries(path), "war3map.w3a");
        Assert.True(GameFinds(path, unlisted));
        Assert.Equal(War3NetReads(Sample, unlisted), War3NetReads(path, unlisted));
        Assert.DoesNotContain("war3map.lua", map.Names);
    }

    [Fact]
    public void Several_files_are_read_at_once()
    {
        var map = MapArchive.Open(Sample);

        var files = map.ReadAll(["war3map.lua", "WAR3MAP.W3I", "none.blp"]);

        Assert.Equal(map.Read("war3map.lua"), files["war3map.lua"]);
        Assert.Equal(map.Read("war3map.w3i"), files["war3map.w3i"]);
        Assert.Null(files["none.blp"]);
    }

    [Fact]
    public void A_name_that_no_file_of_an_archive_can_have_is_of_a_file_it_has_not()
    {
        const string hero = "war3mapImported\\\ud800.mdx"; // Half a letter.
        var map = MapArchive.Open(Copy(Sample, "Sample.w3x"));

        Assert.Null(map.Read(hero));
        Assert.Null(map.ReadImport(hero));
        Assert.Null(map.ReadAll([hero])[hero]);
        Assert.Null(map.WriteProblem(hero));
        map.Write([("a.txt", [1]), (hero, null)]);
        Assert.Equal([1], map.Read("a.txt"));
    }

    [Theory]
    [InlineData("F\u00e4rg.blp")]
    [InlineData("F\u00c4RG.blp")]
    [InlineData("F\u0151rg.blp")]
    [InlineData("10\u00b5s.wav")]
    [InlineData("\u82f1\u96c4.mdx")]
    [InlineData("\U0001f600.txt")]
    public void A_folder_is_packed_with_files_by_any_name_where_the_game_looks_for_them(string name)
    {
        var folder = Path.Combine(_folder, "Folder");
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, "war3map.w3i"), [1]);
        File.WriteAllBytes(Path.Combine(folder, name), [3]);
        var copy = Path.Combine(_folder, "Copy.w3x");

        Assert.Equal("", MapCopy.Write(MapFolder.Open(folder), [], new MapPlace(copy, Folder: false)));

        var map = MapArchive.Open(copy);
        Assert.Equal(new HashSet<string> { name, "war3map.w3i" }, map.Names.Except(Specials).ToHashSet());
        Assert.Equal([3], map.Read(name));
        Assert.True(GameFinds(copy, name));
        map.Write([(name, [4])]);
        Assert.Equal([4], MapArchive.Open(copy).Read(name));
        Assert.True(GameFinds(copy, name));
    }

    // World Editor or a file manager can put any name into a folder, also one with half a letter.
    [Fact]
    public void A_folder_is_packed_without_the_files_that_the_game_would_not_find()
    {
        const string name = "\ud800.txt";

        var folder = Path.Combine(_folder, "Folder");
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, "war3map.w3i"), [1]);
        File.WriteAllBytes(Path.Combine(folder, "Farg.blp"), [2]);
        File.WriteAllBytes(Path.Combine(folder, name), [3]);
        var copy = Path.Combine(_folder, "Copy.w3x");

        var note = MapCopy.Write(MapFolder.Open(folder), [], new MapPlace(copy, Folder: false));

        Assert.Contains(name, note, StringComparison.Ordinal);
        Assert.DoesNotContain("Farg.blp", note, StringComparison.Ordinal);
        var map = MapArchive.Open(copy);
        Assert.Equal(["Farg.blp", "war3map.w3i"], map.Names.Except(Specials).Order());
        Assert.Equal(0, map.Unnamed);
    }

    // World Editor writes a name that is not ASCII so that nothing finds the file again, and so did an earlier version of the editor.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_file_that_was_packed_where_the_game_does_not_look_is_read_and_put_right(bool byWorldEditor)
    {
        const string name = "F\u00e4rg.blp";
        var path = Made("Map.w3x", new MpqArchiveCreateOptions(), MpqFile.New(new MemoryStream([1, 2]), name), MpqFile.New(new MemoryStream([5]), "a.txt"));
        ChangeHashTable(path, table =>
        {
            Func<string, uint, uint> hash = byWorldEditor ? StormHashTable.HashOfWorldEditor : StormHashTable.HashOfLetters;
            var slot = Array.FindIndex(table, each => each.Name1 == StormHashTable.Hash(name, 0x100) && each.Name2 == StormHashTable.Hash(name, 0x200));
            var other = Array.FindIndex(table, each => each.IsEmpty);
            (table[other], table[slot]) = (table[slot] with { Name1 = hash(name, 0x100), Name2 = hash(name, 0x200) }, table[other]);
        });
        Assert.False(GameFinds(path, name));

        var map = MapArchive.Open(path);

        Assert.Equal(0, map.Unnamed);
        Assert.True(map.Has(name));
        Assert.Equal([1, 2], map.Read(name));
        Assert.Equal([1, 2], map.ReadImport(name));
        MapCopy.Write(map, [], new MapPlace(Path.Combine(_folder, "Folder"), Folder: true));
        Assert.Equal([1, 2], File.ReadAllBytes(Path.Combine(_folder, "Folder", name)));

        map.Write([("a.txt", [6])]);

        Assert.True(GameFinds(path, name));
        Assert.Equal([1, 2], MapArchive.Open(path).Read(name));
        Assert.Equal(["F\u00e4rg.blp", "a.txt"], MapArchive.Open(path).Names.Except(Specials).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("Sound\\10\u00b5s.wav")]
    [InlineData("\u0180.txt")]
    [InlineData("\u019a.txt")]
    [InlineData("\ud800.txt")]
    public void A_listed_name_that_no_file_has_keeps_no_archive_from_opening(string name)
    {
        var list = MpqFile.New(new MemoryStream(System.Text.Encoding.UTF8.GetBytes($"war3map.w3i\r\n{name}\r\nmine.txt\r\n")), "(listfile)");
        var path = Made(
            "Map.w3x",
            new MpqArchiveCreateOptions { ListFileCreateMode = MpqFileCreateMode.None },
            list,
            MpqFile.New(new MemoryStream([1]), "war3map.w3i"),
            MpqFile.New(new MemoryStream([2]), "mine.txt"));

        var map = MapArchive.Open(path);

        Assert.Equal(["mine.txt", "war3map.w3i"], map.Names.Except(Specials).Order());
        Assert.Null(map.ReadImport(name));
        Assert.False(map.Has(name));
        map.Write([("mine.txt", [3]), (name, null)]);
        Assert.Equal([3], MapArchive.Open(path).Read("mine.txt"));
    }

    // As in a map that a protector went over.
    [Fact]
    public void A_damaged_listfile_only_leaves_files_without_a_name()
    {
        var path = Path.Combine(_folder, "Map.w3x");
        Rebuild(Sample, path);
        var names = MapArchive.Open(path).Names;
        Assert.Contains(@"Moonwell\hello.txt", names);
        using (var archive = MpqArchive.Open(new MemoryStream(File.ReadAllBytes(path))))
        {
            var list = archive.GetMpqEntries("(listfile)").Single();
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Write);
            stream.Position = list.FilePosition;
            stream.Write(new byte[list.CompressedSize]);
        }

        var before = Entries(path, listed: false);

        var map = MapArchive.Open(path);

        Assert.Equal(names.Count(name => !map.Names.Contains(name)), map.Unnamed);
        Assert.True(map.Unnamed > 0);
        Assert.NotNull(map.Read("war3map.w3i"));
        map.Write([("war3map.w3u", [1, 2, 3])]);
        AssertCarried(before, Entries(path), "war3map.w3u");
        Assert.Equal(War3NetReads(Sample, @"Moonwell\hello.txt"), War3NetReads(path, @"Moonwell\hello.txt"));
    }

    [Fact]
    public void A_file_whose_name_nobody_knew_is_there_when_it_is_asked_for()
    {
        var map = MapArchive.Open(WithoutNames("Map.w3x", null, "war3map.w3i", @"war3mapImported\BTNSword.blp"));
        Assert.Equal(1, map.Unnamed);

        Assert.True(map.Has("WAR3MAPIMPORTED\\btnsword.blp"));
        Assert.True(map.Has("war3map.w3i"));
        Assert.False(map.Has(@"war3mapImported\BTNShield.blp"));
    }

    [Fact]
    public void A_folder_cannot_be_made_of_an_archive_with_a_file_for_several_languages()
    {
        var path = Made(
            "Map.w3x",
            new MpqArchiveCreateOptions(),
            MpqFile.New(new MemoryStream([1]), "war3map.w3i"),
            MpqFile.New(new MemoryStream("english"u8.ToArray()), "war3map.wts"),
            MpqFile.New(new MemoryStream("deutsch"u8.ToArray()), "war3map.wts", (MpqLocale)0x407));
        var folder = Path.Combine(_folder, "Folder");

        var refused = Assert.Throws<IOException>(() => MapCopy.Write(MapArchive.Open(path), [], new MapPlace(folder, Folder: true)));

        Assert.Contains(": 1.", refused.Message, StringComparison.Ordinal);
        Assert.False(Directory.Exists(folder));
    }

    // As StormLib packs one when it is asked to: a block more behind the file's own, with the checksum of each of them.
    [Theory]
    [InlineData(600, false)]
    [InlineData(10000, false)]
    [InlineData(600, true)]
    [InlineData(10000, true)]
    public void A_file_with_checksums_of_its_blocks_is_read_and_kept(int size, bool encrypted)
    {
        const string units = "war3map.w3u";
        for (var seed = 0; seed < 12; seed++)
        {
            var data = new byte[size];
            new Random(seed).NextBytes(data.AsSpan(0, size / 4));
            var stored = MpqFile.New(new MemoryStream(WithChecksums(data, encrypted ? StormHashTable.Hash(units, 0x300) : null)), units);
            stored.TargetFlags = MpqFileFlags.Exists;
            var path = Made($"checksums{seed}.w3x", new MpqArchiveCreateOptions(), stored, MpqFile.New(new MemoryStream([1]), "a.txt"));
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite))
            {
                StormHashTable.ChangeBlocks(stream, 0, blocks =>
                {
                    // It is the first one.
                    Assert.Equal(stored.MpqStream.Length, blocks[1]);
                    (blocks[2], blocks[3]) = ((uint)size, encrypted ? 0x84010200 : 0x84000200);
                });
            }

            var map = MapArchive.Open(path);
            Assert.Equal(data, map.Read(units));
            var before = Entries(path);

            map.Write([("a.txt", [2])]);

            AssertCarried(before, Entries(path), "a.txt");
            Assert.Equal(data, MapArchive.Open(path).Read(units));
        }
    }

    [Theory]
    [InlineData("war3map.w3grp")]
    [InlineData(@"scripts\war3map.lua")]
    [InlineData("war3mapPostProcessing.txt")]
    public void A_file_that_a_map_can_have_is_known_without_a_listfile(string name) =>
        Assert.Equal(0, MapArchive.Open(WithoutNames("Map.w3x", null, name)).Unnamed);

    [Theory]
    [InlineData(MpqFileFlags.CompressedPK)]
    [InlineData(MpqFileFlags.CompressedMulti | MpqFileFlags.FileHasMetadata)]
    [InlineData(MpqFileFlags.CompressedMulti)]
    public void A_file_that_another_tool_packed_can_be_replaced(MpqFileFlags packed)
    {
        // Bytes that cannot be made shorter are stored as they are, so under CompressedPK the file is a right one.
        var random = new byte[64];
        new Random(1).NextBytes(random);
        var script = MpqFile.New(new MemoryStream(random), "war3map.j");
        script.TargetFlags = MpqFileFlags.Exists | packed;
        var path = Made("Map.w3x", new MpqArchiveCreateOptions(), script);

        MapArchive.Open(path).Write([("war3map.j", new byte[5000])]);

        Assert.Equal(new byte[5000], MapArchive.Open(path).Read("war3map.j"));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(10)]
    [InlineData(200)]
    public async Task New_files_that_do_not_fit_beside_those_with_no_known_name_are_refused(int count)
    {
        // 64 files in 64 slots, 58 of them with names that nobody knows.
        string[] names = ["war3map.w3i", "war3map.w3e", "war3map.wpm", "war3map.doo", "war3map.j", "war3map.wts"];
        var path = WithoutNames("Map.w3x", 64, [.. names, .. Enumerable.Range(1, 58).Select(i => $"Units\\{i}.mdx")]);
        var before = File.ReadAllBytes(path);
        var map = MapArchive.Open(path);

        var refused = await Task.Run(() => Record.Exception(
            () => map.Write([.. Enumerable.Range(1, count).Select(i => ($@"war3mapImported\{i}.blp", (byte[]?)[1, 2, 3]))])))
            .WaitAsync(TimeSpan.FromSeconds(20));

        Assert.Contains("64 slots", Assert.IsType<MapArchiveException>(refused).Message);
        Assert.Equal(before, File.ReadAllBytes(path));
        Assert.Equal([path], Directory.GetFiles(_folder));
    }

    [Fact]
    public void New_files_fill_the_table_of_an_archive_with_files_of_no_known_name()
    {
        var path = WithoutNames("Map.w3x", 64, [.. Enumerable.Range(1, 40).Select(i => $"Units\\{i}.mdx")]);

        // With a (listfile) and (attributes) no slot is empty then.
        MapArchive.Open(path).Write([.. Enumerable.Range(1, 22).Select(i => ($@"war3mapImported\{i}.blp", (byte[]?)[1, 2, 3]))]);

        Assert.Equal(40, MapArchive.Open(path).Unnamed);
        Assert.Equal([1, 2, 3], MapArchive.Open(path).Read(@"war3mapImported\22.blp"));
    }

    [Fact]
    public void An_archive_with_the_largest_hash_table_can_be_saved()
    {
        var path = WithoutNames("Map.w3x", ushort.MaxValue, "war3map.w3i", @"Units\Unknown.mdx");

        MapArchive.Open(path).Write([("war3map.w3u", [1])]);

        Assert.Equal([1], War3NetReads(path, "war3map.w3u"));
        Assert.Equal([1, 2, 3], War3NetReads(path, @"Units\Unknown.mdx"));
    }

    [Fact]
    public void What_nothing_in_the_hash_table_points_at_is_no_file()
    {
        var path = WithoutNames("Map.w3x", 16, "war3map.w3i", @"Units\Unknown.mdx");
        Assert.Equal(1, MapArchive.Open(path).Unnamed);

        ChangeHashTable(path, table =>
            table[Array.FindIndex(table, slot => slot.Name == MpqHash.GetHashedFileName(@"Units\Unknown.mdx"))] = StormHashTable.Slot.Deleted);

        var map = MapArchive.Open(path);
        Assert.Equal(0, map.Unnamed);
        MapCopy.Write(map, [], new MapPlace(Path.Combine(_folder, "Copy"), Folder: true));
        map.Write([.. Enumerable.Range(1, 40).Select(i => ($@"war3mapImported\{i}.blp", (byte[]?)[1, 2, 3]))]);
        Assert.Equal([1, 2, 3], map.Read(@"war3mapImported\40.blp"));
    }

    [Fact]
    public void Shared_block_is_a_problem()
    {
        // Two hash entries that point at one block (a protector's trick): War3Net would keep only one name.
        var path = Copy(Sample, "shared.w3x");
        ShareOneBlock(path);
        using (var archive = MpqArchive.Open(path, loadListFile: true))
        {
            var blocks = archive.EnumerateHashes().Select(hash => hash.BlockIndex).ToList();
            Assert.NotEqual(blocks.Count, blocks.Distinct().Count());   // War3Net itself opens it
        }

        var problem = Assert.Throws<MapArchiveException>(() => MapArchive.Open(path));
        Assert.Contains(path, problem.Message);
        Assert.Contains("files under more than one name: 1. They share one block", problem.Message);
    }

    // As protected maps have them: the game reads the last of them, whichever comes first in the archive.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Of_several_files_of_one_name_the_one_that_the_game_reads_is_read_and_kept(bool named)
    {
        const string units = "war3map.w3u";
        var strings = named ? "war3map.wts" : "Unknown.txt";
        foreach (var blocks in new[] { new byte[] { 1, 2, 3 }, [3, 2, 1], [2, 3, 1] })
        {
            var path = Several($"several{string.Concat(blocks)}.w3x", strings, blocks);
            var map = MapArchive.Open(path);
            Assert.Equal(named ? [3] : null, map.Read("war3map.wts"));
            Assert.Equal((named ? 0 : 1, named), (map.Unnamed, map.Sizes().ContainsKey(strings)));

            map.Write([(units, [9])]);

            Assert.Equal([3], GameReads(path, strings));
            Assert.Equal([9], GameReads(path, units));
            Assert.Single(Entries(path), entry => entry.Name == MpqHash.GetHashedFileName(strings));
        }
    }

    [Fact]
    public void Several_files_of_one_name_can_be_replaced_and_taken_out()
    {
        var path = Several("replaced.w3x", "war3map.wts", [1, 2, 3]);
        var map = MapArchive.Open(path);
        Assert.Null(map.WriteProblem("war3map.wts"));
        Assert.Null(map.RemoveProblem("war3map.wts"));

        map.Write([("war3map.wts", [9])]);
        Assert.Equal([9], GameReads(path, "war3map.wts"));
        Assert.Single(Entries(path), entry => entry.FileName == "war3map.wts");

        path = Several("removed.w3x", "war3map.wts", [1, 2, 3]);
        MapArchive.Open(path).Write([("war3map.wts", null)]);
        Assert.Null(GameReads(path, "war3map.wts"));
    }

    [InstallFact]
    public void Losttemple_opens()
    {
        var path = Path.Combine(_folder, "(4)losttemple.w3m");
        using (var files = GameFiles.Open(GameInstall.Find()!))
        {
            File.WriteAllBytes(path, files.Read(@"maps\(4)losttemple.w3m", "sd")!);
        }

        var map = MapArchive.Open(path);

        Assert.True(map.IsArchive);
        Assert.Null(map.Read("war3map.w3u"));
        Assert.Equal(War3NetReads(path, "war3map.wts"), map.Read("war3map.wts"));
        Assert.NotNull(map.Read("war3map.w3i"));
        Assert.Empty(map.PreArchive);
        Assert.Contains("war3map.w3i", map.Names);

        // A save adds war3map.w3u (the map has none), keeps every other file as stored, and drops Blizzard's signature
        // after the archive.
        var before = Entries(path);
        Assert.True(new FileInfo(path).Length > BitConverter.ToUInt32(File.ReadAllBytes(path), 8));
        map.Write([("war3map.w3u", [1, 2, 3])]);
        AssertCarried(before, Entries(path), "war3map.w3u");
        Assert.Equal(new FileInfo(path).Length, BitConverter.ToUInt32(File.ReadAllBytes(path), 8));
        Assert.Equal([1, 2, 3], map.Read("war3map.w3u"));
    }

    [Fact]
    public void World_editors_own_archive_opens()
    {
        // Saved by World Editor from the template map with no object edits (File > Save Map As): no object files.
        var path = Copy(WorldEditorArchive, "ObjectEditorTest.w3x");
        var bytes = File.ReadAllBytes(path);
        var map = MapArchive.Open(path);

        // The MPQ header is the first thing in the file: this World Editor writes no 512-byte HM3W header before it.
        Assert.Equal("MPQ\x1A"u8.ToArray(), bytes[..4]);
        Assert.Empty(map.PreArchive);
        Assert.Equal(16634, bytes.Length);
        Assert.Equal(32u, BitConverter.ToUInt32(bytes, 4));
        Assert.Equal((uint)bytes.Length, BitConverter.ToUInt32(bytes, 8));
        Assert.Equal(3, BitConverter.ToUInt16(bytes, 14));

        // Its seventeen files by name, besides (listfile) and (attributes).
        string[] expected =
        [
            "conversation.json", "war3map.doo", "war3map.lua", "war3map.mmp", "war3map.shd", "war3map.w3c",
            "war3map.w3e", "war3map.w3grp", "war3map.w3i", "war3map.w3l", "war3map.w3r", "war3map.wct", "war3map.wpm",
            "war3map.wtg", "war3map.wts", "war3mapMap.blp", "war3mapUnits.doo",
        ];
        Assert.Equal(
            expected.Order(StringComparer.Ordinal),
            map.Names.Where(name => !Specials.Contains(name)).Order(StringComparer.Ordinal));
        Assert.Contains("(listfile)", map.Names);
        Assert.Contains("(attributes)", map.Names);

        // No read-only kind (no object or strings file under another locale), and what the app reads is what War3Net
        // reads: the strings file, and no object file at all.
        foreach (var name in MapStore.ObjectAndStringFiles)
        {
            Assert.Null(map.WriteProblem(name));
            Assert.Equal(War3NetReads(path, name), map.Read(name));
            Assert.Equal(name == "war3map.wts", map.Read(name) is not null);
        }

        // The strings file is the template's own, with the byte order mark World Editor writes.
        var strings = map.Read("war3map.wts")!;
        Assert.Equal(176, strings.Length);
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, strings[..3]);
        Assert.Contains("Moonwell Template", System.Text.Encoding.UTF8.GetString(strings));

        // Files the app does not read at open are read when asked for.
        foreach (var name in new[] { "war3map.w3i", "war3map.lua", "war3map.w3e", "war3mapMap.blp" })
        {
            Assert.Equal(War3NetReads(path, name), map.Read(name));
        }

        Assert.IsType<MapArchive>(MapStore.Open(path));
    }

    [Fact]
    public void World_editors_own_archive_saves_every_file_as_it_was()
    {
        var path = Copy(WorldEditorArchive, "ObjectEditorTest.w3x");
        var before = Entries(path);
        var map = MapArchive.Open(path);
        var names = map.Names.Where(name => !Specials.Contains(name)).Order(StringComparer.Ordinal).ToList();
        var read = names.ToDictionary(name => name, name => map.Read(name)!);
        Assert.Equal(17, names.Count);

        // A war3map.w3u the archive did not have (the heavy folder fixture's) and a changed war3map.wts.
        var units = Fixtures.Bytes("we-heavy/war3map.w3u");
        byte[] strings = [.. read["war3map.wts"], .. "STRING 7\r\n{\r\nChanged\r\n}\r\n\r\n"u8];
        map.Write([("war3map.w3u", units), ("war3map.wts", strings)]);

        // Every other file is carried as stored (same flags, same bytes), and reads the same.
        var after = Entries(path);
        AssertCarried(before, after, "war3map.w3u", "war3map.wts");
        Assert.Equal(
            before.Single(entry => entry.FileName == "war3map.wts").Flags,
            after.Single(entry => entry.FileName == "war3map.wts").Flags);
        var reopened = MapArchive.Open(path);
        Assert.Equal(units, reopened.Read("war3map.w3u"));
        Assert.Equal(strings, reopened.Read("war3map.wts"));
        foreach (var (name, original) in read.Where(file => file.Key != "war3map.wts"))
        {
            Assert.True(original.AsSpan().SequenceEqual(reopened.Read(name)), $"{name} changed");
        }

        // Every name is still listed, with the new file; the MPQ header is still the first thing in the file.
        Assert.Equal(
            names.Append("war3map.w3u").Order(StringComparer.Ordinal),
            reopened.Names.Where(name => !Specials.Contains(name)).Order(StringComparer.Ordinal));
        Assert.Empty(reopened.PreArchive);
        var saved = File.ReadAllBytes(path);
        Assert.Equal("MPQ\x1A"u8.ToArray(), saved[..4]);
        Assert.Equal((uint)saved.Length, BitConverter.ToUInt32(saved, 8));
        Assert.Equal(3, BitConverter.ToUInt16(saved, 14));
        Assert.False(File.Exists(path + ".saving"));
        Assert.False(File.Exists(path + ".replacing"));
    }

    [Fact]
    public void Block_size_is_kept()
    {
        // Saved with War3Net's default block size, 7 of these files would be compressed again (the spike).
        var path = Path.Combine(_folder, "blocks.w3x");
        Rebuild(Sample, path, blockSize: 4);
        var before = Entries(path);

        MapArchive.Open(path).Write([("war3map.w3u", [1, 2, 3])]);

        Assert.Equal(4, BitConverter.ToUInt16(File.ReadAllBytes(path), 14));
        AssertCarried(before, Entries(path), "war3map.w3u");
    }

    [Fact]
    public void Stamp_changes_when_the_file_does()
    {
        var path = Copy(Sample, "Sample.w3x");
        var time = new DateTime(2001, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        File.SetLastWriteTimeUtc(path, time);
        var map = MapArchive.Open(path);
        var stamp = map.Stamp("war3map.w3u");

        Assert.Equal(stamp, map.Stamp("war3map.w3u"));

        // A later write time.
        File.SetLastWriteTimeUtc(path, time.AddSeconds(1));
        Assert.NotEqual(stamp, map.Stamp("war3map.w3u"));

        // The same write time, but another length.
        File.AppendAllText(path, "x");
        File.SetLastWriteTimeUtc(path, time);
        Assert.NotEqual(stamp, map.Stamp("war3map.w3u"));

        // Another archive in its place: what is read follows the file on disk.
        var other = Path.Combine(_folder, "other.w3x");
        using (var w3u = new MemoryStream([1, 2, 3]))
        using (MpqArchive.Create(other, [MpqFile.New(w3u, "war3map.w3u")], new MpqArchiveCreateOptions()))
        {
        }

        File.Copy(other, path, true);
        Assert.Equal([1, 2, 3], map.Read("war3map.w3u"));
        Assert.Null(map.Read("war3map.wts"));

        File.Delete(path);
        Assert.NotEqual(stamp, map.Stamp("war3map.w3u"));
    }

    // A file as an archive with blocks of 4096 bytes stores it, packed with zlib, and with a last block for the checksums of the others.
    private static byte[] WithChecksums(byte[] data, uint? key)
    {
        var blocks = data.Chunk(4096).Select(block =>
        {
            using var packed = new MemoryStream();
            packed.WriteByte(2);
            using (var zlib = new System.IO.Compression.ZLibStream(packed, System.IO.Compression.CompressionLevel.Optimal, leaveOpen: true))
            {
                zlib.Write(block);
            }

            return packed.ToArray();
        }).ToList();
        var checksums = blocks.SelectMany(block => BitConverter.GetBytes(Adler32(block))).ToArray();
        var starts = new List<uint> { (uint)((blocks.Count + 2) * 4) };
        foreach (var block in blocks.Append(checksums))
        {
            starts.Add(starts[^1] + (uint)block.Length);
        }

        return
        [
            .. key is { } seed ? StormHashTable.Encrypted([.. starts], seed - 1) : starts.SelectMany(BitConverter.GetBytes),
            .. blocks.SelectMany((block, index) => key is { } other ? Encrypted(block, other + (uint)index) : block),
            .. checksums,
        ];

        // What is left behind the last whole number is not encrypted.
        static byte[] Encrypted(byte[] block, uint key)
        {
            var numbers = new uint[block.Length / 4];
            Buffer.BlockCopy(block, 0, numbers, 0, numbers.Length * 4);
            return [.. StormHashTable.Encrypted(numbers, key), .. block[(numbers.Length * 4)..]];
        }

        static uint Adler32(byte[] block)
        {
            var (low, high) = (1u, 0u);
            foreach (var each in block)
            {
                low = (low + each) % 65521;
                high = (high + low) % 65521;
            }

            return (high << 16) | low;
        }
    }

    // An archive with some files that have three bytes each, and without a list of their names.
    private string WithoutNames(string archive, ushort? slots, params string[] names) => Made(
        archive,
        new MpqArchiveCreateOptions
        {
            HashTableSize = slots,
            ListFileCreateMode = MpqFileCreateMode.None,
            AttributesCreateMode = MpqFileCreateMode.None,
        },
        [.. names.Select(name => MpqFile.New(new MemoryStream([1, 2, 3]), name))]);

    // An archive with three files of one name, which hold 1, 2 and 3 in the order that the game finds them, and come in it in the order
    // given.
    private string Several(string archive, string name, byte[] blocks)
    {
        var path = WithoutNames(archive, 64, "war3map.w3i", "war3map.w3u");
        string Other(byte each) => each == 1 ? name : $"other{each}";
        using (var memory = new MemoryStream())
        {
            using (var old = MpqArchive.Open(new MemoryStream(File.ReadAllBytes(path)), loadListFile: true))
            {
                var builder = new MpqArchiveBuilder(old);
                foreach (var each in blocks)
                {
                    builder.AddFile(MpqFile.New(new MemoryStream([each]), Other(each)), MpqFileFlags.Exists);
                }

                var options = new MpqArchiveCreateOptions
                {
                    HashTableSize = 64,
                    ListFileCreateMode = MpqFileCreateMode.None,
                    AttributesCreateMode = MpqFileCreateMode.None,
                };
                builder.SaveTo(memory, options, leaveOpen: true);
            }

            File.WriteAllBytes(path, memory.ToArray());
        }

        ChangeHashTable(path, table =>
        {
            var first = StormHashTable.Find(table, name, 0, table.Length);
            var free = first;
            foreach (var each in new byte[] { 2, 3 })
            {
                var from = StormHashTable.Find(table, Other(each), 0, table.Length);
                while (!table[free].IsEmpty)
                {
                    free = (free + 1) % table.Length;
                }

                table[free] = table[first] with { Block = table[from].Block };
                table[from] = StormHashTable.Slot.Deleted;
            }
        });
        return path;
    }

    // What the game reads by a name: the last file of it, from the slot that the name hashes to, forward to the first empty one.
    private static byte[]? GameReads(string path, string name)
    {
        using var stream = new MemoryStream(File.ReadAllBytes(path));
        var table = StormHashTable.Read(stream, 0);
        using var archive = MpqArchive.Open(stream);
        byte[]? read = null;
        for (var slot = (int)(StormHashTable.Hash(name, 0) & (uint)(table.Length - 1)); !table[slot].IsEmpty; slot = (slot + 1) % table.Length)
        {
            if (table[slot].Name == MpqHash.GetHashedFileName(name) && table[slot].IsLive)
            {
                using var file = archive.OpenFile(archive[(int)table[slot].Block]);
                using var bytes = new MemoryStream();
                file.CopyTo(bytes);
                read = bytes.ToArray();
            }
        }

        return read;
    }

    private string Made(string name, MpqArchiveCreateOptions options, params MpqFile[] files)
    {
        var path = Path.Combine(_folder, name);
        using var archive = new MemoryStream();
        MpqArchive.Create(archive, files, options, leaveOpen: true).Dispose();
        File.WriteAllBytes(path, archive.ToArray());
        return path;
    }

    // Copies a file into this test's folder.
    private string Copy(string source, string name)
    {
        var path = Path.Combine(_folder, name);
        File.Copy(source, path);
        return path;
    }

    // No program holds the file: it can be taken with no sharing and cut to nothing (which a memory-mapped view left
    // open by War3Net would refuse).
    private static void AssertFree(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        stream.SetLength(0);
    }

    // The specials War3Net writes anew in every save.
    private static readonly string[] Specials = ["(listfile)", "(attributes)", "(signature)"];

    /// <summary>One hash entry of an archive, as the file on disk holds it.</summary>
    /// <param name="Name">The file name's hash (what the archive itself keeps of a name).</param>
    /// <param name="Locale">The entry's locale.</param>
    /// <param name="FileName">The name, when War3Net knows it.</param>
    /// <param name="Flags">The block's flags.</param>
    /// <param name="Stored">The block's bytes as stored: compressed, maybe encrypted.</param>
    /// <param name="Data">The file's bytes, decompressed; null when War3Net cannot read them.</param>
    private sealed record Entry(
        ulong Name, MpqLocale Locale, string? FileName, MpqFileFlags Flags, byte[] Stored, byte[]? Data);

    // Every hash entry of an archive, with the names the app knows.
    private static List<Entry> Entries(string path, bool listed = true)
    {
        var bytes = File.ReadAllBytes(path);
        using var archive = MpqArchive.Open(new MemoryStream(bytes), loadListFile: listed);
        archive.AddFileNames(MapArchive.KnownNames);
        var entries = new List<Entry>();
        foreach (var hash in archive.EnumerateHashes().Where(hash => hash.BlockIndex < archive.Count))
        {
            var block = archive[(int)hash.BlockIndex];
            var stored = bytes.AsSpan((int)block.FilePosition, (int)block.CompressedSize).ToArray();
            entries.Add(new Entry(hash.Name, hash.Locale, block.FileName, block.Flags, stored, Unpacked(block)));
        }

        return entries;

        byte[]? Unpacked(MpqEntry block)
        {
            try
            {
                using var stream = archive.OpenFile(block);
                if (!stream.CanRead)
                {
                    return null;
                }

                var memory = new MemoryStream();
                stream.CopyTo(memory);
                return memory.ToArray();
            }
            catch (Exception)
            {
                return null;
            }
        }
    }

    // Every entry of before, other than the written files and the specials, is in after with the same flags and the
    // same stored bytes; after has no other entries than those and the written files.
    private static void AssertCarried(List<Entry> before, List<Entry> after, params string[] written)
    {
        var writtenHashes = written.Select(MpqHash.GetHashedFileName).ToHashSet();
        var specialHashes = Specials.Select(MpqHash.GetHashedFileName).ToHashSet();
        var carried = before.Where(entry => !specialHashes.Contains(entry.Name) && !writtenHashes.Contains(entry.Name))
            .ToList();
        foreach (var old in carried)
        {
            var now = after.Single(entry => entry.Name == old.Name && entry.Locale == old.Locale);
            Assert.Equal(old.Flags, now.Flags);
            Assert.True(old.Stored.AsSpan().SequenceEqual(now.Stored), $"{old.FileName ?? $"{old.Name:X16}"} changed");
        }

        Assert.Equal(carried.Count + written.Length, after.Count(entry => !specialHashes.Contains(entry.Name)));
    }

    // Changes one byte of a file's stored bytes in an archive (MPQ header at 0): the middle one or the last one.
    private static void Spoil(string path, string name, bool middle)
    {
        var bytes = File.ReadAllBytes(path);
        int position;
        using (var archive = MpqArchive.Open(new MemoryStream(bytes), loadListFile: true))
        {
            var block = archive.GetMpqEntries(name).First();
            position = (int)(block.FilePosition + (middle ? block.CompressedSize / 2 : block.CompressedSize - 1));
        }

        bytes[position] ^= 0xFF;
        File.WriteAllBytes(path, bytes);
    }

    // Adds a file to an archive (MPQ header at 0), keeping every other file as it is.
    private static void AddFile(string path, string name)
    {
        using var memory = new MemoryStream();
        using (var archive = MpqArchive.Open(new MemoryStream(File.ReadAllBytes(path)), loadListFile: true))
        {
            var builder = new MpqArchiveBuilder(archive);
            builder.AddFile(MpqFile.New(new MemoryStream([1, 2, 3]), name));
            builder.SaveTo(memory, leaveOpen: true);
        }

        File.WriteAllBytes(path, memory.ToArray());
    }

    // Writes source's files into a new archive at target, as the spike did: optionally one file left out of
    // (listfile), one file stored with other flags, another block size than War3Net's default (3), and a
    // (signature) file (72 bytes, as a weak signature is).
    private static void Rebuild(
        string source,
        string target,
        string? unlisted = null,
        (string Name, MpqFileFlags Flags)? flags = null,
        ushort blockSize = 3,
        bool signature = false)
    {
        using var original = MpqArchive.Open(new MemoryStream(File.ReadAllBytes(source)), loadListFile: true);
        List<string> listed;
        using (var reader = new StreamReader(original.OpenFile("(listfile)")))
        {
            listed = [.. reader.ReadToEnd().Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)];
        }

        var files = new List<MpqFile>();
        foreach (var name in listed.Where(name => !Specials.Contains(name) && original.FileExists(name)))
        {
            var memory = new MemoryStream();
            using (var stream = original.OpenFile(name))
            {
                stream.CopyTo(memory);
            }

            memory.Position = 0;
            var file = MpqFile.New(memory, name);
            file.TargetFlags = flags is { } other && other.Name == name
                ? other.Flags
                : original.GetMpqEntries(name).First().Flags & ~MpqFileFlags.Garbage;
            files.Add(file);
        }

        var listText = string.Join("\r\n", listed.Where(name => name != unlisted)) + "\r\n";
        var listFile = MpqFile.New(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(listText)), "(listfile)");
        listFile.TargetFlags = MpqFileFlags.Exists | MpqFileFlags.CompressedMulti | MpqFileFlags.Encrypted
            | MpqFileFlags.BlockOffsetAdjustedKey;
        files.Add(listFile);
        if (signature)
        {
            var signatureFile = MpqFile.New(new MemoryStream(new byte[72]), "(signature)");
            signatureFile.TargetFlags = MpqFileFlags.Exists;
            files.Add(signatureFile);
        }

        var options = new MpqArchiveCreateOptions
        {
            ListFileCreateMode = MpqFileCreateMode.None,
            AttributesCreateMode = MpqFileCreateMode.Overwrite,
            AttributesFlags = AttributesFlags.Crc32,
            BlockSize = blockSize,
            SignatureCreateMode = signature ? MpqFileCreateMode.None : null,
        };

        using var archive = new MemoryStream();
        MpqArchive.Create(archive, files, options, leaveOpen: true).Dispose();
        File.WriteAllBytes(target, archive.ToArray());
    }

    // A file's bytes as War3Net reads them from the archive, or null when it has none.
    private static byte[]? War3NetReads(string path, string name)
    {
        using var archive = MpqArchive.Open(new MemoryStream(File.ReadAllBytes(path)), loadListFile: true);
        if (!archive.TryOpenFile(name, out var stream))
        {
            return null;
        }

        using (stream)
        {
            var memory = new MemoryStream();
            stream.CopyTo(memory);
            return memory.ToArray();
        }
    }

    // Moves a file's hash entry in an archive (MPQ header at 0) to just past three entries War3Net leaves out of the
    // table it writes: from the slot its name hashes to, the first three slots free (empty or deleted) get a deleted
    // entry, the archive's (signature) entry and an entry that points at no block, and the fourth the file's entry.
    // The slots the file and (signature) left get a deleted entry, so no other file's chain is cut. Returns the
    // three slots.
    private static int[] ChainPastDroppedEntries(string path, string name)
    {
        var dropped = Array.Empty<int>();
        ChangeHashTable(path, table =>
        {
            var file = Array.FindIndex(table, slot => slot.Name == MpqHash.GetHashedFileName(name));
            var signature = Array.FindIndex(table, slot => slot.Name == MpqHash.GetHashedFileName("(signature)"));
            Assert.True(file >= 0 && signature >= 0);
            var (fileEntry, signatureEntry) = (table[file], table[signature]);
            table[file] = StormHashTable.Slot.Deleted;
            table[signature] = StormHashTable.Slot.Deleted;

            var home = (int)(StormHashTable.Hash(name, 0) & (uint)(table.Length - 1));
            var free = Enumerable.Range(0, table.Length)
                .Select(step => (home + step) % table.Length)
                .Where(slot => !table[slot].IsLive)
                .Take(4)
                .ToArray();
            table[free[0]] = StormHashTable.Slot.Deleted;
            table[free[1]] = signatureEntry;
            table[free[2]] = new StormHashTable.Slot(
                StormHashTable.Hash("no block", 0x100), StormHashTable.Hash("no block", 0x200), 0, 0x7FFFFFFF);
            table[free[3]] = fileEntry;
            dropped = free[..3];
        });

        return dropped;
    }

    // Moves a file's hash entry in an archive (MPQ header at 0) to the nearest empty slot before the one its name
    // hashes to: War3Net still finds it (it searches the whole table), the game does not (it stops at the first empty
    // slot after the home). The slot it left gets a deleted entry.
    private static void MoveOutOfReach(string path, string name)
    {
        ChangeHashTable(path, table =>
        {
            var file = Array.FindIndex(table, slot => slot.Name == MpqHash.GetHashedFileName(name));
            var entry = table[file];
            table[file] = StormHashTable.Slot.Deleted;
            var home = (int)(StormHashTable.Hash(name, 0) & (uint)(table.Length - 1));
            var before = Enumerable.Range(1, table.Length - 1)
                .Select(back => (home - back + table.Length) % table.Length)
                .First(slot => table[slot].IsEmpty);
            table[before] = entry;
        });
    }

    // Whether the game would find a file (neutral locale) in an archive (MPQ header at 0): from the slot its name
    // hashes to, forward to the first empty slot.
    private static bool GameFinds(string path, string name)
    {
        using var stream = File.OpenRead(path);
        var blocks = new byte[4];
        stream.Position = 28;
        stream.ReadExactly(blocks);
        return StormHashTable.Find(StormHashTable.Read(stream, 0), name, 0, BitConverter.ToInt32(blocks)) >= 0;
    }

    // Points the second live hash entry of an archive (MPQ header at 0) at the first one's block.
    private static void ShareOneBlock(string path)
    {
        ChangeHashTable(path, table =>
        {
            var live = Enumerable.Range(0, table.Length).Where(slot => table[slot].IsLive).ToList();
            table[live[1]] = table[live[1]] with { Block = table[live[0]].Block };
        });
    }

    // Changes the hash table of an archive (MPQ header at 0), decrypted, and writes it back encrypted.
    private static void ChangeHashTable(string path, Action<StormHashTable.Slot[]> change)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite);
        var table = StormHashTable.Read(stream, 0);
        change(table);
        StormHashTable.Write(stream, 0, table);
    }
}
