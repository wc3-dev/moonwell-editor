namespace MoonwellEditor.Objects.Tests;

/// <summary>Setting fields, against the data of the install.</summary>
public sealed class EditTests
{
    [InstallFact]
    public void Set_and_read_back()
    {
        using var map = TempMap.Of("we-3.0");
        var session = OpenedMap.Open(map.Map);

        session.Set(ObjectKind.Unit, "hfoo", "uhpm", 0, "500");
        session.Set(ObjectKind.Unit, "h000", "uhpm", 0, "275");
        session.Set(ObjectKind.Unit, "hfoo", "ua1c", 0, "1.5");
        session.Set(ObjectKind.Ability, "AHhb", "acdn", 2, "4.5");
        session.Set(ObjectKind.Doodad, "D000", "dvr1", 1, "100");

        var footman = session.Object(ObjectKind.Unit, "hfoo");
        Assert.Equal("500", footman.Field("uhpm").Value);
        Assert.Equal("420", footman.Field("uhpm").Base);
        Assert.True(footman.Field("uhpm").Changed);
        Assert.Equal("1.5", footman.Field("ua1c").Value);
        Assert.Equal("275", session.Field(ObjectKind.Unit, "h000", "uhpm").Value);
        var holyLight = session.Object(ObjectKind.Ability, "AHhb");
        Assert.Equal("4.5", holyLight.Field("acdn", 2).Value);
        Assert.False(holyLight.Field("acdn", 1).Changed);
        Assert.Equal("100", session.Field(ObjectKind.Doodad, "D000", "dvr1", 1).Value);
        Assert.True(session.Tree(ObjectKind.Unit).Single(entry => entry.Id == "hfoo").Changed);
        Assert.True(session.Dirty);

        var main = session.FileOf(ObjectKind.Unit, false)!.Original.Single(entry => entry.BaseId == "hfoo");
        Assert.Equal(new FieldValue.Int(500), main.Find("uhpm", 0)!.Value);
        Assert.Equal(new FieldValue.Unreal(1.5f), main.Find("ua1c", 0)!.Value);

        // A yes/no field takes 1 and 0; a choice stored as text takes its value.
        var units = TestGame.Install.Kind(ObjectKind.Unit);
        var flag = units.Fields.First(field => field.Type == FieldType.Bool && units.Applies(field, units.Object("hfoo")!));
        var other = footman.Field(flag.Id).Value == "1" ? "0" : "1";
        session.Set(ObjectKind.Unit, "hfoo", flag.Id, 0, other);
        Assert.Equal(other, session.Field(ObjectKind.Unit, "hfoo", flag.Id).Value);
        session.Set(ObjectKind.Unit, "hfoo", "urac", 0, "undead");
        Assert.Equal("undead", session.Field(ObjectKind.Unit, "hfoo", "urac").Value);

        Assert.Equal(ObjectsError.NoObject, Refused(() => session.Set(ObjectKind.Unit, "zzzz", "uhpm", 0, "1")));
        Assert.Equal(ObjectsError.NoField, Refused(() => session.Set(ObjectKind.Unit, "hfoo", "zzzz", 0, "1")));
        Assert.Equal(ObjectsError.NoField, Refused(() => session.Set(ObjectKind.Unit, "hfoo", "ustr", 0, "1")));   // a hero's
        Assert.Equal(ObjectsError.NoField, Refused(() => session.Set(ObjectKind.Ability, "AHhb", "acdn", 4, "1")));
        Assert.Equal(ObjectsError.NoField, Refused(() => session.Set(ObjectKind.Ability, "AHhb", "acdn", 0, "1")));
        Assert.Equal(ObjectsError.NoField, Refused(() => session.Set(ObjectKind.Unit, "hfoo", "uhpm", 1, "1")));
    }

    [InstallFact]
    public void Set_goes_to_skin_file()
    {
        using var map = TempMap.Of("we-3.0");
        var session = OpenedMap.Open(map.Map);

        session.Set(ObjectKind.Unit, "hfoo", "unam", 0, "Captain");
        session.Set(ObjectKind.Unit, "hfoo", "uhpm", 0, "500");

        var main = session.FileOf(ObjectKind.Unit, false)!.Original.Single(entry => entry.BaseId == "hfoo");
        var skin = session.FileOf(ObjectKind.Unit, true)!.Original.Single(entry => entry.BaseId == "hfoo");
        Assert.Equal(new FieldValue.Text("Captain"), skin.Find("unam", 0)!.Value);
        Assert.Null(skin.Find("uhpm", 0));
        Assert.Equal(new FieldValue.Int(500), main.Find("uhpm", 0)!.Value);
        Assert.Null(main.Find("unam", 0));
        Assert.Equal("Captain", session.Object(ObjectKind.Unit, "hfoo").Name);

        // A map without object files gets them.
        using var empty = TempMap.Of(null);
        var fresh = OpenedMap.Open(empty.Map);
        fresh.Set(ObjectKind.Unit, "hfoo", "unam", 0, "Captain");
        Assert.Null(fresh.FileOf(ObjectKind.Unit, false));
        Assert.Equal(
            new FieldValue.Text("Captain"),
            fresh.FileOf(ObjectKind.Unit, true)!.Original.Single().Find("unam", 0)!.Value);
        Assert.True(fresh.Undo());
        Assert.Null(fresh.FileOf(ObjectKind.Unit, true));
    }

