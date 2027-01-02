using System.Numerics;
using MoonwellEditor.Bridge;
using MoonwellEditor.Light;
using MoonwellEditor.MapScript;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.Terrain.Tests;

public sealed class PlacedThingsTests
{
    private static readonly PasteParts OnlyThings = new(false, false, false, false, true);
    private static readonly PasteParts AllParts = new(true, true, true, true, true);

    [Theory]
    [InlineData(45f)]
    [InlineData(225f)]
    public void A_doodad_blocks_the_ground_that_it_is_drawn_on(float facing)
    {
        using var made = SmallGame.Map();
        SetTexture(made, "8x2");

        var wall = Place(made, ThingKind.Doodad, "ZPlp", 3000, 3000, facing);

        Assert.Equal(Covered(made, wall), Blocked(made));
    }

    [Theory]
    [InlineData("none", 2075, 2010)] // it stood anywhere
    [InlineData(@"PathTextures\2x2Default.tga", 2080, 2016)]
    public void A_doodad_whose_type_gets_another_pathing_texture_blocks_the_ground_that_it_is_drawn_on(string before, float x, float y)
    {
        using var made = SmallGame.Map();
        made.Objects.Set(ObjectKind.Doodad, "ZPlp", [new NewValue("dptx", 0, before)]);
        var wall = Place(made, ThingKind.Doodad, "ZPlp", 2075, 2010);
        Assert.Equal((x, y), PlaceOf(made, wall));

        SetTexture(made, "4x4");

        Assert.Equal(Covered(made, wall), Blocked(made));
        Assert.Equal(PlaceOf(made, wall), (made.Terrain.State.Need(wall).Position.X, made.Terrain.State.Need(wall).Position.Y));

        made.Map.Undo();
        Assert.Equal((x, y), PlaceOf(made, wall)); // both in one edit
    }

