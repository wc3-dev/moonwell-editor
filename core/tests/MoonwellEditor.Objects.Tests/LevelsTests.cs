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

    // The game's own texts name values of an ability that it has no field for.
    [Fact]
    public void The_numbers_that_an_ability_has_no_field_for_are_told_at_each_level()
    {
        using var export = new ExportCopy();
        export.Change("units/abilitymetadata.slk", text => text.Replace("K\"AHsw,AHmc\"", "K\"AHsw,AHmc,AHtb\"", StringComparison.Ordinal));
        export.Change("units/abilitydata.slk", text => text
            .Replace("C;X48;K5\r", "C;X48;K7\r", StringComparison.Ordinal).Replace("C;X110;K5\r", "C;X110;K0.50\r", StringComparison.Ordinal));
        using var files = TempMap.Of(null);
        var map = OpenedMap.Open(files.Map, export.Data);

        var bolt = map.Object(ObjectKind.Ability, "AHtb");
        Assert.DoesNotContain(bolt.Fields, field => field.Id == "adur");
        Assert.Equal([("Dur1", "5"), ("Dur2", "7"), ("Dur3", "5")], Told(bolt));
        Assert.Empty(map.Object(ObjectKind.Ability, "AHhb").OtherNumbers);
        Assert.Empty(map.Object(ObjectKind.Unit, "hfoo").OtherNumbers);

        // Past the last level of the table the game goes on with that one.
        map.Set(ObjectKind.Ability, "AHtb", "alev", 0, "6");
        Assert.Equal(["5", "7", "5", "0.5", "0.5", "0.5"], Told(map.Object(ObjectKind.Ability, "AHtb")).Select(each => each.Item2));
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

    [Fact]
    public void A_reset_puts_back_the_levels_that_do_not_show()
    {
        using var files = TempMap.Of(null);
        var map = OpenedMap.Open(files.Map, TestGame.Export);
        map.Set(ObjectKind.Ability, "AHhb", "Hhb1", 3, "999");
        map.Set(ObjectKind.Ability, "AHhb", "Hhb1", 1, "9");
        map.Set(ObjectKind.Ability, "AHhb", "alev", 0, "2");
        var before = map.Snapshot();

        Assert.Equal(2, map.Objects.Reset(ObjectKind.Ability, "AHhb"));

        Assert.Equal(3, map.Object(ObjectKind.Ability, "AHhb").Levels);
        Assert.NotEqual("999", map.Field(ObjectKind.Ability, "AHhb", "Hhb1", 3).Value);
        Assert.False(map.Dirty);

        // As one edit.
        Assert.True(map.Undo());
        Assert.Equal(before, map.Snapshot());
        Assert.True(map.Redo());
        Assert.False(map.Dirty);
        Assert.Equal(0, map.Objects.Reset(ObjectKind.Ability, "AHhb"));
    }

    [Theory]
    [InlineData(ObjectKind.Ability, "AHhb", "alev", "acdn", "77")]
    [InlineData(ObjectKind.Upgrade, "Rhme", "glvl", "gnam", "Swords")]
    public void A_reset_puts_back_the_levels_above_the_standard_ones(
        ObjectKind kind, string id, string count, string field, string value)
    {
        using var files = TempMap.Of(null);
        var map = OpenedMap.Open(files.Map, TestGame.Export);
        var custom = map.Objects.Create(kind, id);
        foreach (var each in new[] { id, custom })
        {
            map.SetAll(kind, each, new(count, 0, "10"), new(field, 10, value));
            map.Set(kind, each, count, 0, null);
            Assert.DoesNotContain(map.Object(kind, each).Fields, shown => shown.Changed);

            Assert.Equal(1, map.Objects.Reset(kind, each));
            Assert.False(Assert.Single(map.Tree(kind), entry => entry.Id == each).Changed);
        }

        // It stays, as its base.
        Assert.Equal(id, map.Object(kind, custom).BaseId);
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

    [Fact]
    public void A_level_past_the_tables_has_the_values_of_the_last_one()
    {
        using var files = TempMap.Of(null);
        var map = OpenedMap.Open(files.Map, TestGame.Export);
        map.Set(ObjectKind.Ability, "AHtb", "alev", 0, "10");

        Assert.Equal(["325", "325", "325"], new[] { 6, 7, 10 }.Select(level => Value("Htb1", level)));
        Assert.Equal(["BPSE", "BPSE"], new[] { 4, 10 }.Select(level => Value("abuf", level)));

        // The tooltips end at the levels that they name.
        Assert.Equal("", Value("aub1", 10));

        // To type that value changes nothing, and another one is written, be it nothing or 0.
        map.Set(ObjectKind.Ability, "AHtb", "Htb1", 8, "325");
        Assert.False(map.Field(ObjectKind.Ability, "AHtb", "Htb1", 8).Changed);
        map.Set(ObjectKind.Ability, "AHtb", "abuf", 8, "");
        map.Set(ObjectKind.Ability, "AHtb", "Htb1", 8, "0");
        Assert.True(map.Field(ObjectKind.Ability, "AHtb", "abuf", 8).Changed);
        Assert.Equal(("0", true), (Value("Htb1", 8), map.Field(ObjectKind.Ability, "AHtb", "Htb1", 8).Changed));

        string Value(string field, int level) => map.Field(ObjectKind.Ability, "AHtb", field, level).Value;
    }

    // It counts bytes, as the time depends on the machine.
    [Fact]
    public void A_look_at_an_ability_does_not_grow_with_the_square_of_its_levels()
    {
        using var files = TempMap.Of(null);
        var map = OpenedMap.Open(files.Map, TestGame.Export);
        var id = map.Objects.Create(ObjectKind.Ability, "AHtb");
        var ability = map.FileOf(ObjectKind.Ability, false)!.Custom.Single(each => each.Id == id);
        ability.Set("alev", 0, 0, new FieldValue.Int(1000));
        foreach (var field in new[] { "Htb1", "acdn", "adur", "ahdu", "aran" })
        {
            for (var level = 1; level <= 1000; level++)
            {
                ability.Set(field, level, field == "Htb1" ? 1 : 0, new FieldValue.Unreal(level));
            }
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        var shown = map.Object(ObjectKind.Ability, id);

        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 100_000_000);
        Assert.Equal("1000", shown.Field("Htb1", 1000).Value);
    }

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

    private static List<(string, string)> Told(ObjectView ability) => [.. ability.OtherNumbers.Select(each => (each.Key, each.Value))];
}
