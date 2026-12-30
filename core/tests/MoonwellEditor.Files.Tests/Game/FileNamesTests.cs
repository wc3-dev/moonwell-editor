using MoonwellEditor.Files.Game;

namespace MoonwellEditor.Files.Tests.Game;

/// <summary>The names World Editor shows files by, as its screens showed them on 2026-10-27 (Definitive Edition).</summary>
public sealed class FileNamesTests
{
    [InstallFact]
    public void Icons_and_models_are_named_by_the_objects_that_have_them()
    {
        var names = FreshGame.Data.FileNames;

        // Units in the order of their table: the Paladin before the campaign heroes, which show by their proper names.
        Assert.Equal(
            [
                "Paladin", "Admiral Proudmoore", "Dagren the Orcslayer", "Halahk the Lifebringer",
                "Magroth the Defender", "Lord Nicholas Buzan",
            ],
            names.Of("icon", @"ReplaceableTextures\CommandButtons\BTNHeroPaladin.blp").Take(6));
        Assert.Equal(["Peasant"], names.Of("model", @"units\human\Peasant\Peasant"));
        Assert.Equal(["Castle", "Keep", "Town Hall"], names.Of("model", @"buildings\human\TownHall\TownHall"));
        Assert.Equal(
            ["Castle", "Guard Tower", "Keep", "Town Hall", "Watch Tower", "Night Elf Battleship", "Night Elf Frigate"],
            names.Of("model", @"Abilities\Weapons\GuardTowerMissile\GuardTowerMissile.mdl"));
        Assert.Equal(
            ["Archmage <Special>", "Blood Mage <Special>", "Mountain King <Special>", "Paladin <Special>"],
            names.Of("model", @"Objects\Spawnmodels\Human\HumanLargeDeathExplode\HumanLargeDeathExplode.mdl").Take(4));

        // A unit with other models by version is not named by its model: the Priest's shows its path.
        Assert.Empty(names.Of("model", @"units\human\Priest\Priest"));
        Assert.Null(names.Shown("model", @"units\human\Priest\Priest"));
        Assert.Equal(["Priest <Caster>", "Emissary <Caster>"], names.Of("icon", Value(ObjectKind.Unit, "hmpr", "ucua")));

        // Abilities by name and suffix, tagged by their field; a buff's target art by the buffs; a tree wall's model.
        Assert.Equal(
            ["Holy Light <Normal>", "Holy Light <Research>"],
            names.Of("icon", @"ReplaceableTextures\CommandButtons\BTNHolyBolt.blp").Take(2));
        Assert.Equal(
            [
                "Brilliance Aura <Target>", "Devotion Aura <Target>", "War Drums <Target>", "Command Aura <Target>",
                "Endurance Aura <Target>",
            ],
            names.Of("modelList", @"Abilities\Spells\Other\GeneralAuraTarget\GeneralAuraTarget.mdl").Take(5));
        Assert.Equal(
            ["Ashenvale Tree Wall <Base>", "Felwood Tree Wall <Base>", "Icecrown Tree Wall <Base>"],
            names.Of("model", @"Doodads\Terrain\AshenTree\AshenTree"));

        // A doodad shows no suffix (World Editor's Wooden Coffin; the data's suffix reads "(Default)").
        Assert.Equal(["Wooden Coffin <Base>"], names.Of("model", Value(ObjectKind.Doodad, "UOcw", "dfil")));

        // An upgrade's icon shows the items that share it, never the upgrade.
        Assert.Equal(["|cffaeaeaeSteel Sword|r"], names.Of("icon", Value(ObjectKind.Upgrade, "Rhme", "gar1:1")));
        Assert.Empty(names.Of("soundLabel", @"units\human\Peasant\Peasant"));
    }

    [Fact]
    public void A_long_list_is_cut_after_the_last_name_that_fits()
    {
        Assert.Equal("", FileNames.Joined([], 10));
        Assert.Equal("One, Two", FileNames.Joined(["One", "Two"], 10));
        Assert.Equal("One, Two, ...", FileNames.Joined(["One", "Two", "Three"], 10));
        Assert.Equal("Longer than the limit, ...", FileNames.Joined(["Longer than the limit", "Two"], 10));
    }

    private static string Value(ObjectKind kind, string id, string key) => FreshGame.Data.Kind(kind).Object(id)!.Values[key];
}
