using System.Numerics;
using MoonwellEditor.Bridge;
using MoonwellEditor.MapScript;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain.Tests;

public sealed class ThingEditsTests
{
    [InstallFact]
    public void Things_are_moved_turned_and_removed_together_each_as_one_edit()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var (x, y) = map.OpenGround();
        var count = map.State.Things.All.Count;
        var drawn = new DrawnMap(map.Terrain, GraphicsMode.Sd);

        var numbers = map.Do(edit => ThingEdits.Place(
            edit, new PlaceArgs(ThingKind.Unit, "hfoo", 1, [new PlaceSpot(x, y, 0), new PlaceSpot(x + 128, y, 90)])));

        Assert.Equal([count + 1, count + 2], numbers);
        map.Do(edit => ThingEdits.Move(edit, new MoveArgs([new ThingSpot(numbers[0], x + 10, y + 20), new ThingSpot(numbers[1], x + 138, y + 20)])));
        Assert.Equal((x + 10, y + 20), map.PlaceOf(numbers[0]));
        map.Do(edit => ThingEdits.Arrange(edit, new ArrangeArgs(numbers, Arrangement.Left)));
        Assert.Equal((x + 74, y - 44), map.PlaceOf(numbers[0]));
        Assert.Equal((x + 74, y + 84), map.PlaceOf(numbers[1]));
        Assert.Equal([90f, 180f], numbers.Select(map.FacingOf));
        map.Do(edit => ThingEdits.Arrange(edit, new ArrangeArgs(numbers, Arrangement.MirrorY)));
        Assert.Equal((x + 74, y + 84), map.PlaceOf(numbers[0]));
        Assert.Equal([270f, 180f], numbers.Select(map.FacingOf));
        map.Do(edit => ThingEdits.Turn(edit, new TurnArgs(numbers, 90, true)));
        Assert.Equal((x + 10, y + 20), map.PlaceOf(numbers[0]));
        Assert.Equal([0f, 270f], numbers.Select(map.FacingOf));
        map.Do(edit => ThingEdits.Turn(edit, new TurnArgs(numbers, -45, false)));
        Assert.Equal((x + 10, y + 20), map.PlaceOf(numbers[0]));
        Assert.Equal([315f, 225f], numbers.Select(map.FacingOf));
        map.Do(edit => Properties.Set(edit, new SetPropertiesArgs(numbers, new ThingValues(Owner: 2))));
        drawn.Follow();
        drawn.AssertWhole();
        map.Do(edit => ThingEdits.Remove(edit, new ThingsArgs(numbers)));
        Assert.Equal(count, map.State.Things.All.Count);
        Assert.Equal(numbers, drawn.Follow().Gone);
        drawn.AssertWhole();

        Assert.True(map.Map.Undo());
        Assert.Equal([2, 2], numbers.Select(number => map.Terrain.Properties(number).Owner));
        for (var step = 0; step < 7; step++)
        {
            Assert.True(map.Map.Undo());
        }