    // A map from before the skin files has everything in the one file, and there it would hide what the skin file has.
    [InstallFact]
    public void Set_takes_the_same_field_out_of_the_other_file()
    {
        using var map = TempMap.Of(null);
        var units = ObjectFile.Empty(ObjectKind.Unit);
        units.AddOriginal("hfoo").Set("unam", 0, 0, new FieldValue.Text("Old"));
        var custom = units.AddCustom("hfoo", "h001");
        custom.Set("uhpm", 0, 0, new FieldValue.Int(500));
        custom.Set("unam", 0, 0, new FieldValue.Text("Older"));
        File.WriteAllBytes(Path.Combine(map.Folder, "war3map.w3u"), units.ToBytes());
        var session = OpenedMap.Open(map.Map);

        foreach (var id in new[] { "hfoo", "h001" })
        {
            session.Set(ObjectKind.Unit, id, "unam", 0, "Captain");
            Assert.Equal("Captain", session.Field(ObjectKind.Unit, id, "unam").Value);
        }

        var main = session.FileOf(ObjectKind.Unit, false)!;
        Assert.Empty(main.Original);
        Assert.Equal(["uhpm"], main.Custom.Single().Mods.Select(mod => mod.Field));

        Assert.True(session.Undo());
        Assert.True(session.Undo());
        Assert.Equal(units.ToBytes(), session.FileOf(ObjectKind.Unit, false)!.ToBytes());
        Assert.Null(session.FileOf(ObjectKind.Unit, true));
    }

    // Effect 1 of Rhme takes whole numbers, and that of Rugf any.
    [InstallFact]
    public void An_upgrades_effect_says_what_its_values_can_be()
    {
        using var map = TempMap.Of("we-3.0");
        var session = OpenedMap.Open(map.Map);

        Assert.Equal(ObjectsError.NotNumber, Refused(() => session.Set(ObjectKind.Upgrade, "Rhme", "gba1", 0, "1.5")));
        session.Set(ObjectKind.Upgrade, "Rugf", "gba1", 0, "1.5");
        Assert.Equal("1.5", session.Field(ObjectKind.Upgrade, "Rugf", "gba1").Value);

        // Attacks to enable is a list, and an effect set along with its value counts already.
        Assert.Equal(ObjectsError.BadValue, Refused(() => session.SetAll(ObjectKind.Upgrade, "Rhme", new("gba1", 0, "77"), new("gef1", 0, "renw"))));
        session.SetAll(ObjectKind.Upgrade, "Rhme", new("gba1", 0, "2"), new("gef1", 0, "renw"));
        Assert.Equal(("2", FieldType.Choice), (session.Field(ObjectKind.Upgrade, "Rhme", "gba1").Value, session.Field(ObjectKind.Upgrade, "Rhme", "gba1").Type));
        Assert.Equal(ObjectsError.BadValue, Refused(() => session.Set(ObjectKind.Upgrade, "Rhme", "gba1", 0, "77")));

        // Without that effect the value is as it was typed for any.
        session.Set(ObjectKind.Upgrade, "Rhme", "gef1", 0, null);
        session.Set(ObjectKind.Upgrade, "Rhme", "gba1", 0, null);
        Assert.False(session.Field(ObjectKind.Upgrade, "Rhme", "gba1").Changed);
    }

    [InstallFact]
    public void Float_equal_to_base_removes_record()
    {
        using var map = TempMap.Of("we-3.0");
        var session = OpenedMap.Open(map.Map);

        session.Set(ObjectKind.Unit, "hfoo", "ua1c", 0, "2");
        var footman = session.FileOf(ObjectKind.Unit, false)!.Original.Single(entry => entry.BaseId == "hfoo");
        Assert.Equal(new FieldValue.Unreal(2), footman.Find("ua1c", 0)!.Value);
        session.Set(ObjectKind.Unit, "hfoo", "ua1c", 0, "1.35");

        var cooldown = session.Field(ObjectKind.Unit, "hfoo", "ua1c");
        Assert.False(cooldown.Changed);
        Assert.Equal("1.35", cooldown.Value);
        Assert.DoesNotContain(session.FileOf(ObjectKind.Unit, false)!.Original, entry => entry.BaseId == "hfoo");
        Assert.False(session.Tree(ObjectKind.Unit).Single(entry => entry.Id == "hfoo").Changed);

        // Numbers are compared as numbers; a value equal to the base with no mod is no edit.
        session.Set(ObjectKind.Unit, "hfoo", "uhpm", 0, "0420");
        session.Set(ObjectKind.Unit, "hfoo", "ua1c", 0, "1.350");
        Assert.False(session.Field(ObjectKind.Unit, "hfoo", "ua1c").Changed);
        Assert.True(session.Undo());   // the 1.35 that removed the record
        Assert.Equal("2", session.Field(ObjectKind.Unit, "hfoo", "ua1c").Value);
        Assert.True(session.Undo());
        Assert.False(session.Undo());
        Assert.False(session.Dirty);
    }

