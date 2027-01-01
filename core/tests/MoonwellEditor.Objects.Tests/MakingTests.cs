using System.Text.RegularExpressions;

namespace MoonwellEditor.Objects.Tests;

/// <summary>New, copied and deleted objects, and their ids.</summary>
public sealed class MakingTests
{
    [InstallFact]
    public void New_ids_follow_world_editor()
    {
        using var files = TempMap.Of("we-3.0");
        var map = OpenedMap.Open(files.Map).Objects;

        Assert.Equal("h001", map.Create(ObjectKind.Unit, "hfoo"));
        Assert.Equal("h002", map.Create(ObjectKind.Unit, "hpea"));
        Assert.Equal("H000", map.Create(ObjectKind.Unit, "Hpal"));
        Assert.Equal("I001", map.Create(ObjectKind.Item, "ratf"));
        Assert.Equal("B001", map.Create(ObjectKind.Destructable, "DTrf"));
        Assert.Equal("D001", map.Create(ObjectKind.Doodad, "UObb"));
        Assert.Equal("A001", map.Create(ObjectKind.Ability, "AHhb"));
        Assert.Equal("B001", map.Create(ObjectKind.Buff, "BNab"));
        Assert.Equal("R001", map.Create(ObjectKind.Upgrade, "Rhme"));
        Assert.Equal("h00Z", map.Create(ObjectKind.Unit, "hfoo", "h00Z"));
        Assert.Equal("h003", map.Create(ObjectKind.Unit, "hfoo"));

        Assert.Equal(ObjectsError.IdTaken, Refused(() => map.Create(ObjectKind.Ability, "AHhb", "A000")));
        Assert.Equal(ObjectsError.IdTaken, Refused(() => map.Create(ObjectKind.Unit, "hfoo", "hpea")));
        Assert.Equal(ObjectsError.IdTaken, Refused(() => map.Create(ObjectKind.Unit, "hfoo", "h001")));
        Assert.Equal(ObjectsError.IdInvalid, Refused(() => map.Create(ObjectKind.Unit, "hfoo", "h0")));
        Assert.Equal(ObjectsError.NoObject, Refused(() => map.Create(ObjectKind.Unit, "zzzz")));
        Assert.Equal(ObjectsError.NoObject, Refused(() => map.Create(ObjectKind.Unit, "h001")));

        // The new object is in both files, with no modifications, after the map's own objects.
        var view = map.Object(ObjectKind.Unit, "h001");
        Assert.Equal("hfoo", view.BaseId);
        Assert.Equal("Footman", view.Name);
        Assert.All(view.Fields, field => Assert.False(field.Changed, field.Id));
        string[] units = ["h000", "h001", "h002", "H000", "h00Z", "h003"];
        foreach (var skin in new[] { false, true })
        {
            var file = map.FileOf(ObjectKind.Unit, skin)!;
            Assert.Equal(units, file.Custom.Select(entry => entry.Id));
            Assert.Empty(file.Custom[1].Mods);
            Assert.Equal(1, file.Custom[1].SetCount);
        }

        Assert.Equal(
            units.Order(StringComparer.Ordinal),
            map.Tree(ObjectKind.Unit).Where(entry => entry.BaseId != null).Select(entry => entry.Id).Order(StringComparer.Ordinal));
    }

    [InstallFact]
    public void A_copy_has_the_objects_changes_and_texts_of_its_own()
    {
        using var files = TempMap.Of("we-3.0");
        var opened = OpenedMap.Open(files.Map);
        var map = opened.Objects;

        opened.Set(ObjectKind.Unit, "hfoo", "uhpm", 0, "500");
        Assert.Equal("h001", map.Copy(ObjectKind.Unit, "h000"));
        Assert.Equal("h002", map.Copy(ObjectKind.Unit, "hfoo"));
        Assert.Equal("A00A", map.Copy(ObjectKind.Ability, "A000", "A00A"));

        // A unit is a hero by its id, so a copy of a hero based on a peasant is a hero too.
        map.Create(ObjectKind.Unit, "hpea", "H00P");
        Assert.Equal("H000", map.Copy(ObjectKind.Unit, "H00P"));

        var copy = map.Object(ObjectKind.Unit, "h001");
        Assert.Equal("hpea", copy.BaseId);
        Assert.Equal(map.Object(ObjectKind.Unit, "h000").Name, copy.Name);
        var name = map.FileOf(ObjectKind.Unit, true)!.Custom.Single(entry => entry.Id == "h001").Find("unam", 0)!;
        Assert.Equal(new FieldValue.Text(opened.Strings.Get(12)!), name.Value);
        var footman = map.Object(ObjectKind.Unit, "h002");
        Assert.Equal("hfoo", footman.BaseId);
        Assert.Equal("500", footman.Field("uhpm").Value);

        // A field whose id has three letters in the game's data.
        opened.Set(ObjectKind.Ability, "Acrs", "Crs", 1, "0.5");
        Assert.Equal("0.5", opened.Field(ObjectKind.Ability, map.Copy(ObjectKind.Ability, "Acrs"), "Crs", 1).Value);

        Assert.Equal(ObjectsError.IdTaken, Refused(() => map.Copy(ObjectKind.Unit, "hfoo", "h000")));
        Assert.Equal(ObjectsError.NoObject, Refused(() => map.Copy(ObjectKind.Unit, "zzzz")));
    }

