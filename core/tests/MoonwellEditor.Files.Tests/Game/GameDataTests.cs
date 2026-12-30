using System.Text.Json;
using System.Text.RegularExpressions;
using MoonwellEditor.Files.Game;
using FieldType = MoonwellEditor.Files.Game.FieldType;
using Xunit.Abstractions;

namespace MoonwellEditor.Files.Tests.Game;

/// <summary>The game data built from the install, against what World Editor and the game show.</summary>
public sealed class GameDataTests(ITestOutputHelper output)
{
    [InstallFact]
    public void Known_values()
    {
        var data = FreshGame.Data;
        Assert.Equal("420", data.Kind(ObjectKind.Unit).Object("hfoo")!.Values["uhpm"]);
        Assert.Equal("30", data.Kind(ObjectKind.Ability).Object("Amls")!.Values["acdn:1"]);
        Assert.Contains(data.Choices["attackType"].Entries, entry => entry.Value == "normal");
    }

    [InstallFact]
    public void A_bit_World_Editor_does_not_list_is_hidden_and_bits_are_their_values()
    {
        var data = FreshGame.Data;
        // Extra Versions lists Reign of Chaos (1) and The Frozen Throne (2); the 4 that 20 standard units hold (the
        // Priest's 6) is kept but hidden (mdlsvensson, 2026-10-28).
        var versions = data.Choices["versionFlags"].Entries;
        Assert.Equal(
            [("1", false), ("2", false), ("4", true)],
            versions.Select(entry => (entry.Value, entry.Hidden)));
        Assert.Equal("6", data.Kind(ObjectKind.Unit).Object("hmpr")!.Values["uver"]);
    }

    [InstallFact]
    public void Tooltips_take_world_editors_lengths()
    {
        var data = FreshGame.Data;
        // World Editor's box takes 2048 characters of a tooltip and 8191 of an extended one (mdlsvensson, 2026-10-29).
        var units = data.Kind(ObjectKind.Unit);
        var abilities = data.Kind(ObjectKind.Ability);
        Assert.Equal(2048, units.Field("utip")!.MaxLength);
        Assert.Equal(2048, units.Field("utpr")!.MaxLength);
        Assert.Equal(8191, units.Field("utub")!.MaxLength);
        Assert.Equal(2048, abilities.Field("aut1")!.MaxLength);
        Assert.Equal(8191, abilities.Field("arut")!.MaxLength);
        Assert.Null(units.Field("ides")!.MaxLength);
    }

    // A game installed in Russian has no letter from A to Z in its labels.
    [Fact]
    public void The_data_is_the_same_with_labels_in_another_alphabet()
    {
        using var export = new ExportCopy();
        var english = export.Data;
        export.Change(
            "_locales/enus.w3mod/ui/worldeditstrings.txt", text => Regex.Replace(text, "(?m)(?<==)(?!WESTRING).*$", label => Cyrillic(label.Value)));

        var other = export.Data;

        Assert.Equal(
            english.Choices["attributeType"].Entries.Select(entry => (entry.Value, Cyrillic(entry.Label))),
            other.Choices["attributeType"].Entries.Select(entry => (entry.Value, entry.Label)));
        foreach (var kind in Enum.GetValues<ObjectKind>())
        {
            Assert.Equal(english.Kind(kind).LevelField, other.Kind(kind).LevelField);
            Assert.Equal(english.Kind(kind).Fields.Select(Said), other.Kind(kind).Fields.Select(Said));
            Assert.Equal(english.Kind(kind).Objects.Select(each => each.Values), other.Kind(kind).Objects.Select(each => each.Values));
        }

        // The limit of a tooltip is one of what is the same in every language.
        static string Said(FieldInfo field) => JsonSerializer.Serialize(field with { Label = "" });

        // Another letter for each, whatever it spells.
        static string Cyrillic(string text) => Regex.Replace(text, "[A-Za-z]", letter => ((char)('а' + (letter.Value[0] % 32))).ToString());
    }

    [Fact]
    public void A_list_has_world_editors_labels()
    {
        var data = TestGame.Export;

        // It has "Air, &Air" and "Enem&y" for these, and a key for the attribute.
        Assert.Equal(["Air", "Enemy"], data.Choices["targetList"].Entries.Where(entry => entry.Value is "air" or "enemies").Select(entry => entry.Label));
        Assert.Equal("Strength", data.Choices["attributeType"].Entries.Single(entry => entry.Value == "STR").Label);
    }

