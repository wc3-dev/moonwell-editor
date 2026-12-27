using War3Net.Build.Extensions;
using War3Net.Build.Widget;
using War3Net.CodeAnalysis;
using War3Net.CodeAnalysis.Jass;
using War3Net.CodeAnalysis.Jass.Extensions;
using War3Net.Common.Extensions;

namespace MoonwellEditor.MapScript;

/// <summary>
/// The functions for each player's buildings and units and the neutral ones, those that call them, and <c>CreateAllUnits</c>.
/// </summary>
/// <param name="writer">Where they go.</param>
/// <param name="files">The map's files.</param>
/// <param name="names">The placed things that have a variable.</param>
/// <param name="units">What is placed, each with its place in its file. The start locations make no unit.</param>
internal sealed class AllUnitsWriter(
    IndentedTextWriter writer, PlacedFiles files, IReadOnlySet<string> names, IReadOnlyList<(UnitData Unit, int Place)> units)
{
    private const string Hostile = "PLAYER_NEUTRAL_AGGRESSIVE";
    private const string Passive = "PLAYER_NEUTRAL_PASSIVE";

    /// <summary>Writes them.</summary>
    public void All()
    {
        var (buildings, others) = (new List<string>(), new List<string>());
        for (var player = 0; player < files.Players; player++)
        {
            buildings.AddRange(Make($"CreateBuildingsForPlayer{player}", JassLiteral.Int(player), player, buildings: true));
            others.AddRange(Make($"CreateUnitsForPlayer{player}", JassLiteral.Int(player), player, buildings: false));
        }

        var (hostile, passive) = (files.Players, files.Players + 3);
        var hostileBuildings = Make("CreateNeutralHostileBuildings", Hostile, hostile, buildings: true);
        var hostileUnits = Make("CreateNeutralHostile", Hostile, hostile, buildings: false);
        var passiveBuildings = Make("CreateNeutralPassiveBuildings", Passive, passive, buildings: true);
        var passiveUnits = Make("CreateNeutralPassive", Passive, passive, buildings: false);

        // World Editor writes these two even with nothing in them.
        Call("CreatePlayerBuildings", buildings);
        Call("CreatePlayerUnits", others);
        Call(
            "CreateAllUnits",
            [.. hostileBuildings, .. passiveBuildings, "CreatePlayerBuildings", .. hostileUnits, .. passiveUnits, "CreatePlayerUnits"]);
    }

    // Writes the function that makes an owner's buildings, or its other units. Gives its name, or nothing when it would be empty and so
    // is not there.
    private string[] Make(string name, string player, int owner, bool buildings)
    {
        var these = units.Where(each => each.Unit.IsUnit() && !each.Unit.IsPlayerStartLocation()
            && UnitOwner.Of(each.Unit) == owner && IsBuilding(each.Unit) == buildings).ToList();
        if (these.Count == 0)
        {
            return [];
        }

        Function(name, () => new PlacedUnitWriter(writer, files, names).All(player, these));
        return [name];
    }

    // Writes a function that calls others.
    private void Call(string name, IReadOnlyList<string> functions) => Function(name, () =>
    {
        foreach (var function in functions)
        {
            writer.WriteCall(function);
        }
    });

    private void Function(string name, Action body)
    {
        writer.WriteLine("//===========================================================================");
        writer.WriteFunction(name);
        body();
        writer.EndFunction();
        writer.WriteLine();
    }

    // A building by the game's data with the map's changes.
    private bool IsBuilding(UnitData unit) => unit.IsRandomBuilding() || files.Field(unit.TypeId.ToRawcode(), "ubdg") == "1";
}