    [InstallFact]
    public void Mode_values_keep_record()
    {
        var units = TestGame.Install.Kind(ObjectKind.Unit);
        var (standard, field) = units.Objects
            .SelectMany(obj => obj.Modes.Keys.Select(key => (obj, field: units.Field(key))))
            .First(pair => pair.field is { PerLevel: false } && units.Applies(pair.field, pair.obj));

        using var map = TempMap.Of("we-3.0");
        var session = OpenedMap.Open(map.Map);
        var baseValue = session.Field(ObjectKind.Unit, standard.Id, field!.Id).Base;

        session.Set(ObjectKind.Unit, standard.Id, field.Id, 0, baseValue);

        var view = session.Field(ObjectKind.Unit, standard.Id, field.Id);
        Assert.True(view.Changed);
        Assert.Equal(baseValue, view.Value);
        Assert.NotNull(view.Modes);
    }

    [InstallFact]
    public void Trigstr_edit_updates_wts()
    {
        using var map = TempMap.Of("we-3.0");
        var session = OpenedMap.Open(map.Map);
        var before = session.Strings.Get(12);

        session.Set(ObjectKind.Unit, "h000", "unam", 0, "Knight");

        Assert.Equal("Knight", session.Object(ObjectKind.Unit, "h000").Name);
        Assert.Equal("Knight", session.Strings.Get(12));
        var skin = session.FileOf(ObjectKind.Unit, true)!.Custom.Single(entry => entry.Id == "h000");
        Assert.Equal(new FieldValue.Text("TRIGSTR_012"), skin.Find("unam", 0)!.Value);

        // A string that was inline stays inline.
        session.Set(ObjectKind.Unit, "hfoo", "unam", 0, "Captain");
        var footman = session.FileOf(ObjectKind.Unit, true)!.Original.Single(entry => entry.BaseId == "hfoo");
        Assert.Equal(new FieldValue.Text("Captain"), footman.Find("unam", 0)!.Value);

        // The format cannot hold a line that is a lone }.
        Assert.Equal(ObjectsError.BadText, Refused(() => session.Set(ObjectKind.Unit, "h000", "unam", 0, "a\n}\nb")));
        Assert.Equal("Knight", session.Strings.Get(12));

        Assert.True(session.Undo());
        Assert.True(session.Undo());
        Assert.Equal(before, session.Strings.Get(12));
        Assert.Equal(0, session.Strings.Changes());
    }

    [InstallFact]
    public void Shared_trigstr_is_written_inline()
    {
        // Another kind's modification refers to the same entry as h000's name (TRIGSTR_012), spelled differently.
        using var map = TempMap.Of("we-3.0");
        var abilityPath = Path.Combine(map.Folder, "war3map.w3a");
        var abilities = ObjectFile.ReadExact(ObjectKind.Ability, File.ReadAllBytes(abilityPath));
        abilities.AddOriginal("AHhb").Set("atp1", 1, 0, new FieldValue.Text("TRIGSTR_12"));
        File.WriteAllBytes(abilityPath, abilities.ToBytes());
        var session = OpenedMap.Open(map.Map);
        var before = session.Strings.Get(12);

        session.Set(ObjectKind.Unit, "h000", "unam", 0, "Knight");

        Assert.Equal("Knight", session.Object(ObjectKind.Unit, "h000").Name);
        var skin = session.FileOf(ObjectKind.Unit, true)!.Custom.Single(entry => entry.Id == "h000");
        Assert.Equal(new FieldValue.Text("Knight"), skin.Find("unam", 0)!.Value);
        Assert.Equal(before, session.Strings.Get(12));
        Assert.Equal(0, session.Strings.Changes());
        var shared = session.FileOf(ObjectKind.Ability, false)!.Original.Single(entry => entry.BaseId == "AHhb");
        Assert.Equal(new FieldValue.Text("TRIGSTR_12"), shared.Find("atp1", 1)!.Value);

        Assert.True(session.Undo());
        Assert.Equal(new FieldValue.Text("TRIGSTR_012"), skin.Find("unam", 0)!.Value);
        Assert.False(session.Dirty);
    }

    [InstallFact]
    public void Trigstr_is_written_inline_while_an_object_file_is_unreadable()
    {
        // War3Net cannot read war3map.w3a, so whether one of its modifications refers to TRIGSTR_012 is not known: the
        // entry is taken for shared, and the new text goes inline.
        using var map = TempMap.Of("we-3.0");
        File.WriteAllBytes(Path.Combine(map.Folder, "war3map.w3a"), [3, 0, 0, 0, 0]);
        var session = OpenedMap.Open(map.Map);
        Assert.Null(session.FileOf(ObjectKind.Ability, false));

        session.Set(ObjectKind.Unit, "h000", "unam", 0, "Knight");

        Assert.Equal("Knight", session.Object(ObjectKind.Unit, "h000").Name);
        var skin = session.FileOf(ObjectKind.Unit, true)!.Custom.Single(entry => entry.Id == "h000");
        Assert.Equal(new FieldValue.Text("Knight"), skin.Find("unam", 0)!.Value);
        Assert.Equal(0, session.Strings.Changes());
    }

