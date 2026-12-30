using System.Globalization;
using System.Numerics;
using MoonwellEditor.Files;
using MoonwellEditor.Objects;
using War3Net.Build.Environment;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.MapTriggers.Tests;

/// <summary>
/// What a World Editor map makes in the game comes from its script: a save that changed the placed units and items writes them
/// there too.
/// </summary>
public sealed class PlacedUnitsSaveTests
{
    [InstallFact]
    public void A_unit_and_an_item_placed_on_a_jass_map_are_made_by_its_script()
    {
        using var map = EditedMap.Of(InstallMaps.LostTemple);
        var before = map.Script;
        UnitData moved = null!, removed = null!;
        map.Units(units =>
        {
            var creeps = units.Where(unit => unit.OwnerId == 24).ToList();
            (moved, removed) = (creeps[0], creeps[1]);
            moved.Position += new Vector3(256, 0, 0);
            units.Remove(removed);
            units.Add(New("hpea", 1280, -6400));
            units.Add(New("phea", 1408, -6400, item: true));
        });

        var report = map.Map.Save();

        // The script comes first: when a file after it fails, the next save writes it again.
        Assert.Equal("", report.Note);
        Assert.Equal(["war3map.j", MapUnits.FileName], report.Written);
        var script = map.Script;
        Assert.Contains(
            "    set u = BlzCreateUnitWithSkin( p, 'hpea', 1280.0, -6400.0, 270.000, 'hpea' )",
            Function(script, "function CreateUnitsForPlayer0 takes nothing returns nothing", "endfunction"));
        Assert.Contains("    call CreateUnitsForPlayer0(  )", Function(script, "function CreatePlayerUnits takes nothing returns nothing", "endfunction"));
        Assert.Contains(
            "    call BlzCreateItemWithSkin( 'phea', 1408.0, -6400.0, 'phea' )",
            Function(script, "function CreateAllItems takes nothing returns nothing", "endfunction"));
        var main = Function(script, "function main takes nothing returns nothing", "endfunction");
        Assert.Equal(main.IndexOf("    call CreateAllItems(  )") + 1, main.IndexOf("    call CreateAllUnits(  )"));
        Assert.Contains($"'{moved.TypeId.ToRawcode()}', {Coordinate(moved.Position.X)}, {Coordinate(moved.Position.Y)},", script);
        Assert.DoesNotContain($"'{removed.TypeId.ToRawcode()}', {Coordinate(removed.Position.X)}, {Coordinate(removed.Position.Y)},", script);

        // Only the parts for placed things changed: the script from the triggers on is as it was.
        const string Triggers = "//*  Triggers";
        Assert.Equal(
            before[before.IndexOf(Triggers, StringComparison.Ordinal)..]
                .Replace("    call CreateAllUnits(  )\n", "    call CreateAllItems(  )\n    call CreateAllUnits(  )\n", StringComparison.Ordinal),
            script[script.IndexOf(Triggers, StringComparison.Ordinal)..]);
    }

    [InstallFact]
    public void A_unit_and_an_item_placed_on_a_lua_map_are_made_by_its_script()
    {
        using var map = EditedMap.Of(InstallMaps.ForgottenHollow);
        map.Units(units => units.AddRange([New("hpea", -14400, 15400), New("phea", -14272, 15400, item: true)]));

        Assert.Equal("", map.Save());

        var script = map.Script;
        Assert.Contains(
            "u = BlzCreateUnitWithSkin(p, FourCC(\"hpea\"), -14400.0, 15400.0, 270.000, FourCC(\"hpea\"))",
            Function(script, "function CreateUnitsForPlayer0()", "end"));
        Assert.Contains("CreateUnitsForPlayer0()", Function(script, "function CreatePlayerUnits()", "end"));
        var items = Function(script, "function CreateAllItems()", "end");
        var made = items.IndexOf("i = BlzCreateItemWithSkin(FourCC(\"phea\"), -14272.0, 15400.0, FourCC(\"phea\"))");
        Assert.True(made > 0);
        Assert.Equal("BlzSetItemColor(i, ConvertPlayerColor(24))", items[made + 1]);
    }

    [InstallFact]
    public void A_script_whose_units_were_changed_by_hand_is_left_as_it_is_and_says_why()
    {
        using var map = EditedMap.Of(InstallMaps.LostTemple);
        map.Rewrite(script => script.Replace("'nfor', -809.6, 6474.4", "'nfor', -809.6, 6000.0", StringComparison.Ordinal));
        var byHand = map.Script;
        Assert.Contains("'nfor', -809.6, 6000.0", byHand);
        map.Units(units => units.Add(New("hpea", 1280, -6400)));

        Assert.Equal(Texts.Get("script.partCut", ("part", Texts.Get("script.part.units"))), map.Save());
        Assert.Equal(byHand, map.Script);
    }

