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

    // Upgrades are the odd ones: which of their fields hold a list goes by the effects they name.
    [InstallFact]
    public void Every_object_uses_what_its_own_view_shows_in_a_list()
    {
        using var files = TempMap.Of("we-heavy");
        var map = OpenedMap.Open(files.Map).Objects;
        var shown = new Dictionary<(ObjectKind Kind, string Id), List<string>>();
        foreach (var kind in ObjectRules.Kinds)
        {
            foreach (var entry in map.Tree(kind))
            {
                var view = map.Object(kind, entry.Id);
                foreach (var use in view.Fields.Where(field => field.ListOf != null)
                    .SelectMany(field => field.Value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(id => (field.ListOf, Id: id, field.Label)))
                    .SelectMany(each => ObjectRules.ListKinds[each.ListOf!.Value].Select(named => (Named: (named, each.Id), each.Label)))
                    .Distinct()
                    .GroupBy(each => each.Named, each => each.Label))
                {
                    if (!shown.TryGetValue(use.Key, out var users))
                    {
                        shown[use.Key] = users = [];
                    }

                    users.Add($"{kind} {entry.Id} {view.Name}: {string.Join(", ", use)}");
                }
            }
        }

        Assert.NotEmpty(shown);
        Assert.All(shown, each => Assert.Equal(
            each.Value.Order(StringComparer.Ordinal),
            map.UsedBy(each.Key.Kind, each.Key.Id).Select(user => $"{user.Kind} {user.Id} {user.Name}: {string.Join(", ", user.Fields)}").Order(StringComparer.Ordinal)));
    }
}
