using MoonwellEditor.TerrainRules;
using War3Net.Build.Environment;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain.Tests;

/// <summary>The pathing of the doodads that belong to the cliffs, such as the mouth of a cave, through which units go into it.</summary>
public sealed class CliffDoodadsTests
{
    // How many are in its pathing and how many not: two caves that World Editor has closed, and collapsed cliffs, which bar all of their
    // ground either way.
    [InstallTheory]
    [InlineData("Campaign/Reforged/TFT/NightElfX06.w3x", 3, 2)]
    [InlineData("Campaign/Classic/TFT/HumanX03.w3x", 7, 11)]
    public void One_that_a_map_has_open_or_closed_stays_so_when_the_ground_there_is_worked_out_again(string map, int open, int closed)
    {
        var terrain = MadeMap.OfInstall(map).Part<TerrainPart>();
        var (doodads, before) = (terrain.State.SpecialDoodads, terrain.State.Ground!.Cells!.ToArray());
        var inPathing = new PlacedStamps(terrain.State.LooksIn(GraphicsMode.Sd)).InPathing(terrain.State);
        Assert.Equal((open, closed), (inPathing.Count, doodads.Count - inPathing.Count));

        terrain.Do(edit => edit.Repath(Under(doodads)));

        Assert.Equal(before, terrain.State.Ground.Cells);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void One_in_a_cliff_beside_an_edit_stays_as_it_was(bool isOpen)
    {
        using var made = SmallGame.Map();
        var ground = Grids.Flat(65, 65);
        foreach (var row in Enumerable.Range(0, 65))
        {
            ground.At(20, row).CliffLevel = 4;
        }

        made.Put(ground);
        var rock = made.Objects.Create(ObjectKind.Doodad, "ZPlp");
        made.Objects.Set(ObjectKind.Doodad, rock, [new NewValue("dptx", 0, @"PathTextures\8x8Default.tga")]);
        var cave = made.Objects.Create(ObjectKind.Doodad, "ZPlp");
        made.Objects.Set(ObjectKind.Doodad, cave, [new NewValue("dptx", 0, @"PathTextures\12x12Unbuildable.tga")]);
        var state = made.Terrain.State;
        state.PathingWith([]).All().CopyTo(state.Ground!.Cells!, 0);
        var doodad = new SpecialDoodadData { TypeId = cave.FromRawcode(), Position = new System.Drawing.Point(18, 30) };
        made.Terrain.Do(edit => edit.SetSpecialDoodads([doodad], [(doodad, isOpen)]));
        var before = state.Ground.Cells!.ToArray();
        Assert.Equal(isOpen ? 144 : 0, before.Count(cell => cell == 0x08));

        // It stands beside the cave, near enough for its tiles to be worked out again.
        var number = made.Terrain.Do(edit => ThingEdits.Place(
            edit, new PlaceArgs(ThingKind.Doodad, rock, 0, [new PlaceSpot(17 * 128, 32 * 128, Variation: 0)], true)))[0];
        Assert.NotEqual(before, state.Ground.Cells);
        made.Terrain.Do(edit => ThingEdits.Remove(edit, new ThingsArgs([number])));

        Assert.Equal(before, state.Ground.Cells);
        while (made.Map.Undo())
        {
        }

        Assert.DoesNotContain((byte)0x08, state.Ground.Cells!);
    }

    private static IEnumerable<(int Column, int Row)> Under(IEnumerable<SpecialDoodadData> doodads) =>
        from doodad in doodads
        from row in Enumerable.Range(0, 4)
        from column in Enumerable.Range(0, 4)
        select (doodad.Position.X + column, doodad.Position.Y + row);
}