    [InstallFact]
    public void Only_custom_objects_can_be_deleted_and_their_ids_are_free_again()
    {
        using var files = TempMap.Of("we-3.0");
        var map = OpenedMap.Open(files.Map).Objects;
        Assert.Equal("h001", map.Create(ObjectKind.Unit, "hfoo"));

        map.Delete(ObjectKind.Unit, "h001");

        Assert.Null(map.Find(ObjectKind.Unit, "h001"));
        Assert.DoesNotContain(map.FileOf(ObjectKind.Unit, false)!.Custom, entry => entry.Id == "h001");
        Assert.DoesNotContain(map.FileOf(ObjectKind.Unit, true)!.Custom, entry => entry.Id == "h001");
        Assert.Equal("h001", map.Create(ObjectKind.Unit, "hfoo"));
        Assert.Equal(ObjectsError.NoObject, Refused(() => map.Delete(ObjectKind.Unit, "hfoo")));
        Assert.Equal(ObjectsError.NoObject, Refused(() => map.Delete(ObjectKind.Unit, "zzzz")));
    }

    [InstallFact]
    public void Next_id_is_the_one_a_new_object_gets()
    {
        using var files = TempMap.Of("we-3.0");
        var opened = OpenedMap.Open(files.Map);
        var map = opened.Objects;

        // The map has h000 and A000; asking makes nothing.
        Assert.Equal("h001", map.NextId(ObjectKind.Unit, "hfoo"));
        Assert.Equal("h001", map.NextId(ObjectKind.Unit, "hfoo"));
        Assert.Equal("H000", map.NextId(ObjectKind.Unit, "Hpal"));
        Assert.Equal("A001", map.NextId(ObjectKind.Ability, "AHhb"));
        Assert.Equal("h001", map.NextId(ObjectKind.Unit, "h000"));
        Assert.Equal(["o000", "u000", "e000", "n000", "O000"], new[] { "ogru", "ugho", "earc", "nzom", "Obla" }.Select(from => map.NextId(ObjectKind.Unit, from)));
        Assert.False(opened.Dirty);

        Assert.Equal(map.NextId(ObjectKind.Unit, "hfoo"), map.Create(ObjectKind.Unit, "hfoo"));
        Assert.Equal("h002", map.NextId(ObjectKind.Unit, "hfoo"));
        Assert.Equal(ObjectsError.NoObject, Refused(() => map.NextId(ObjectKind.Unit, "zzzz")));
    }

    [InstallFact]
    public void A_unit_is_a_hero_by_its_own_id()
    {
        using var files = TempMap.Of("we-3.0");
        var opened = OpenedMap.Open(files.Map);
        var map = opened.Objects;

        // World Editor makes a Peasant copied to an upper-case H id a hero, with the hero fields (mdlsvensson, 2026-10-28).
        var hero = map.Object(ObjectKind.Unit, map.Create(ObjectKind.Unit, "hpea", "H00P"));
        Assert.Contains(hero.Fields, field => field.Id == "ustr");
        Assert.Contains(hero.Fields, field => field.Id == "uhab");
        Assert.Contains(hero.Chain, link => link.Name == "Hero");
        opened.Set(ObjectKind.Unit, "H00P", "ustr", 0, "30");
        Assert.Equal("30", opened.Field(ObjectKind.Unit, "H00P", "ustr").Value);

        var unit = map.Object(ObjectKind.Unit, map.Create(ObjectKind.Unit, "Hpal", "h00P"));
        Assert.DoesNotContain(unit.Fields, field => field.Id == "ustr");
    }

    [Fact]
    public void A_typed_id_may_have_signs()
    {
        using var files = TempMap.Of(null);
        var map = OpenedMap.Open(files.Map, TestGame.Export).Objects;

        foreach (var id in new[] { "A00!", "A~#%", "A+-.", "!!!!" })
        {
            Assert.Equal(id, map.Create(ObjectKind.Ability, "AHhb", id));
            Assert.Equal(ObjectsError.IdTaken, Refused(() => map.Create(ObjectKind.Ability, "AHhb", id)));
        }

        foreach (var id in new[] { "A0,0", "A00 ", "A00å", "A00!!", "A0", "" })
        {
            Assert.Equal(ObjectsError.IdInvalid, Refused(() => map.Create(ObjectKind.Ability, "AHhb", id)));
        }
    }

