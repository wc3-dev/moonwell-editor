using System.Text.RegularExpressions;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.Objects.Tests;

/// <summary>The values, names and users of objects are read from what the map's game data option names.</summary>
public sealed class MapsSetTests : IDisposable
{
    private readonly ExportCopy _export = new();
    private readonly TempMap _files = TempMap.Of(null);

    [Fact]
    public void What_uses_an_object_agrees_with_the_values_shown()
    {
        GiveTheFootmanHolyLight();
        var map = Open(GameDataSet.Custom, GameDataVersion.RoC);

        // The Footman's abilities in this map, and so the Footman uses Holy Light.
        Assert.Equal("AHhb,Aihn", map.Field(ObjectKind.Unit, "hfoo", "uabi").Value);
        Assert.Contains(map.Objects.UsedBy(ObjectKind.Ability, "AHhb"), each => each.Id == "hfoo");
    }

    [Fact]
    public void What_the_set_takes_away_is_not_used()
    {
        GiveTheFootmanHolyLight();
        Assert.DoesNotContain(Open(GameDataSet.Custom, GameDataVersion.RoC).Objects.UsedBy(ObjectKind.Ability, "Adef"), each => each.Id == "hfoo");
        Assert.Contains(Open(GameDataSet.Custom, GameDataVersion.TFT).Objects.UsedBy(ObjectKind.Ability, "Adef"), each => each.Id == "hfoo");
    }

    [Theory]
    [InlineData(GraphicsMode.Sd)]
    [InlineData(GraphicsMode.Hd)]
    [InlineData(GraphicsMode.De)]
    public void A_sets_own_value_is_the_standard_one_in_every_graphics_mode(GraphicsMode mode)
    {
        // The base table has a scale of the Footman for each mode. The set's own table has one for all.
        _export.Change(
            "units/unitskin.txt",
            text => Regex.Replace(text, @"modelScale:de=0\.8\s+modelScale:hd=0\.95\s+modelScale:sd=1", "modelScale=1.5"),
            "_balance/custom_v0.w3mod/units/unitskin.txt");
        var map = Open(GameDataSet.Custom, GameDataVersion.RoC);
        var scale = map.Field(ObjectKind.Unit, "hfoo", "usca");

        Assert.Equal("1.5", scale.Value);
        Assert.Equal("1.5", scale.Modes?[mode].Value ?? scale.Value);
        Assert.NotNull(Open(GameDataSet.Custom, GameDataVersion.TFT).Field(ObjectKind.Unit, "hfoo", "usca").Modes);

        // So to type it changes nothing.
        map.Set(ObjectKind.Unit, "hfoo", "usca", 0, "1.5");
        Assert.False(map.Dirty);
    }

    [Fact]
    public void A_set_with_more_levels_than_the_base_tables_has_its_texts_at_all_of_them()
    {
        const string Levels = "C;X8;K3";
        _export.Change("units/upgradedata.slk", text => text.Replace(Levels, "C;X8;K2", StringComparison.Ordinal), "_balance/custom_v0.w3mod/units/upgradedata.slk");
        _export.Change("units/upgradedata.slk", text => text.Replace(Levels, "C;X8;K1", StringComparison.Ordinal));
        var map = Open(GameDataSet.Custom, GameDataVersion.RoC);

        // The other sets' names Spellbreakers, which Reign of Chaos does not have.
        Assert.Contains("Gryphon Riders and Knights", map.Field(ObjectKind.Upgrade, "Rhme", "gub1", 2).Value, StringComparison.Ordinal);
        Assert.DoesNotContain("Spellbreakers", map.Field(ObjectKind.Upgrade, "Rhme", "gub1", 2).Value, StringComparison.Ordinal);
    }

