using System.Text;

namespace MoonwellEditor.Session.Tests;

/// <summary>Saving a map in a folder.</summary>
public sealed class SaveTests
{
    private static readonly DateTime Old = new(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Save_writes_only_changed_files_after_a_backup_of_them()
    {
        using var files = TextMap.Folder("a", "b", "c");
        foreach (var path in Directory.GetFiles(files.Folder))
        {
            File.SetLastWriteTimeUtc(path, Old);
        }

        var map = TextMap.Open(files, "a", "b", "new");
        map.Text("a").Set("new");
        map.Text("b").Set("new");
        map.Text("b").Set("old");
        map.Text("new").Set("made");

        var report = map.Save();

        Assert.Equal(["a", "new"], report.Written);
        Assert.Equal("", report.Note);
        Assert.Equal(
            ["a: new", "b: old", "c: old", "new: made"],
            Directory.GetFiles(files.Folder).Select(path => $"{Path.GetFileName(path)}: {File.ReadAllText(path)}"));
        Assert.Equal(Old, File.GetLastWriteTimeUtc(files.File("b")));
        Assert.Equal(Old, File.GetLastWriteTimeUtc(files.File("c")));

        // The backup sits beside the map and holds the replaced file as it was.
        Assert.Equal(files.Folder + ".backup", Path.GetDirectoryName(report.Backup));
        var backedUp = Assert.Single(Directory.GetFiles(report.Backup));
        Assert.Equal(("a", "old"), (Path.GetFileName(backedUp), File.ReadAllText(backedUp)));
    }

    [Fact]
    public void A_save_of_new_files_only_has_nothing_to_back_up()
    {
        using var files = TextMap.Folder();
        var map = TextMap.Open(files, "a");
        map.Text("a").Set("made");

        var report = map.Save();

        Assert.Equal(["a"], report.Written);
        Assert.Equal("", report.Backup);
        Assert.False(Directory.Exists(files.Folder + ".backup"));
    }

    [Fact]
    public void After_a_save_nothing_is_unsaved_and_undo_still_works()
    {
        using var files = TextMap.Folder("a");
        var map = TextMap.Open(files, "a");
        map.Text("a").Set("new");
        Assert.True(map.Dirty());
        var told = 0;
        map.Changed += () => told++;

        map.Save();
        Assert.False(map.Dirty());
        Assert.Equal(1, told);
        Assert.Empty(map.Save().Written);

        // Undo after a save is an edit like any other.
        Assert.True(map.Undo());
        Assert.True(map.Dirty());
        Assert.Equal(["a"], map.Save().Written);
        Assert.False(map.Dirty());
        Assert.Equal("old", File.ReadAllText(files.File("a")));
        Assert.True(map.Redo());
        Assert.True(map.Dirty());
    }

    [Fact]
    public void Backup_keeps_ten()
    {
        using var files = TextMap.Folder("a");
        var backups = files.Folder + ".backup";
        var oldest = Path.Combine(backups, "2000-01-01 00-00-00");
        var notes = Path.Combine(backups, "notes");
        Directory.CreateDirectory(oldest);
        Directory.CreateDirectory(notes);
        var map = TextMap.Open(files, "a");

        // Twelve saves, many in the same second.
        var made = new List<string>();
        for (var i = 0; i < 12; i++)
        {
            map.Text("a").Set($"save {i}");
            made.Add(map.Save().Backup);
        }

        Assert.Equal(12, made.Distinct().Count());
        Assert.Equal(11, Directory.GetDirectories(backups).Length);   // the newest ten, and notes
        Assert.True(Directory.Exists(notes));
        Assert.False(Directory.Exists(oldest));
        Assert.False(Directory.Exists(made[0]));
        Assert.False(Directory.Exists(made[1]));
        Assert.All(made.Skip(2), folder => Assert.True(Directory.Exists(folder), folder));
        Assert.Equal("save 10", File.ReadAllText(Path.Combine(made[^1], "a")));
    }

    [Fact]
    public void Backup_just_made_is_kept_when_later_ones_exist()
    {
        // Ten backups named later than now (the clock was set back since): the save's own backup still stays.
        using var files = TextMap.Folder("a");
        var backups = files.Folder + ".backup";
        var later = Enumerable.Range(1, 10).Select(i => Path.Combine(backups, $"2999-01-{i:00} 00-00-00")).ToList();
        later.ForEach(folder => Directory.CreateDirectory(folder));
        var map = TextMap.Open(files, "a");

        map.Text("a").Set("new");
        var report = map.Save();

        Assert.Equal("old", File.ReadAllText(Path.Combine(report.Backup, "a")));
        Assert.Equal(10, Directory.GetDirectories(backups).Length);   // the new one and the newest nine
        Assert.False(Directory.Exists(later[0]));
        Assert.All(later.Skip(1), folder => Assert.True(Directory.Exists(folder), folder));
    }

    [Fact]
    public void Save_refuses_when_a_file_a_part_read_changed_on_disk()
    {
        using var files = TextMap.Folder("a", "b");
        var map = TextMap.Open(files, "a", "b", "missing");
        map.Text("a").Set("new");

        // Another tool writes b, which this save would not.
        File.WriteAllText(files.File("b"), "another tool's");
        Assert.Equal(MapError.ChangedOnDisk, TextMap.Refused(() => map.Save()));
        Assert.Equal("old", File.ReadAllText(files.File("a")));
        Assert.Equal("another tool's", File.ReadAllText(files.File("b")));
        Assert.False(Directory.Exists(files.Folder + ".backup"));
        Assert.True(map.Dirty());

        // One it made where the map had none, and one it deleted, count too.
        map = TextMap.Open(files, "a", "missing");
        map.Text("a").Set("new");
        File.WriteAllText(files.File("missing"), "made");
        Assert.Equal(MapError.ChangedOnDisk, TextMap.Refused(() => map.Save()));
        map = TextMap.Open(files, "a", "missing");
        map.Text("a").Set("new");
        File.Delete(files.File("missing"));
        Assert.Equal(MapError.ChangedOnDisk, TextMap.Refused(() => map.Save()));

        // So do other bytes under the same time and length.
        map = TextMap.Open(files, "a");
        map.Text("a").Set("new");
        var time = File.GetLastWriteTimeUtc(files.File("a"));
        File.WriteAllText(files.File("a"), "odd");
        File.SetLastWriteTimeUtc(files.File("a"), time);
        Assert.Equal(MapError.ChangedOnDisk, TextMap.Refused(() => map.Save()));
        Assert.Equal("odd", File.ReadAllText(files.File("a")));
    }

    [Fact]
    public void A_file_written_again_with_the_same_bytes_is_not_changed_on_disk()
    {
        // As a copy or a sync does: only the dates are others.
        using var files = TextMap.Folder("a", "b");
        var map = TextMap.Open(files, "a", "b");
        map.Text("a").Set("new");
        File.SetLastWriteTimeUtc(files.File("a"), Old);
        File.SetLastWriteTimeUtc(files.File("b"), Old);
        Assert.Equal(["a"], map.Save().Written);

        // What changes after that is seen.
        map.Text("a").Set("newer");
        File.WriteAllText(files.File("b"), "odd");
        Assert.Equal(MapError.ChangedOnDisk, TextMap.Refused(() => map.Save()));
    }

    [Fact]
    public void A_file_read_only_while_saving_may_change_between_saves()
    {
        // A part that edits another's file as it is on disk at each save, as the map's script is.
        using var files = TextMap.Folder("a", "script");
        var map = new OpenMap(MapStore.Open(files.Map), map =>
        [
            new TextPart(map, "a", save =>
            {
                if (save.Read("script") is { } script)
                {
                    save.Put("script", [.. script, (byte)'!']);
                }
            }),
        ]);

        map.Text("a").Set("one");
        Assert.Equal(["script", "a"], map.Save().Written);
        Assert.Equal("old!", File.ReadAllText(files.File("script")));

        File.WriteAllText(files.File("script"), "by hand");
        map.Text("a").Set("two");
        Assert.Equal(["script", "a"], map.Save().Written);
        Assert.Equal("by hand!", File.ReadAllText(files.File("script")));
    }

    [Fact]
    public void A_file_made_from_others_can_be_written_before_them()
    {
        using var files = TextMap.Folder("a", "b", "script", "same");
        var map = new OpenMap(MapStore.Open(files.Map), map =>
        [
            new TextPart(map, "a"),
            new TextPart(map, "b", save =>
            {
                save.PutAhead("script", save.Read("a")!);
                save.PutAhead("same", save.Before("same")!);
            }),
        ]);
        map.Text("a").Set("new");
        map.Text("b").Set("new");

        Assert.Equal(["script", "a", "b"], map.Save().Written);
        Assert.Equal("new", File.ReadAllText(files.File("script")));
    }

    [Fact]
    public void A_part_sees_what_the_parts_before_it_put()
    {
        using var files = TextMap.Folder("a", "b");
        var seen = new List<string>();
        string Text(byte[]? bytes) => bytes == null ? "none" : Encoding.Latin1.GetString(bytes);
        var map = new OpenMap(MapStore.Open(files.Map), map =>
        [
            new TextPart(map, "a"),
            new TextPart(map, "b", save =>
            {
                seen.Add($"{Text(save.Before("a"))} {Text(save.Read("a"))} {save.Changed("a")}");
                seen.Add($"{Text(save.Before("b"))} {Text(save.Read("b"))} {save.Changed("b")}");
                seen.Add($"{Text(save.Before("c"))} {Text(save.Read("c"))} {save.Changed("c")}");

                // Put as it was: it is then not written.
                save.Put("a", save.Before("a")!);
                save.Note("One.");
                save.Note("Two.");
            }),
        ]);
        map.Text("a").Set("new");
        map.Text("b").Set("new");

        var report = map.Save();

        Assert.Equal(["old new True", "old old False", "none none False"], seen);
        Assert.Equal(["b"], report.Written);
        Assert.Equal("One.\nTwo.", report.Note);
    }

    [Fact]
    public void A_save_that_fails_leaves_a_folder_as_it_was()
    {
        using var files = TextMap.Folder("a", "b", "c");
        var map = TextMap.Open(files, "a", "b", "c", "new");
        foreach (var name in new[] { "a", "b", "c", "new" })
        {
            map.Text(name).Set("new");
        }

        var told = 0;
        map.Changed += () => told++;
        File.SetAttributes(files.File("c"), FileAttributes.ReadOnly);

        var refused = Assert.Throws<RefusedException>(() => map.Save());

        Assert.Equal(MapError.MapFile, refused.Code);
        Assert.StartsWith("The map was not saved, and is as it was. c could not be written: ", refused.Message);
        Assert.All(["a", "b", "c"], name => Assert.Equal("old", File.ReadAllText(files.File(name))));
        Assert.Equal(["a", "b", "c"], Directory.GetFileSystemEntries(files.Folder).Select(Path.GetFileName));
        Assert.Equal((0, false, true), (told, map.PartlySaved, map.Dirty()));

        File.SetAttributes(files.File("c"), FileAttributes.Normal);
        Assert.Equal(["a", "b", "c", "new"], map.Save().Written);
        Assert.False(map.Dirty());
    }

    [Fact]
    public void A_save_that_could_not_be_put_back_stays_unsaved_after_an_undo()
    {
        using var files = TextMap.Folder("a", "b");
        var map = TextMap.Open(files, "a", "b");
        map.Text("a").Set("new");
        map.Text("b").Set("new");
        var told = 0;
        map.Changed += () => told++;

        // a is written, then b cannot be replaced, nor a put back.
        HalfSave.Run(map.Store, "b", () =>
        {
            var refused = Assert.Throws<RefusedException>(() => map.Save());
            Assert.Equal(MapError.MapFile, refused.Code);
            Assert.Contains("b could not be written: ", refused.Message);
            Assert.Contains($"could not be put back: a. What they were before is in {files.Folder}.backup", refused.Message);
        });

        Assert.Equal(1, told);
        Assert.Equal("new", File.ReadAllText(files.File("a")));
        Assert.True(map.Undo());
        Assert.True(map.Undo());

        // The edits are undone, but the map on disk still has the first one.
        Assert.True(map.Dirty());
        Assert.Equal(["a"], map.Save().Written);
        Assert.Equal("old", File.ReadAllText(files.File("a")));
        Assert.False(map.Dirty());
    }

    [Fact]
    public void A_map_file_another_program_holds_is_a_clear_error()
    {
        using var files = TextMap.Folder("a");
        var map = TextMap.Open(files, "a");
        map.Text("a").Set("new");

        using (new FileStream(files.File("a"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var saving = Assert.Throws<RefusedException>(() => map.Save());
            Assert.Equal(MapError.MapFile, saving.Code);
            Assert.StartsWith("The map file is gone or locked: ", saving.Message);
            var opening = Assert.Throws<RefusedException>(() => TextMap.Open(files, "a"));
            Assert.Equal(MapError.MapFile, opening.Code);
        }

        Assert.True(map.Dirty());
        Assert.Equal("old", File.ReadAllText(files.File("a")));
        Assert.Equal(["a"], map.Save().Written);
    }

    [Fact]
    public void Nothing_is_written_when_no_backup_can_be_made()
    {
        using var files = TextMap.Folder("a");
        File.WriteAllText(files.Folder + ".backup", "a file where the backups go");
        var map = TextMap.Open(files, "a");
        map.Text("a").Set("new");

        Assert.Equal(MapError.MapFile, TextMap.Refused(() => map.Save()));

        Assert.Equal("old", File.ReadAllText(files.File("a")));
        Assert.True(map.Dirty());
    }

    // As an AI's: it is saved then, and the page shows how much is not.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_file_outside_the_map_that_was_written_is_told_when_the_map_was_not(bool saveAs)
    {
        using var files = TextMap.Folder("a");
        var outside = Path.Combine(files.Root, "outside.txt");
        File.WriteAllText(outside, "old");
        File.WriteAllText(files.Folder + ".backup", "a file where the backups go");
        var map = new OpenMap(MapStore.Open(files.Map), map => [new TextPart(map, "a", save => save.PutOutside(outside, "new"u8.ToArray())), map.Strings]);
        map.Outside.Read(outside);
        map.Text("a").Set("new");
        var told = 0;
        map.Changed += () => told++;

        void Fail() => Assert.Equal(MapError.MapFile, TextMap.Refused(() =>
        {
            if (saveAs)
            {
                map.SaveAs(new MapPlace(files.File("Copy"), Folder: true));
            }
            else
            {
                map.Save();
            }
        }));

        Fail();
        Assert.Equal(("new", 1), (File.ReadAllText(outside), told));

        // It is saved already now.
        Fail();
        Assert.Equal(1, told);
    }

    [Fact]
    public void Save_files_treats_order_names_without_regard_to_case()
    {
        using var files = TextMap.Folder("Foo.txt", "Bar.txt");
        var save = new SaveFiles(new MapFiles(MapStore.Open(files.Map)));

        save.Put("Foo.txt", "new"u8.ToArray());
        save.Put("Bar.txt", "bar"u8.ToArray());
        save.PutAhead("bar.txt", "again"u8.ToArray());
        Assert.Equal(["Bar.txt", "Foo.txt"], save.Written);
        Assert.Equal(["Bar.txt", "Foo.txt"], save.Changes.Select(change => change.Name));

        // Reverting under different casing removes the entry from both _changes and _order.
        save.Put("FOO.TXT", "old"u8.ToArray());
        Assert.Equal(["Bar.txt"], save.Written);
        Assert.Equal(["Bar.txt"], save.Changes.Select(change => change.Name));
    }
}