    [InstallFact]
    public void Hero_fields_only_on_heroes()
    {
        var data = FreshGame.Data;
        var units = data.Kind(ObjectKind.Unit);
        var strength = units.Field("ustr")!;
        Assert.True(units.Applies(strength, units.Object("Hpal")!));
        Assert.False(units.Applies(strength, units.Object("hfoo")!));
    }

    [InstallFact]
    public void A_field_listed_by_the_abilitys_id_belongs_to_it()
    {
        var data = FreshGame.Data;
        // Cargo Capacity (Car1) is listed for Sch2 to Sch5 by their ids, though their code (Amtc) lists no field of its
        // own; World Editor shows it on Sch2 (mdlsvensson, 2026-10-28).
        var abilities = data.Kind(ObjectKind.Ability);
        var capacity = abilities.Field("Car1")!;
        Assert.True(abilities.Applies(capacity, abilities.Object("Sch2")!));
        // An ability that neither its id nor its code lists does not get it.
        Assert.False(abilities.Applies(capacity, abilities.Object("AHhb")!));
        // A field listed by the id takes the column from one listed by the code: AIls (code Alsh) has Idps on DataA,
        // not Lsh1.
        var ils = abilities.Object("AIls")!;
        Assert.True(abilities.Applies(abilities.Field("Idps")!, ils));
        Assert.False(abilities.Applies(abilities.Field("Lsh1")!, ils));
    }

    [InstallFact]
    public void Ability_levels()
    {
        var data = FreshGame.Data;
        var abilities = data.Kind(ObjectKind.Ability);
        Assert.Equal("alev", abilities.LevelField);
        Assert.Equal(3, abilities.Levels(abilities.Object("AHhb")!));
        Assert.Equal("glvl", data.Kind(ObjectKind.Upgrade).LevelField);
        Assert.Null(data.Kind(ObjectKind.Unit).LevelField);
        Assert.Equal(0, data.Kind(ObjectKind.Unit).Levels(data.Kind(ObjectKind.Unit).Object("hfoo")!));
    }

    [InstallFact]
    public void Counts()
    {
        var data = FreshGame.Data;
        foreach (var kind in Enum.GetValues<ObjectKind>())
        {
            var kindData = data.Kind(kind);
            Assert.NotEmpty(kindData.Objects);
            Assert.NotEmpty(kindData.Fields);
            var counts = $"{kindData.Objects.Count} objects, {kindData.Fields.Count} fields";
            output.WriteLine($"{Kinds.Key(kind)}: {counts}");
        }

        Assert.True(data.Kind(ObjectKind.Unit).Objects.Count > 400);
    }

    [InstallFact]
    public void Graphics_modes_where_they_differ()
    {
        var data = FreshGame.Data;
        // Every per-mode entry has the three modes, they are not all one value, and the standard value is the de one.
        var entries = 0;
        foreach (var kind in Enum.GetValues<ObjectKind>())
        {
            foreach (var obj in data.Kind(kind).Objects)
            {
                foreach (var (key, modes) in obj.Modes)
                {
                    entries++;
                    Assert.Equal(Enum.GetValues<GraphicsMode>(), modes.Keys.Order());
                    Assert.True(modes.Values.Distinct().Count() > 1, $"{obj.Id} {key}");
                    Assert.Equal(modes[GraphicsMode.De], obj.Values.GetValueOrDefault(key, ""));
                }
            }
        }

        output.WriteLine($"{entries} values differ between graphics modes");
        var footman = data.Kind(ObjectKind.Unit).Object("hfoo")!;
        Assert.True(footman.Modes.ContainsKey("usca"));
        Assert.NotEqual(footman.Modes["usca"][GraphicsMode.Sd], footman.Modes["usca"][GraphicsMode.Hd]);
    }