    // An imported texture can be larger than any of the game's, whose largest is 32 cells across.
    [Theory]
    [InlineData(3100, 0)]
    [InlineData(3600, 0)]
    [InlineData(4096, 1)] // right beside it
    public void Nothing_is_placed_in_what_has_a_very_large_pathing_texture(float x, int placed)
    {
        using var made = SmallGame.Map();
        SetTexture(made, "64x64");
        Place(made, ThingKind.Doodad, "ZPlp", 2048, 2048);

        Assert.Equal(placed, made.Terrain.Do(edit => ThingEdits.Place(
            edit, new PlaceArgs(ThingKind.Doodad, "ZPlp", 0, [new PlaceSpot(x, 2048, 270, Variation: 0)]))).Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_tree_and_a_very_large_doodad_keep_apart_whichever_is_there_first(bool tree)
    {
        using var made = SmallGame.Map();
        SetTexture(made, "128x128");
        made.Objects.Set(ObjectKind.Destructable, "LTlt", [new NewValue("bptx", 0, @"PathTextures\4x4Default.tga")]);
        (ThingKind Kind, string Type, float X)[] both = [(ThingKind.Doodad, "ZPlp", 4096), (ThingKind.Destructable, "LTlt", 5600)];
        var (first, second) = tree ? (both[1], both[0]) : (both[0], both[1]);
        Place(made, first.Kind, first.Type, first.X, 4096);

        Assert.Empty(made.Terrain.Do(edit => ThingEdits.Place(
            edit, new PlaceArgs(second.Kind, second.Type, 0, [new PlaceSpot(second.X, 4096, 270, Variation: 0)]))));
    }

    [Theory]
    [InlineData("none", -1)] // its things turn all the same
    [InlineData(@"PathTextures\4x4Default.tga", 0)]
    public void A_type_with_a_facing_of_its_own_says_so_only_where_that_counts(string texture, float expected)
    {
        using var made = SmallGame.Map();
        made.Objects.Set(ObjectKind.Destructable, "LTlt", [new NewValue("bptx", 0, texture), new NewValue("bfxr", 0, "0")]);

        Assert.Equal(expected, made.Terrain.PlaceType(new PlaceTypeArgs(GraphicsMode.Sd, ThingKind.Destructable, "LTlt", 0)).FixedFacing);
    }

    [Fact]
    public void A_placed_type_that_is_reset_makes_the_minimap_old()
    {
        using var made = SmallGame.Map();
        Place(made, ThingKind.Destructable, "LTlt", 2048, 2048);
        made.Objects.Set(ObjectKind.Destructable, "LTlt", [new NewValue("bfil", 0, @"Doodads\Other.mdl")]);
        made.Terrain.KeepMinimap(new SetMinimapArgs(new byte[ToolRules.MinimapSize * ToolRules.MinimapSize * 4]));
        made.Map.Save();
        Assert.False(made.Terrain.MinimapIsOld());

        made.Objects.Reset(ObjectKind.Destructable, "LTlt");

        Assert.True(made.Terrain.MinimapIsOld());
    }

    [Theory]
    [InlineData(45f)]
    [InlineData(225f)]
    public void A_doodad_goes_as_far_as_it_is_dragged(float facing)
    {
        using var made = SmallGame.Map();
        SetTexture(made, "8x6");
        var granary = Place(made, ThingKind.Doodad, "ZPlp", 3000, 3000, facing);
        var (x, y) = PlaceOf(made, granary);

        made.Terrain.Do(edit => ThingEdits.Move(edit, new MoveArgs([new ThingSpot(granary, x + 64, y)])));

        Assert.Equal((x + 64, y), PlaceOf(made, granary));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(44, 0)]
    [InlineData(45, 1)]
    [InlineData(225, 3)]
    [InlineData(315, 0)]
    [InlineData(-45, 0)]
    [InlineData(-46, 3)]
    public void Halfway_between_two_quarters_the_next_one_counts(float degrees, int quarters) =>
        Assert.Equal(quarters, PictureLie.QuartersOf(degrees * ThingEdits.Degree));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_doodad_that_is_turned_blocks_the_ground_that_it_is_drawn_on(bool typed)
    {
        using var made = SmallGame.Map();
        SetTexture(made, "8x6");
        var granary = Place(made, ThingKind.Doodad, "ZPlp", 3000, 3000);
        Assert.Equal(Covered(made, granary), Blocked(made));

        made.Terrain.Do(edit =>
        {
            if (typed)
            {
                Properties.Set(edit, new SetPropertiesArgs([granary], new ThingValues(Facing: 0)));
            }
            else
            {
                ThingEdits.Turn(edit, new TurnArgs([granary], 90, Together: false));
            }
        });

        Assert.Equal(Covered(made, granary), Blocked(made));
    }

    [Theory]
    [InlineData(100, 4)]
    [InlineData(0, 8)]
    public void A_bridge_without_life_lies_in_the_pathing_with_the_texture_of_a_broken_one(byte life, int cells)
    {
        using var made = SmallGame.Map();
        made.Objects.Set(ObjectKind.Destructable, "LTlt", [
            new NewValue("bwal", 0, "1"),
            new NewValue("bptx", 0, @"PathTextures\4x4Default.tga"),
            new NewValue("bptd", 0, @"PathTextures\8x8Default.tga")]);
        var bridge = Tree(1024, 1024);
        bridge.Life = life;

        Assert.Equal(cells, new PlacedStamps(made.Terrain.State.LooksIn(GraphicsMode.Sd)).Of(bridge)!.Picture.Width);
    }

    [Theory]
    [InlineData(ThingKind.Destructable, "LTlt", 2048, 2240)] // two trees
    [InlineData(ThingKind.Doodad, "ZPlp", 2048)] // a doodad of 8 by 6 cells
    public void Four_quarter_turns_bring_things_back(ThingKind kind, string type, params int[] places)
    {
        using var made = SmallGame.Map();
        SetTexture(made, "8x6");
        var numbers = places.Select(x => Place(made, kind, type, x, 2048)).ToList();
        var before = numbers.Select(number => PlaceOf(made, number)).ToList();

        for (var turn = 0; turn < 4; turn++)
        {
            made.Terrain.Do(edit => ThingEdits.Arrange(edit, new ArrangeArgs(numbers, Arrangement.Left)));
        }

        Assert.Equal(before, numbers.Select(number => PlaceOf(made, number)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_turn_there_and_back_with_the_ring_leaves_things_where_they_were(bool together)
    {
        using var made = SmallGame.Map();
        SetTexture(made, "8x6");
        int[] numbers = [Place(made, ThingKind.Doodad, "ZPlp", 2048, 2048), Place(made, ThingKind.Destructable, "LTlt", 2560, 2048)];
        var before = numbers.Select(number => PlaceOf(made, number)).ToList();

        made.Terrain.Do(edit => ThingEdits.Turn(edit, new TurnArgs(numbers, 90, together)));
        Assert.NotEqual(before, numbers.Select(number => PlaceOf(made, number)));
        made.Terrain.Do(edit => ThingEdits.Turn(edit, new TurnArgs(numbers, -90, together)));

        Assert.Equal(before, numbers.Select(number => PlaceOf(made, number)));
    }

    // A bridge that has a facing of its own, and buildings, whose texture does not turn. 6 by 4 cells are 3 by 2 squares of the grid.
    [Theory]
    [InlineData("12x4", "4x4", Arrangement.Right)]
    [InlineData("10x4", "4x4", Arrangement.Right)]
    [InlineData("4x10", "6x6", Arrangement.Right)]
    [InlineData("8x8", "6x4", Arrangement.Right)]
    [InlineData("10x4", "4x6", Arrangement.Right)]
    [InlineData("12x4", "4x4", Arrangement.Left)]
    [InlineData("10x4", "4x4", Arrangement.Left)]
    [InlineData("4x10", "6x6", Arrangement.Left)]
    [InlineData("8x8", "6x4", Arrangement.Left)]
    [InlineData("10x4", "4x6", Arrangement.Left)]
    public void Turns_undo_each_other_with_things_whose_texture_does_not_turn(string bridge, string building, Arrangement then)
    {
        using var made = SmallGame.Map();
        SetTexture(made, "8x6");
        made.Objects.Set(ObjectKind.Destructable, "LTlt", [new NewValue("bptx", 0, $@"PathTextures\{bridge}Default.tga"), new NewValue("bfxr", 0, "270")]);
        made.Objects.Set(ObjectKind.Unit, "Hpal", [new NewValue("ubdg", 0, "1"), new NewValue("upat", 0, $@"PathTextures\{building}Default.tga")]);
        int[] all =
        [
            Place(made, ThingKind.Destructable, "LTlt", 3072, 3072), Place(made, ThingKind.Unit, "Hpal", 3328, 3072),
            Place(made, ThingKind.Doodad, "ZPlp", 3072, 3500), Place(made, ThingKind.Unit, "hfoo", 3001, 3333),
        ];
        foreach (var numbers in new[] { [all[0]], [all[1]], [all[0], all[1]], [all[1], all[2]], [all[0], all[3]], all })
        {
            var before = numbers.Select(number => PlaceOf(made, number)).ToList();
            var turns = then == Arrangement.Left ? 3 : 1;

            made.Terrain.Do(edit => ThingEdits.Arrange(edit, new ArrangeArgs(numbers, Arrangement.Left, Overlap: true)));
            for (var turn = 0; turn < turns; turn++)
            {
                made.Terrain.Do(edit => ThingEdits.Arrange(edit, new ArrangeArgs(numbers, then, Overlap: true)));
            }

            Assert.Equal(before, numbers.Select(number => PlaceOf(made, number)));
        }
    }

    // The page has the same places in change.test.ts, from 0, 0 instead of 3072, 3072.
    [Fact]
    public void A_bridge_turns_with_a_building_without_its_texture()
    {
        using var made = SmallGame.Map();
        MakeFarm(made);
        made.Objects.Set(ObjectKind.Destructable, "LTlt", [new NewValue("bptx", 0, @"PathTextures\10x4Default.tga"), new NewValue("bfxr", 0, "270")]);
        int[] numbers = [Place(made, ThingKind.Destructable, "LTlt", 3104, 3072), Place(made, ThingKind.Unit, "Hpal", 3328, 3072)];
        Assert.Equal([(3104f, 3072f), (3328f, 3072f)], numbers.Select(number => PlaceOf(made, number)));

        made.Terrain.Do(edit => ThingEdits.Arrange(edit, new ArrangeArgs(numbers, Arrangement.Left)));

        Assert.Equal([(3072f + 96, 3072f - 64), (3072f + 64, 3072f + 128)], numbers.Select(number => PlaceOf(made, number)));
    }

    // One beside it stays as far from it as it was, whether what is pasted was turned or not.
    [Theory]
    [InlineData(2030, null)]
    [InlineData(2050, null)]
    [InlineData(2050, Arrangement.Left)]
    public void What_is_pasted_keeps_its_places_to_each_other(float x, Arrangement? how)
    {
        using var made = SmallGame.Map();
        MakeFarm(made);
        int[] numbers = [Place(made, ThingKind.Unit, "hfoo", 3168, 3072), Place(made, ThingKind.Unit, "Hpal", 3072, 3072)];
        var clip = TerrainClip.Of(made.Terrain.State, new CopyThingsArgs(numbers));

        var pasted = made.Terrain.Do(edit => (how is { } turned ? clip.Arranged(turned) : clip).Paste(edit, new PasteArgs(x, 1024, OnlyThings)));

        var (footman, farm) = (PlaceOf(made, pasted[0]), PlaceOf(made, pasted[1]));
        Assert.Equal((0, 0), (farm.X % 64, farm.Y % 64));
        Assert.Equal(how == null ? (96, 0) : (0, 96), (footman.X - farm.X, footman.Y - farm.Y));
    }

    // The groups are in a file of the map's own.
    [Fact]
    public void What_is_pasted_into_another_map_is_in_none_of_its_groups()
    {
        using var from = SmallGame.Map();
        using var to = SmallGame.Map();
        int[] numbers = [Place(from, ThingKind.Unit, "hfoo", 1024, 1024), Place(from, ThingKind.Doodad, "ZPlp", 2048, 1024)];
        from.Terrain.Do(edit => ThingEdits.Each(edit, numbers, thing =>
        {
            if (thing is UnitData unit)
            {
                unit.GroupId = 3;
            }
            else
            {
                ((DoodadData)thing).GroupId = 3;
            }
        }));
        var clip = TerrainClip.Of(from.Terrain.State, new CopyThingsArgs(numbers));

        Assert.Equal([ThingEdits.NoGroup, ThingEdits.NoGroup], Pasted(to));
        Assert.Equal([3u, 3u], Pasted(from));

        IEnumerable<uint> Pasted(MadeMap map) => map.Terrain.Do(edit => clip.Paste(edit, new PasteArgs(3072, 3072, OnlyThings)))
            .Select(map.Terrain.State.Need).Select(thing => thing is UnitData unit ? unit.GroupId : ((DoodadData)thing).GroupId);
    }

    [Theory]
    [InlineData(1024.001f, false, 1056)]
    [InlineData(1023.999f, false, 1056)]
    [InlineData(1024.001f, true, 992)]
    public void In_the_middle_between_two_places_a_thing_goes_the_way_that_is_asked_for(float x, bool down, float expected)
    {
        using var made = SmallGame.Map();
        SetTexture(made, "2x2");
        var doodad = new DoodadData { TypeId = "ZPlp".FromRawcode() };

        Assert.Equal(expected, made.Terrain.State.Placing.Snapped(doodad, new Vector2(x, 1000), down).X);
    }

    [Fact]
    public void Things_turned_at_the_edge_of_the_map_keep_their_places_to_each_other()
    {
        using var made = SmallGame.Map();
        int[] numbers =
            [Place(made, ThingKind.Destructable, "LTlt", 64, 64), Place(made, ThingKind.Destructable, "LTlt", 1024, 64), Place(made, ThingKind.Unit, "hfoo", 500, 100)];

        made.Terrain.Do(edit => ThingEdits.Arrange(edit, new ArrangeArgs(numbers, Arrangement.Left)));

        var places = numbers.Select(number => PlaceOf(made, number)).ToList();
        Assert.Equal((0, 960), (places[1].X - places[0].X, places[1].Y - places[0].Y));
        Assert.Equal((-36, 436), (places[2].X - places[0].X, places[2].Y - places[0].Y));
    }

    [Theory]
    [InlineData(45, 45)]
    [InlineData(60, 60)]
    [InlineData(100, 0)]
    public void A_tree_leans_the_way_it_is_tilted_though_it_always_faces_south(float east, float north)
    {
        using var made = SmallGame.Map();
        var tree = Place(made, ThingKind.Destructable, "LTlt", 1024, 1024);

        made.Terrain.Do(edit => ThingEdits.Turn(edit, new TurnArgs([tree], east, false, TurnAxis.East)));
        made.Terrain.Do(edit => ThingEdits.Turn(edit, new TurnArgs([tree], north, false, TurnAxis.North)));

        var asked = Matrix4x4.CreateRotationX(east * MathF.PI / 180) * Matrix4x4.CreateRotationY(north * MathF.PI / 180);
        AssertTop(Vector3.Transform(Vector3.UnitZ, asked), Drawn(made, tree));
    }

    [Theory]
    [InlineData(TurnAxis.East, Arrangement.MirrorY)]
    [InlineData(TurnAxis.East, Arrangement.Left)]
    [InlineData(TurnAxis.North, Arrangement.MirrorY)]
    public void A_tree_that_leans_is_mirrored_and_turned_with_the_way_it_leans(TurnAxis about, Arrangement how)
    {
        using var made = SmallGame.Map();
        var tree = Place(made, ThingKind.Destructable, "LTlt", 1024, 1024);
        made.Terrain.Do(edit => ThingEdits.Turn(edit, new TurnArgs([tree], 30, false, about)));
        var before = TopOf(Drawn(made, tree));
        var clip = TerrainClip.Of(made.Terrain.State, new CopyThingsArgs([tree])).Arranged(how);

        made.Terrain.Do(edit => ThingEdits.Arrange(edit, new ArrangeArgs([tree], how)));
        var pasted = made.Terrain.Do(edit => clip.Paste(edit, new PasteArgs(2048, 2048, OnlyThings)))[0];

        var after = how == Arrangement.MirrorY ? before with { Y = -before.Y } : new Vector3(-before.Y, before.X, before.Z);
        AssertTop(after, Drawn(made, tree));
        AssertTop(after, Drawn(made, pasted));
    }

    [Fact]
    public void A_tree_that_is_turned_by_itself_stays_as_it_is()
    {
        using var made = SmallGame.Map();
        made.Put(Tree(1024, 1024));
        var before = made.Terrain.State.Need(1).Rotation;

        made.Terrain.Do(edit => ThingEdits.Turn(edit, new TurnArgs([1], 40, Together: false)));
        made.Terrain.Do(edit => ThingEdits.Arrange(edit, new ArrangeArgs([1], Arrangement.Left)));
        made.Terrain.Do(edit => Properties.Set(edit, new SetPropertiesArgs([1], new ThingValues(Facing: 100))));

        Assert.Equal(before, made.Terrain.State.Need(1).Rotation);
        Assert.DoesNotContain(ThingValue.Facing, made.Terrain.Shared([1]).Has);
        Assert.False(made.Map.State().CanUndo);
    }

    // The script makes an item without a facing.
    [Fact]
    public void An_item_is_not_turned()
    {
        using var made = SmallGame.Map();
        var item = Place(made, ThingKind.Item, "ratf", 1024, 1024);
        var before = Drawn(made, item);
        var clip = TerrainClip.Of(made.Terrain.State, new CopyThingsArgs([item])).Arranged(Arrangement.Left);

        made.Terrain.Do(edit => ThingEdits.Turn(edit, new TurnArgs([item], 40, Together: false)));
        made.Terrain.Do(edit => ThingEdits.Arrange(edit, new ArrangeArgs([item], Arrangement.Left)));
        made.Terrain.Do(edit => Properties.Set(edit, new SetPropertiesArgs([item], new ThingValues(Facing: 90))));
        var pasted = made.Terrain.Do(edit => clip.Paste(edit, new PasteArgs(2048, 2048, OnlyThings)))[0];

        Assert.Equal(before, Drawn(made, item));
        Assert.Equal(before.Facing, Drawn(made, pasted).Facing);
        Assert.Equal(Turning.Never, before.Limits?.Turns);
        Assert.Equal(270, made.Terrain.PlaceType(new PlaceTypeArgs(GraphicsMode.Sd, ThingKind.Item, "ratf", 0)).FixedFacing);
    }

    [Fact]
    public void A_lake_that_is_pasted_has_its_water_drawn_level_as_far_as_the_shore()
    {
        using var made = SmallGame.Map();
        made.Terrain.Do(edit =>
        {
            var lake = edit.Corner((10 * 65) + 10);
            (lake.IsWater, lake.WaterHeight) = (true, 2);
        });
        var clip = TerrainClip.Of(made.Terrain.State, new CopyThingsArgs([], new CornerArea(10, 10, 10, 10)));

        made.Terrain.Do(edit => { clip.Paste(edit, new PasteArgs(30 * 128, 30 * 128, new PasteParts(true, true, true, true, true))); });

        var grid = made.Terrain.State.Grid!;
        Assert.All(new[] { (30, 30), (29, 30), (31, 31) }, at => Assert.Equal((2 * 128) - 89.6f, grid.Surface(at.Item1, at.Item2)!.Value, 2));
        Assert.True(made.Map.Undo());
        Assert.Null(made.Terrain.State.Grid!.Surface(29, 30));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_water_around_dry_ground_that_is_pasted_is_drawn_level_as_far_as_its_shore(bool withPond)
    {
        using var made = SmallGame.Map();
        var land = Grids.Flat(65, 65);
        land.CliffTypes.Add(CliffType.L_Dirt);
        land.TerrainTiles.ForEach(corner => (corner.CliffTexture, corner.CliffLevel) = (15, 5));
        made.Put(land);
        made.Terrain.Strokes.Go(new StrokeArgs(1, GroundTool.ShallowWater, [new MapPoint(40 * 128, 40 * 128)], new Brush(BrushShape.Square, 8, 0)));
        if (withPond)
        {
            made.Terrain.Do(edit =>
            {
                var pond = edit.Corner((12 * 65) + 12);
                (pond.IsWater, pond.WaterHeight) = (true, 4);
            });
        }

        var clip = TerrainClip.Of(made.Terrain.State, new CopyThingsArgs([], new CornerArea(10, 10, 14, 14)));

        made.Terrain.Do(edit => { clip.Paste(edit, new PasteArgs(40 * 128, 40 * 128, AllParts)); });

        // The island is from 38 to 42, and the pond in its middle has a shore of its own.
        var grid = made.Terrain.State.Grid!;
        var lake = grid.Surface(37, 40)!.Value;
        Assert.Equal(294.4f, lake, 2);
        Assert.All(new[] { (38, 40), (38, 38), (42, 42), (40, 38) }, at => Assert.Equal(lake, grid.Surface(at.Item1, at.Item2)!.Value, 2));
        if (withPond)
        {
            var pond = grid.Surface(40, 40)!.Value;
            Assert.NotEqual(lake, pond);
            Assert.All(new[] { (39, 40), (41, 41) }, at => Assert.Equal(made.Terrain.State.Ground!.Terrain.TerrainTiles[(12 * 65) + 11].WaterHeight,
                made.Terrain.State.Ground!.Terrain.TerrainTiles[(at.Item2 * 65) + at.Item1].WaterHeight));
        }
    }

    // A hill of the first type with one of the second on it.
    [Theory]
    [InlineData(Arrangement.Left)]
    [InlineData(Arrangement.Right)]
    [InlineData(Arrangement.MirrorX)]
    [InlineData(Arrangement.MirrorY)]
    public void A_piece_of_the_ground_that_is_turned_or_mirrored_keeps_the_type_of_each_cliff(Arrangement how)
    {
        using var made = SmallGame.Map();
        var land = Grids.Flat(65, 65);
        land.CliffTypes.Add(CliffType.L_Dirt);
        land.CliffTypes.Add(CliffType.L_Grass);
        land.TerrainTiles.ForEach(corner => corner.CliffTexture = 15);
        made.Put(land);
        foreach (var (type, size) in new[] { (0, 5), (1, 2) })
        {
            made.Terrain.Strokes.Go(new StrokeArgs(
                type + 1, GroundTool.CliffUp, [new MapPoint(20 * 128, 20 * 128)], new Brush(BrushShape.Square, size, 0), CliffType: type));
        }

        var before = Cliffs(12);
        var clip = TerrainClip.Of(made.Terrain.State, new CopyThingsArgs([], new CornerArea(12, 12, 28, 28))).Arranged(how);

        made.Terrain.Do(edit => { clip.Paste(edit, new PasteArgs(44 * 128, 44 * 128, AllParts)); });

        // The hill is the same from all sides.
        Assert.Contains(before, piece => piece.CliffType == 1);
        Assert.Equal(before, Cliffs(36));

        List<(int Column, int Row, int CliffType)> Cliffs(int from) =>
        [
            .. made.Terrain.State.CliffsIn(GraphicsMode.Sd).Pieces.Select(piece => (Column: piece.Column - from, Row: piece.Row - from, piece.CliffType))
                .Where(piece => piece.Column is >= 0 and < 16 && piece.Row is >= 0 and < 16).Order(),
        ];
    }

    [Fact]
    public void A_tilted_doodad_pasted_into_an_older_map_is_shown_as_it_will_be_saved()
    {
        using var newer = SmallGame.Map();
        using var older = SmallGame.Map();
        older.Put(new MapDoodads(MapWidgetsFormatVersion.v8, MapWidgetsSubVersion.v11, true)); // the layout from before 2.0.4
        var doodad = Place(newer, ThingKind.Doodad, "ZPlp", 1024, 1024);
        newer.Terrain.Do(edit => ThingEdits.Turn(edit, new TurnArgs([doodad], 30, Together: false, TurnAxis.East)));
        var clip = TerrainClip.Of(newer.Terrain.State, new CopyThingsArgs([doodad]));

        var pasted = older.Terrain.Do(edit => clip.Paste(edit, new PasteArgs(1024, 1024, OnlyThings)))[0];

        var shown = Drawn(older, pasted).Pitch;
        older.Map.Save();
        using var reader = new BinaryReader(File.OpenRead(Path.Combine(older.Folder, MapDoodads.FileName)));
        Assert.Equal(reader.ReadMapDoodads().Doodads[^1].Pitch, shown);
    }

    [Theory]
    [InlineData("move")]
    [InlineData("duplicate")]
    [InlineData("paste")]
    [InlineData("bounds")]
    public void A_tree_from_outside_the_playable_area_is_a_normal_one_inside_it(string how)
    {
        using var made = SmallGame.Map();
        made.Put(Info(unplayed: 4));
        var outside = Tree(256, 256);
        outside.State |= DoodadState.NonSolidVisible;
        made.Put(outside);

        var number = made.Terrain.Do(edit =>
        {
            switch (how)
            {
                case "duplicate":
                    return ThingEdits.Duplicate(edit, new DuplicateArgs([1], 3840, 3840))[0];
                case "paste":
                    return TerrainClip.Of(edit.State, new CopyThingsArgs([1])).Paste(edit, new PasteArgs(4096, 4096, OnlyThings))[0];
                case "bounds":
                    MapSize.Set(edit, new SetBoundsArgs(0, 0, 0, 0, 0, 0, 0, 0)); // all of the map is played on
                    return 1;
                default:
                    ThingEdits.Move(edit, new MoveArgs([new ThingSpot(1, 4096, 4096)]));
                    return 1;
            }
        });

        Assert.Equal(DoodadState.Normal, ((DoodadData)made.Terrain.State.Need(number)).State);
    }

    [Fact]
    public void What_comes_to_stand_outside_the_playable_area_is_marked_as_World_Editor_does()
    {
        using var made = SmallGame.Map();
        made.Put(Info());
        var (tree, doodad) = (Place(made, ThingKind.Destructable, "LTlt", 256, 256), Place(made, ThingKind.Doodad, "ZPlp", 512, 1024));

        made.Terrain.Do(edit => MapSize.Set(edit, new SetBoundsArgs(0, 0, 0, 0, 4, 4, 4, 4)));

        // One right on the edge is inside.
        Assert.Equal((DoodadState.Normal | DoodadState.NonSolidVisible, DoodadState.Normal), (StateOf(tree), StateOf(doodad)));
        Assert.Equal(DoodadState.Normal | DoodadState.NonSolidVisible, StateOf(Place(made, ThingKind.Doodad, "ZPlp", 511, 1024)));

        DoodadState StateOf(int number) => ((DoodadData)made.Terrain.State.Need(number)).State;
    }

    [Fact]
    public void So_are_units_items_and_start_locations_and_the_mark_goes_again_inside()
    {
        using var made = SmallGame.Map();
        made.Put(Info());
        made.Put([.. new[] { "hfoo", "ratf", "sloc" }.Select(type =>
        {
            var unit = Unit(type, 256);
            unit.Flags = 2;
            return unit;
        })]);
        Assert.Equal([2, 2, 2], Flags());

        made.Terrain.Do(edit => MapSize.Set(edit, new SetBoundsArgs(0, 0, 0, 0, 4, 4, 4, 4)));
        Assert.Equal([3, 3, 3], Flags());

        made.Terrain.Do(edit => ThingEdits.Move(
            edit, new MoveArgs([.. Enumerable.Range(1, 3).Select(number => new ThingSpot(number, 4096, 1024 * number))])));
        Assert.Equal([2, 2, 2], Flags());
        made.Map.Undo();
        Assert.Equal([3, 3, 3], Flags());
        made.Map.Undo();
        Assert.Equal([2, 2, 2], Flags());

        IEnumerable<int> Flags() => Enumerable.Range(1, 3).Select(number => (int)((UnitData)made.Terrain.State.Need(number)).Flags);
    }

    // The script makes one that drops items, and the game any other.
    [Fact]
    public void A_tree_outside_the_playable_area_has_its_mark_again_once_it_drops_nothing()
    {
        using var made = SmallGame.Map();
        made.Put(Info(unplayed: 4));
        int[] trees = [Place(made, ThingKind.Destructable, "LTlt", 256, 256), Place(made, ThingKind.Destructable, "LTlt", 4096, 4096)];
        var before = States();

        made.Terrain.Do(edit => Properties.Set(edit, new SetPropertiesArgs(trees, new ThingValues(Drops: [new DropSet([new Chance("ratf", 100)])]))));
        Assert.All(trees, tree => Assert.True(ScriptMade.Is((DoodadData)made.Terrain.State.Need(tree))));
        made.Terrain.Do(edit => Properties.Set(edit, new SetPropertiesArgs(trees, new ThingValues(DropTable: -1, Drops: []))));

        Assert.Equal([DoodadState.Normal | DoodadState.NonSolidVisible, DoodadState.Normal], before);
        Assert.Equal(before, States());

        List<DoodadState> States() => [.. trees.Select(tree => ((DoodadData)made.Terrain.State.Need(tree)).State)];
    }

    // A save marks the tree in the file for the triggers that name it, and the terrain does not hear of that.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_tree_that_the_script_makes_is_as_on_disk_again_also_after_the_map_was_played(bool undo)
    {
        using var made = SmallGame.Map();
        made.Put(Tree(512, 512));
        var map = new OpenMap(MapStore.Open(made.Folder), map =>
            [new ObjectsPart(map, TestGame.Export), map.Strings, new TerrainPart(map, new SmallGame()), new LightPart(map, new SmallGame()), new Marks()]);
        var terrain = map.Part<TerrainPart>();
        Move(576);
        Assert.Contains(MapDoodads.FileName, map.Save().Written);

        Move(768);
        map.Copy(); // as Play does
        if (undo)
        {
            map.Undo();
        }
        else
        {
            Move(576);
        }

        Assert.Equal((false, 0), (map.State().Dirty, terrain.Changes()));

        void Move(float x) => terrain.Do(edit => ThingEdits.Move(edit, new MoveArgs([new ThingSpot(1, x, 512)])));
    }

    [Fact]
    public void A_doodad_that_is_made_smaller_gets_smaller()
    {
        using var made = SmallGame.Map();
        var lilypad = Place(made, ThingKind.Doodad, "ZPlp", 1024, 1024);
        made.Terrain.Do(edit => ThingEdits.Resize(edit, new ResizeArgs([lilypad], 4, 4, 4)));
        var large = Drawn(made, lilypad).ScaleX;

        made.Terrain.Do(edit => ThingEdits.Resize(edit, new ResizeArgs([lilypad], 0.5f, 0.5f, 0.5f)));

        Assert.True(Drawn(made, lilypad).ScaleX < large, $"{Drawn(made, lilypad).ScaleX} after {large}");
    }

    [Fact]
    public void A_scale_is_kept_within_what_the_type_allows()
    {
        using var made = SmallGame.Map();
        var lilypad = made.Terrain.Do(edit => ThingEdits.Place(
            edit, new PlaceArgs(ThingKind.Doodad, "ZPlp", 0, [new PlaceSpot(1024, 1024, ScaleX: 3, ScaleY: 1, ScaleZ: 0.5f)])))[0];
        Assert.Equal(new Vector3(1.2f, 1, 0.8f), made.Terrain.State.Need(lilypad).Scale);

        made.Terrain.Do(edit => Properties.Set(edit, new SetPropertiesArgs([lilypad], new ThingValues(ScaleY: 5))));

        Assert.Equal(new Vector3(1.2f, 1.2f, 0.8f), made.Terrain.State.Need(lilypad).Scale);
        Assert.Equal(new TypeLimits(0, 0, Turning.Freely, new ScaleLimits(0.8f, 1.2f, 1, 1)), Drawn(made, lilypad).Limits);
    }

    [Fact]
    public void A_copy_goes_as_far_from_its_original_as_was_asked()
    {
        using var made = SmallGame.Map();
        made.Put(Tree(4470, 2870));
        var (x, y) = PlaceOf(made, 1);

        var copy = made.Terrain.Do(edit => ThingEdits.Duplicate(edit, new DuplicateArgs([1], X: 0, Y: 512)))[0];

        Assert.Equal((x, y + 512), PlaceOf(made, copy));
    }

    [Fact]
    public void A_place_that_is_typed_for_one_axis_leaves_the_other_alone()
    {
        using var made = SmallGame.Map();
        made.Put(Tree(4470, 2870));
        var (_, y) = PlaceOf(made, 1);

        made.Terrain.Do(edit => Properties.Set(edit, new SetPropertiesArgs([1], new ThingValues(X: 4480))));

        Assert.Equal((4480, y), PlaceOf(made, 1));
    }

    [Fact]
    public void Trees_beside_the_grid_keep_their_places_to_each_other_in_a_copy_and_a_mirror()
    {
        using var made = SmallGame.Map();
        made.Put(Tree(4430, 2816), Tree(4600, 2816)); // they stand at 4416 and 4544
        var clip = TerrainClip.Of(made.Terrain.State, new CopyThingsArgs([1, 2]));

        var pasted = made.Terrain.Do(edit => clip.Paste(edit, new PasteArgs(1024, 1024, OnlyThings)));
        made.Terrain.Do(edit => ThingEdits.Arrange(edit, new ArrangeArgs([1, 2], Arrangement.MirrorX)));

        Assert.Equal(128, PlaceOf(made, pasted[1]).X - PlaceOf(made, pasted[0]).X);
        Assert.Equal([4544, 4416], new[] { 1, 2 }.Select(number => PlaceOf(made, number).X));
    }

    [Fact]
    public void A_copy_shows_a_height_that_counts_for_nothing_as_the_grounds()
    {
        using var made = SmallGame.Map();
        var tree = Tree(1024, 1024);
        tree.Position = tree.Position with { Z = -128 };
        made.Put(tree);

        var clip = TerrainClip.Of(made.Terrain.State, new CopyThingsArgs([1]));

        Assert.Equal(0, made.Terrain.Clip(clip, GraphicsMode.Sd).Things.Single().Z);
    }

    [Fact]
    public void A_start_location_that_is_not_copied_does_not_move_the_middle()
    {
        using var made = SmallGame.Map();
        made.Put(Unit("hfoo", 2048), Unit("sloc", 1536));
        var clip = TerrainClip.Of(made.Terrain.State, new CopyThingsArgs([1, 2]));

        var footman = Assert.Single(made.Terrain.Do(edit => clip.Paste(edit, new PasteArgs(3072, 3072, OnlyThings))));

        Assert.Equal(3072, made.Terrain.State.Need(footman).Position.X);
    }

    [Fact]
    public void The_name_of_a_unit_that_is_gone_is_not_given_to_another()
    {
        using var made = SmallGame.Map();
        var old = Place(made, ThingKind.Unit, "hfoo", 1024, 1024);
        var name = Drawn(made, old).Ref; // what triggers and the script call it

        made.Terrain.Do(edit => ThingEdits.Remove(edit, new ThingsArgs([old])));
        var other = Place(made, ThingKind.Unit, "hfoo", 2048, 1024);

        Assert.NotEqual(name, Drawn(made, other).Ref);
    }

    [Fact]
    public void A_name_that_the_script_has_is_given_to_nothing_new()
    {
        using var made = SmallGame.Map();
        made.Put("war3map.j", "call KillUnit(gg_unit_hfoo_0000)"u8.ToArray());

        Assert.Equal("gg_unit_hfoo_0001", Drawn(made, Place(made, ThingKind.Unit, "hfoo", 1024, 1024)).Ref);
    }

    [Fact]
    public void A_waygate_that_is_pasted_leads_to_no_other_region_than_it_did()
    {
        using var made = SmallGame.Map();
        made.Put(new MapRegions(MapRegionsFormatVersion.v5) { Regions = { Named("Start", 0), Named("Exit", 1) } });
        var gate = Unit("hfoo", 1024);
        gate.WaygateDestinationRegionId = 1;
        made.Put(gate);
        var clip = TerrainClip.Of(made.Terrain.State, new CopyThingsArgs([1]));
        made.Terrain.Do(edit => MarkEdits.Remove(edit, new MarksArgs([2], []))); // Exit
        made.Terrain.Do(edit => MarkEdits.Set(
            edit, new SetRegionArgs(Left: 3000, Bottom: 3000, Right: 3200, Top: 3200, Name: "Ambush")));

        var pasted = made.Terrain.Do(edit => clip.Paste(edit, new PasteArgs(2048, 2048, OnlyThings)))[0];

        Assert.Equal(-1, ((UnitData)made.Terrain.State.Need(pasted)).WaygateDestinationRegionId);

        static Region Named(string name, int number) =>
            new() { Name = name, Left = 512, Bottom = 512, Right = 640, Top = 640, CreationNumber = number, AmbientSound = "" };
    }

    [Fact]
    public void A_creep_that_is_pasted_drops_what_its_table_held_once_another_has_the_number()
    {
        using var made = SmallGame.Map();
        made.Put(Info());
        made.Put(Unit("hfoo", 1024));
        SetTable("High", "ratf");
        made.Terrain.Do(edit => Properties.Set(edit, new SetPropertiesArgs([1], new ThingValues(DropTable: 1))));
        Assert.Equal(1, made.Terrain.State.Need(1).MapItemTableId);
        var clip = TerrainClip.Of(made.Terrain.State, new CopyThingsArgs([1]));
        SetTable("Quest", "ratc");

        var pasted = made.Terrain.State.Need(made.Terrain.Do(edit => clip.Paste(edit, new PasteArgs(2048, 2048, OnlyThings)))[0]);

        Assert.Equal(-1, pasted.MapItemTableId);
        Assert.Equal("ratf", Assert.Single(Assert.Single(pasted.ItemTableSets).Items).ItemId.ToRawcode());

        void SetTable(string name, string item) => made.Terrain.Do(edit =>
            MapTables.Set(edit, new MapTables([new ItemTable(1, name, [new DropSet([new Chance(item, 100)])])], [])));
    }

    [Fact]
    public void A_paste_that_puts_nothing_down_says_so()
    {
        using var made = SmallGame.Map();
        MakeFarm(made);
        var farm = Place(made, ThingKind.Unit, "Hpal", 1024, 1024);
        var clip = TerrainClip.Of(made.Terrain.State, new CopyThingsArgs([farm], new CornerArea(7, 7, 9, 9)));

        var refused = Assert.Throws<RefusedException>(() =>
            made.Terrain.Do(edit => clip.Paste(edit, new PasteArgs(1024, 1024, OnlyThings))));

        Assert.Equal(TerrainError.Taken, refused.Code);
    }

    [Fact]
    public void Things_of_an_older_map_are_in_no_group()
    {
        using var older = SmallGame.Map();
        using var newer = SmallGame.Map();
        var wood = new MapDoodads(MapWidgetsFormatVersion.v8, MapWidgetsSubVersion.v11, true); // the layout from before 2.0.4
        wood.Doodads.Add(Tree(1024, 1024));
        older.Put(wood);
        newer.Put(new MapDoodads(MapWidgetsFormatVersion.v13, MapWidgetsSubVersion.v11, true));
        var clip = TerrainClip.Of(older.Terrain.State, new CopyThingsArgs([1]));

        var pasted = newer.Terrain.Do(edit => clip.Paste(edit, new PasteArgs(1024, 1024, OnlyThings)))[0];

        var tree = (DoodadData)newer.Terrain.State.Need(pasted);
        Assert.Equal((uint.MaxValue, -1), (tree.GroupId, tree.Unk1));
    }

    [Theory]
    [InlineData(20f, 20f, 20f)]
    [InlineData(0.05f, 0.05f, 0.05f)]
    [InlineData(-1f, 1f, 1f)]
    public void A_scale_that_the_editor_does_not_give_stays_when_something_else_is_set(float x, float y, float z)
    {
        using var made = SmallGame.Map();
        var tree = Tree(1024, 1024);
        tree.Scale = new Vector3(x, y, z);
        made.Put(tree);

        made.Terrain.Do(edit => Properties.Set(edit, new SetPropertiesArgs([1], new ThingValues(Life: 50))));

        Assert.Equal(new Vector3(x, y, z), made.Terrain.State.Need(1).Scale);
    }

    [Fact]
    public void Something_mirrored_by_its_scale_is_made_larger_and_stays_mirrored()
    {
        using var made = SmallGame.Map();
        var tree = Tree(1024, 1024);
        tree.Scale = new Vector3(-1, 20, 1);
        made.Put(tree);

        made.Terrain.Do(edit => ThingEdits.Resize(edit, new ResizeArgs([1], 2, 2, 1)));

        Assert.Equal(new Vector3(-2, 20, 1), made.Terrain.State.Need(1).Scale);
    }

    [Fact]
    public void Things_moved_together_do_not_come_to_stand_in_each_other()
    {
        using var made = SmallGame.Map();
        MakeFarm(made);
        var farm = Place(made, ThingKind.Unit, "Hpal", 3072, 3072);
        var footman = Place(made, ThingKind.Unit, "hfoo", 3168, 3072); // right beside it
        Assert.Equal([footman], Under());

        made.Terrain.Do(edit => ThingEdits.Move(
            edit, new MoveArgs([new ThingSpot(farm, 3112, 3072), new ThingSpot(footman, 3208, 3072)])));

        Assert.Equal([footman], Under());

        // What stands where the Footman does: he himself, and what he stands in.
        IEnumerable<int> Under()
        {
            var thing = made.Terrain.State.Need(footman);
            return new Crowding(made.Terrain.State, [ThingEdits.PlaceOf(thing)]).Under(thing);
        }
    }

    [Fact]
    public void Things_moved_together_go_as_far_as_the_one_on_the_grid()
    {
        using var made = SmallGame.Map();
        MakeFarm(made);
        int[] numbers = [Place(made, ThingKind.Unit, "Hpal", 3072, 3072), Place(made, ThingKind.Unit, "hfoo", 3168, 3080)];

        made.Terrain.Do(edit => ThingEdits.Move(
            edit, new MoveArgs([new ThingSpot(numbers[0], 3112, 3062), new ThingSpot(numbers[1], 3208, 3070)])));
        var copies = made.Terrain.Do(edit => ThingEdits.Duplicate(edit, new DuplicateArgs(numbers, X: 300)));

        Assert.Equal([(3136, 3072), (3232, 3080)], numbers.Select(number => PlaceOf(made, number)));
        Assert.Equal([(3456, 3072), (3552, 3080)], copies.Select(number => PlaceOf(made, number)));
    }

    [Fact]
    public void Trees_in_a_row_are_not_turned_into_each_other()
    {
        using var made = SmallGame.Map();
        var trees = new[] { 2048, 2176, 2304 }.Select(x => Place(made, ThingKind.Destructable, "LTlt", x, 2048)).ToList();

        Assert.Equal(TerrainError.Taken, Assert.Throws<RefusedException>(() => Turn(false)).Code);
        Turn(true);

        void Turn(bool overlap) => made.Terrain.Do(edit => ThingEdits.Turn(edit, new TurnArgs(trees, 45, Together: true, Overlap: overlap)));
    }

    [Fact]
    public void A_unit_that_is_no_building_is_drawn_where_it_stands()
    {
        using var made = SmallGame.Map();
        made.Objects.Set(ObjectKind.Unit, "Hpal", [new NewValue("upat", 0, @"PathTextures\4x4Default.tga")]); // it is no building

        var tower = Place(made, ThingKind.Unit, "Hpal", 2100, 2100);

        var file = made.Terrain.State.Need(tower).Position;
        Assert.Equal((file.X, file.Y), PlaceOf(made, tower));
    }

    [Fact]
    public void A_random_building_goes_to_the_grid()
    {
        using var made = SmallGame.Map();

        var building = Place(made, ThingKind.Unit, "bDNR", 2100, 2100);

        Assert.Equal(12, Drawn(made, building).Body!.Across); // it has the room of World Editor's texture
        Assert.Equal((2112f, 2112f), PlaceOf(made, building)); // where a building of 12 by 12 cells goes
    }

    [Fact]
    public void An_ancient_that_is_uprooted_is_not_shown_rooted()
    {
        using var made = SmallGame.Map();
        var (rooted, uprooted) = (Unit("Hpal", 1024), Unit("Hpal", 2048));
        uprooted.OwnerId = 0x10000; // player 1's, placed uprooted
        made.Put(rooted, uprooted);

        made.Objects.Set(ObjectKind.Unit, "Hpal", [new NewValue("uabi", 0, "Aro1")]); // it can root now, as an ancient

        Assert.NotEqual(Drawn(made, 1).Animation, Drawn(made, 2).Animation);
    }

    // World Editor turns only one that was placed uprooted.
    [Fact]
    public void A_building_turns_whether_it_is_uprooted_or_not()
    {
        using var made = SmallGame.Map();
        var (rooted, uprooted) = (Unit("Hpal", 1024), Unit("Hpal", 2048));
        uprooted.OwnerId = 0x10000;
        made.Put(rooted, uprooted);
        MakeFarm(made);
        bool HasFacing(int number) =>
            made.Terrain.State.Placing.ValuesOf(made.Terrain.State.Need(number)).Contains(ThingValue.Facing);

        var before = PlaceOf(made, 1);
        made.Terrain.Do(edit => ThingEdits.Turn(edit, new TurnArgs([1], 30, Together: false)));
        Assert.Equal(MathF.PI / 6f, Drawn(made, 1).Facing, 1e-4f);
        Assert.Equal(before, PlaceOf(made, 1));

        made.Terrain.Do(edit => ThingEdits.Turn(edit, new TurnArgs([1, 2], 90, Together: true)));

        Assert.Equal(MathF.PI * 2f / 3f, Drawn(made, 1).Facing, 1e-4f);
        Assert.Equal(MathF.PI / 2f, Drawn(made, 2).Facing, 1e-4f);
        Assert.NotEqual(1024f, PlaceOf(made, 1).X);
        Assert.Equal((true, true), (HasFacing(1), HasFacing(2)));
    }

    // Gives the doodad of the small export a pathing texture of some cells.
    private static void SetTexture(MadeMap made, string size) =>
        made.Objects.Set(ObjectKind.Doodad, "ZPlp", [new NewValue("dptx", 0, $@"PathTextures\{size}Default.tga")]);

    // Makes the Paladin a building of 4 by 4 cells, as a Farm is.
    private static void MakeFarm(MadeMap made) => made.Objects.Set(
        ObjectKind.Unit, "Hpal", [new NewValue("ubdg", 0, "1"), new NewValue("upat", 0, @"PathTextures\4x4Default.tga")]);

    // Places a thing, whatever stands there, and gives its number.
    private static int Place(MadeMap made, ThingKind kind, string type, float x, float y, float facing = 270) =>
        made.Terrain.Do(edit => ThingEdits.Place(
            edit, new PlaceArgs(kind, type, 0, [new PlaceSpot(x, y, facing, Variation: 0)], Overlap: true)))[0];

    // A thing as the map draws it, and where.
    private static PlacedThing Drawn(MadeMap made, int number) => made.Things().Single(thing => thing.Number == number);

    private static (float X, float Y) PlaceOf(MadeMap made, int number) => (Drawn(made, number).X, Drawn(made, number).Y);

    // The box of the ground that a thing covers as it is drawn. Its texture's width lies along x, but not at 0 and 180 degrees.
    private static (float Left, float Bottom, float Right, float Top) Covered(MadeMap made, int number)
    {
        var thing = Drawn(made, number);
        var (across, up) = MathF.Abs(MathF.Cos(thing.Facing)) > 0.5f
            ? (thing.Body!.Up, thing.Body.Across)
            : (thing.Body!.Across, thing.Body.Up);
        return (thing.X - (across * 16), thing.Y - (up * 16), thing.X + (across * 16), thing.Y + (up * 16));
    }

    // The box of the cells where nothing walks in the map's pathing.
    private static (float Left, float Bottom, float Right, float Top) Blocked(MadeMap made)
    {
        var cells = made.Terrain.State.Ground!.Cells!;
        var at = Enumerable.Range(0, cells.Length).Where(cell => (cells[cell] & 2) != 0)
            .Select(cell => (X: cell % 256 * 32f, Y: cell / 256 * 32f)).ToList();
        return (at.Min(cell => cell.X), at.Min(cell => cell.Y), at.Max(cell => cell.X) + 32, at.Max(cell => cell.Y) + 32);
    }

    // A map's info, with so many tiles on each side that are not played on.
    private static MapInfo Info(int unplayed = 0) => new(MapInfoFormatVersion.v31)
    {
        GameVersion = new Version(1, 32, 0, 0),
        CameraBounds = new Quadrilateral(0, 0, 0, 0),
        CameraBoundsComplements = new RectangleMargins(unplayed, unplayed, unplayed, unplayed),
    };

    // A tree and a unit of a map's file.
    private static DoodadData Tree(float x, float y) => new()
    {
        TypeId = "LTlt".FromRawcode(), SkinId = "LTlt".FromRawcode(), Position = new Vector3(x, y, 0), Scale = Vector3.One,
        State = DoodadState.Normal, Life = 100, MapItemTableId = -1, CreationNumber = 1,
    };

    private static UnitData Unit(string type, float x) => new()
    {
        TypeId = type.FromRawcode(), SkinId = type.FromRawcode(), Position = new Vector3(x, 2048, 0), Scale = Vector3.One, HeroLevel = 1,
        MapItemTableId = -1, WaygateDestinationRegionId = -1, CustomPlayerColorId = -1, RandomData = new RandomUnitAny(),
    };

    // Where the top of a thing points: to the east, to the north and up.
    private static Vector3 TopOf(PlacedThing thing) => Vector3.Transform(
        Vector3.UnitZ,
        Matrix4x4.CreateRotationX(thing.Roll) * Matrix4x4.CreateRotationY(thing.Pitch) * Matrix4x4.CreateRotationZ(thing.Facing));

    private static void AssertTop(Vector3 expected, PlacedThing thing) =>
        Assert.True(Vector3.Distance(expected, TopOf(thing)) < 1e-3f, $"{TopOf(thing)}, not {expected}");

    // Marks every tree as the script's to make as a save writes the file, as the triggers' part does with those that a trigger names.
    private sealed class Marks : IMapPart
    {
        public string Name => "marks";

        public IReadOnlyList<string> Problems => [];

        public int Changes() => 0;

        public void Write(SaveFiles save)
        {
            using var reader = new BinaryReader(new MemoryStream(save.Read(MapDoodads.FileName)!));
            var placed = reader.ReadMapDoodads();
            placed.Doodads.ForEach(tree => ScriptMade.Set(tree, made: true));
            save.PutAhead(MapDoodads.FileName, TerrainOutputs.Bytes(writer => writer.Write(placed)));
        }

        public void Saved()
        {
        }
    }
}