    [Fact]
    public void The_icon_of_a_set_is_the_one_in_every_graphics_mode()
    {
        _export.Change("units/unitskin.txt", text => text.Replace(
            "[hfoo]", "[hfoo]\r\nArt:sd=Old.blp\r\nArt:hd=New.blp\r\nArt:hd:custom,V0=Old.blp", StringComparison.Ordinal));

        var inSet = Footman(Open(GameDataSet.Custom, GameDataVersion.RoC));
        var outside = Footman(Open(GameDataSet.Custom, GameDataVersion.TFT));

        Assert.Equal(("Old.blp", null), (inSet.Icon, inSet.IconModes));
        Assert.Equal(("New.blp", "Old.blp"), (outside.Icon, outside.IconModes?[GraphicsMode.Sd]));
    }

    // Which are in the common files, each under a key with the set behind it.
    [Fact]
    public void The_texts_are_those_of_the_maps_set()
    {
        Assert.DoesNotContain("Spellbreakers", Text(GameDataSet.Custom, GameDataVersion.RoC), StringComparison.Ordinal);
        Assert.DoesNotContain("Spellbreakers", Text(GameDataSet.Melee, GameDataVersion.RoC), StringComparison.Ordinal);
        Assert.Contains("Spellbreakers", Text(GameDataSet.Custom, GameDataVersion.TFT), StringComparison.Ordinal);

        string Text(GameDataSet set, GameDataVersion version) => Open(set, version).Field(ObjectKind.Upgrade, "Rhme", "gub1", 1).Value;
    }

    // Its values are those of the base tables.
    [Fact]
    public void A_melee_map_of_the_frozen_throne_has_texts_of_its_own()
    {
        _export.Change("_locales/enus.w3mod/units/humanunitstrings.txt", text => text.Replace(
            "[hfoo]", "[hfoo]\r\nHotkey:melee,V1=W", StringComparison.Ordinal));

        Assert.Equal("W", Hotkey(GameDataSet.Melee, GameDataVersion.TFT));
        Assert.Equal("F", Hotkey(GameDataSet.Melee, GameDataVersion.TFT + 1));
        Assert.Equal("F", Hotkey(GameDataSet.Custom, GameDataVersion.TFT));

        string Hotkey(GameDataSet set, GameDataVersion version) => Open(set, version).Field(ObjectKind.Unit, "hfoo", "uhot").Value;
    }

    [Fact]
    public void An_object_has_the_name_and_the_suffix_of_the_set()
    {
        _export.Change("_locales/enus.w3mod/units/humanunitstrings.txt", text => text.Replace(
            "[hfoo]", "[hfoo]\r\nName:custom,V0=Swordsman\r\nEditorSuffix:custom,V0=(Old)", StringComparison.Ordinal));
        var map = Open(GameDataSet.Custom, GameDataVersion.RoC);
        var id = map.Objects.Create(ObjectKind.Unit, "hfoo");

        Assert.Equal(("Swordsman", "(Old)"), (Footman(map).Name, Footman(map).Suffix));
        Assert.Equal("Swordsman", map.Object(ObjectKind.Unit, id).Name);
        Assert.Equal("Footman", Footman(Open(GameDataSet.Custom, GameDataVersion.TFT)).Name);
    }

    public void Dispose()
    {
        _export.Dispose();
        _files.Dispose();
    }

    private static TreeEntry Footman(OpenedMap map) => map.Tree(ObjectKind.Unit).Single(each => each.Id == "hfoo");

    // A table in the set of Custom and Reign of Chaos gives the Footman Holy Light in place of Defend.
    private void GiveTheFootmanHolyLight() => _export.Change(
        "units/unitabilities.slk",
        text => text.Replace("\"Adef,Aihn\"", "\"AHhb,Aihn\"", StringComparison.Ordinal),
        "_balance/custom_v0.w3mod/units/unitabilities.slk");

    private OpenedMap Open(GameDataSet set, GameDataVersion version)
    {
        MapInfo info;
        using (var reader = new BinaryReader(File.OpenRead(Fixtures.PathOf("map-info/war3map.w3i"))))
        {
            info = reader.ReadMapInfo();
        }

        info.GameDataSet = set;
        info.GameDataVersion = version;
        using (var writer = new BinaryWriter(File.Create(Path.Combine(_files.Folder, "war3map.w3i"))))
        {
            writer.Write(info);
        }

        return OpenedMap.Open(_files.Map, _export.Data);
    }
}