    // The script holds what the object editor changes too: a unit's team colour, whether it is a building, its abilities'
    // orders. The editor before this one left the script as it was then, and took it for changed by hand at the next save
    // that moved a unit.
    [InstallFact]
    public void A_units_new_team_colour_reaches_the_script_with_the_save_that_changes_it()
    {
        using var map = EditedMap.Of(InstallMaps.LostTemple);
        var objects = map.Map.Part<ObjectsPart>();
        var type = "nfor"; // a creep of the map with no colour of its own
        Assert.Contains($"'{type}'", map.Script);
        Assert.DoesNotContain("ConvertPlayerColor(5)", map.Script);

        objects.Set(ObjectKind.Unit, type, [new NewValue("utco", 0, "5")]);
        Assert.Equal(EditedMap.NoMelee("custom unit data"), map.Save());

        Assert.Contains("    call SetUnitColor( u, ConvertPlayerColor(5) )", map.Script);

        objects.Set(ObjectKind.Unit, type, [new NewValue("utco", 0, "6")]);
        map.Units(units => units.Add(New("hpea", 1280, -6400)));
        Assert.Equal("", map.Save());

        Assert.DoesNotContain("ConvertPlayerColor(5)", map.Script);
        Assert.Contains("    call SetUnitColor( u, ConvertPlayerColor(6) )", map.Script);
        Assert.Contains("'hpea', 1280.0, -6400.0", map.Script);
    }

    // As World Editor writes them (3.0.1, 2026-12-24).
    [InstallTheory]
    [InlineData("ACmf", null, "manashieldon")] // the data of these two leave out what the ability with their effect has
    [InlineData("AIdv", null, "divineshield")]
    [InlineData("Anhe", null, "healon")]
    [InlineData("Anhe", "aoro ", "")] // the map has emptied it
    [InlineData("ACsa", "aoru ", "flamingarrows")]
    [InlineData("AHhb", null, null)]
    [InlineData("AHhb", "aoru unholy", "holybolt")]
    public void A_placed_units_ability_is_turned_on_with_the_order_World_Editor_gives(string ability, string? changed, string? order)
    {
        using var map = EditedMap.Of(InstallMaps.LostTemple);
        if (changed != null)
        {
            map.Map.Part<ObjectsPart>().Set(ObjectKind.Ability, ability, [new NewValue(changed[..4], 0, changed[5..])]);
        }

        map.Units(units =>
        {
            var unit = New("hpea", 1280, -6400);
            unit.AbilityData.Add(new ModifiedAbilityData { AbilityId = ability.FromRawcode(), IsAutocastActive = true, HeroAbilityLevel = 1 });
            units.Add(unit);
        });

        Assert.Equal(changed == null ? "" : EditedMap.NoMelee("custom ability data"), map.Save());

        Assert.Equal(
            order == null ? [] : [$"    call IssueImmediateOrder( u, \"{order}\" )"],
            Function(map.Script, "function CreateUnitsForPlayer0 takes nothing returns nothing", "endfunction").Where(line => line.Contains("Order(")));
    }

    private static UnitData New(string type, float x, float y, bool item = false) => new()
    {
        TypeId = type.FromRawcode(),
        SkinId = type.FromRawcode(),
        CreationNumber = 9000 + (item ? 1 : 0),
        Position = new Vector3(x, y, 0),
        Rotation = 1.5f * MathF.PI,
        Scale = Vector3.One,
        HP = -1,
        MP = -1,
        TargetAcquisition = -1,
        HeroLevel = item ? 0 : 1,
        MapItemTableId = -1,
        CustomPlayerColorId = -1,
        WaygateDestinationRegionId = -1,
        RandomData = new RandomUnitAny { Level = 1 },
    };

    private static string Coordinate(float value) => value.ToString("0.0", CultureInfo.InvariantCulture);

    // The lines of a function of the script, from its first to its end.
    private static List<string> Function(string script, string start, string end)
    {
        var lines = script.Split('\n').ToList();
        var from = lines.IndexOf(start);
        Assert.True(from >= 0, start);
        return [.. lines.Skip(from).TakeWhile(line => line != end)];
    }
}
