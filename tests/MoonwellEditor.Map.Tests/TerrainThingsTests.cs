using War3Net.Build.Extensions;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Map.Tests;

/// <summary>Many placed things changed at once, their properties, and the clipboard.</summary>
public sealed class TerrainThingsTests(ITestOutputHelper output)
{
    [Fact]
    public void Things_are_moved_turned_and_removed_together_each_as_one_undo_step()
    {
        if (EditedMap.Open(InstallMaps.LostTemple, output) is not var (folder, _, session, editor))
        {
            return;
        }

        using (folder)
        {
            var (x, y) = EditedMap.OpenGround(editor);
            var count = editor.Things("sd").Count;

            var numbers = editor.Place(PlaceKind.Unit, "hfoo", 1, [new PlaceSpot(x, y, 0), new PlaceSpot(x + 128, y, 90)]);

            Assert.Equal([count + 1, count + 2], numbers);
            editor.Move([new ThingSpot(numbers[0], x + 10, y + 20), new ThingSpot(numbers[1], x + 138, y + 20)]);
            Assert.Equal((x + 10, y + 20), Place(editor, numbers[0]));
            editor.Arrange(numbers, Arrangement.Left);
            Assert.Equal((x + 74, y - 44), Place(editor, numbers[0]));
            Assert.Equal((x + 74, y + 84), Place(editor, numbers[1]));
            Assert.Equal([90f, 180f], numbers.Select(number => MathF.Round(editor.Details(number).Facing)));
            editor.Arrange(numbers, Arrangement.MirrorY);
            Assert.Equal((x + 74, y + 84), Place(editor, numbers[0]));
            Assert.Equal([270f, 180f], numbers.Select(number => MathF.Round(editor.Details(number).Facing)));
            editor.Own(numbers, 2);
            editor.Remove(numbers);
            Assert.Equal(count, editor.Things("sd").Count);

            Assert.True(session.Undo());
            Assert.Equal([2, 2], numbers.Select(number => editor.Details(number).Owner));
            for (var step = 0; step < 5; step++)
            {
                Assert.True(session.Undo());
            }

            Assert.Equal(count, editor.Things("sd").Count);
            Assert.False(session.Dirty);
        }
    }

    [Fact]
    public void Doodads_follow_the_ground_unless_their_height_is_fixed()
    {
        if (EditedMap.Open(InstallMaps.LostTemple, output) is not var (folder, _, session, editor))
        {
            return;
        }

        using (folder)
        {
            var (x, y) = EditedMap.OpenGround(editor);
            var tree = editor.Doodads!.Doodads.Select(doodad => doodad.TypeId.ToRawcode()).First(id => id.EndsWith("tw", StringComparison.Ordinal));
            var numbers = editor.Place(PlaceKind.Destructable, tree, 0, [new PlaceSpot(x, y), new PlaceSpot(x, y)]);
            var z = editor.Details(numbers[0]).Z;
            editor.Lift([numbers[1]], 50);
            Assert.Equal((z + 50, true), (editor.Details(numbers[1]).Z, editor.Details(numbers[1]).FixedHeight));

            editor.Stroke(GroundTool.Raise, [(x, y)], new Brush(BrushShape.Square, 3, 128), null, "sd", first: true);
            var rises = editor.EndStroke();

            Assert.Contains(rises, rise => rise.Number == numbers[0] && rise.By > 60);
            Assert.DoesNotContain(rises, rise => rise.Number == numbers[1]);
            Assert.True(editor.Details(numbers[0]).Z > z + 60);
            Assert.Equal(z + 50, editor.Details(numbers[1]).Z);
            Assert.True(session.Undo());
            Assert.Equal(z, editor.Details(numbers[0]).Z);
            Assert.True(session.Redo());
            editor.Settle([numbers[1]]);
            Assert.False(editor.Details(numbers[1]).FixedHeight);
            Assert.Equal(editor.Details(numbers[0]).Z, editor.Details(numbers[1]).Z);
        }
    }

