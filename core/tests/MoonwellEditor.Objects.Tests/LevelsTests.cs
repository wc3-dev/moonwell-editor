using System.Globalization;

namespace MoonwellEditor.Objects.Tests;

/// <summary>An object's number of levels, and values of levels that come and go with it.</summary>
public sealed class LevelsTests
{
    private static readonly string Most = ObjectRules.MostLevels.ToString(CultureInfo.InvariantCulture);

    [Fact]
    public void A_new_level_and_its_values_are_one_edit()
    {
        using var files = TempMap.Of(null);
        var map = OpenedMap.Open(files.Map, TestGame.Export);
        Assert.Equal(3, map.Object(ObjectKind.Ability, "AHhb").Levels);

        // In either order.
        map.SetAll(ObjectKind.Ability, "AHhb", new("acdn", 5, "2"), new("alev", 0, "5"), new("acdn", 4, "3"));

        Assert.Equal("3", map.Field(ObjectKind.Ability, "AHhb", "acdn", 4).Value);
        Assert.Equal("2", map.Field(ObjectKind.Ability, "AHhb", "acdn", 5).Value);
        Assert.True(map.Undo());
        Assert.False(map.Dirty);

        // Not one that it does not get either.
        var refused = Assert.Throws<RefusedException>(
            () => map.SetAll(ObjectKind.Ability, "AHhb", new("alev", 0, "4"), new("acdn", 5, "3")));
        Assert.Equal(ObjectsError.NoField, refused.Code);
        Assert.Equal(3, map.Object(ObjectKind.Ability, "AHhb").Levels);
    }

    // As the page does to put back all that the map changes of an object.
    [Fact]
    public void Levels_and_their_values_are_taken_away_in_one_edit()
    {
        using var files = TempMap.Of(null);
        var map = OpenedMap.Open(files.Map, TestGame.Export);
        map.SetAll(ObjectKind.Ability, "AHhb", new("alev", 0, "4"), new("acdn", 4, "3"));

        map.SetAll(ObjectKind.Ability, "AHhb", new("alev", 0, null), new("acdn", 4, null));

        Assert.Equal(3, map.Object(ObjectKind.Ability, "AHhb").Levels);
        Assert.False(map.Dirty);

        // The standard ability has more levels than the map gives it.
        map.Set(ObjectKind.Ability, "AHhb", "alev", 0, "1");
        map.SetAll(ObjectKind.Ability, "AHhb", new("alev", 0, null), new("acdn", 3, "4"));
        Assert.Equal("4", map.Field(ObjectKind.Ability, "AHhb", "acdn", 3).Value);
    }

    [Theory]
    [InlineData(ObjectKind.Ability, "AHhb", "alev")]
    [InlineData(ObjectKind.Upgrade, "Rhme", "glvl")]
    public void More_levels_than_show_are_refused(ObjectKind kind, string id, string count) =>
        MoreAreRefused(TestGame.Export, kind, id, count);

    // World Editor takes any number, and a damaged map can have one.
    [Theory]
    [InlineData(ObjectKind.Ability, "AHhb", "alev")]
    [InlineData(ObjectKind.Upgrade, "Rhme", "glvl")]
    public void An_object_that_has_more_shows_the_first_and_can_be_mended(ObjectKind kind, string id, string count) =>
        MoreCanBeMended(TestGame.Export, kind, id, count);

    [InstallFact]
    public void A_doodads_variations_are_its_levels()
    {
        MoreAreRefused(TestGame.Install, ObjectKind.Doodad, "ZPlp", "dvar");
        MoreCanBeMended(TestGame.Install, ObjectKind.Doodad, "ZPlp", "dvar");
    }

    private static void MoreAreRefused(GameData game, ObjectKind kind, string id, string count)
    {
        using var files = TempMap.Of(null);
        var map = OpenedMap.Open(files.Map, game);
        map.Set(kind, id, count, 0, Most);
        Assert.Equal(ObjectRules.MostLevels, map.Object(kind, id).Levels);

        foreach (var more in new[] { ObjectRules.MostLevels + 1, int.MaxValue })
        {
            var typed = more.ToString(CultureInfo.InvariantCulture);
            var refused = Assert.Throws<RefusedException>(() => map.Set(kind, id, count, 0, typed));
            Assert.Equal(ObjectsError.BadValue, refused.Code);
            Assert.EndsWith($" can be {Most} at most, not {typed}.", refused.Message, StringComparison.Ordinal);
        }

        Assert.Equal(Most, map.Field(kind, id, count).Value);
    }

    private static void MoreCanBeMended(GameData game, ObjectKind kind, string id, string count)
    {
        using var files = TempMap.Of(null);
        var file = ObjectFile.Empty(kind);
        file.AddOriginal(id).Set(count, 0, 0, new FieldValue.Int(int.MaxValue));
        File.WriteAllBytes(Path.Combine(files.Folder, KindFiles.NameOf(kind, skin: false)), file.ToBytes());
        var map = OpenedMap.Open(files.Map, game);

        var view = map.Object(kind, id);

        Assert.Equal(ObjectRules.MostLevels, view.Levels);
        Assert.Equal(ObjectRules.MostLevels, view.Fields.Max(field => field.Level));
        Assert.Equal("2147483647", view.Field(count).Value);
        Assert.EndsWith(Texts.Get("limit.levels", ("limit", Most)), view.Field(count).Warning, StringComparison.Ordinal);

        map.Set(kind, id, count, 0, "2");
        Assert.Equal(2, map.Object(kind, id).Levels);
        Assert.Null(map.Field(kind, id, count).Warning);
    }
}
