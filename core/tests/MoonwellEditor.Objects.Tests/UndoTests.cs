namespace MoonwellEditor.Objects.Tests;

/// <summary>Undoing and making again edits of objects gives the files back exactly.</summary>
public sealed class UndoTests
{
    [InstallFact]
    public void Undo_and_redo_of_every_way_to_set()
    {
        using var files = TempMap.Of("we-3.0");
        var map = OpenedMap.Open(files.Map);
        var before = map.Snapshot();
        var name = map.Object(ObjectKind.Unit, "h000").Name;
        var states = new List<List<string>> { before };
        void Set(ObjectKind kind, string id, string field, int level, string value)
        {
            map.Set(kind, id, field, level, value);
            states.Add(map.Snapshot());
        }

        Set(ObjectKind.Unit, "hfoo", "uhpm", 0, "500");      // a new entry in the main file
        Set(ObjectKind.Unit, "hfoo", "uhpm", 0, "600");      // changed in place
        Set(ObjectKind.Unit, "hfoo", "unam", 0, "Captain");  // a new entry in the skin file
        Set(ObjectKind.Unit, "h000", "unam", 0, "Knight");   // an entry of war3map.wts
        Set(ObjectKind.Ability, "A000", "acdn", 1, "5");     // a custom object, at a level
        Set(ObjectKind.Ability, "AHhb", "Hhb1", 1, "400");
        Set(ObjectKind.Unit, "hfoo", "uhpm", 0, "420");      // the standard value: the entry goes
        Assert.Equal(states.Count, states.Select(state => string.Join("\n", state)).Distinct().Count());

        for (var i = states.Count - 2; i >= 0; i--)
        {
            Assert.True(map.Undo());
            Assert.Equal(states[i], map.Snapshot());
        }

        Assert.False(map.Undo());
        Assert.False(map.Dirty);
        Assert.Equal(name, map.Object(ObjectKind.Unit, "h000").Name);
        foreach (var kind in Enum.GetValues<ObjectKind>())
        {
            Assert.Equal(File.ReadAllBytes(Path.Combine(files.Folder, Kinds.MainName(kind))), map.FileOf(kind, false)!.ToBytes());
            Assert.Equal(File.ReadAllBytes(Path.Combine(files.Folder, Kinds.SkinName(kind))), map.FileOf(kind, true)!.ToBytes());
        }

        foreach (var state in states.Skip(1))
        {
            Assert.True(map.Redo());
            Assert.Equal(state, map.Snapshot());
        }

        Assert.False(map.Redo());
    }

    [InstallFact]
    public void Undo_and_redo_of_new_copied_and_deleted_objects()
    {
        using var files = TempMap.Of("we-3.0");
        var map = OpenedMap.Open(files.Map);
        var states = new List<List<string>> { map.Snapshot() };
        void Do(Action edit)
        {
            edit();
            states.Add(map.Snapshot());
        }

        Do(() => map.Set(ObjectKind.Unit, "h000", "unam", 0, "Knight"));    // an entry of war3map.wts
        Do(() => Assert.Equal("h001", map.Objects.Create(ObjectKind.Unit, "hfoo")));
        Do(() => map.Set(ObjectKind.Unit, "h001", "uhpm", 0, "700"));
        Do(() => Assert.Equal("h002", map.Objects.Copy(ObjectKind.Unit, "h001")));
        Do(() => map.Objects.Delete(ObjectKind.Unit, "h000"));
        Do(() => map.Objects.Create(ObjectKind.Item, "ratf"));
        Do(() => map.SetAll(ObjectKind.Unit, "h002", new NewValue("uhpm", 0, null)));
        Assert.Null(map.Objects.Find(ObjectKind.Unit, "h000"));
        Assert.Equal(states.Count, states.Select(state => string.Join("\n", state)).Distinct().Count());

        for (var i = states.Count - 2; i >= 0; i--)
        {
            Assert.True(map.Undo());
            Assert.Equal(states[i], map.Snapshot());
        }

        Assert.False(map.Undo());
        Assert.False(map.Dirty);
        foreach (var state in states.Skip(1))
        {
            Assert.True(map.Redo());
            Assert.Equal(state, map.Snapshot());
        }

        Assert.False(map.Redo());

        // A new edit after an undo drops what could be made again.
        Assert.True(map.Undo());
        map.Set(ObjectKind.Unit, "hfoo", "uhpm", 0, "600");
        Assert.False(map.Redo());
    }

