using MoonwellEditor.TerrainRules;
using War3Net.Build.Widget;

namespace MoonwellEditor.Terrain.Tests;

public sealed class WholePathingTests
{
    // Ramps, cliffs in the water and a shore; bridges over water, with doodads on them; Outland's abyss; a map of 3.0.
    [InstallTheory]
    [InlineData(InstallMaps.LostTemple)]
    [InlineData("Maps/FrozenThrone/(2)TheTwoRivers.w3x")]
    [InlineData("Maps/FrozenThrone/(4)Hellfire.w3x")]
    [InlineData(InstallMaps.WarChasers)]
    public void All_of_a_maps_pathing_is_as_World_Editor_made_it(string map)
    {
        var state = MadeMap.OfInstall(map).Part<TerrainPart>().State;
        var stamps = new PlacedStamps(state.LooksIn(GraphicsMode.Sd)).On(state.Things.All.Values.OfType<DoodadData>());

        var cells = state.PathingWith(stamps).All();

        var theirs = state.Ground!.Cells!;
        Assert.Equal(theirs.Length, cells.Length);
        Assert.Empty(Enumerable.Range(0, cells.Length).Where(index => cells[index] != theirs[index])
            .Select(index => $"cell {index % state.Ground.CellsAcross}, {index / state.Ground.CellsAcross}: {cells[index]:X2}, not {theirs[index]:X2}")
            .Take(10));
    }
}