    [InstallFact]
    public void Pointer_comes_from_metadata_unless_the_record_has_one()
    {
        var heal = TestGame.Install.Kind(ObjectKind.Ability).Field("Hhb1")!;
        Assert.True(heal.Pointer > 0);
        using var map = TempMap.Of(null);
        var abilities = ObjectFile.Empty(ObjectKind.Ability);
        abilities.AddOriginal("AHhb").Set("Hhb1", 1, 0, new FieldValue.Unreal(300));
        File.WriteAllBytes(Path.Combine(map.Folder, "war3map.w3a"), abilities.ToBytes());
        var session = OpenedMap.Open(map.Map);

        session.Set(ObjectKind.Ability, "AHhb", "Hhb1", 1, "400");
        session.Set(ObjectKind.Ability, "AHhb", "Hhb1", 2, "500");

        var entry = session.FileOf(ObjectKind.Ability, false)!.Original.Single();
        Assert.Equal(0, entry.Find("Hhb1", 1)!.Pointer);
        Assert.Equal(new FieldValue.Unreal(400), entry.Find("Hhb1", 1)!.Value);
        Assert.Equal(heal.Pointer, entry.Find("Hhb1", 2)!.Pointer);
    }

    [InstallFact]
    public void A_field_whose_id_has_three_letters_is_set_and_put_back_as_any_other()
    {
        // Curse's chance to miss is Crs in the game's data, and a file has the id with a zero behind it.
        using var files = TempMap.Of("we-3.0");
        var map = OpenedMap.Open(files.Map);
        var id = map.Objects.Create(ObjectKind.Ability, "Acrs");
        map.Save();
        map.Set(ObjectKind.Ability, id, "Crs", 1, "0.5");
        map.Set(ObjectKind.Ability, id, "Crs", 1, "0.6");

        var shown = map.Field(ObjectKind.Ability, id, "Crs", 1);
        Assert.Equal(("0.6", "0.33", true), (shown.Value, shown.Base, shown.Changed));
        Assert.Equal(1, map.Objects.Changes());
        map.Save();
        map = map.Reopened();
        Assert.Equal("0.6", map.Field(ObjectKind.Ability, id, "Crs", 1).Value);
        var mod = Assert.Single(Curse().Mods);
        Assert.Equal(("Crs\0", 1, 1, new FieldValue.Unreal(0.6f)), (mod.Field, mod.Level, mod.Pointer, mod.Value));

        map.Set(ObjectKind.Ability, id, "Crs", 1, null);
        Assert.Empty(Curse().Mods);
        Assert.False(map.Field(ObjectKind.Ability, id, "Crs", 1).Changed);
        Assert.Equal(1, map.Objects.Changes());
        Assert.True(map.Undo());
        Assert.Equal(1, map.Objects.Reset(ObjectKind.Ability, id));
        Assert.Equal("0.33", map.Field(ObjectKind.Ability, id, "Crs", 1).Value);

        ObjectEntry Curse() => map.FileOf(ObjectKind.Ability, false)!.Custom.Single(entry => entry.Id == id);
    }

    [InstallFact]
    public void A_field_whose_id_has_three_letters_can_be_in_a_file_twice()
    {
        using var files = TempMap.Of(null);
        var abilities = ObjectFile.Empty(ObjectKind.Ability);
        var curse = abilities.AddOriginal("Acrs");
        curse.Set("Crs", 1, 1, new FieldValue.Unreal(0.5f));
        var other = ObjectFile.Empty(ObjectKind.Ability).AddOriginal("Acrs");
        var second = other.Set("Crs", 1, 1, new FieldValue.Unreal(0.75f));
        other.Remove(second);
        curse.Insert(1, second);
        File.WriteAllBytes(Path.Combine(files.Folder, "war3map.w3a"), abilities.ToBytes());
        var map = OpenedMap.Open(files.Map);

        Assert.Equal("0.75", map.Field(ObjectKind.Ability, "Acrs", "Crs", 1).Value);
        map.Set(ObjectKind.Ability, "Acrs", "Crs", 1, null);

        Assert.Equal("0.33", map.Field(ObjectKind.Ability, "Acrs", "Crs", 1).Value);
        Assert.Empty(map.FileOf(ObjectKind.Ability, false)!.Original);
    }