    [Fact]
    public void A_units_properties_reach_its_file_and_undo_puts_the_old_ones_back()
    {
        if (EditedMap.Open(InstallMaps.LostTemple, output) is not var (folder, store, session, editor))
        {
            return;
        }

        using (folder)
        {
            var edited = new EditedMap(folder, store, session, editor);
            var (x, y) = EditedMap.OpenGround(editor);
            var number = editor.Place(PlaceKind.Unit, "Hpal", x, y, 0);
            var before = editor.Details(number);
            Assert.Equal((-1, -1, 1, -1f), (before.Health, before.Mana, before.Level, before.Acquisition));

            editor.Edit([number], new ThingEdit(
                Facing: 45, Health: 50, Mana: 10, Level: 5, Strength: 30, Color: 3, Acquisition: -2,
                Items: [new HeldItem(1, "ratf")], Abilities: [new HeldAbility("AHhb", false, 2)],
                Drops: [new DropSet([new Chance("ratf", 100)])]));

            session.Save();
            var saved = edited.Saved("war3mapUnits.doo", reader => reader.ReadMapUnits()).Units.Single(unit => unit.TypeId.ToRawcode() == "Hpal");
            Assert.Equal((50, 10, 5, 30, 3, -2f), (saved.HP, saved.MP, saved.HeroLevel, saved.HeroStrength, saved.CustomPlayerColorId, saved.TargetAcquisition));
            Assert.Equal((1, "ratf"), (saved.InventoryData[0].Slot, saved.InventoryData[0].ItemId.ToRawcode()));
            Assert.Equal(("AHhb", 2), (saved.AbilityData[0].AbilityId.ToRawcode(), saved.AbilityData[0].HeroAbilityLevel));
            Assert.Equal("ratf", saved.ItemTableSets[0].Items[0].ItemId.ToRawcode());
            Assert.Equal(MathF.PI / 4, saved.Rotation, 4);
            Assert.True(session.Undo());
            var after = editor.Details(number);
            Assert.Equal((before.Health, before.Mana, before.Level, before.Facing), (after.Health, after.Mana, after.Level, after.Facing));
            Assert.Empty(after.Items);
            Assert.Empty(after.Drops);
        }
    }

