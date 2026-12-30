namespace MoonwellEditor.Objects.Tests;

/// <summary>What objects are called in the tree and in what names them.</summary>
public sealed class NamesTests
{
    [Fact]
    public void The_suffix_a_map_gives_an_upgrade_shows_after_its_name()
    {
        using var files = TempMap.Of(null);
        var map = OpenedMap.Open(files.Map, TestGame.Export);

        map.Set(ObjectKind.Upgrade, "Rhme", "gnsf", 1, "(Orcs)");

        Assert.Equal("(Orcs)", map.Tree(ObjectKind.Upgrade).Single(each => each.Id == "Rhme").Suffix);
    }

    [Fact]
    public void A_suffix_that_the_map_empties_is_gone()
    {
        using var export = new ExportCopy();
        export.Change("_locales/enus.w3mod/units/humanunitstrings.txt", text => text.Replace(
            "[hfoo]", "[hfoo]\r\nEditorSuffix=(Morphed)", StringComparison.Ordinal));
        using var files = TempMap.Of(null);
        var map = OpenedMap.Open(files.Map, export.Data);
        var id = map.Objects.Create(ObjectKind.Unit, "hfoo");
        Assert.Equal("(Morphed)", SuffixOf(id));

        map.Set(ObjectKind.Unit, id, "unsf", 0, "");

        Assert.Equal("", SuffixOf(id));

        string SuffixOf(string unit) => map.Tree(ObjectKind.Unit).Single(each => each.Id == unit).Suffix;
    }

    // The game's data has the names and suffixes of its destructables as keys of World Editor's texts.
    [InstallFact]
    public void The_field_of_a_suffix_has_the_words_of_the_tree()
    {
        using var files = TempMap.Of(null);
        var map = OpenedMap.Open(files.Map, TestGame.Install);

        var shown = map.Object(ObjectKind.Destructable, "ATg1").Fields.Single(field => field.Id == "bsuf").Value;

        Assert.DoesNotContain("WESTRING", shown, StringComparison.Ordinal);
        Assert.NotEqual("", shown);
        Assert.Equal(map.Tree(ObjectKind.Destructable).Single(each => each.Id == "ATg1").Suffix, shown);
    }

    [Fact]
    public void Used_by_tells_two_objects_of_one_name_apart()
    {
        using var files = TempMap.Of(null);
        var map = OpenedMap.Open(files.Map, TestGame.Export);
        foreach (var suffix in new[] { "(Elite)", "(Plain)" })
        {
            var id = map.Objects.Create(ObjectKind.Unit, "hfoo");
            map.SetAll(ObjectKind.Unit, id, new("unam", 0, "Guard"), new("unsf", 0, suffix), new("uabi", 0, "AHhb"));
        }

        Assert.Equal(
            ["(Elite)", "(Plain)"],
            map.Objects.UsedBy(ObjectKind.Ability, "AHhb").Where(user => user.Name == "Guard").Select(user => user.Suffix));
    }

    [Fact]
    public void The_base_has_the_name_that_the_map_gives_it()
    {
        using var files = TempMap.Of(null);
        var map = OpenedMap.Open(files.Map, TestGame.Export);
        map.Set(ObjectKind.Unit, "hfoo", "unam", 0, "Soldier");
        var id = map.Objects.Create(ObjectKind.Unit, "hfoo");

        Assert.Equal("Soldier", map.Object(ObjectKind.Unit, "hfoo").Chain[^1].Name);
        Assert.Equal("Soldier", map.Object(ObjectKind.Unit, id).Chain[^2].Name);
    }
}
