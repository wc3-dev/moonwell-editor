namespace MoonwellEditor.Session.Tests;

/// <summary>Saving a map in an archive (<c>.w3x</c>), and the errors a save can meet there.</summary>
public sealed class ArchiveSaveTests
{
    private const string Units = "war3map.w3u";
    private const string Skin = "war3mapSkin.w3u";

    [Fact]
    public void A_save_writes_the_changed_files_and_leaves_the_rest_as_they_were()
    {
        using var files = TempMap.OfArchive();
        var before = Contents(files.Map);
        var map = TextMap.Open(files, Units, Skin);

        map.Text(Units).Set("one");
        map.Text(Skin).Set("two");
        var report = map.Save();

        Assert.Equal([Units, Skin], report.Written);
        Assert.Equal("", report.Note);
        Assert.False(map.Dirty());
        var after = Contents(files.Map);
        Assert.Equal(before.Keys.Order(), after.Keys.Order());
        Assert.Equal("one"u8.ToArray(), after[Units]);
        Assert.Equal("two"u8.ToArray(), after[Skin]);
        Assert.All(
            before.Where(file => !report.Written.Contains(file.Key)),
            file => Assert.True(file.Value.AsSpan().SequenceEqual(after[file.Key]), $"{file.Key} changed"));

        // Nothing is left beside the map but its backups; a save with nothing to write makes none.
        Assert.Equal(
            ["Sample.w3x", "Sample.w3x.backup"],
            Directory.GetFileSystemEntries(files.Folder).Select(Path.GetFileName).Order());
        var empty = map.Save();
        Assert.Empty(empty.Written);
        Assert.Equal("", empty.Backup);
        Assert.Single(Directory.GetDirectories(files.Map + ".backup"));

        // The archive changed on disk (World Editor saved it): the save is refused.
        map.Text(Units).Set("three");
        SavedElsewhere(files, Units);
        Assert.Equal(MapError.ChangedOnDisk, TextMap.Refused(() => map.Save()));
    }

    [Fact]
    public void A_refused_save_of_a_read_only_map_leaves_no_backup()
    {
        using var files = TempMap.OfArchive();
        var map = TextMap.Open(files, Units);
        map.Text(Units).Set("one");
        File.SetAttributes(files.Map, FileAttributes.ReadOnly);
        try
        {
            Assert.Equal(MapError.MapFile, TextMap.Refused(() => map.Save()));

            Assert.Empty(Directory.GetDirectories(files.Map + ".backup"));
        }
        finally
        {
            // Or the folder of the test could not be deleted.
            foreach (var file in Directory.GetFiles(files.Root, "*", SearchOption.AllDirectories))
            {
                File.SetAttributes(file, FileAttributes.Normal);
            }
        }
    }

    [Fact]
    public void An_archive_with_the_same_files_is_not_changed_on_disk()
    {
        using var files = TempMap.OfArchive();
        var map = TextMap.Open(files, Units);

        // Written again as it was, as a copy or a sync does.
        map.Text(Units).Set("one");
        File.SetLastWriteTimeUtc(files.Map, DateTime.UtcNow.AddMinutes(1));
        Assert.Equal([Units], map.Save().Written);

        // Another program changed a file no part read: the save keeps that change.
        map.Text(Units).Set("two");
        SavedElsewhere(files, Skin);
        Assert.Equal([Units], map.Save().Written);
        var after = Contents(files.Map);
        Assert.Equal("two"u8.ToArray(), after[Units]);
        Assert.Equal("elsewhere"u8.ToArray(), after[Skin]);
    }

