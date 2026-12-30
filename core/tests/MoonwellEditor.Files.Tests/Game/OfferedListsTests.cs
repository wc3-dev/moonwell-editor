using Moonwell.GameData;
using MoonwellEditor.Files.Game;
using FieldType = MoonwellEditor.Files.Game.FieldType;

namespace MoonwellEditor.Files.Tests.Game;

/// <summary>The lists World Editor offers for a ground texture and a shadow (mdlsvensson, 2026-10-27).</summary>
public sealed class OfferedListsTests
{
    [Fact]
    public void Splats_are_listed_by_world_editors_names_after_none()
    {
        MetaRow[] table = [Row("INIT"), Row("HTOW"), Row("HSMA")];

        var list = OfferedLists.Splats(table, key => key == "WESTRING_UBERSPLAT_HSMA" ? "Human Small Building" : key);

        // HTOW has no name here, so it shows its code; INIT is not a splat.
        Assert.False(list.Flags);
        Assert.Equal(
            [("", "None"), ("HTOW", "HTOW"), ("HSMA", "Human Small Building")],
            list.Entries.Select(entry => (entry.Value, entry.Label)));

        static MetaRow Row(string id) => new(id, new Dictionary<string, string>());
    }

    [InstallFact]
    public void The_game_has_both_and_their_fields_name_them()
    {
        var data = FreshGame.Data;
        var units = data.Kind(ObjectKind.Unit);
        var townHall = units.Object("htow")!;

        var splat = units.Field("uubs")!;
        Assert.Equal(FieldType.String, splat.Type);
        Assert.Contains(data.Choices[splat.Choice!].Entries, entry => entry.Value == townHall.Values["uubs"] && entry.Label != entry.Value);
        Assert.Contains(data.Choices[units.Field("ushb")!.Choice!].Entries, entry => entry.Value == townHall.Values["ushb"]);
        Assert.Equal("shadowTexture", data.Kind(ObjectKind.Destructable).Field("bshd")!.Choice);
    }

    [InstallFact]
    public void Shadows_are_listed_under_buildings_and_destructables_by_the_objects_that_have_them()
    {
        var list = FreshGame.Data.Choices["shadowTexture"];
        var house = list.Entries.Single(entry => entry.Value == "ShadowHouse");
        var tree = list.Entries.First(entry => entry.Group == "Destructibles");

        Assert.Equal(("", "None", null), (list.Entries[0].Value, list.Entries[0].Label, list.Entries[0].Group));
        Assert.Equal("Buildings", house.Group);
        Assert.StartsWith("Farm", house.Label);
        Assert.NotEqual("", tree.Label);
        // Each shadow once per heading.
        Assert.Equal(list.Entries.Count, list.Entries.Select(entry => (entry.Group, FileNames.Key(entry.Value))).Distinct().Count());
    }
}