    [InstallFact]
    public void Undo_of_a_modification_taken_away_puts_it_back_in_place()
    {
        // hpea's udef comes before its uhpm in the file; an undo must not move it to the end.
        using var files = TempMap.Of("moonwell-mymap");
        var bytes = File.ReadAllBytes(Path.Combine(files.Folder, "war3map.w3u"));
        var map = OpenedMap.Open(files.Map);
        var peasant = map.FileOf(ObjectKind.Unit, false)!.Original.Single(entry => entry.BaseId == "hpea");
        Assert.NotEqual(peasant.Mods.Count - 1, peasant.Mods.ToList().FindIndex(mod => mod.Field == "udef"));

        map.Set(ObjectKind.Unit, "hpea", "udef", 0, map.Field(ObjectKind.Unit, "hpea", "udef").Base);
        Assert.Null(peasant.Find("udef", 0));
        Assert.True(map.Undo());

        Assert.False(map.Dirty);
        Assert.Equal(bytes, map.FileOf(ObjectKind.Unit, false)!.ToBytes());
        for (var i = 0; i < 3; i++)
        {
            Assert.True(map.Redo());
            Assert.Null(peasant.Find("udef", 0));
            Assert.True(map.Undo());
            Assert.Equal(bytes, map.FileOf(ObjectKind.Unit, false)!.ToBytes());
        }

        Assert.Empty(map.Save().Written);
    }

    [InstallFact]
    public void Undo_and_redo_of_a_field_whose_id_has_three_letters()
    {
        using var files = TempMap.Of("we-3.0");
        var map = OpenedMap.Open(files.Map);
        var states = new List<List<string>> { map.Snapshot() };
        foreach (var value in new[] { "0.5", "0.6", null })
        {
            map.Set(ObjectKind.Ability, "Acrs", "Crs", 1, value);
            states.Add(map.Snapshot());
        }

        Assert.Equal(states[0], states[3]);
        for (var i = 0; i < 2; i++)
        {
            foreach (var state in Enumerable.Reverse(states).Skip(1))
            {
                Assert.True(map.Undo());
                Assert.Equal(state, map.Snapshot());
            }

            foreach (var state in states.Skip(1))
            {
                Assert.True(map.Redo());
                Assert.Equal(state, map.Snapshot());
            }
        }
    }

    [Fact]
    public void Undo_of_a_modification_taken_away_keeps_a_duplicate()
    {
        // A file may hold two modifications of one field and level: the first is taken away, and the undo puts that one
        // back, leaving the other as it is.
        using var files = TempMap.Of(null);
        var units = ObjectFile.Empty(ObjectKind.Unit);
        var footman = units.AddOriginal("hfoo");
        footman.Set("uhpm", 0, 0, new FieldValue.Int(500));
        footman.Set("udef", 0, 0, new FieldValue.Int(3));
        var spare = ObjectFile.Empty(ObjectKind.Unit).AddOriginal("hfoo");
        var duplicate = spare.Set("uhpm", 0, 0, new FieldValue.Int(600));
        spare.Remove(duplicate);
        footman.Insert(2, duplicate);
        var bytes = units.ToBytes();
        File.WriteAllBytes(Path.Combine(files.Folder, "war3map.w3u"), bytes);
        var map = OpenedMap.Open(files.Map, TestGame.Export);

        map.Set(ObjectKind.Unit, "hfoo", "uhpm", 0, map.Field(ObjectKind.Unit, "hfoo", "uhpm").Base);
        Assert.NotEqual(bytes, map.FileOf(ObjectKind.Unit, false)!.ToBytes());
        Assert.True(map.Undo());
        Assert.Equal(bytes, map.FileOf(ObjectKind.Unit, false)!.ToBytes());
        Assert.True(map.Redo());
        Assert.True(map.Undo());

        Assert.Equal(bytes, map.FileOf(ObjectKind.Unit, false)!.ToBytes());
        Assert.False(map.Dirty);
    }
}