    [Fact]
    public void The_backup_holds_the_previous_archive_and_five_are_kept()
    {
        using var files = TempMap.OfArchive();
        var backups = files.Map + ".backup";
        var oldest = Path.Combine(backups, "2000-01-01 00-00-00");
        Directory.CreateDirectory(oldest);
        var map = TextMap.Open(files, Units);

        // Seven saves, many in the same second: each backup holds the whole archive as it was before that save, named
        // with .bak after the map's own name.
        var made = new List<string>();
        for (var i = 0; i < 7; i++)
        {
            map.Text(Units).Set($"save {i}");
            var previous = File.ReadAllBytes(files.Map);
            var report = map.Save();
            Assert.Equal(backups, Path.GetDirectoryName(report.Backup));
            var copy = Assert.Single(Directory.GetFiles(report.Backup));
            Assert.Equal("Sample.w3x.bak", Path.GetFileName(copy));   // not a map the game's list shows
            Assert.Equal(previous, File.ReadAllBytes(copy));
            made.Add(report.Backup);
        }

        Assert.Equal(7, made.Distinct().Count());
        Assert.Equal(5, Directory.GetDirectories(backups).Length);
        Assert.False(Directory.Exists(oldest));
        Assert.False(Directory.Exists(made[0]));
        Assert.False(Directory.Exists(made[1]));
        Assert.All(made.Skip(2), folder => Assert.True(Directory.Exists(folder), folder));
    }

    [Fact]
    public void Saved_although_the_replace_reported_an_error_is_a_save_with_a_note()
    {
        // Win32's ReplaceFile fails half way with the map gone (1176): the checked new archive is put in its place.
        using var files = TempMap.OfArchive();
        var store = MapArchive.Open(files.Map);
        store.ReplaceFile = (_, target, _) =>
        {
            File.Delete(target);
            throw new IOException("Simulated", unchecked((int)0x80070498));
        };
        var map = TextMap.Open(store, Units);
        map.Text(Units).Set("one");

        var report = map.Save();

        Assert.Equal([Units], report.Written);
        Assert.Contains("was saved", report.Note);
        Assert.True(Directory.Exists(report.Backup));
        Assert.False(map.Dirty());
        Assert.Equal("one", TextMap.Open(files, Units).Text(Units).Text);

        // What is on disk is now what was written: the next save is not taken for a change there.
        store.ReplaceFile = File.Replace;
        map.Text(Units).Set("two");
        var next = map.Save();
        Assert.Equal([Units], next.Written);
        Assert.Equal("", next.Note);
        Assert.Equal("two", TextMap.Open(files, Units).Text(Units).Text);
    }