    [InstallTheory]
    [InlineData("hfoo")]
    [InlineData("h000")]
    public void A_reset_takes_what_every_record_of_an_object_has(string id)
    {
        using var files = TempMap.Of(null);
        foreach (var (name, points) in new[] { ("war3map.w3u", 500), ("war3mapSkin.w3u", 700) })
        {
            var units = ObjectFile.Empty(ObjectKind.Unit);
            Record(units).Set("uhpm", 0, 0, new FieldValue.Int(points));
            var second = Record(units);
            second.Set("uhpm", 0, 0, new FieldValue.Int(points + 100));
            second.Set("udef", 0, 0, new FieldValue.Int(9));
            File.WriteAllBytes(Path.Combine(files.Folder, name), units.ToBytes());
        }

        var map = OpenedMap.Open(files.Map);
        var before = map.Snapshot();
        Assert.Equal("500", map.Field(ObjectKind.Unit, id, "uhpm").Value);

        map.Set(ObjectKind.Unit, id, "uhpm", 0, null);
        Assert.False(map.Field(ObjectKind.Unit, id, "uhpm").Changed);
        Assert.Equal(2, Left("udef"));
        map.Undo();
        map.Set(ObjectKind.Unit, id, "uhpm", 0, "420");
        Assert.False(map.Field(ObjectKind.Unit, id, "uhpm").Changed);
        map.Undo();
        Assert.Equal(before, map.Snapshot());

        Assert.Equal(2, map.Objects.Reset(ObjectKind.Unit, id));
        Assert.Equal(0, Left("uhpm") + Left("udef"));
        Assert.All(map.Object(ObjectKind.Unit, id).Fields, field => Assert.False(field.Changed));
        var after = map.Snapshot();
        map.Undo();
        Assert.Equal(before, map.Snapshot());
        map.Redo();
        Assert.Equal(after, map.Snapshot());

        ObjectEntry Record(ObjectFile file) => id == "hfoo" ? file.AddOriginal(id) : file.AddCustom("hfoo", id);

        int Left(string field) => new[] { false, true }.Select(skin => map.FileOf(ObjectKind.Unit, skin)!)
            .SelectMany(file => file.Original.Concat(file.Custom)).SelectMany(entry => entry.Mods).Count(mod => mod.Field == field);
    }

    [InstallFact]
    public void Past_limit_warns_not_fails()
    {
        using var map = TempMap.Of("we-3.0");
        var session = OpenedMap.Open(map.Map);
        Assert.Null(session.Field(ObjectKind.Unit, "hfoo", "uhpm").Warning);

        session.Set(ObjectKind.Unit, "hfoo", "uhpm", 0, "600000");
        session.Set(ObjectKind.Unit, "h000", "uhpm", 0, "0");
        session.Set(ObjectKind.Unit, "hfoo", "unam", 0, "");

        var hitPoints = session.Field(ObjectKind.Unit, "hfoo", "uhpm");
        Assert.Equal("600000", hitPoints.Value);
        Assert.Equal("Above World Editor's limit of 500000.", hitPoints.Warning);
        Assert.Equal(
            "Below World Editor's limit of 1.",
            session.Field(ObjectKind.Unit, "h000", "uhpm").Warning);
        Assert.Equal("May not be empty.", session.Field(ObjectKind.Unit, "hfoo", "unam").Warning);

        var units = TestGame.Install.Kind(ObjectKind.Unit);
        var footman = units.Object("hfoo")!;
        var text = units.Fields.First(field =>
            field is { MaxLength: not null, Store: FieldStore.String, Required: false, MaxEntries: null }
            && units.Applies(field, footman));
        var list = units.Fields.First(field =>
            field is { MaxEntries: not null, Store: FieldStore.String, MaxLength: null } && units.Applies(field, footman));
        session.Set(ObjectKind.Unit, "hfoo", text.Id, 0, new string('a', text.MaxLength!.Value + 1));
        var entries = string.Join(",", Enumerable.Repeat("hfoo", list.MaxEntries!.Value + 1));
        session.Set(ObjectKind.Unit, "hfoo", list.Id, 0, entries);
        var view = session.Object(ObjectKind.Unit, "hfoo");
        Assert.Equal(
            $"Longer than World Editor's limit of {text.MaxLength} characters.",
            view.Field(text.Id).Warning);
        Assert.Equal(
            $"More than World Editor's limit of {list.MaxEntries} entries.",
            view.Field(list.Id).Warning);
    }

    [InstallFact]
    public void Text_in_number_field_refused()
    {
        using var map = TempMap.Of("we-3.0");
        var session = OpenedMap.Open(map.Map);

        Assert.Equal(ObjectsError.NotNumber, Refused(() => session.Set(ObjectKind.Unit, "hfoo", "uhpm", 0, "lots")));
        Assert.Equal(ObjectsError.NotNumber, Refused(() => session.Set(ObjectKind.Unit, "hfoo", "uhpm", 0, "1.5")));
        Assert.Equal(ObjectsError.NotNumber, Refused(() => session.Set(ObjectKind.Unit, "hfoo", "uhpm", 0, "")));
        Assert.Equal(ObjectsError.NotNumber, Refused(() => session.Set(ObjectKind.Unit, "hfoo", "ua1c", 0, "fast")));
        Assert.Equal(ObjectsError.NotNumber, Refused(() => session.Set(ObjectKind.Unit, "hfoo", "ua1c", 0, "NaN")));
        Assert.Equal(ObjectsError.NotNumber, Refused(() => session.Set(ObjectKind.Unit, "hfoo", "ua1c", 0, "1,5")));

        Assert.False(session.Dirty);
        Assert.False(session.Field(ObjectKind.Unit, "hfoo", "uhpm").Changed);
        Assert.DoesNotContain(session.FileOf(ObjectKind.Unit, false)!.Original, entry => entry.BaseId == "hfoo");
    }