        Assert.False(map.Map.State().CanUndo);
        Assert.Equal(count, map.State.Things.All.Count);
        Assert.False(map.Dirty);
        drawn.Follow();
        drawn.AssertWhole();
    }

    [InstallFact]
    public void A_unit_placed_is_in_the_unit_file_after_a_save_and_an_edit_that_changes_nothing_is_none()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var (x, y) = map.OpenGround();

        var number = map.Place(ThingKind.Unit, "hfoo", x, y);

        var footman = map.Terrain.Things(GraphicsMode.Sd).Single(thing => thing.Number == number);
        Assert.Equal(("hfoo", 0, x, y), (footman.TypeId, footman.Owner, footman.X, footman.Y));
        Assert.StartsWith("gg_unit_hfoo_", footman.Ref);
        map.Do(edit => ThingEdits.Move(edit, new MoveArgs([new ThingSpot(number, x, y)])));
        Assert.Equal(["war3mapUnits.doo", "war3map.w3i"], map.Map.Save().Written); // no longer a melee map
        var saved = map.Saved("war3mapUnits.doo", reader => reader.ReadMapUnits()).Units[^1];
        Assert.Equal(("hfoo", x), (saved.TypeId.ToRawcode(), saved.Position.X));
        Assert.True(map.Map.Undo());
        Assert.False(map.Map.State().CanUndo);
        Assert.Null(map.State.Things.Find(number));
    }

    [InstallFact]
    public void The_first_things_of_a_map_are_written_as_World_Editor_writes_them()
    {
        // A map World Editor made, whose list of doodads holds nothing and so does not say how one is written.
        using var map = EditedMap.OfFixture("we-heavy-archive/ObjectEditorTest.w3x");

        map.Place(ThingKind.Destructable, "LTlt", 0, 0);
        map.Place(ThingKind.Doodad, "ZPsh", 256, 0);
        map.Place(ThingKind.Unit, "hfoo", 0, 256);
        map.Place(ThingKind.Item, "ratf", 256, 256);
        map.Map.Save();

        var doodads = map.Saved("war3map.doo", reader => reader.ReadMapDoodads());
        Assert.True(doodads.UseNewFormat);
        Assert.Equal(["LTlt", "ZPsh"], doodads.Doodads.Select(doodad => doodad.TypeId.ToRawcode()));
        Assert.All(doodads.Doodads, doodad => Assert.Equal(
            (doodad.TypeId, uint.MaxValue, -1), (doodad.SkinId, doodad.GroupId, doodad.Unk1)));
        var units = map.Saved("war3mapUnits.doo", reader => reader.ReadMapUnits()).Units;
        Assert.Equal(["sloc", "hfoo", "ratf"], units.Select(unit => unit.TypeId.ToRawcode()));
        Assert.All(units, unit => Assert.Equal(
            (unit.TypeId, uint.MaxValue, -1, -1), (unit.SkinId, unit.GroupId, unit.HP, unit.MP)));
    }

    [InstallFact]
    public void Things_follow_the_ground_unless_their_height_is_fixed()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var (x, y) = map.OpenGround();
        var (loose, lifted) = (map.Place(ThingKind.Destructable, "LTlt", x, y), map.Place(ThingKind.Destructable, "LTlt", x, y, overlap: true));
        float Z(int number) => map.State.Things.Find(number)!.Position.Z;
        var z = Z(loose);
        map.Do(edit => ThingEdits.Lift(edit, new LiftArgs([lifted], 50)));
        Assert.Equal((z + 50, true), (Z(lifted), map.Terrain.Properties(lifted).FixedHeight));

        map.Stroke(GroundTool.Raise, new Brush(BrushShape.Square, 3, 7), new MapPoint(x, y));

        Assert.True(Z(loose) > z + 60);
        Assert.Equal(z + 50, Z(lifted));
        Assert.True(map.Map.Undo());
        Assert.Equal(z, Z(loose));
        Assert.True(map.Map.Redo());
        map.Do(edit => ThingEdits.Settle(edit, new SettleArgs([lifted, loose])));
        Assert.False(map.Terrain.Properties(lifted).FixedHeight);
        Assert.Equal(Z(loose), Z(lifted));
    }

    [InstallFact]
    public void Things_are_duplicated_with_their_values_as_one_edit_but_for_start_locations()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var (x, y) = map.OpenGround();
        var (unit, tree) = (map.Place(ThingKind.Unit, "hfoo", x, y), map.Place(ThingKind.Destructable, "LTlt", x + 256, y));
        map.Do(edit => ThingEdits.Turn(edit, new TurnArgs([unit], 30, false)));
        map.Do(edit => Properties.Set(edit, new SetPropertiesArgs([unit], new ThingValues(Owner: 2))));
        var start = map.State.Things.All.First(thing => thing.Value.IsStart()).Key;
        var count = map.State.Things.All.Count;

        var copies = map.Do(edit => ThingEdits.Duplicate(edit, new DuplicateArgs([unit, start, tree], 0, 256, 32, Overlap: true)));

        Assert.Equal(2, copies.Count);
        Assert.Equal((x, y + 256), map.PlaceOf(copies[0]));
        Assert.Equal((x + 256, y + 256), map.PlaceOf(copies[1]));
        Assert.Equal((map.FacingOf(unit), 2), (map.FacingOf(copies[0]), map.Terrain.Properties(copies[0]).Owner));
        Assert.Equal((false, true), (map.Terrain.Properties(tree).FixedHeight, map.Terrain.Properties(copies[1]).FixedHeight));
        Assert.Equal(map.State.Things.All.Count, map.State.Things.All.Values.Select(thing => (thing is DoodadData, thing.CreationNumber)).Distinct().Count());
        Assert.True(map.Map.Undo());
        Assert.Equal(count, map.State.Things.All.Count);
        Assert.Empty(map.Do(edit => ThingEdits.Duplicate(edit, new DuplicateArgs([start]))));
    }

    [InstallFact]
    public void What_floats_is_lifted_from_the_water()
    {
        using var made = new MadeMap();
        var terrain = Grids.Flat(33, 33);
        foreach (var corner in terrain.TerrainTiles)
        {
            (corner.IsWater, corner.WaterHeight) = (true, 1);
        }

        made.Put(terrain);
        var looks = made.Terrain.State.LooksIn(GraphicsMode.Sd);
        var floats = TestGame.Install.Kind(ObjectKind.Doodad).Objects.Select(type => type.Id)
            .First(id => looks.Find(ObjectKind.Doodad, id)?.Number("dflt", 0f) == 1f);
        IReadOnlyList<int> Place() => made.Terrain.Do(edit =>
            ThingEdits.Place(edit, new PlaceArgs(ThingKind.Doodad, floats, 0, [new PlaceSpot(1024, 1024, Variation: 0)], Overlap: true)));
        float Z(int number) => made.Things().Single(thing => thing.Number == number).Z;
        var (lifted, held) = (Place()[0], Place()[0]);
        var surface = Z(lifted);
        Assert.True(surface > 0);

        made.Terrain.Do(edit => ThingEdits.Lift(edit, new LiftArgs([lifted], 16)));
        made.Terrain.Do(edit => Properties.Set(edit, new SetPropertiesArgs([held], new ThingValues(FixedHeight: true))));

        Assert.Equal((surface + 16, surface), (Z(lifted), Z(held)));
        made.Terrain.Do(edit => ThingEdits.Lift(edit, new LiftArgs([lifted], 16)));
        Assert.Equal(surface + 32, Z(lifted));
    }

    [InstallFact]
    public void Doodads_get_another_size_along_each_of_their_own_axes_and_units_keep_theirs()
    {
        using var made = new MadeMap();
        made.Put(Grids.Flat(33, 33));
        int Place(ThingKind kind, string type) => made.Terrain.Do(edit =>
            ThingEdits.Place(edit, new PlaceArgs(kind, type, 0, [new PlaceSpot(1024, 1024, 90, 2, 1, 0.5f, 0)], Overlap: true)))[0];
        Vector3 Scale(int number) => made.Terrain.State.Things.Find(number)!.Scale;
        var (tree, unit) = (Place(ThingKind.Destructable, "LTlt"), Place(ThingKind.Unit, "hfoo"));

        made.Terrain.Do(edit => ThingEdits.Resize(edit, new ResizeArgs([tree, unit], 1.5f, 1, 0.1f)));

        Assert.Equal((new Vector3(3, 1, ThingRules.LeastScale), Vector3.One), (Scale(tree), Scale(unit)));
    }

    // YT16 faces 0 whatever its file says, and its pathing texture is not the same each way (seen in the game).
    [InstallFact]
    public void A_type_with_a_facing_of_its_own_lies_so_in_the_pathing_and_on_the_grid()
    {
        using var made = new MadeMap();
        made.Put(Grids.Flat(33, 33));
        made.Put(new MapPathingMap(MapPathingMapFormatVersion.v0) { Width = 128, Height = 128, Cells = [.. new PathingType[128 * 128]] });
        int Place(float facing) => made.Terrain.Do(edit => ThingEdits.Place(edit, new PlaceArgs(
            ThingKind.Destructable, "YT16", 0, [new PlaceSpot(2048, 2048, facing, Variation: 0)], Overlap: true)))[0];
        var (straight, turned) = (Place(0), Place(270));
        var state = made.Terrain.State;
        var stamps = new PlacedStamps(state.LooksIn(GraphicsMode.Sd));

        Assert.Equal(state.Need(straight).Position, state.Need(turned).Position);
        Assert.Equal(stamps.Of(state.Need(straight)), stamps.Of(state.Need(turned)));

        // What becomes such a type takes its facing, as in World Editor.
        made.Terrain.Do(edit => ThingEdits.Replace(edit, new ReplaceThingsArgs(ThingKind.Destructable, "YT16", "LT06", false, false, [turned])));
        Assert.Equal(90, MathF.Round(made.Terrain.Properties(turned).Facing));
    }

    [InstallFact]
    public void A_type_that_is_no_id_is_not_replaced()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);

        foreach (var from in new[] { "", "hfo", "hfooo" })
        {
            Assert.Equal(TerrainError.NoType, Assert.Throws<RefusedException>(() => map.Do(edit =>
                ThingEdits.Replace(edit, new ReplaceThingsArgs(ThingKind.Unit, from, "hfoo", false, false)))).Code);
        }

        Assert.Equal(0, map.Do(edit => ThingEdits.Replace(edit, new ReplaceThingsArgs(ThingKind.Unit, "zzzz", "hfoo", false, false))));
    }

    [InstallFact]
    public void Items_that_drop_together_are_not_those_of_which_one_drops()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var (x, y) = map.OpenGround();
        var (both, either) = (map.Place(ThingKind.Unit, "hkni", x, y), map.Place(ThingKind.Unit, "hkni", x + 128, y, overlap: true));
        void Drop(int number, params DropSet[] sets) =>
            map.Do(edit => Properties.Set(edit, new SetPropertiesArgs([number], new ThingValues(Drops: sets))));
        var (one, other) = (new Chance("ratf", 50), new Chance("rat6", 50));

        Drop(both, new DropSet([one]), new DropSet([other]));
        Drop(either, new DropSet([one, other]));
        Assert.Contains(ThingValue.Drops, map.Terrain.Shared([both, either]).Differ);

        Drop(both, new DropSet([one, other]));
        Assert.DoesNotContain(ThingValue.Drops, map.Terrain.Shared([both, either]).Differ);
    }

    [InstallFact]
    public void A_doodad_blocks_its_cells_until_it_is_moved_away()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var looks = map.State.LooksIn(GraphicsMode.Sd);
        var type = map.State.Things.All.Values.OfType<DoodadData>().Select(doodad => doodad.TypeId.ToRawcode())
            .First(id => looks.FootprintOf(looks.Find(ObjectKind.Doodad, id), "dptx") != null);
        var (x, y) = map.OpenGround();
        var drawn = new DrawnMap(map.Terrain, GraphicsMode.Sd);
        var before = map.Cells[map.CellAt(x, y)];

        var number = map.Place(ThingKind.Doodad, type, x, y);

        Assert.Equal(PathingRules.NotWalkable, map.Cells[map.CellAt(x, y)] & PathingRules.NotWalkable);
        Assert.NotNull(drawn.Follow().Pathing);
        drawn.AssertWhole();
        map.Do(edit => ThingEdits.Move(edit, new MoveArgs([new ThingSpot(number, x + 1024, y)])));
        Assert.Equal(before, map.Cells[map.CellAt(x, y)]);
        map.Do(edit => ThingEdits.Remove(edit, new ThingsArgs([number])));
        drawn.Follow();
        drawn.AssertWhole();
        while (map.Map.Undo())
        {
        }

        Assert.Equal(before, map.Cells[map.CellAt(x, y)]);
        Assert.False(map.Dirty);
    }

    // In Classic a building's and a destructable's shadow is drawn into the ground.
    [InstallFact]
    public void What_casts_a_shadow_on_the_ground_takes_it_along()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var drawn = new DrawnMap(map.Terrain, GraphicsMode.Sd);
        var (x, y) = map.OpenGround();

        var castle = map.Place(ThingKind.Unit, "hcas", x, y, overlap: true);

        Assert.NotNull(drawn.Follow().Ground);
        drawn.AssertWhole();
        map.Do(edit => ThingEdits.Move(edit, new MoveArgs([new ThingSpot(castle, x + 512, y + 256)], Overlap: true)));
        drawn.Follow();
        drawn.AssertWhole();
        var tree = map.State.Things.All.First(thing => thing.Value.TypeId.ToRawcode() == "LTlt" || thing.Value.TypeId.ToRawcode() == "ITtw").Key;
        map.Do(edit => ThingEdits.Remove(edit, new ThingsArgs([castle, tree])));
        drawn.Follow();
        drawn.AssertWhole();
    }

    [InstallFact]
    public void Types_are_replaced_and_swapped()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var (x, y) = map.OpenGround();
        var numbers = new[] { "hfoo", "hrif", "hfoo" }.Select((id, at) => map.Place(ThingKind.Unit, id, x + (at * 64), y)).ToList();
        IEnumerable<string> Types() => numbers.Select(number => map.Terrain.Properties(number).TypeId);
        int Replace(string from, string to, bool swap, IReadOnlyList<int>? only = null) =>
            map.Do(edit => ThingEdits.Replace(edit, new ReplaceThingsArgs(ThingKind.Unit, from, to, swap, false, only)));

        Assert.Equal(3, Replace("hfoo", "hrif", swap: true));

        Assert.Equal(["hrif", "hfoo", "hrif"], Types());
        Assert.Equal(1, Replace("hrif", "hkni", swap: false, [numbers[0]]));
        Assert.Equal(["hkni", "hfoo", "hrif"], Types());
        Assert.Equal("hkni", map.Terrain.Properties(numbers[0]).Skin);
        Assert.Equal(0, Replace("hpea", "hkni", swap: false));
        Assert.True(map.Map.Undo());
        Assert.True(map.Map.Undo());
        Assert.Equal(["hfoo", "hrif", "hfoo"], Types());
        Assert.Equal(TerrainError.NoType, Assert.Throws<RefusedException>(() => Replace("hfoo", "zzzz", swap: false)).Code);
    }

    // As World Editor 3.0.1 does it (checked 2026-12-26): a Farm at 256, 1536 becomes a Lumber Mill at 288, 1568, and that a Farm
    // at 320, 1600.
    [InstallFact]
    public void What_is_replaced_goes_to_the_grid_of_its_new_type()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var (x, y) = map.OpenGround();
        var farm = map.Place(ThingKind.Unit, "hhou", x, y);
        var footman = map.Place(ThingKind.Unit, "hfoo", x + 197, y + 7);
        var blocker = map.Place(ThingKind.Destructable, "YTpc", x - 192, y, overlap: true);
        void Replace(ThingKind kind, string from, string to, int number) =>
            map.Do(edit => ThingEdits.Replace(edit, new ReplaceThingsArgs(kind, from, to, false, false, [number])));

        Replace(ThingKind.Unit, "hhou", "hlum", farm);
        Assert.Equal((x + 32, y + 32), map.PlaceOf(farm));
        Replace(ThingKind.Unit, "hlum", "hhou", farm);
        Assert.Equal((x + 64, y + 64), map.PlaceOf(farm));
        Replace(ThingKind.Destructable, "YTpc", "YTpb", blocker);
        Assert.Equal((x - 160, y + 32), map.PlaceOf(blocker));
        Replace(ThingKind.Unit, "hfoo", "hrif", footman);
        Assert.Equal((x + 197, y + 7), map.PlaceOf(footman));

        while (map.Map.Undo())
        {
        }

        Assert.False(map.Dirty);
    }

    // As World Editor 3.0.1 does it (checked 2026-12-26 on a Banner at 152 degrees). A Granary's pathing texture is 8 cells by 6.
    [InstallTheory]
    [InlineData("LSgs", 180f)]
    [InlineData("LObr", 152f)]
    public void A_replaced_doodad_faces_a_quarter_turn_where_its_grid_is_not_the_same_each_way(string to, float facing)
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var (x, y) = map.OpenGround();
        var banner = map.Do(edit => ThingEdits.Place(
            edit, new PlaceArgs(ThingKind.Doodad, "LOh1", 0, [new PlaceSpot(x, y, 152, Variation: 0)])))[0];

        map.Do(edit => ThingEdits.Replace(edit, new ReplaceThingsArgs(ThingKind.Doodad, "LOh1", to, false, false, [banner])));

        Assert.Equal(facing, map.FacingOf(banner));
    }

    [InstallFact]
    public void A_replaced_unit_loses_the_skills_of_the_old_type_and_keeps_the_rest()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var (x, y) = map.OpenGround();
        var (hero, priest) = (map.Place(ThingKind.Unit, "Hpal", x, y), map.Place(ThingKind.Unit, "hmpr", x + 192, y));
        map.Do(edit => Properties.Set(edit, new SetPropertiesArgs(
            [hero], new ThingValues(Level: 5, Items: [new HeldItem(0, "ratf")], Abilities: [new HeldAbility("AHhb", false, 2)]))));
        map.Do(edit => Properties.Set(edit, new SetPropertiesArgs(
            [priest], new ThingValues(Abilities: [new HeldAbility("Ahea", false, 1)]))));
        void Replace(string from, string to) =>
            map.Do(edit => ThingEdits.Replace(edit, new ReplaceThingsArgs(ThingKind.Unit, from, to, false, false)));

        Replace("hmpr", "hsor");
        Replace("Hpal", "Hamg");

        var now = map.Terrain.Properties(hero);
        Assert.Equal(("Hamg", 5, "ratf"), (now.TypeId, now.Level, Assert.Single(now.Items).Id));
        Assert.Empty(now.Abilities);
        Assert.Empty(map.Terrain.Properties(priest).Abilities);
        Assert.True(map.Map.Undo());
        Assert.Equal([new HeldAbility("AHhb", false, 2)], map.Terrain.Properties(hero).Abilities);
    }

    [InstallFact]
    public void A_type_with_a_pathing_texture_keeps_to_the_grid_and_says_so()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var (x, y) = map.OpenGround();
        PlaceType TypeOf(ThingKind kind, string id) => map.Terrain.PlaceType(new PlaceTypeArgs(GraphicsMode.Sd, kind, id, 3));

        var farm = TypeOf(ThingKind.Unit, "hhou");
        Assert.Equal((4, 4, -1f), (farm.CellsX, farm.CellsY, farm.FixedFacing));
        Assert.Equal((0f, 0f, 0f, 3), (farm.Samples[0].X, farm.Samples[0].Y, farm.Samples[0].Z, Assert.Single(farm.Samples).Player));

        Assert.Equal((x, y), map.PlaceOf(map.Place(ThingKind.Unit, "hhou", x + 20, y - 25)));

        var footman = TypeOf(ThingKind.Unit, "hfoo");
        Assert.Equal((0, "Footman", -1f), (footman.CellsX, footman.Name, footman.FixedFacing));
        var tree = TypeOf(ThingKind.Destructable, "LTlt");
        Assert.True(tree.Samples.Count > 1);
        Assert.True(tree.LeastScale > 0 && tree.MostScale >= tree.LeastScale);
        Assert.Equal(tree.Samples.Count, tree.Samples.Select(sample => sample.Model).Distinct().Count());
        Assert.Equal(ThingKind.Item, Assert.Single(TypeOf(ThingKind.Item, "ratf").Samples).Kind);
        Assert.Equal(ThingKind.StartLocation, Assert.Single(TypeOf(ThingKind.StartLocation, "sloc").Samples).Kind);
    }

    [InstallFact]
    public void Things_picked_by_chance_and_start_locations_are_placed()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var (x, y) = map.OpenGround();
        int Starts() => map.State.Things.All.Values.Count(thing => thing.IsStart());
        var starts = Starts();
        var unit = map.Place(ThingKind.Unit, ThingRules.RandomUnit, x, y, 24);
        map.Do(edit => Properties.Set(
            edit, new SetPropertiesArgs([unit], new ThingValues(Random: new RandomPick(PickFrom.Any, 3, 8, 0, 0, [])))));
        var item = map.Place(ThingKind.Item, ThingRules.RandomItem, x + 64, y);
        Assert.Equal((ThingKind.Item, "Random Item"), (map.Terrain.Properties(item).Kind, map.Terrain.Properties(item).Name));

        var start = map.Place(ThingKind.StartLocation, ThingRules.StartLocation, x, y + 256, 1);

        Assert.Equal(starts, Starts());
        Assert.Equal((x, y + 256), map.PlaceOf(start));
        Assert.Equal(3, map.Terrain.Properties(unit).Random!.Level);
        map.Map.Save();
        var info = map.Saved("war3map.w3i", reader => reader.ReadMapInfo());
        Assert.Equal(new System.Numerics.Vector2(x, y + 256), info.Players.Single(player => player.Id == 1).StartPosition);
        var saved = map.Saved("war3mapUnits.doo", reader => reader.ReadMapUnits()).Units;
        Assert.Equal(3, Assert.IsType<RandomUnitAny>(saved.Single(each => each.TypeId.ToRawcode() == "uDNR").RandomData).Level);
        Assert.Equal(TerrainError.NoType, Assert.Throws<RefusedException>(() => map.Place(ThingKind.Unit, "zzzz", x, y)).Code);

        // One goes to no player who has one, to no neutral one and to none that the map does not have.
        foreach (var player in new[] { 0, 27, 9 })
        {
            map.Do(edit => Properties.Set(edit, new SetPropertiesArgs([start], new ThingValues(Owner: player))));
            Assert.Equal(1, map.Terrain.Properties(start).Owner);
        }

        map.Do(edit => ThingEdits.Remove(edit, new ThingsArgs([map.State.StartOf(3)!.Value])));
        map.Do(edit => Properties.Set(edit, new SetPropertiesArgs([start], new ThingValues(Owner: 3))));
        Assert.Equal(3, map.Terrain.Properties(start).Owner);
    }

    // In the file a placed item's class is one more than in the name of a random item that is dropped, and 0 is any (seen in the
    // scripts World Editor 3.0.1 writes for them, 2026-12-24).
    [InstallTheory]
    [InlineData(8, 0)]
    [InlineData(0, 1)]
    [InlineData(5, 6)]
    [InlineData(6, 7)]
    [InlineData(7, 8)]
    public void The_class_of_a_placed_random_item_is_written_with_World_Editors_number(int picked, int stored)
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var (x, y) = map.OpenGround();
        var item = map.Place(ThingKind.Item, ThingRules.RandomItem, x, y);
        Assert.Equal(8, map.Terrain.Properties(item).Random!.Class);

        void Pick(int number) => map.Do(edit => Properties.Set(
            edit, new SetPropertiesArgs([item], new ThingValues(Random: new RandomPick(PickFrom.Any, 3, number, 0, 0, [])))));
        Pick(picked);

        Assert.Equal(picked, map.Terrain.Properties(item).Random!.Class);
        map.Map.Save();
        var saved = map.Saved("war3mapUnits.doo", reader => reader.ReadMapUnits()).Units;
        Assert.Equal(stored, (int)Assert.IsType<RandomUnitAny>(saved.Single(each => each.TypeId.ToRawcode() == "iDNR").RandomData).Class);
    }

    [InstallFact]
    public void The_players_are_the_maps_and_the_neutral_ones()
    {
        var players = MadeMap.OfInstall(InstallMaps.WarChasers).Part<TerrainPart>().Players();

        Assert.Equal([24, 27], players.TakeLast(2).Select(player => player.Number));
        Assert.Equal(0, players[0].Number);
        Assert.All(players, player => Assert.DoesNotContain("TRIGSTR", player.Name, StringComparison.Ordinal));
        Assert.All(players, player => Assert.NotEqual("", player.Name));
    }

    // World Editor had 12 players before 1.29 (seen in 67 maps from then, 2026-12-25).
    [Fact]
    public void An_old_maps_neutral_units_are_the_neutral_players_and_have_its_own_numbers_in_its_file()
    {
        using var map = Old(TestGame.Export, [.. new[] { 12, 15, 3, 24 }.Select(owner => Unit("hfoo", owner)), Unit("ratf", 15, hero: 0)]);

        // The last footman is as this editor saved a hostile one in such a map until 2026-12-25.
        Assert.Equal([24, 27, 3, 24, -1], map.Things().Select(thing => thing.Owner));
        Assert.Equal([24, 27, 3, 24], map.Things().SkipLast(1).Select(thing => thing.Player));

        map.Terrain.Do(edit => Properties.Set(edit, new SetPropertiesArgs([1], new ThingValues(Owner: PlayerRules.NeutralPassive))));
        map.Terrain.Do(edit => Properties.Set(edit, new SetPropertiesArgs([3], new ThingValues(Owner: PlayerRules.NeutralHostile))));
        map.Terrain.Do(edit => ThingEdits.Place(edit, new PlaceArgs(ThingKind.Item, "ratf", 0, [new PlaceSpot(512, 0)])));
        map.Map.Save();

        using var reader = new BinaryReader(File.OpenRead(Path.Combine(map.Folder, "war3mapUnits.doo")));
        Assert.Equal([15, 15, 12, 12, 15, 15], reader.ReadMapUnits().Units.Select(unit => unit.OwnerId));
        Assert.Equal([27, 27, 24, 24, -1, -1], map.Things().Select(thing => thing.Owner));
        Assert.Throws<RefusedException>(() => map.Terrain.Do(edit =>
            ThingEdits.Place(edit, new PlaceArgs(ThingKind.Unit, "hfoo", 12, [new PlaceSpot(0, 0)]))));
    }

    // The map is from War3Net, which names no World Editor.
    [Fact]
    public void The_neutral_units_of_a_map_from_another_program_keep_their_numbers()
    {
        using var map = new MadeMap(TestGame.Export, "small-terrain") { GameFiles = new NoGameFiles() };

        map.Terrain.Do(edit => ThingEdits.Place(edit, new PlaceArgs(ThingKind.Unit, "hfoo", 24, [new PlaceSpot(0, 0)])));
        map.Map.Save();

        using var reader = new BinaryReader(File.OpenRead(Path.Combine(map.Folder, "war3mapUnits.doo")));
        Assert.Equal([24, 24, 27], reader.ReadMapUnits().Units.Select(unit => unit.OwnerId).Where(owner => owner > 11).Order());
    }

    [Fact]
    public void What_a_failed_save_wrote_is_taken_back_by_the_next_when_it_was_undone()
    {
        using var map = new MadeMap(TestGame.Export, "small-terrain") { GameFiles = new NoGameFiles() };
        var units = Path.Combine(map.Folder, "war3mapUnits.doo");
        var before = File.ReadAllBytes(units);
        map.Terrain.Do(edit => ThingEdits.Place(edit, new PlaceArgs(ThingKind.Unit, "hfoo", 0, [new PlaceSpot(0, 0)])));
        map.Terrain.Do(edit => MarkEdits.Set(edit, new SetRegionArgs(Left: 0, Bottom: 0, Right: 64, Top: 64)));
        HalfSave.Run(map.Map.Store, "war3map.w3r", () => Assert.Throws<RefusedException>(() => map.Map.Save()));

        Assert.NotEqual(before, File.ReadAllBytes(units));
        Assert.True(map.Map.Undo());
        Assert.True(map.Map.Undo());
        map.Map.Save();

        Assert.Equal(before, File.ReadAllBytes(units));
        Assert.False(map.Map.State().Dirty);
    }

    [InstallFact]
    public void An_old_maps_shops_have_their_marks_on_the_minimap()
    {
        using var map = Old(TestGame.Install, Unit("ngme", 15), Unit("ngme", 3));

        Assert.Equal(PreviewIconType.NeutralBuilding, Assert.Single(Minimap.MarksOf(map.Terrain.State)).IconType);
    }

    [InstallTheory]
    [InlineData("ngol", PreviewIconType.GoldMine)]
    [InlineData("ugol", PreviewIconType.GoldMine)]
    [InlineData("ngol", PreviewIconType.GoldMine, true)]
    [InlineData("hfoo", null)]
    [InlineData("ngme", PreviewIconType.NeutralBuilding)]
    [InlineData("nnfm", PreviewIconType.NeutralBuilding)] // of the naga
    [InlineData("npgr", null)] // of the orcs
    [InlineData("nfnp", null)] // of the night elves
    public void Every_gold_mine_and_shop_has_its_mark_on_the_minimap(string type, PreviewIconType? mark, bool own = false)
    {
        using var made = new MadeMap();
        made.Put(Grids.Flat(33, 33));
        var id = own ? made.Objects.Create(ObjectKind.Unit, type) : type;

        made.Terrain.Do(edit => ThingEdits.Place(edit, new PlaceArgs(ThingKind.Unit, id, PlayerRules.NeutralPassive, [new PlaceSpot(1024, 1024)], true)));

        Assert.Equal(mark == null ? [] : [mark.Value], Minimap.MarksOf(made.Terrain.State).Select(each => each.IconType));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    [InlineData(99)]
    public void A_start_location_of_a_player_that_there_is_not_has_a_white_mark_on_the_minimap(int owner)
    {
        using var made = new MadeMap(TestGame.Export) { GameFiles = new NoGameFiles() };
        made.Put(Grids.Flat(33, 33));
        made.Put(Unit(ThingRules.StartLocation, owner));

        Assert.Empty(made.Terrain.Drawn(GraphicsMode.Sd).Scene.Problems);
        var mark = Assert.Single(Minimap.MarksOf(made.Terrain.State));
        Assert.Equal((PreviewIconType.PlayerStartLocation, 0xFFFFFF), (mark.IconType, mark.Color.ToArgb() & 0xFFFFFF));
    }

    // Where World Editor has them in (2)ConcealedHill, in OrcX02_02, above the playable area, and in (8)ChimneyIsles_S2_v1.3.
    [Theory]
    [InlineData(-2560, 5056, 76, 20, -5120, -6528, 5120, 6016)]
    [InlineData(-3328, 6208, 75, -7, -7040, -10624, 7040, 5760)]
    [InlineData(-6592, 2240, 64, 174, -13312, 768, 13312, 13312)]
    public void A_mark_is_on_the_pixel_where_World_Editor_has_it(
        float x, float y, int column, int row, float left, float bottom, float right, float top)
    {
        var bounds = new MapRect(left, bottom, right, top);

        var icon = Minimap.IconOf(new MinimapMark(PreviewIconType.GoldMine, 0, new Vector2(x, y)), bounds);

        Assert.Equal((column, row), (icon.X, icon.Y));
        for (var at = -9; at < 265; at++)
        {
            var mark = new PreviewIcon { X = at, Y = at };
            var again = Minimap.IconOf(Minimap.MarkOf(mark, bounds), bounds);
            Assert.Equal((at, at), (again.X, again.Y));
        }
    }

    // World Editor adds 0x10000 to the owner's number of a night elf building that is placed uprooted.
    [Fact]
    public void An_uprooted_building_belongs_to_a_player_and_stays_uprooted()
    {
        const int Uprooted = 0x10000;
        using var map = With(TestGame.Export, Unit("Hpal", Uprooted | 1));
        var thing = Assert.Single(map.Things());
        Assert.Equal((1, 1), (thing.Owner, thing.Player));
        Assert.Equal(1, map.Terrain.Properties(thing.Number).Owner);

        map.Terrain.Do(edit => Properties.Set(edit, new SetPropertiesArgs([thing.Number], new ThingValues(Owner: 3))));
        Assert.Equal(Uprooted | 3, ((UnitData)map.Terrain.State.Need(thing.Number)).OwnerId);
    }

    [Fact]
    public void An_ability_a_hero_has_not_learnt_stays_so()
    {
        var hero = Unit("Hpal", 0);
        hero.AbilityData.Add(new ModifiedAbilityData { AbilityId = "AHhb".FromRawcode() });
        using var map = With(TestGame.Export, hero);
        var number = Assert.Single(map.Things()).Number;
        var before = map.Terrain.Properties(number).Abilities;
        Assert.Equal([new HeldAbility("AHhb", false, 0)], before);

        map.Terrain.Do(edit => Properties.Set(edit, new SetPropertiesArgs([number], new ThingValues(Abilities: before))));

        Assert.Equal(before, map.Terrain.Properties(number).Abilities);
        Assert.False(map.Map.State().CanUndo);
    }

    // World Editor takes any number of them, and the page gets one of each.
    [InstallFact]
    public void A_type_with_too_many_variations_is_shown_with_the_first()
    {
        using var map = With(TestGame.Install);
        map.Objects.Set(ObjectKind.Destructable, "LTlt", [new NewValue("bvar", 0, "2147483647")]);

        var tree = map.Terrain.PlaceType(new PlaceTypeArgs(GraphicsMode.Sd, ThingKind.Destructable, "LTlt", 0));

        Assert.Equal(ObjectRules.MostLevels, tree.Samples.Count);
    }

    [InstallFact]
    public void A_units_properties_reach_its_file_and_an_undo_gives_back_the_old_ones()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var (x, y) = map.OpenGround();
        var number = map.Place(ThingKind.Unit, "Hpal", x, y);
        var before = map.Terrain.Properties(number);
        Assert.Equal((-1, -1, 1, -1f, 12500), (before.Health, before.Mana, before.Level, before.Acquisition, before.Gold));

        map.Do(edit => Properties.Set(edit, new SetPropertiesArgs([number], new ThingValues(
            Facing: 45, Health: 50, Mana: 10, Level: 5, Strength: 30, Color: 3, Acquisition: -2,
            Items: [new HeldItem(1, "ratf"), new HeldItem(9, "ratf"), new HeldItem(2, "")],
            Abilities: [new HeldAbility("AHhb", false, 2), new HeldAbility("", false, 1)],
            Drops: [new DropSet([new Chance("ratf", 100)]), new DropSet([])]))));

        map.Map.Save();
        var saved = map.Saved("war3mapUnits.doo", reader => reader.ReadMapUnits()).Units.Single(unit => unit.TypeId.ToRawcode() == "Hpal");
        Assert.Equal((50, 10, 5, 30), (saved.HP, saved.MP, saved.HeroLevel, saved.HeroStrength));
        Assert.Equal((-1, -2f), (saved.CustomPlayerColorId, saved.TargetAcquisition)); // a paladin has his owner's colour
        Assert.Equal((1, "ratf"), (Assert.Single(saved.InventoryData).Slot, saved.InventoryData[0].ItemId.ToRawcode()));
        Assert.Equal(("AHhb", 2), (Assert.Single(saved.AbilityData).AbilityId.ToRawcode(), saved.AbilityData[0].HeroAbilityLevel));
        Assert.Equal("ratf", Assert.Single(saved.ItemTableSets).Items[0].ItemId.ToRawcode());
        Assert.Equal(MathF.PI / 4, saved.Rotation, 4);
        Assert.True(map.Map.Undo());
        var after = map.Terrain.Properties(number);
        Assert.Equal((before.Health, before.Mana, before.Level, before.Facing), (after.Health, after.Mana, after.Level, after.Facing));
        Assert.Empty(after.Items);
        Assert.Empty(after.Drops);
    }

    [InstallFact]
    public void Things_share_the_values_that_are_the_same_for_all_that_have_them()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var (x, y) = map.OpenGround();
        var knight = map.Place(ThingKind.Unit, "hkni", x, y, 1);
        var hero = map.Place(ThingKind.Unit, "Hpal", x + 128, y, 1, overlap: true);
        var tree = map.Place(ThingKind.Destructable, "LTlt", x, y + 256, overlap: true);
        IReadOnlyList<HeldItem> claws = [new HeldItem(0, "ratf")];
        map.Do(edit => Properties.Set(edit, new SetPropertiesArgs([knight, hero], new ThingValues(Health: 50, Items: claws))));
        map.Do(edit => Properties.Set(edit, new SetPropertiesArgs([hero], new ThingValues(Level: 5, Mana: 10))));

        var units = map.Terrain.Shared([knight, hero]);
        Assert.False(units.OneType);
        Assert.Equal(("hkni", 50, 5), (units.Shown.TypeId, units.Shown.Health, units.Shown.Level));
        Assert.Contains(ThingValue.Strength, units.Has);
        Assert.DoesNotContain(ThingValue.ScaleX, units.Has);
        // They stand beside each other. Their items are two lists that hold the same.
        Assert.Equal([ThingValue.X, ThingValue.Mana], units.Differ);

        var all = map.Terrain.Shared([knight, tree, 99_999]);
        Assert.Equal(map.Terrain.Properties(tree).ScaleX, all.Shown.ScaleX);
        Assert.Contains(ThingValue.Life, all.Has);
        Assert.Contains(ThingValue.Drops, all.Has);
        Assert.True(map.Terrain.Shared([tree]) is { OneType: true, Differ: [] });
        Assert.Equal(TerrainError.NoThing, Assert.Throws<RefusedException>(() => map.Terrain.Shared([99_999])).Code);
    }

    // What World Editor's script makes of a 0 (3.0.1, 2026-12-24).
    [InstallFact]
    public void A_life_or_mana_of_nothing_is_the_types()
    {
        using var map = EditedMap.OfFixture("we-heavy-archive/ObjectEditorTest.w3x");
        var number = map.Place(ThingKind.Unit, "hmpr", 0, 0);
        void Set(ThingValues values) => map.Do(edit => Properties.Set(edit, new SetPropertiesArgs([number], values)));
        Set(new ThingValues(Health: 1, Mana: 1));
        Assert.Equal((1, 1), (map.Terrain.Properties(number).Health, map.Terrain.Properties(number).Mana));

        Set(new ThingValues(Health: 0, Mana: 0));

        Assert.Equal((-1, -1), (map.Terrain.Properties(number).Health, map.Terrain.Properties(number).Mana));
    }

    // The units' file of a map that does not need the expansion has no room for them (World Editor 3.0.1).
    [InstallTheory]
    [InlineData("Hpal", 30, null)]
    [InlineData("ngna", null, 0)]
    public void Own_attributes_and_a_drop_from_a_table_make_a_map_need_the_expansion(string type, int? strength, int? table)
    {
        using var map = EditedMap.OfFixture("we-heavy-archive/ObjectEditorTest.w3x");
        (MapWidgetsSubVersion Layout, bool Expansion, int Strength, int Table) Saved()
        {
            map.Map.Save();
            var file = map.Saved("war3mapUnits.doo", reader => reader.ReadMapUnits());
            var unit = file.Units.Single(unit => unit.TypeId.ToRawcode() == type);
            var info = map.Saved("war3map.w3i", reader => reader.ReadMapInfo());
            return (file.SubVersion, info.MapFlags.HasFlag(MapFlags.RequiresExpansion), unit.HeroStrength, unit.MapItemTableId);
        }

        map.Do(edit => MapTables.Set(edit, new MapTables([new ItemTable(0, "Table", [])], [])));
        var number = map.Place(ThingKind.Unit, type, 0, 0);
        Assert.Equal((MapWidgetsSubVersion.v9, false, 0, -1), Saved());

        map.Do(edit => Properties.Set(edit, new SetPropertiesArgs([number], new ThingValues(Strength: strength, DropTable: table))));

        Assert.Equal((MapWidgetsSubVersion.v11, true, strength ?? 0, table ?? -1), Saved());
        Assert.True(map.Map.Undo());
        Assert.Equal((MapWidgetsSubVersion.v9, false, 0, -1), Saved());
    }

    [InstallFact]
    public void Drops_find_room_in_a_doodads_file_of_Reign_of_Chaos()
    {
        using var made = new MadeMap();
        made.Put(Grids.Flat(33, 33));
        var tree = new DoodadData { TypeId = "LTlt".FromRawcode(), Position = new Vector3(512, 512, 0), Scale = Vector3.One, Life = 100 };
        made.Put(new MapDoodads(MapWidgetsFormatVersion.v7, MapWidgetsSubVersion.v9, useNewFormat: false) { Doodads = { tree } });
        MapDoodads Saved()
        {
            made.Map.Save();
            using var reader = new BinaryReader(File.OpenRead(Path.Combine(made.Folder, MapDoodads.FileName)));
            return reader.ReadMapDoodads();
        }

        var number = Assert.Single(made.Terrain.State.Things.All).Key;
        made.Terrain.Do(edit => ThingEdits.Move(edit, new MoveArgs([new ThingSpot(number, 640, 512)])));
        Assert.Equal(MapWidgetsFormatVersion.v7, Saved().FormatVersion);

        made.Terrain.Do(edit => Properties.Set(edit, new SetPropertiesArgs(
            [number], new ThingValues(Drops: [new DropSet([new Chance("ratf", 100)])]))));

        var saved = Saved();
        Assert.Equal((MapWidgetsFormatVersion.v8, MapWidgetsSubVersion.v11), (saved.FormatVersion, saved.SubVersion));
        Assert.Equal("ratf", saved.Doodads[0].ItemTableSets[0].Items[0].ItemId.ToRawcode());
    }

    [InstallFact]
    public void A_doodads_properties_stay_within_what_it_can_have()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var (x, y) = map.OpenGround();
        var tree = map.Place(ThingKind.Destructable, "LTlt", x, y);
        void Set(ThingValues values) => map.Do(edit => Properties.Set(edit, new SetPropertiesArgs([tree], values)));

        Set(new ThingValues(ScaleX: 20, ScaleY: 0, Variation: 99, Life: 300, Health: 5, Z: 700));

        var set = map.Terrain.Properties(tree);
        Assert.Equal((ThingRules.MostScale, ThingRules.LeastScale, 1f), (set.ScaleX, set.ScaleY, set.ScaleZ));
        Assert.Equal((set.Variations - 1, 255, 700f, true), (set.Variation, set.Life, set.Z, set.FixedHeight));
        Set(new ThingValues(FixedHeight: false));
        Assert.Equal((map.State.Grid!.GroundAt(x, y), false), (map.Terrain.Properties(tree).Z, map.Terrain.Properties(tree).FixedHeight));
        Assert.Equal(TerrainError.NoType, Assert.Throws<RefusedException>(() => Set(new ThingValues(Skin: "abc"))).Code);
        Assert.Equal(TerrainError.NoThing, Assert.Throws<RefusedException>(() => map.Terrain.Properties(99999)).Code);
    }

    [InstallFact]
    public void A_destructable_that_drops_items_is_the_scripts_to_make()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var (x, y) = map.OpenGround();
        var tree = map.Place(ThingKind.Destructable, "LTlt", x, y);
        DoodadState State() => ((DoodadData)map.State.Things.Find(tree)!).State;
        void Set(ThingValues values) => map.Do(edit => Properties.Set(edit, new SetPropertiesArgs([tree], values)));
        map.Do(edit => MapTables.Set(edit, new MapTables([new ItemTable(0, "Table", [])], [])));

        Set(new ThingValues(Drops: [new DropSet([new Chance("ratf", 100)])]));
        Assert.Equal((DoodadState)0, State());
        Set(new ThingValues(DropTable: 0));
        Assert.Equal((DoodadState)0, State());
        Assert.Empty(map.Terrain.Properties(tree).Drops);
        Set(new ThingValues(DropTable: -1));
        Assert.Equal(DoodadState.Normal, State());
        Set(new ThingValues(DropTable: 0));
        map.Do(edit => MapTables.Set(edit, new MapTables([], [])));
        Assert.Equal(DoodadState.Normal, State());
    }

    // The game makes a doodad itself, unless its file marks it as the script's. An earlier version of the editor gave drops to all
    // that was selected.
    [Fact]
    public void Only_units_and_destructables_are_given_items_to_drop_and_anything_can_lose_them()
    {
        using var made = new MadeMap(TestGame.Export, "small-terrain") { GameFiles = new NoGameFiles() };
        var all = made.Terrain.State.Things.All.Keys.ToList();
        DropSet[] drops = [new DropSet([new Chance("ratf", 100)])];
        void Set(ThingValues values) => made.Terrain.Do(edit => Properties.Set(edit, new SetPropertiesArgs(all, values)));
        IEnumerable<ThingKind> KindsThatDrop() => all.Select(made.Terrain.Properties)
            .Where(thing => thing.Drops.Count > 0 || thing.DropTable >= 0).Select(thing => thing.Kind).Distinct().Order();
        IEnumerable<DoodadData> Scripts() => all.Select(made.Terrain.State.Things.Find).OfType<DoodadData>().Where(ScriptMade.Is);
        made.Terrain.Do(edit => MapTables.Set(edit, new MapTables([new ItemTable(0, "Table", drops)], [])));

        Assert.All([new ThingValues(Drops: drops), new ThingValues(DropTable: 0)], values =>
        {
            Set(values);
            Assert.Equal([ThingKind.Unit, ThingKind.Destructable], KindsThatDrop());
            Assert.Equal("LTlt", Assert.Single(Scripts()).TypeId.ToRawcode());
        });

        made.Terrain.Do(edit => ThingEdits.Each(edit, all, thing =>
        {
            thing.MapItemTableId = thing.MapItemTableId < 0 ? 0 : -1;
            thing.ItemTableSets.AddRange(thing.MapItemTableId < 0 ? Chances.SetsOf(drops) : []);
            Properties.Mark(thing);
        }));
        Assert.Equal(5, KindsThatDrop().Count());
        Set(new ThingValues(DropTable: -1, Drops: []));
        Assert.Empty(KindsThatDrop());
        Assert.Empty(Scripts());
    }

    // An earlier version of the editor saved a map so: a doodad that was selected with a tree had the tree's drops too, and was
    // marked as the script's to make, which can only make the tree. In the game it was missing.
    [Fact]
    public void A_doodad_that_was_given_items_to_drop_has_none_and_any_save_gives_it_back_to_the_game()
    {
        using var made = WithDropsOnAll(out var before);
        IEnumerable<string> Dropping() => made.Terrain.State.Things.All.Values.OfType<DoodadData>()
            .Where(each => each.Drops() && ScriptMade.Is(each)).Select(each => each.TypeId.ToRawcode());

        Assert.Equal(["LTlt", "D0ZZ"], Dropping()); // the last is of a type that is not there
        Assert.Equal((false, 0), (made.Map.State().Dirty, made.Terrain.Changes()));

        made.Objects.Set(ObjectKind.Unit, "hfoo", [new NewValue("uhpm", 0, "500")]);
        Assert.Equal(["war3map.w3u", MapDoodads.FileName], made.Map.Save().Written);

        const DoodadState TheGames = DoodadState.Normal | DoodadState.WithZ;
        var saved = Placed(made).Doodads;
        Assert.Equal([DoodadState.WithZ, TheGames, DoodadState.WithZ, TheGames], saved.Select(each => each.State));
        Assert.Equal([true, false, true, false], saved.Select(each => each.Drops()));
        Assert.Equal(before.Select(each => (each.TypeId, each.Position)), saved.Select(each => (each.TypeId, each.Position)));
        Assert.False(made.Map.State().Dirty);
        made.Terrain.Do(edit => ThingEdits.Remove(edit, new ThingsArgs([1])));
        Assert.Equal([MapDoodads.FileName], made.Map.Save().Written);
        Assert.Empty(made.Map.Save().Written);
    }

    [Fact]
    public void Doodads_that_World_Editor_saved_since_they_were_read_are_not_written_over()
    {
        using var made = WithDropsOnAll(out _);
        Assert.NotEmpty(made.Terrain.State.Things.All);
        var other = Placed(made);
        other.Doodads.Clear();
        made.Put(other);

        made.Objects.Set(ObjectKind.Unit, "hfoo", [new NewValue("uhpm", 0, "500")]);

        Assert.Equal(["war3map.w3u"], made.Map.Save().Written);
        Assert.Empty(Placed(made).Doodads);
    }

    [InstallFact]
    public void A_file_that_cannot_be_read_is_not_edited_and_the_others_are()
    {
        using var made = new MadeMap();
        made.Put(Grids.Flat(33, 33));
        made.Put(MapDoodads.FileName, [1, 2, 3]);
        IReadOnlyList<int> Place(ThingKind kind, string type) => made.Terrain.Do(edit =>
            ThingEdits.Place(edit, new PlaceArgs(kind, type, 0, [new PlaceSpot(500, 500)])));

        Assert.Equal(TerrainError.TerrainFile, Assert.Throws<RefusedException>(() => Place(ThingKind.Destructable, "LTlt")).Code);

        Assert.Single(Place(ThingKind.Unit, "hfoo"));
        Assert.Equal(["war3mapUnits.doo"], made.Map.Save().Written);
        Assert.Equal([1, 2, 3], File.ReadAllBytes(Path.Combine(made.Folder, MapDoodads.FileName)));
        Assert.Empty(made.Terrain.State.Things.All.Values.OfType<DoodadData>());
        Assert.False(File.Exists(Path.Combine(made.Folder, "war3map.w3r")));
    }

    [InstallFact]
    public void The_first_edit_is_refused_when_the_doodads_changed_on_disk_but_not_when_a_save_marked_some_for_the_script()
    {
        Assert.Null(AfterChange(placed => ScriptMade.Set(placed, made: true)));
        Assert.Equal(MapError.ChangedOnDisk, AfterChange(placed => placed.Position += Vector3.UnitX));

        static Enum? AfterChange(Action<DoodadData> change)
        {
            using var map = new EditedMap(InstallMaps.LostTemple);
            var count = map.State.Things.All.Count;
            var placed = map.Saved(MapDoodads.FileName, reader => reader.ReadMapDoodads());
            change(placed.Doodads[0]);
            using var file = new MemoryStream();
            using (var writer = new BinaryWriter(file))
            {
                writer.Write(placed);
            }

            map.Map.Store.Write([(MapDoodads.FileName, file.ToArray())]);
            Assert.Equal(count, map.State.Things.All.Count);
            return (Record.Exception(() => map.Place(ThingKind.Unit, "hfoo", 0, 0)) as RefusedException)?.Code;
        }
    }

    [Theory]
    [InlineData(@"PathTextures\8x8.tga", 64)]
    [InlineData(@"PathTextures\4x4.tga", 16)]
    [InlineData("none", 0)]
    [InlineData(null, 0)] // deleted
    public void The_pathing_of_a_doodad_follows_its_type(string? texture, int cells)
    {
        using var made = new MadeMap(GrownGame.Data) { GameFiles = new GrownGame() };
        made.Put(Grids.Flat(33, 33));
        made.Put(new MapPathingMap(MapPathingMapFormatVersion.v0) { Width = 128, Height = 128, Cells = [.. new PathingType[128 * 128]] });
        var type = made.Objects.Create(ObjectKind.Doodad, "ZPlp");
        made.Objects.Set(ObjectKind.Doodad, type, [new NewValue("dptx", 0, @"PathTextures\8x8.tga")]);
        var number = made.Terrain.Do(edit => ThingEdits.Place(
            edit, new PlaceArgs(ThingKind.Doodad, type, 0, [new PlaceSpot(2048, 2048, Variation: 0)])))[0];
        if (texture == null)
        {
            made.Objects.Delete(ObjectKind.Doodad, type);
        }
        else
        {
            made.Objects.Set(ObjectKind.Doodad, type, [new NewValue("dptx", 0, texture)]);
        }

        var with = Blocked();
        made.Terrain.Do(edit => ThingEdits.Remove(edit, new ThingsArgs([number])));

        Assert.Equal((cells, 0), (with, Blocked()));

        int Blocked() => made.Terrain.State.Ground!.Cells!.Count(cell => (cell & PathingRules.NotWalkable) != 0);
    }

    [Fact]
    public void A_map_without_a_units_file_keeps_the_marks_of_its_minimap()
    {
        using var made = new MadeMap(TestGame.Export) { GameFiles = new NoGameFiles() };
        made.Put(Grids.Flat(33, 33));
        made.Put("war3mapMap.blp", [1]);
        // Two start locations and a gold mine.
        made.Put("war3map.mmp", [0, 0, 0, 0, 3, 0, 0, 0, .. Mark(2, 40), .. Mark(2, 200), .. Mark(0, 100)]);

        made.Terrain.Strokes.Go(new StrokeArgs(1, GroundTool.Raise, [new MapPoint(1024, 1024)], new Brush(BrushShape.Square, 1, 1)));
        made.Map.Save();

        using var reader = new BinaryReader(File.OpenRead(Path.Combine(made.Folder, "war3map.mmp")));
        Assert.Equal(3, reader.ReadMapPreviewIcons().Icons.Count);

        static byte[] Mark(byte kind, byte x) => [kind, 0, 0, 0, x, 0, 0, 0, 60, 0, 0, 0, 3, 3, 255, 255];
    }

    [Theory]
    [InlineData("war3mapUnits.doo")]
    [InlineData("war3map.doo")]
    [InlineData("war3map.w3i")]
    public void A_map_keeps_its_minimap_while_a_file_that_it_is_made_from_cannot_be_read(string name)
    {
        using var made = new MadeMap(TestGame.Export) { GameFiles = new NoGameFiles() };
        made.Put(Grids.Flat(33, 33));
        made.Put(name, [99, 0, 0, 0, 5, 6, 7, 8]);
        made.Put("war3mapMap.blp", [1]);
        made.Put("war3map.mmp", [0, 0, 0, 0, 1, 0, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 3, 3, 255, 255]);
        made.Terrain.Strokes.Go(new StrokeArgs(1, GroundTool.Raise, [new MapPoint(1024, 1024)], new Brush(BrushShape.Square, 1, 1)));

        try
        {
            made.Terrain.KeepMinimap(new SetMinimapArgs(new byte[256 * 256 * 4])); // as the page does before each save
        }
        catch (RefusedException)
        {
            // The page goes on without a picture then.
        }

        Assert.Equal(["war3map.w3e"], made.Map.Save().Written);
    }

    [Fact]
    public void The_minimap_of_the_last_save_is_there_again_after_undo_and_redo()
    {
        using var made = new MadeMap(TestGame.Export) { GameFiles = new NoGameFiles() };
        made.Put(Grids.Flat(33, 33));
        made.Terrain.Do(edit => Minimap.Set(edit, Picture(10)));
        made.Terrain.Strokes.Go(new StrokeArgs(1, GroundTool.Raise, [new MapPoint(512, 512)], new Brush(BrushShape.Square, 1, 1)));
        made.Terrain.KeepMinimap(Picture(200)); // as the page does before a save
        made.Map.Save();
        var saved = made.Terrain.State.Minimap!.Picture;

        Assert.True(made.Map.Undo() && made.Map.Undo());
        Assert.True(made.Map.Redo() && made.Map.Redo());

        Assert.Equal((false, false), (made.Map.State().Dirty, made.Terrain.MinimapIsOld()));
        Assert.Equal(saved, made.Terrain.State.Minimap.Picture);

        static SetMinimapArgs Picture(byte gray) => new([.. Enumerable.Repeat(gray, ToolRules.MinimapSize * ToolRules.MinimapSize * 4)]);
    }

    // The page may not have all of the map's textures and models by then.
    [Fact]
    public void A_minimap_that_a_save_went_without_is_old_until_a_save_has_one()
    {
        using var made = new MadeMap(TestGame.Export) { GameFiles = new NoGameFiles() };
        made.Put(Grids.Flat(33, 33));
        var picture = new SetMinimapArgs(new byte[ToolRules.MinimapSize * ToolRules.MinimapSize * 4]);
        made.Terrain.Do(edit => Minimap.Set(edit, picture));
        made.Map.Save();
        Assert.False(made.Terrain.MinimapIsOld());

        made.Terrain.Strokes.Go(new StrokeArgs(1, GroundTool.Raise, [new MapPoint(512, 512)], new Brush(BrushShape.Square, 1, 1)));
        Assert.DoesNotContain("war3mapMap.blp", made.Map.Save().Written);
        Assert.True(made.Terrain.MinimapIsOld());
        made.Map.Save();
        Assert.True(made.Terrain.MinimapIsOld());

        Array.Fill(picture.Pixels, (byte)200);
        made.Terrain.KeepMinimap(picture);
        Assert.False(made.Map.State().Dirty); // nothing is edited
        Assert.Contains("war3mapMap.blp", made.Map.Save().Written);
        Assert.False(made.Terrain.MinimapIsOld());
    }

    [Fact]
    public void A_map_that_was_saved_as_another_one_without_a_minimap_still_lacks_it()
    {
        using var made = new MadeMap(TestGame.Export) { GameFiles = new NoGameFiles() };
        made.Put(Grids.Flat(33, 33));
        made.Terrain.Strokes.Go(new StrokeArgs(1, GroundTool.Raise, [new MapPoint(512, 512)], new Brush(BrushShape.Square, 1, 1)));
        using var other = new MadeMap(TestGame.Export) { GameFiles = new NoGameFiles() };
        other.Put(Grids.Flat(33, 33));

        made.Map.Copy(); // writes what a save would, as SaveAs does
        Assert.False(other.Terrain.MinimapIsOld());
        other.Map.TakeOver(made.Map);

        Assert.True(other.Terrain.MinimapIsOld());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Marks_made_to_play_the_map_go_once_the_map_is_as_on_disk_again(bool undo)
    {
        using var made = new MadeMap(TestGame.Export) { GameFiles = new NoGameFiles() };
        made.Put(Grids.Flat(33, 33));
        made.Put(new UnitData { TypeId = "sloc".FromRawcode(), Position = new Vector3(512, 1024, 0), Scale = Vector3.One });
        Move(1024);
        made.Terrain.Do(edit => Minimap.Set(edit, new SetMinimapArgs(new byte[ToolRules.MinimapSize * ToolRules.MinimapSize * 4])));
        made.Map.Save();

        Move(3072);
        made.Map.Copy(); // as Play does
        if (undo)
        {
            made.Map.Undo();
        }
        else
        {
            Move(1024);
        }

        Assert.Equal((false, 0), (made.Map.State().Dirty, made.Map.Save().Written.Count));

        void Move(float x) => made.Terrain.Do(edit => ThingEdits.Move(edit, new MoveArgs([new ThingSpot(1, x, 1024)])));
    }

    [Fact]
    public void A_neutral_building_has_a_mark_on_the_minimap_once_its_type_says_so()
    {
        using var made = new MadeMap(GrownGame.Data) { GameFiles = new GrownGame() };
        made.Put(Grids.Flat(33, 33));
        var type = made.Objects.Create(ObjectKind.Unit, "hfoo");
        made.Terrain.Do(edit => ThingEdits.Place(
            edit, new PlaceArgs(ThingKind.Unit, type, PlayerRules.NeutralPassive, [new PlaceSpot(1024, 1024)], true)));
        made.Terrain.KeepMinimap(new SetMinimapArgs(new byte[ToolRules.MinimapSize * ToolRules.MinimapSize * 4]));
        made.Map.Save();

        made.Objects.Set(ObjectKind.Unit, type, [new NewValue("unbm", 0, "1")]);
        made.Map.Save();

        using var reader = new BinaryReader(File.OpenRead(Path.Combine(made.Folder, "war3map.mmp")));
        Assert.Equal(Minimap.MarksOf(made.Terrain.State).Count(), reader.ReadMapPreviewIcons().Icons.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_unit_that_swims_is_drawn_anew_when_the_pathing_under_it_changes(bool boundary)
    {
        using var made = new MadeMap(GrownGame.Data) { GameFiles = new GrownGame() };
        var ground = Grids.Flat(33, 33);
        ground.TerrainTiles.ForEach(corner => (corner.IsWater, corner.Height) = (true, -1.5f)); // deep water
        made.Put(ground);
        made.Put(new MapPathingMap(MapPathingMapFormatVersion.v0)
        {
            Width = 128, Height = 128, Cells = [.. Enumerable.Repeat(PathingType.Walk | PathingType.Build, 128 * 128)],
        });
        var (naga, rock) = (made.Objects.Create(ObjectKind.Unit, "hfoo"), made.Objects.Create(ObjectKind.Doodad, "ZPlp"));
        made.Objects.Set(ObjectKind.Unit, naga, [new NewValue("umvt", 0, "amph")]);
        made.Objects.Set(ObjectKind.Doodad, rock, [new NewValue("dptx", 0, @"PathTextures\8x8.tga")]);
        made.Terrain.Do(edit => ThingEdits.Place(edit, new PlaceArgs(ThingKind.Unit, naga, 0, [new PlaceSpot(2048, 2048, Variation: 0)])));
        var page = new DrawnMap(made.Terrain, GraphicsMode.Sd);

        if (boundary)
        {
            made.Terrain.Strokes.Go(new StrokeArgs(1, GroundTool.Boundary, [new MapPoint(2048, 2048)], new Brush(BrushShape.Square, 3, 1)));
        }
        else
        {
            made.Terrain.Do(edit => ThingEdits.Place(
                edit, new PlaceArgs(ThingKind.Doodad, rock, 0, [new PlaceSpot(2048, 2048, Variation: 0)], true)));
        }

        page.Follow();
        page.AssertWhole();
    }

    [Theory]
    [InlineData(16)] // 8 tiles from the tree
    [InlineData(12)] // 12 tiles
    public void A_long_shadow_stays_whole_when_the_ground_under_it_is_edited(int column)
    {
        // A TGA of 64 by 64 pixels of 32 bits, from the top: all in shadow, the red one, the tree's place, at 56, 56.
        byte[] picture =
        [
            0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 64, 0, 64, 0, 32, 40,
            .. Enumerable.Range(0, 64 * 64).SelectMany(at => new byte[] { 0, 0, (byte)(at == (56 * 64) + 56 ? 255 : 0), 255 }),
        ];
        using var made = new MadeMap(GrownGame.Data) { GameFiles = new GrownGame((@"ReplaceableTextures\Shadows\Long.blp", picture)) };
        made.Put(Grids.Flat(33, 33));
        made.Objects.Set(ObjectKind.Destructable, "LTlt", [new NewValue("bshd", 0, "Long")]);
        made.Terrain.Do(edit => ThingEdits.Place(
            edit, new PlaceArgs(ThingKind.Destructable, "LTlt", 0, [new PlaceSpot(24 * 128, 8 * 128, Variation: 0)])));
        var page = new DrawnMap(made.Terrain, GraphicsMode.Sd);

        made.Terrain.Do(edit => edit.Corner((8 * 33) + column).Texture = 1);

        page.Follow();
        page.AssertWhole();
    }

    [InstallFact]
    public void A_mine_that_was_placed_adds_its_mark_to_those_of_a_map_without_a_units_file()
    {
        using var made = new MadeMap();
        made.Put(Grids.Flat(33, 33));
        made.Put("war3mapMap.blp", [1]);
        made.Put("war3map.mmp", [0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0, 100, 0, 0, 0, 60, 0, 0, 0, 255, 255, 255, 255]);

        made.Terrain.Do(edit => ThingEdits.Place(edit, new PlaceArgs(ThingKind.Unit, ThingRules.GoldMine, 15, [new PlaceSpot(1024, 1024)], true)));
        made.Map.Save();

        using var reader = new BinaryReader(File.OpenRead(Path.Combine(made.Folder, "war3map.mmp")));
        Assert.Equal([(100, 60), (64, 192)], reader.ReadMapPreviewIcons().Icons.Select(mark => (mark.X, mark.Y)));
    }

    [Fact]
    public void The_pathing_under_a_bridge_follows_its_type_and_undo_takes_both_back()
    {
        using var made = new MadeMap(GrownGame.Data) { GameFiles = new GrownGame() };
        made.Put(Grids.Flat(33, 33));
        made.Put(new MapPathingMap(MapPathingMapFormatVersion.v0)
        {
            Width = 128, Height = 128, Cells = [.. Enumerable.Repeat(PathingType.Water, 128 * 128)],
        });
        var bridge = made.Objects.Create(ObjectKind.Destructable, "LTlt");
        made.Objects.Set(ObjectKind.Destructable, bridge, [new NewValue("bptx", 0, @"PathTextures\8x8.tga")]);
        made.Terrain.Do(edit => ThingEdits.Place(edit, new PlaceArgs(ThingKind.Destructable, bridge, 0, [new PlaceSpot(2048, 2048, Variation: 0)])));
        Assert.Equal(0, Open());

        made.Objects.Set(ObjectKind.Destructable, bridge, [new NewValue("bwal", 0, "1")]);
        Assert.Equal(64, Open());
        made.Map.Save();
        made.Objects.Delete(ObjectKind.Destructable, bridge);
        Assert.Equal(0, Open());
        Assert.Contains(MapPathingMap.FileName, made.Map.Save().Written);
        Assert.True(made.Map.Undo());
        Assert.Equal(64, Open());
        Assert.True(made.Map.Redo());
        Assert.Equal(0, Open());

        int Open() => made.Terrain.State.Ground!.Cells!.Count(cell => cell == 0);
    }

    [Fact]
    public void A_thing_after_the_highest_creation_number_gets_the_lowest_that_the_map_did_not_have()
    {
        using var map = With(TestGame.Export);
        var trees = Placed(map);
        trees.Doodads.AddRange(new[] { 0, 2, int.MaxValue }.Select(number => new DoodadData
        {
            TypeId = "LTlt".FromRawcode(), SkinId = "LTlt".FromRawcode(), Scale = Vector3.One,
            CreationNumber = number,
        }));
        map.Put(trees);
        var first = map.Terrain.State.Things.All.Keys.First();

        var placed = map.Terrain.Do(edit =>
        {
            ThingEdits.Remove(edit, new ThingsArgs([first]));
            return ThingEdits.Place(edit, new PlaceArgs(ThingKind.Destructable, "LTlt", 0, [new PlaceSpot(0, 0), new PlaceSpot(128, 0)], true));
        });

        Assert.Equal([1, 3], placed.Select(number => ((DoodadData)map.Terrain.State.Need(number)).CreationNumber));
    }

    // With a hero level of 0 it is an item.
    private static UnitData Unit(string type, int owner, int hero = 1) => new()
    {
        TypeId = type.FromRawcode(),
        SkinId = type.FromRawcode(),
        Scale = Vector3.One,
        OwnerId = owner,
        HeroLevel = hero,
        CustomPlayerColorId = -1,
        RandomData = new RandomUnitAny { Level = 1 },
    };

    // A small map with nothing on it but these, last saved with World Editor 1.28.
    private static MadeMap Old(GameData game, params UnitData[] units)
    {
        var map = With(game, units);
        using var reader = new BinaryReader(new MemoryStream(File.ReadAllBytes(Path.Combine(map.Folder, "war3map.w3i"))));
        var info = reader.ReadMapInfo();
        info.EditorVersion = (EditorVersion)6059;
        map.Put(info);
        return map;
    }

    // A small map with nothing on it but these.
    private static MadeMap With(GameData game, params UnitData[] units)
    {
        var map = new MadeMap(game, "small-terrain") { GameFiles = new NoGameFiles() };
        map.Put(units);
        map.Put(Array.Empty<DoodadData>());
        return map;
    }

    // The small map with a second doodad, all marked as the script's: every other one drops an item of its own, the rest what a
    // table has.
    private static MadeMap WithDropsOnAll(out IReadOnlyList<DoodadData> doodads)
    {
        var made = new MadeMap(TestGame.Export, "small-terrain") { GameFiles = new NoGameFiles() };
        var file = Placed(made);
        file.Doodads.Add(Copies.Of(file.Doodads[1]));
        foreach (var (at, each) in file.Doodads.Index())
        {
            var own = at % 2 == 0;
            each.State = DoodadState.WithZ;
            each.MapItemTableId = own ? -1 : 0;
            each.ItemTableSets.AddRange(own ? Chances.SetsOf([new DropSet([new Chance("ratf", 100)])]) : []);
        }

        made.Put(file);
        doodads = file.Doodads;
        return made;
    }

    private static MapDoodads Placed(MadeMap map)
    {
        using var reader = new BinaryReader(File.OpenRead(Path.Combine(map.Folder, MapDoodads.FileName)));
        return reader.ReadMapDoodads();
    }
}