    [Fact]
    public void A_failed_save_keeps_the_edits_unsaved()
    {
        using var files = TempMap.OfArchive();
        var bytes = File.ReadAllBytes(files.Map);
        var map = TextMap.Open(files, Units);
        map.Text(Units).Set("one");

        // World Editor holds the map: it can be read, not replaced.
        using (new FileStream(files.Map, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var problem = Assert.Throws<RefusedException>(() => map.Save());
            Assert.Equal(MapError.MapFile, problem.Code);
            Assert.Equal(
                "The map is open in another program (World Editor?): close it there and save again.", problem.Message);
        }

        Assert.True(map.Dirty());
        Assert.Equal(bytes, File.ReadAllBytes(files.Map));

        // The backup of a save that left the map as it was is not kept (it would push out the older ones).
        Assert.Empty(Directory.GetDirectories(files.Map + ".backup"));

        // Once it is closed there, the save goes through.
        Assert.Equal([Units], map.Save().Written);
        Assert.False(map.Dirty());
        Assert.Single(Directory.GetDirectories(files.Map + ".backup"));
        Assert.Equal("one", TextMap.Open(files, Units).Text(Units).Text);
    }

    [Fact]
    public void A_failed_save_keeps_its_backup_unless_the_map_is_known_to_be_as_it_was()
    {
        // The save fails, and then the map cannot be read: whether it is as it was is not known, so the backup stays.
        using var files = TempMap.OfArchive();
        var store = new FailingStore(MapArchive.Open(files.Map));
        var map = TextMap.Open(store, Units);
        map.Text(Units).Set("one");
        store.FailWrite = () => store.FailStamp = true;
        Assert.Equal(MapError.MapFile, TextMap.Refused(() => map.Save()));
        Assert.Single(Directory.GetDirectories(files.Map + ".backup"));
        Assert.True(map.Dirty());

        // Readable again and as it was: the next save goes through.
        store.FailStamp = false;
        store.FailWrite = null;
        Assert.Equal([Units], map.Save().Written);
        Assert.Equal(2, Directory.GetDirectories(files.Map + ".backup").Length);

        // The save fails and the map on disk is not as it was (another program wrote it meanwhile): the backup stays, and
        // the next save is refused as changed on disk.
        map.Text(Units).Set("two");
        store.FailWrite = () => SavedElsewhere(files, Units);
        Assert.Equal(MapError.MapFile, TextMap.Refused(() => map.Save()));
        Assert.Equal(3, Directory.GetDirectories(files.Map + ".backup").Length);
        store.FailWrite = null;
        Assert.Equal(MapError.ChangedOnDisk, TextMap.Refused(() => map.Save()));
    }

    [Fact]
    public void An_archive_changed_after_the_save_checked_it_is_refused_as_changed_on_disk()
    {
        // World Editor saves the map after the save checked its stamp, before the archive's write holds it.
        using var files = TempMap.OfArchive();
        var store = new FailingStore(MapArchive.Open(files.Map));
        var map = TextMap.Open(store, Units);
        map.Text(Units).Set("one");
        store.BeforeWrite = () => SavedElsewhere(files, Units);

        Assert.Equal(MapError.ChangedOnDisk, TextMap.Refused(() => map.Save()));
        Assert.Equal("elsewhere"u8.ToArray(), Contents(files.Map)[Units]);
        Assert.True(map.Dirty());
        store.BeforeWrite = null;
        Assert.Equal(MapError.ChangedOnDisk, TextMap.Refused(() => map.Save()));
    }

    [Fact]
    public void An_archive_moved_away_is_changed_on_disk()
    {
        using var files = TempMap.OfArchive();
        var map = TextMap.Open(files, Units);
        map.Text(Units).Set("one");
        File.Move(files.Map, files.Map + ".moved");

        Assert.Equal(MapError.ChangedOnDisk, TextMap.Refused(() => map.Save()));

        Assert.True(map.Dirty());
        Assert.Equal("one", map.Text(Units).Text);
    }

    // Another program, such as World Editor, saves the archive with another text in one of its files.
    private static void SavedElsewhere(TempMap files, string name) =>
        MapArchive.Open(files.Map).Write([(name, "elsewhere"u8.ToArray())]);

    // Every named file of an archive and its bytes, but the archive's own files, which every save writes anew.
    private static Dictionary<string, byte[]> Contents(string path)
    {
        var archive = MapArchive.Open(path);
        return archive.Names
            .Where(name => name is not ("(listfile)" or "(attributes)" or "(signature)"))
            .ToDictionary(name => name, name => archive.Read(name)!, StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// A map archive whose write fails (after running <see cref="FailWrite"/>) while that is set, and whose stamp cannot be
    /// read while <see cref="FailStamp"/> is true.
    /// </summary>
    private sealed class FailingStore(MapArchive archive) : IMapStore
    {
        public Action? FailWrite { get; set; }

        public Action? BeforeWrite { get; set; }

        public bool FailStamp { get; set; }

        public string Path => archive.Path;

        public bool IsArchive => true;

        public byte[]? Read(string name) => archive.Read(name);

        public string? WriteProblem(string name) => archive.WriteProblem(name);

        public void Write(IReadOnlyList<(string Name, byte[]? Bytes)> files, string? stamp = null)
        {
            if (FailWrite is { } fail)
            {
                fail();
                throw new IOException("Simulated");
            }

            BeforeWrite?.Invoke();
            archive.Write(files, stamp);
        }

        public string Stamp(string name) =>
            FailStamp ? throw new IOException("Simulated: the map cannot be read") : archive.Stamp(name);
    }
}