    [InstallFact]
    public void Bool_and_choice_values_are_checked()
    {
        using var map = TempMap.Of("we-3.0");
        var session = OpenedMap.Open(map.Map);

        // A yes/no field takes 1 or 0 only.
        Assert.Equal(ObjectsError.BadValue, Refused(() => session.Set(ObjectKind.Unit, "hfoo", "ubdg", 0, "7")));
        Assert.Equal(ObjectsError.BadValue, Refused(() => session.Set(ObjectKind.Unit, "hfoo", "ubdg", 0, "-1")));
        Assert.Equal(ObjectsError.BadValue, Refused(() => session.Set(ObjectKind.Unit, "hfoo", "ubdg", 0, "Yes")));
        Assert.Equal(ObjectsError.BadValue, Refused(() => session.Set(ObjectKind.Unit, "hfoo", "ubdg", 0, "")));

        // A choice of one value takes one of its list's values, not anything else and not a label that differs.
        Assert.Equal(ObjectsError.BadValue, Refused(() => session.Set(ObjectKind.Unit, "hfoo", "udty", 0, "Bogus")));
        Assert.Equal(ObjectsError.BadValue, Refused(() => session.Set(ObjectKind.Unit, "hfoo", "udty", 0, "Fortified")));
        Assert.Equal(ObjectsError.BadValue, Refused(() => session.Set(ObjectKind.Unit, "hfoo", "udty", 0, "")));
        Assert.Equal(ObjectsError.BadValue, Refused(() => session.Set(ObjectKind.Unit, "hfoo", "udea", 0, "7")));   // stored as int
        Assert.Equal(ObjectsError.BadValue, Refused(() => session.Set(ObjectKind.Unit, "hfoo", "udea", 0, "fast")));
        var message = Assert.Throws<RefusedException>(() => session.Set(ObjectKind.Unit, "hfoo", "udty", 0, "Bogus"))
            .Message;
        Assert.Contains("\"Bogus\"", message);
        Assert.Contains("fort", message);
        Assert.False(session.Dirty);

        session.Set(ObjectKind.Unit, "hfoo", "ubdg", 0, "1");
        Assert.Equal("1", session.Field(ObjectKind.Unit, "hfoo", "ubdg").Value);

        // Case does not matter; the value is stored as the list spells it.
        session.Set(ObjectKind.Unit, "hfoo", "udty", 0, "FORT");
        Assert.Equal("fort", session.Field(ObjectKind.Unit, "hfoo", "udty").Value);
        session.Set(ObjectKind.Unit, "hfoo", "ua1t", 0, "Pierce");
        Assert.Equal("pierce", session.Field(ObjectKind.Unit, "hfoo", "ua1t").Value);
        var main = session.FileOf(ObjectKind.Unit, false)!.Original.Single(entry => entry.BaseId == "hfoo");
        Assert.Equal(new FieldValue.Text("fort"), main.Find("udty", 0)!.Value);
        session.Set(ObjectKind.Unit, "hfoo", "udea", 0, "2");
        Assert.Equal(new FieldValue.Int(2), main.Find("udea", 0)!.Value);

        // Its standard value takes the map's away.
        session.Set(ObjectKind.Unit, "hfoo", "udty", 0, session.Field(ObjectKind.Unit, "hfoo", "udty").Base);
        Assert.False(session.Field(ObjectKind.Unit, "hfoo", "udty").Changed);
    }