    // A placed one of either kind is in the same list of the map, with its id alone.
    [Fact]
    public void Doodads_and_destructables_share_their_ids()
    {
        using var files = TempMap.Of(null);
        var map = OpenedMap.Open(files.Map, TestGame.Export);
        map.Objects.Create(ObjectKind.Doodad, "ZPlp", "D001");

        Assert.Equal(ObjectsError.IdTaken, Refused(ObjectKind.Destructable, "LTlt", "D001"));
        Assert.Equal(ObjectsError.IdTaken, Refused(ObjectKind.Doodad, "ZPlp", "LTlt"));
        Assert.Equal("D001", map.Objects.Create(ObjectKind.Unit, "hfoo", "D001"));

        Enum Refused(ObjectKind kind, string from, string id) =>
            Assert.Throws<RefusedException>(() => map.Objects.Create(kind, from, id)).Code;
    }

    [Fact]
    public void The_page_checks_an_id_as_the_core_does()
    {
        var rule = new Regex(ObjectRules.Id);
        foreach (var letter in Enumerable.Range(0, 0x180).Select(code => (char)code))
        {
            foreach (var id in new[] { $"{letter}000", $"00{letter}0", $"000{letter}", $"0000{letter}", $"00{letter}" })
            {
                Assert.True(rule.IsMatch(id) == ObjectIds.IsValid(id), $"{(int)letter:x2} in \"{id}\"");
            }
        }
    }

    [InstallFact]
    public void A_read_only_kind_and_object_refuse()
    {
        using var files = TempMap.Of("we-3.0");
        File.WriteAllBytes(Path.Combine(files.Folder, "war3map.w3a"), [3, 0, 0, 0, 0]);
        var opened = OpenedMap.Open(files.Map);
        Assert.Equal(ObjectsError.ReadOnly, Refused(() => opened.Objects.Create(ObjectKind.Ability, "AHhb")));
        Assert.Equal(ObjectsError.ReadOnly, Refused(() => opened.Objects.Copy(ObjectKind.Ability, "A000")));
        Assert.Equal(ObjectsError.ReadOnly, Refused(() => opened.Objects.Delete(ObjectKind.Ability, "A000")));
        Assert.False(opened.Dirty);

        // A version 3 record with two set flags is read only; the kind's other objects are not.
        var bytes = File.ReadAllBytes(Fixtures.PathOf("we-3.0/war3map.w3u"));
        using var twoSets = TempMap.Of(null);
        File.WriteAllBytes(
            Path.Combine(twoSets.Folder, "war3map.w3u"),
            [.. bytes[..20], 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, .. bytes[28..]]);
        var sets = OpenedMap.Open(twoSets.Map).Objects;
        Assert.Equal(ObjectsError.ReadOnly, Refused(() => sets.Delete(ObjectKind.Unit, "h000")));
        Assert.Equal(ObjectsError.ReadOnly, Refused(() => sets.Copy(ObjectKind.Unit, "h000")));
        Assert.Equal("h001", sets.Create(ObjectKind.Unit, "hfoo"));
    }

    // World Editor saves such a record with the last value alone (seen in 3.0.1).
    [Fact]
    public void The_last_value_counts_when_a_field_is_there_twice()
    {
        using var files = TempMap.Of(null);
        var units = ObjectFile.Empty(ObjectKind.Unit);
        var entry = units.AddCustom("hfoo", "h000");
        entry.Set("uhpm", 0, 0, new FieldValue.Int(500));
        var other = ObjectFile.Empty(ObjectKind.Unit).AddOriginal("hfoo");
        var second = other.Set("uhpm", 0, 0, new FieldValue.Int(900));
        other.Remove(second);
        entry.Insert(1, second);
        File.WriteAllBytes(Path.Combine(files.Folder, "war3map.w3u"), units.ToBytes());
        var map = OpenedMap.Open(files.Map, TestGame.Export);

        var copy = map.Objects.Copy(ObjectKind.Unit, "h000");

        Assert.Equal(("900", "900"), (map.Field(ObjectKind.Unit, "h000", "uhpm").Value, map.Field(ObjectKind.Unit, copy, "uhpm").Value));
        Assert.Equal([new FieldValue.Int(900)], map.Objects.FileOf(ObjectKind.Unit, false)!.Custom[1].Mods.Select(mod => mod.Value));

        map.Set(ObjectKind.Unit, "h000", "uhpm", 0, "700");
        Assert.Equal("700", map.Field(ObjectKind.Unit, "h000", "uhpm").Value);
        map.Set(ObjectKind.Unit, "h000", "uhpm", 0, null);
        Assert.Empty(map.Objects.FileOf(ObjectKind.Unit, false)!.Custom[0].Mods);

        Assert.True(map.Undo());
        Assert.True(map.Undo());
        Assert.Equal([new FieldValue.Int(500), new FieldValue.Int(900)], map.Objects.FileOf(ObjectKind.Unit, false)!.Custom[0].Mods.Select(mod => mod.Value));
    }

    private static Enum Refused(Action edit) => Assert.Throws<RefusedException>(edit).Code;
}