    [Fact]
    public void A_destructable_with_drops_is_the_scripts_to_make()
    {
        if (EditedMap.Open(InstallMaps.LostTemple, output) is not var (folder, store, session, editor))
        {
            return;
        }

        using (folder)
        {
            var edited = new EditedMap(folder, store, session, editor);
            var (x, y) = EditedMap.OpenGround(editor);
            var number = editor.Place(PlaceKind.Destructable, "LTlt", x, y, 0);
            DoodadData Saved() => edited.Saved("war3map.doo", reader => reader.ReadMapDoodads()).Doodads[number - 1];

            editor.Edit([number], new ThingEdit(Drops: [new DropSet([new Chance("ratf", 100)])]));
            session.Save();

            Assert.Equal((DoodadState)0, Saved().State);
            Assert.Contains("DestructableWithSkin('LTlt'", Script(store).Replace(" ", "", StringComparison.Ordinal), StringComparison.Ordinal);
            editor.Edit([number], new ThingEdit(Drops: []));
            session.Save();
            Assert.Equal(DoodadState.Normal, Saved().State);
            Assert.DoesNotContain("DestructableWithSkin('LTlt'", Script(store).Replace(" ", "", StringComparison.Ordinal), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void A_random_item_and_the_tilesets_sounds_reach_the_script()
    {
        if (EditedMap.Open(InstallMaps.LostTemple, output) is not var (folder, store, session, editor))
        {
            return;
        }

        using (folder)
        {
            var (x, y) = EditedMap.OpenGround(editor);
            editor.Place(PlaceKind.Item, "iDNR", x, y, 0);
            editor.SetTileset(editor.Converted("A"));

            session.Save();

            var script = Script(store).Replace(" ", "", StringComparison.Ordinal);
            Assert.Matches(@"setitemID=ChooseRandomItem(Ex)?\([\w,]+\)\r?\n", script);
            Assert.Contains("SetAmbientDaySound(\"AshenvaleDay\")", script, StringComparison.Ordinal);
            Assert.Contains("SetAmbientNightSound(\"AshenvaleNight\")", script, StringComparison.Ordinal);
            Assert.Contains("DNCAshenvaleTerrain.mdl", script, StringComparison.Ordinal);
            Assert.DoesNotContain("DNCLordaeron", script, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void A_region_and_the_camera_bounds_reach_the_script()
    {
        if (EditedMap.Open(InstallMaps.LostTemple, output) is not var (folder, store, session, editor))
        {
            return;
        }

        using (folder)
        {
            Assert.Contains(editor.Weathers(), weather => weather.Id == "RAhr");
            Assert.DoesNotContain(editor.Weathers(), weather => weather.Id == "RAls");
            Assert.Throws<ArgumentException>(() => editor.SetRegion(0, 0, 0, 512, 256, "Spawn", new RegionLook(Weather: "RAls")));
            editor.SetRegion(0, 0, 0, 512, 256, "Spawn", new RegionLook(Weather: "RAhr"));
            var bounds = editor.Bounds!;
            editor.SetBounds(new BoundsEdit(0, 0, 0, 0, bounds.Left + 4, bounds.Bottom, bounds.Right, bounds.Top));

            var report = session.Save();

            Assert.Contains("war3map.w3i", report.Written);
            var script = Script(store);
            output.WriteLine(string.Join('\n', script.Split('\n').Where(line => line.Contains("gg_rct_Spawn", StringComparison.Ordinal) || line.Contains("SetCameraBounds", StringComparison.Ordinal))));
            Assert.Contains("set gg_rct_Spawn = Rect", script, StringComparison.Ordinal);
            Assert.Contains("AddWeatherEffect", script, StringComparison.Ordinal);
            var left = (bounds.Playable.Left + 512).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            Assert.Contains($"SetCameraBounds( {left} + GetCameraMargin", script, StringComparison.Ordinal);
        }
    }

    private static string Script(MoonwellEditor.Files.IMapStore store) =>
        System.Text.Encoding.UTF8.GetString(MoonwellEditor.Files.MapStore.Open(store.Path).Read("war3map.j")!);

    [Fact]
    public void Random_things_and_start_locations_are_placed()
    {
        if (EditedMap.Open(InstallMaps.LostTemple, output) is not var (folder, store, session, editor))
        {
            return;
        }

        using (folder)
        {
            var edited = new EditedMap(folder, store, session, editor);
            var (x, y) = EditedMap.OpenGround(editor);
            var starts = editor.Things("sd").Count(thing => thing.Kind == ThingKind.StartLocation);
            var unit = editor.Place(PlaceKind.Unit, "uDNR", x, y, 24);
            editor.Edit([unit], new ThingEdit(Random: new RandomPick("Any", 3, 8, 0, 0, [])));
            var item = editor.Place(PlaceKind.Item, "iDNR", x + 64, y, 0);
            Assert.Equal((ThingKind.Item, "Random Item"), (editor.Details(item).Kind, editor.Details(item).Name));

            var start = editor.Place(PlaceKind.StartLocation, "", x, y + 256, 1);

            Assert.Equal(starts, editor.Things("sd").Count(thing => thing.Kind == ThingKind.StartLocation));
            Assert.Equal((x, y + 256), Place(editor, start));
            Assert.Equal(3, editor.Details(unit).Random!.Level);
            session.Save();
            var info = edited.Saved("war3map.w3i", reader => reader.ReadMapInfo());
            Assert.Equal((x, y + 256), (info.Players.Single(player => player.Id == 1).StartPosition.X, info.Players.Single(player => player.Id == 1).StartPosition.Y));
            var saved = edited.Saved("war3mapUnits.doo", reader => reader.ReadMapUnits()).Units;
            Assert.Equal(3, Assert.IsType<RandomUnitAny>(saved.Single(each => each.TypeId.ToRawcode() == "uDNR").RandomData).Level);
            Assert.Throws<ArgumentException>(() => editor.Place(PlaceKind.Unit, "zzzz", x, y, 0));
        }
    }

    [Fact]
    public void Types_are_replaced_and_swapped()
    {
        if (EditedMap.Open(InstallMaps.LostTemple, output) is not var (folder, _, session, editor))
        {
            return;
        }

        using (folder)
        {
            var (x, y) = EditedMap.OpenGround(editor);
            var numbers = new[] { "hfoo", "hrif", "hfoo" }.Select((id, at) => editor.Place(PlaceKind.Unit, id, x + (at * 64), y, 0)).ToList();

            editor.Redrawn("sd");
            Assert.Equal(3, editor.ReplaceThings(PlaceKind.Unit, "hfoo", "hrif", swap: true, vary: false));
            Assert.True(editor.Redrawn("sd").Things);

            Assert.Equal(["hrif", "hfoo", "hrif"], numbers.Select(number => editor.Details(number).TypeId));
            Assert.Equal(1, editor.ReplaceThings(PlaceKind.Unit, "hrif", "hkni", swap: false, vary: false, [numbers[0]]));
            Assert.Equal(["hkni", "hfoo", "hrif"], numbers.Select(number => editor.Details(number).TypeId));
            Assert.Equal("hkni", editor.Details(numbers[0]).Skin);
            Assert.True(session.Undo());
            Assert.True(session.Undo());
            Assert.Equal(["hfoo", "hrif", "hfoo"], numbers.Select(number => editor.Details(number).TypeId));
        }
    }

    [Fact]
    public void A_piece_of_terrain_is_copied_turned_and_pasted_with_its_things_as_one_undo_step()
    {
        if (EditedMap.Open(InstallMaps.LostTemple, output) is not var (folder, _, session, editor))
        {
            return;
        }

        using (folder)
        {
            var terrain = editor.Terrain;
            var (x, y) = EditedMap.OpenGround(editor);
            var (column, row) = ((int)((x - terrain.Left) / 128), (int)((y - terrain.Bottom) / 128));
            var number = editor.Place(PlaceKind.Unit, "hfoo", x + 128, y, 0);
            terrain.At(column + 1, row).Height = 1;
            var count = editor.Things("sd").Count;
            var heights = terrain.TerrainTiles.Select(corner => corner.Height).ToList();
            var cells = editor.Cells.ToArray();

            var clip = editor.Copy([number], new CornerArea(column - 1, row - 1, column + 1, row + 1)).Arranged(Arrangement.Left);
            Assert.Equal((3, 3, 1), (editor.Shown(clip, "sd").Columns, editor.Shown(clip, "sd").Rows, editor.Shown(clip, "sd").Things.Count));
            editor.Redrawn("sd");
            var pasted = editor.Paste(clip, x + (10 * 128) + 5, y + 7, new PasteParts());
            var redrawn = editor.Redrawn("sd");
            Assert.True(redrawn.Things);
            Assert.True(redrawn.Ground.Columns > 0);

            Assert.Equal([count + 1], pasted);
            Assert.Equal((x + (10 * 128), y + 128), Place(editor, pasted[0])); // east of the middle turned to north of it
            Assert.Equal(1, terrain.At(column + 10, row + 1).Height);
            Assert.True(session.Undo());
            Assert.Equal(count, editor.Things("sd").Count);
            Assert.Equal(heights, terrain.TerrainTiles.Select(corner => corner.Height));
            Assert.Equal(cells, editor.Cells);
            Assert.True(session.Redo());
            Assert.Equal(1, terrain.At(column + 10, row + 1).Height);
            Assert.Equal(count + 1, editor.Things("sd").Count);
        }
    }

    [Fact]
    public void A_doodad_with_a_pathing_picture_keeps_to_the_grid_and_its_type_says_so()
    {
        if (EditedMap.Open(InstallMaps.LostTemple, output) is not var (folder, _, _, editor))
        {
            return;
        }

        using (folder)
        {
            var (x, y) = EditedMap.OpenGround(editor);
            var farm = editor.TypeOf(PlaceKind.Unit, "hhou", 0, "sd");
            Assert.Equal((4, 4), (farm.CellsX, farm.CellsY));
            Assert.Single(farm.Samples);

            var number = editor.Place(PlaceKind.Unit, "hhou", x + 20, y - 25, 0);

            Assert.Equal((x, y), Place(editor, number));
            var footman = editor.TypeOf(PlaceKind.Unit, "hfoo", 0, "sd");
            Assert.Equal((0, "Footman"), (footman.CellsX, footman.Name));
            var tree = editor.TypeOf(PlaceKind.Destructable, "LTlt", 0, "sd");
            Assert.True(tree.Samples.Count > 1);
            Assert.True(tree.MinScale > 0 && tree.MaxScale >= tree.MinScale);
            Assert.Equal(tree.Samples.Count, tree.Samples.Select(sample => sample.Model).Distinct().Count());
        }
    }

    private static (float X, float Y) Place(TerrainEditor editor, int number)
    {
        var details = editor.Details(number);
        return (MathF.Round(details.X, 2), MathF.Round(details.Y, 2));
    }
}