    [InstallFact]
    public void Every_standard_bool_and_choice_value_is_taken()
    {
        using var map = TempMap.Of(null);
        var session = OpenedMap.Open(map.Map);
        var refused = new List<string>();
        var tried = 0;
        foreach (var kind in Enum.GetValues<ObjectKind>())
        {
            var data = TestGame.Install.Kind(kind);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var standard in data.Objects)
            {
                foreach (var (key, value) in standard.Values)
                {
                    var parts = key.Split(':');
                    var field = data.Field(parts[0]);
                    var single = field?.Choice is { } choice && TestGame.Install.Choices.TryGetValue(choice, out var list)
                        && !list.Flags;
                    if (field == null || (field.Type != FieldType.Bool && !single) || !seen.Add(field.Id + "=" + value))
                    {
                        continue;
                    }

                    var level = parts.Length > 1 ? int.Parse(parts[1]) : 0;
                    tried++;
                    try
                    {
                        session.Set(kind, standard.Id, field.Id, level, value);
                    }
                    catch (RefusedException exception) when (exception.Code is ObjectsError.BadValue or ObjectsError.NotNumber)
                    {
                        refused.Add($"{standard.Id} {key} = \"{value}\": {exception.Message}");
                    }
                    catch (RefusedException)
                    {
                        // A field that does not apply to the object (or a level past its count) is no value check.
                    }
                }
            }
        }
        Assert.True(tried > 100, $"{tried} values tried");
        Assert.Empty(refused);
    }

    [InstallFact]
    public void Standard_choice_in_the_lists_spelling_changes_nothing()
    {
        // The game's data spells some standard choice values unlike World Editor's list ("no occlusion" against
        // "No occlusion"): setting the list's spelling of the standard value is no change.
        var found = new List<(ObjectKind Kind, string Id, string Field, int Level, string Spelling)>();
        foreach (var kind in Enum.GetValues<ObjectKind>())
        {
            var data = TestGame.Install.Kind(kind);
            foreach (var standard in data.Objects)
            {
                foreach (var (key, value) in standard.Values)
                {
                    var parts = key.Split(':');
                    var field = data.Field(parts[0]);
                    if (field?.Choice is not { } choice || !TestGame.Install.Choices.TryGetValue(choice, out var list) || list.Flags
                        || standard.Modes.ContainsKey(key))
                    {
                        continue;
                    }

                    var entry = list.Entries.FirstOrDefault(entry =>
                        entry.Value != value && string.Equals(entry.Value, value, StringComparison.OrdinalIgnoreCase));
                    if (entry != null && found.Count < 5)
                    {
                        found.Add((kind, standard.Id, field.Id, parts.Length > 1 ? int.Parse(parts[1]) : 0, entry.Value));
                    }
                }
            }
        }

        Assert.NotEmpty(found);
        using var map = TempMap.Of(null);
        var session = OpenedMap.Open(map.Map);
        foreach (var (kind, id, field, level, spelling) in found)
        {
            session.Set(kind, id, field, level, spelling);
            Assert.False(session.Dirty);
            Assert.DoesNotContain(
                session.Object(kind, id).Fields,
                view => view.Id == field && view.Level == level && view.Changed);
        }
    }

    [InstallFact]
    public void Yes_no_field_set_back_to_no_where_the_data_has_none_changes_nothing()
    {
        // The data has no value ("-") for the footman's Display As Neutral Hostile; the game reads that as No
        // (mdlsvensson, 2026-10-27: toggling it on and off left the footman changed).
        Assert.False(TestGame.Install.Kind(ObjectKind.Unit).Object("hfoo")!.Values.ContainsKey("uhos"));
        using var map = TempMap.Of(null);
        var session = OpenedMap.Open(map.Map);

        session.Set(ObjectKind.Unit, "hfoo", "uhos", 0, "1");
        Assert.True(session.Dirty);
        session.Set(ObjectKind.Unit, "hfoo", "uhos", 0, "0");

        foreach (var skin in new[] { false, true })
        {
            Assert.DoesNotContain(session.FileOf(ObjectKind.Unit, skin)?.Original ?? [], entry => entry.Id == "hfoo");
        }
        Assert.DoesNotContain(session.Object(ObjectKind.Unit, "hfoo").Fields, view => view.Changed);
        Assert.False(session.Tree(ObjectKind.Unit).Single(entry => entry.Id == "hfoo").Changed);
    }

    [Theory]
    [InlineData(ObjectKind.Unit, "hfoo", "umpm", 0, "100")]
    [InlineData(ObjectKind.Unit, "hfoo", "umpr", 0, "1.5")]
    [InlineData(ObjectKind.Ability, "AHhb", "aare", 1, "200")]
    public void A_number_set_back_to_0_where_the_data_has_none_changes_nothing(ObjectKind kind, string id, string field, int level, string other)
    {
        using var files = TempMap.Of(null);
        var map = OpenedMap.Open(files.Map, TestGame.Export);
        Assert.Equal("", map.Field(kind, id, field, level).Base);

        map.Set(kind, id, field, level, other);
        Assert.True(map.Dirty);
        map.Set(kind, id, field, level, "0");

        Assert.False(map.Field(kind, id, field, level).Changed);
        Assert.False(map.Dirty);
    }

    // The page writes flags as World Editor's list spells and sorts them, the game's data as air,ground,debris,enemy,neutral,organic.
    [Fact]
    public void Flags_ticked_off_and_on_again_change_nothing()
    {
        using var files = TempMap.Of(null);
        var map = OpenedMap.Open(files.Map, TestGame.Export);

        map.Set(ObjectKind.Ability, "AHtb", "atar", 1, "enemies,ground,debris,neutral,organic");
        Assert.True(map.Field(ObjectKind.Ability, "AHtb", "atar", 1).Changed);
        map.Set(ObjectKind.Ability, "AHtb", "atar", 1, "air,enemies,ground,debris,neutral,organic");

        Assert.False(map.Field(ObjectKind.Ability, "AHtb", "atar", 1).Changed);
        Assert.False(map.Dirty);
    }

    [Theory]
    [InlineData("air,enemies", "enemy, Air", true)]
    [InlineData("air", "air,other", false)]
    [InlineData("air,other", "other,air", true)]
    [InlineData("", "air", false)]
    [InlineData("", "", true)]
    public void Flags_are_the_same_in_any_order_and_spelling(string value, string standard, bool same)
    {
        var field = TestGame.Export.Kind(ObjectKind.Ability).Field("atar")!;
        Assert.Equal(same, FieldValues.IsStandard(TestGame.Export, field, new FieldValue.Text(value), standard));
    }

    [Fact]
    public void A_choice_picked_again_that_the_data_spells_otherwise_changes_nothing()
    {
        using var export = new ExportCopy();
        export.Change("ui/uniteditordata.txt", text => text.Replace(
            "02=STR,WESTRING_UE_ATTRIBUTETYPE_STR", "02=STR,WESTRING_UE_ATTRIBUTETYPE_STR\r\n02_Alt=strong", StringComparison.Ordinal));
        export.Change("units/unitbalance.slk", text => text.Replace("\"STR\"", "\"strong\"", StringComparison.Ordinal));
        using var files = TempMap.Of(null);
        var map = OpenedMap.Open(files.Map, export.Data);
        Assert.Equal("strong", map.Field(ObjectKind.Unit, "Hpal", "upra").Value);

        map.Set(ObjectKind.Unit, "Hpal", "upra", 0, "INT");
        Assert.True(map.Dirty);
        map.Set(ObjectKind.Unit, "Hpal", "upra", 0, "STR");

        Assert.False(map.Dirty);
    }

    // In a map from before the game had skin files.
    [Theory]
    [InlineData("umdl", @"units\x.mdl", null)]
    [InlineData("unam", "Soldier", "Guard")]
    public void A_field_put_back_in_a_map_without_skin_files_leaves_nothing_unsaved(string field, string other, string? before)
    {
        using var files = TempMap.Of(null);
        var units = ObjectFile.Empty(ObjectKind.Unit);
        var unit = units.AddCustom("hfoo", "h000");
        unit.Set("uhpm", 0, 0, new FieldValue.Int(500));
        unit.Set("unam", 0, 0, new FieldValue.Text("Guard"));
        File.WriteAllBytes(Path.Combine(files.Folder, "war3map.w3u"), units.ToBytes());
        var map = OpenedMap.Open(files.Map, TestGame.Export);
        var skins = Path.Combine(files.Folder, "war3mapSkin.w3u");

        map.Set(ObjectKind.Unit, "h000", field, 0, other);
        Assert.True(map.Dirty);
        map.Set(ObjectKind.Unit, "h000", field, 0, before);

        Assert.False(map.Dirty);

        // Nor does a save for something else make a skin file that says nothing.
        map.Set(ObjectKind.Unit, "h000", "uhpm", 0, "600");
        map.Save();
        Assert.Equal(before != null, File.Exists(skins));

        // A new object is in both files, as World Editor has it.
        map.Objects.Create(ObjectKind.Unit, "hfoo");
        map.Save();
        Assert.True(File.Exists(skins));
    }

    [InstallFact]
    public void Read_only_kind_refuses()
    {
        using var map = TempMap.Of("we-3.0");
        File.WriteAllBytes(Path.Combine(map.Folder, "war3map.w3a"), [3, 0, 0, 0, 0]);
        var session = OpenedMap.Open(map.Map);

        Assert.Equal(ObjectsError.ReadOnly, Refused(() => session.Set(ObjectKind.Ability, "AHhb", "acdn", 1, "5")));
        Assert.Equal(ObjectsError.ReadOnly, Refused(() => session.Set(ObjectKind.Ability, "A000", "anam", 0, "Name")));
        Assert.False(session.Dirty);
        Assert.NotNull(session.FileOf(ObjectKind.Ability, true)!.Custom.Single().Find("anam", 0));

        session.Set(ObjectKind.Unit, "hfoo", "uhpm", 0, "500");   // other kinds can still be edited
        Assert.True(session.Dirty);

        // A version 3 record with two set flags is read only; the kind's other objects are not.
        var bytes = File.ReadAllBytes(Fixtures.PathOf("we-3.0/war3map.w3u"));
        using var twoSets = TempMap.Of(null);
        File.WriteAllBytes(
            Path.Combine(twoSets.Folder, "war3map.w3u"),
            [.. bytes[..20], 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, .. bytes[28..]]);
        var sets = OpenedMap.Open(twoSets.Map);
        Assert.Equal(ObjectsError.ReadOnly, Refused(() => sets.Set(ObjectKind.Unit, "h000", "uhpm", 0, "5")));
        sets.Set(ObjectKind.Unit, "hfoo", "uhpm", 0, "500");
        Assert.Equal("500", sets.Field(ObjectKind.Unit, "hfoo", "uhpm").Value);
    }

    private static Enum Refused(Action edit) => Assert.Throws<RefusedException>(edit).Code;
}
