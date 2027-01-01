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

        // Nothing is left beside the map.
        Assert.Equal([files.Folder], Directory.GetFileSystemEntries(files.Root));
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
            Assert.Contains("could not be put back: a. Save again once", refused.Message);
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

    // As a virus scanner does with a new file.
    [Fact]
    public void A_save_that_wrote_the_map_does_not_fail_when_another_program_has_it_open_right_after()
    {
        using var files = TextMap.Folder("a", MeleeInfo.FileName);
        var map = TextMap.Open(new HeldAfterAWrite(MapStore.Open(files.Map)), "a", MeleeInfo.FileName);
        Assert.Null(map.Options);
        map.Text("a").Set("new");
        map.Text(MeleeInfo.FileName).Set(Encoding.Latin1.GetString(Fixtures.Bytes("map-info/war3map.w3i")));

        Assert.Equal(["a", MeleeInfo.FileName], map.Save().Written);

        Assert.False(map.Dirty());
        Assert.Equal(MapOptions.Read(MapStore.Open(files.Map)), map.Options);
        Assert.NotNull(map.Options);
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
        using var held = HalfSave.Hold(files.File("a"));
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

    private sealed class HeldAfterAWrite(IMapStore folder) : IMapStore
    {
        private bool _wrote;

        public string Path => folder.Path;

        public bool IsArchive => folder.IsArchive;

        public byte[]? Read(string name) => _wrote ? throw new IOException("Another program has the file.") : folder.Read(name);

        public string? WriteProblem(string name) => folder.WriteProblem(name);

        public string Stamp(string name) => folder.Stamp(name);

        public void Write(IReadOnlyList<(string Name, byte[]? Bytes)> files, string? stamp = null)
        {
            folder.Write(files, stamp);
            _wrote = true;
        }
    }
}
