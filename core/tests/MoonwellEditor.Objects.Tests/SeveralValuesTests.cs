namespace MoonwellEditor.Objects.Tests;

/// <summary>Setting several fields of an object as one edit.</summary>
public sealed class SeveralValuesTests
{
    [InstallFact]
    public void Every_value_is_set_and_undone_in_one_step()
    {
        using var files = TempMap.Of("moonwell-mymap");
        var map = OpenedMap.Open(files.Map);
        var before = map.Snapshot();

        map.SetAll(ObjectKind.Unit, "u001", new("uhpm", 0, "1235"), new("unam", 0, "Bruiser"), new("udef", 0, "7"));
        var after = map.Snapshot();
        Assert.Equal("1235", map.Field(ObjectKind.Unit, "u001", "uhpm").Value);
        Assert.Equal("Bruiser", map.Object(ObjectKind.Unit, "u001").Name);
        Assert.Equal("7", map.Field(ObjectKind.Unit, "u001", "udef").Value);

        Assert.True(map.Undo());
        Assert.False(map.Dirty);
        Assert.Equal(before, map.Snapshot());
        Assert.False(map.Undo());
        Assert.True(map.Redo());
        Assert.Equal(after, map.Snapshot());
        Assert.False(map.Redo());

        map.SetAll(ObjectKind.Ability, "A001", new("acdn", 1, "7.5"), new("acdn", 2, "8.5"), new("acdn", 3, "9.5"));
        Assert.Equal(["7.5", "8.5", "9.5"], Enumerable.Range(1, 3).Select(level => map.Field(ObjectKind.Ability, "A001", "acdn", level).Value));
    }

    [InstallFact]
    public void One_refused_value_leaves_all_as_they_were()
    {
        using var files = TempMap.Of("moonwell-mymap");
        Name(files, ("H001", "Hpal", "unam", "TRIGSTR_003"));
        var map = OpenedMap.Open(files.Map);
        var before = map.Snapshot();
        void Refused(ObjectsError why, ObjectKind kind, string id, params NewValue[] values)
        {
            Assert.Equal(why, Assert.Throws<RefusedException>(() => map.SetAll(kind, id, values)).Code);
            Assert.False(map.Dirty);
            Assert.False(map.Undo());
            Assert.Equal(before, map.Snapshot());
        }

        Refused(ObjectsError.NotNumber, ObjectKind.Unit, "u001", new("uhpm", 0, "1234"), new("udef", 0, "lots"));

        // A field that does not apply to the object (a hero's strength), and a level it does not have.
        Refused(ObjectsError.NoField, ObjectKind.Unit, "u001", new("uhpm", 0, "1234"), new("ustr", 0, "5"));
        Refused(ObjectsError.NoField, ObjectKind.Ability, "A001", new("acdn", 1, "5"), new("acdn", 99, "5"));

        // Text a strings file entry cannot hold is found only when it is written: what came before it is taken back too.
        Refused(ObjectsError.BadText, ObjectKind.Unit, "H001", new("uhpm", 0, "1235"), new("unam", 0, "a\n}\nb"));
    }

    [InstallFact]
    public void Null_puts_the_standard_value_back()
    {
        // hpea's udef and uhpm are changed by the map; new values and standard ones mix.
        using var files = TempMap.Of("moonwell-mymap");
        var map = OpenedMap.Open(files.Map);
        var before = map.Snapshot();
        Assert.True(map.Field(ObjectKind.Unit, "hpea", "udef").Changed);
        Assert.True(map.Field(ObjectKind.Unit, "hpea", "uhpm").Changed);

        map.SetAll(ObjectKind.Unit, "hpea", new("udef", 0, null), new("uhpm", 0, null), new("umvs", 0, "300"), new("ufoo", 0, null));

        Assert.False(map.Field(ObjectKind.Unit, "hpea", "udef").Changed);
        Assert.False(map.Field(ObjectKind.Unit, "hpea", "uhpm").Changed);
        Assert.Equal("300", map.Field(ObjectKind.Unit, "hpea", "umvs").Value);
        Assert.True(map.Undo());
        Assert.Equal(before, map.Snapshot());
    }

    [InstallFact]
    public void An_objects_last_change_can_be_taken_away_with_others()
    {
        // The object's record goes with its last modification, and one after that makes it again.
        using var files = TempMap.Of("moonwell-mymap");
        var map = OpenedMap.Open(files.Map);
        map.Set(ObjectKind.Unit, "hfoo", "uhpm", 0, "500");
        var before = map.Snapshot();

        map.SetAll(ObjectKind.Unit, "hfoo", new("uhpm", 0, null), new("udef", 0, "9"));

        var entry = map.FileOf(ObjectKind.Unit, false)!.Original.Single(each => each.BaseId == "hfoo");
        Assert.Equal("udef", Assert.Single(entry.Mods).Field);
        Assert.True(map.Undo());
        Assert.Equal(before, map.Snapshot());
    }

    [InstallFact]
    public void Two_fields_that_share_a_text_each_get_their_own()
    {
        // The unit's name and tooltip are one entry of the strings file (spelled differently); its proper name is another.
        using var files = TempMap.Of("moonwell-mymap");
        Name(files, ("u001", "hfoo", "unam", "TRIGSTR_003"), ("u001", "hfoo", "utip", "TRIGSTR_3"), ("u001", "hfoo", "utub", "TRIGSTR_004"));
        var map = OpenedMap.Open(files.Map);
        Assert.Equal("Nondescript", map.Object(ObjectKind.Unit, "u001").Name);
        var before = map.Snapshot();

        map.SetAll(ObjectKind.Unit, "u001", new("unam", 0, "Alpha"), new("utip", 0, "Beta"), new("utub", 0, "Gamma"));

        // Both go inline: the second is still shared, as the map was before this edit.
        var skin = map.FileOf(ObjectKind.Unit, true)!.Custom.Single(entry => entry.Id == "u001");
        Assert.Equal(new FieldValue.Text("Alpha"), skin.Find("unam", 0)!.Value);
        Assert.Equal(new FieldValue.Text("Beta"), skin.Find("utip", 0)!.Value);
        Assert.Equal(new FieldValue.Text("TRIGSTR_004"), skin.Find("utub", 0)!.Value);
        Assert.Equal("Nondescript", map.Strings.Get(3));
        Assert.Equal("Gamma", map.Strings.Get(4));
        Assert.Equal("Alpha", map.Tree(ObjectKind.Unit).Single(entry => entry.Id == "u001").Name);

        Assert.True(map.Undo());
        Assert.Equal(before, map.Snapshot());
    }

    [InstallFact]
    public void No_values_change_nothing()
    {
        using var files = TempMap.Of("moonwell-mymap");
        var map = OpenedMap.Open(files.Map);

        map.SetAll(ObjectKind.Unit, "hfoo");

        Assert.False(map.Dirty);
        Assert.False(map.Undo());
    }

    // Writes texts into the map's war3mapSkin.w3u: custom units' (id, base id, field, text).
    private static void Name(TempMap map, params (string Id, string BaseId, string Field, string Text)[] texts)
    {
        var path = Path.Combine(map.Folder, "war3mapSkin.w3u");
        var skin = ObjectFile.ReadExact(ObjectKind.Unit, File.ReadAllBytes(path));
        foreach (var (id, baseId, field, text) in texts)
        {
            var entry = skin.Custom.FirstOrDefault(candidate => candidate.Id == id) ?? skin.AddCustom(baseId, id);
            entry.Set(field, 0, 0, new FieldValue.Text(text));
        }

        File.WriteAllBytes(path, skin.ToBytes());
    }
}
