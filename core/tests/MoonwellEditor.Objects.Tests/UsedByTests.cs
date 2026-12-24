namespace MoonwellEditor.Objects.Tests;

/// <summary>Which objects name which.</summary>
public sealed class UsedByTests
{
    [InstallFact]
    public void Standard_objects_that_name_an_object_use_it()
    {
        using var files = TempMap.Of(null);
        var map = OpenedMap.Open(files.Map).Objects;
        var units = TestGame.Install.Kind(ObjectKind.Unit);

        // The Paladin's hero abilities hold Holy Light.
        var paladin = Assert.Single(map.UsedBy(ObjectKind.Ability, "AHhb"), each => each.Id == "Hpal");
        Assert.Equal(ObjectKind.Unit, paladin.Kind);
        Assert.Equal(units.Object("Hpal")!.Name, paladin.Name);
        Assert.Contains(units.Field("uhab")!.Label, paladin.Fields);

        // The Barracks trains Footmen.
        Assert.Contains(map.UsedBy(ObjectKind.Unit, "hfoo"), each => each is { Id: "hbar", Kind: ObjectKind.Unit });
        Assert.Empty(map.UsedBy(ObjectKind.Unit, "zzzz"));
    }

    [InstallFact]
    public void The_maps_changes_count()
    {
        using var files = TempMap.Of(null);
        var map = OpenedMap.Open(files.Map);

        // A custom unit given Holy Light uses it; the Paladin no longer does once the map takes it away from its hero abilities
        // and their skin list (which names abilities too).
        var custom = map.Objects.Create(ObjectKind.Unit, "hfoo");
        map.Set(ObjectKind.Unit, custom, "uabi", 0, "AHhb");
        map.SetAll(ObjectKind.Unit, "Hpal", new("uhab", 0, "AHds"), new("uhas", 0, "AHds"));

        var users = map.Objects.UsedBy(ObjectKind.Ability, "AHhb");
        Assert.Equal(ObjectKind.Unit, Assert.Single(users, each => each.Id == custom).Kind);
        Assert.DoesNotContain(users, each => each.Id == "Hpal");
        Assert.Contains(map.Objects.UsedBy(ObjectKind.Ability, "AHds"), each => each.Id == "Hpal");
    }
}