    [InstallFact]
    public void World_editors_own_lists_and_skin_lists()
    {
        var data = FreshGame.Data;
        // World Editor shows tilesets, and destructable and doodad categories, by name (its screens, 2026-10-27).
        var tilesets = data.Choices["tilesetList"];
        Assert.True(tilesets.Flags);
        Assert.Equal("All", tilesets.Entries.Single(entry => entry.Value == "*").Label);
        Assert.Equal("Ashenvale", tilesets.Entries.Single(entry => entry.Value == "A").Label);
        Assert.Equal("Undercity", tilesets.Entries.Single(entry => entry.Value == "u").Label);
        Assert.Equal("Cityscape Ruins", tilesets.Entries.Single(entry => entry.Value == "P").Label);
        Assert.Equal(
            "Trees/Destructibles",
            data.Choices["destructableCategory"].Entries.Single(entry => entry.Value == "D").Label);
        Assert.Equal("Props", data.Choices["doodadCategory"].Entries.Single(entry => entry.Value == "O").Label);
        var tilesetField = data.Kind(ObjectKind.Destructable).Field("btil")!;
        Assert.Equal((FieldType.Choice, "tilesetList"), (tilesetField.Type, tilesetField.Choice));
        Assert.Equal("doodadCategory", data.Kind(ObjectKind.Doodad).Field("dcat")!.Choice);

        // A unit's skin lists hold ability ids, which World Editor shows by name.
        var skins = data.Kind(ObjectKind.Unit).Field("uabs")!;
        Assert.Equal((FieldType.ObjectList, ListOf.Ability, "abilitySkinList"), (skins.Type, skins.ListOf, skins.Meta));
        Assert.Equal("model", data.Kind(ObjectKind.Unit).Field("umdl")!.Meta);
    }

    [InstallFact]
    public void Upgrade_effects_and_suffixes()
    {
        var data = FreshGame.Data;
        var upgrades = data.Kind(ObjectKind.Upgrade);
        Assert.Equal(
            [("Base", "Attack Dice Bonus - Base", FieldType.Int), ("Mod", "Attack Dice Bonus - Increment", FieldType.Int)],
            upgrades.Effects["ratd"].Select(field => (field.DataType, field.Label, field.Type)));
        Assert.Equal(FieldType.Float, upgrades.Effects["rats"][0].Type);
        Assert.Equal((FieldType.ObjectRef, ListOf.Ability), (upgrades.Effects["rlev"][2].Type, upgrades.Effects["rlev"][2].ListOf));

        // Each value that is one of a list has that list, also where no other field has it.
        Assert.Equal(
            [("renw", "attackBits"), ("rart", "defenseTypeInt"), ("rtma", "techAvail")],
            new[] { "renw", "rart", "rtma" }.Select(effect => (effect, upgrades.Effects[effect].Single(field => field.DataType == "Base").Choice)));
        Assert.Equal([("-1", "Available"), ("1", "Unavailable")], data.Choices["techAvail"].Entries.Select(entry => (entry.Value, entry.Label)));

        // An upgrade is named by its first level's suffix, as World Editor names Glyph of Fortification (Upgrade 1).
        Assert.Equal("(Upgrade 1)", upgrades.Object("Rgfo")!.Suffix);
    }

    [InstallFact]
    public void A_suffix_is_the_first_entry_of_its_list_with_its_bracket_closed()
    {
        var data = FreshGame.Data;
        // As World Editor shows them, in the tree and in the Text - Editor Suffix field (mdlsvensson, 2026-10-28).
        var units = data.Kind(ObjectKind.Unit);
        Assert.Equal("(ruined)", units.Object("nvr0")!.Suffix);
        Assert.Equal("(Morphed)", units.Object("Eevm")!.Suffix);
        var abilities = data.Kind(ObjectKind.Ability);
        Assert.Equal("(New)", abilities.Object("Afrc")!.Suffix);
        Assert.Equal("(Neutral Hostile 3)", abilities.Object("Awrg")!.Suffix);
    }

    [InstallFact]
    public void Object_details()
    {
        var data = FreshGame.Data;
        var units = data.Kind(ObjectKind.Unit);
        var footman = units.Object("hfoo")!;
        Assert.Equal("Footman", footman.Name);
        Assert.Equal("human", footman.Race);
        Assert.False(footman.Hero);
        Assert.False(footman.Building);
        Assert.True(units.Object("Hpal")!.Hero);
        Assert.True(units.Object("htow")!.Building);
        Assert.Equal("AHhb", data.Kind(ObjectKind.Ability).Object("AHhb")!.Code);
        var hitPoints = units.Field("uhpm")!;
        Assert.Equal(FieldType.Int, hitPoints.Type);
        Assert.Equal(FieldStore.Int, hitPoints.Store);
        Assert.Equal("attackType", units.Field("ua1t")!.Choice);
        Assert.Equal(FieldType.Choice, units.Field("ua1t")!.Type);
    }
}
