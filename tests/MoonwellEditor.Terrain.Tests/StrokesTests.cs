using MoonwellEditor.Bridge;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;
using Xunit.Abstractions;

namespace MoonwellEditor.Terrain.Tests;

public sealed class StrokesTests(ITestOutputHelper output)
{
    private static readonly Brush One = new(BrushShape.Square, 1, 0);

    [InstallTheory]
    [InlineData(InstallMaps.LostTemple, 99.5)]
    [InlineData(InstallMaps.Stromguarde, 99.5)]
    [InlineData(InstallMaps.WarChasers, 98.5)]
    public void Pathing_worked_out_from_the_map_matches_World_Editors(string map, double least)
    {
        var state = MadeMap.OfInstall(map).Part<TerrainPart>().State;
        var stamps = new PlacedStamps(state.LooksIn(GraphicsMode.Sd));

        var made = state.PathingWith(stamps.On(state.Things.All.Values.OfType<DoodadData>())).All();

        var same = made.Zip(state.Ground!.Cells!).Count(cell => cell.First == cell.Second);
        var percent = 100.0 * same / made.Length;
        output.WriteLine($"{map}: {percent:F2}% of {made.Length} cells as World Editor wrote them");
        Assert.InRange(percent, least, 100);
    }

    [InstallFact]
    public void A_stroke_is_one_edit_used_once_at_each_corner_and_leaves_nothing_changed_when_it_is_undone()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        Assert.False(map.Dirty);
        var height = map.Corner(80, 80).Height;
        var cells = map.Cells.ToArray();
        var brush = new Brush(BrushShape.Circle, 1, 20);
        var (x, y) = map.At(80, 80);
        void Go(params MapPoint[] points) => map.Terrain.Strokes.Go(new StrokeArgs(7, GroundTool.Raise, [.. points], brush));

        // Held still or moved about at one corner it does no more than a click, as World Editor's; back from another it does.
        Go(new MapPoint(x, y), new MapPoint(x + 50, y - 50));
        Go(new MapPoint(x, y));
        Assert.Equal(height + 1f, map.Corner(80, 80).Height, 2);
        Go(new MapPoint(x + 128, y), new MapPoint(x, y));

        Assert.Equal(height + 2f, map.Corner(80, 80).Height, 2);
        Assert.True(map.Dirty);
        Assert.True(map.Map.Undo());
        Assert.Equal(height, map.Corner(80, 80).Height);
        Assert.Equal(cells, map.Cells);
        Assert.False(map.Dirty);
        Assert.False(map.Map.State().CanUndo);
        Assert.True(map.Map.Redo());
        Assert.Equal(height + 2f, map.Corner(80, 80).Height, 2);
    }

    [InstallFact]
    public void What_a_stroke_began_on_counts_for_all_of_it_and_not_for_the_next()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var (column, row) = map.Land(6);
        map.Stroke(GroundTool.Raise, new Brush(BrushShape.Square, 1, 40), map.At(column, row));
        var plateau = map.Corner(column, row).Height;

        void Go(long stroke, int right) => map.Terrain.Strokes.Go(
            new StrokeArgs(stroke, GroundTool.Plateau, [map.At(column + right, row)], new Brush(BrushShape.Square, 1, 0)));
        Go(50, 0);
        Go(50, 1);
        Assert.Equal(plateau, map.Corner(column + 1, row).Height);
        var low = map.Corner(column + 3, row).Height;
        Go(51, 3);
        Go(51, 1);
        Assert.Equal(low, map.Corner(column + 1, row).Height);
    }

    [InstallFact]
    public void Painting_a_tile_the_map_does_not_list_adds_it_and_a_save_writes_the_terrain()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var listed = map.Ground.Terrain.TerrainTypes.Count;
        var palette = map.Terrain.Palette(GraphicsMode.Sd);
        Assert.All(palette.Tiles, tile => Assert.True(tile.InMap)); // Lost Temple lists all of Icecrown's tiles
        Assert.All(palette.Cliffs, cliff => Assert.DoesNotContain("WESTRING", cliff.Name, StringComparison.Ordinal));
        Assert.Equal(map.Ground.Terrain.CliffTypes.Count, palette.Cliffs.Count);
        var drawn = new DrawnMap(map.Terrain, GraphicsMode.Sd);

        map.Stroke(GroundTool.Paint, new Brush(BrushShape.Square, 2, 0), "Ldrt", map.At(70, 70));

        Assert.NotNull(drawn.Follow().Scene);
        drawn.AssertWhole();
        Assert.Equal(listed + 1, map.Ground.Terrain.TerrainTypes.Count);
        Assert.Equal(listed, map.Corner(70, 70).Texture);
        Assert.Contains("war3map.w3e", map.Map.Save().Written);
        var saved = map.Saved("war3map.w3e", reader => reader.ReadMapEnvironment());
        Assert.Equal((listed + 1, true), (saved.TerrainTypes.Count, saved.IsCustomTileset));
        Assert.Equal(listed, saved.At(70, 70).Texture);
        Assert.False(map.Dirty);
        Assert.True(map.Map.Undo());
        Assert.Equal(listed, map.Ground.Terrain.TerrainTypes.Count);
        Assert.True(map.Dirty);
        drawn.Follow();
        drawn.AssertWhole();
    }

    [InstallFact]
    public void A_tile_the_game_does_not_have_is_refused_and_so_is_one_too_many()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        TerrainError Refused(string? tile) =>
            Assert.IsType<TerrainError>(Assert.Throws<RefusedException>(() => map.Stroke(GroundTool.Paint, One, tile, map.At(70, 70))).Code);

        Assert.Equal(TerrainError.NoType, Refused("zzzz"));
        Assert.Equal(TerrainError.NoType, Refused(null));
        var others = map.State.Types.Tiles(map.Ground.Terrain, GraphicsMode.Sd).Where(tile => !tile.InMap).Select(tile => tile.Id).ToList();
        foreach (var tile in others.Take(ToolRules.MostTiles - map.Ground.Terrain.TerrainTypes.Count))
        {
            map.Stroke(GroundTool.Paint, One, tile, map.At(70, 70));
        }

        Assert.Equal(TerrainError.TileCount, Refused(others[^1]));
        Assert.Equal(ToolRules.MostTiles, map.Ground.Terrain.TerrainTypes.Count);
        map.Map.Save();
        var saved = map.Saved("war3map.w3e", reader => reader.ReadMapEnvironment());
        Assert.Equal(MapEnvironmentFormatVersion.v12, saved.FormatVersion);
        Assert.Equal(ToolRules.MostTiles - 1, saved.At(70, 70).Texture);
    }

    [InstallFact]
    public void Ground_raised_out_of_the_water_is_dry_and_a_save_writes_the_pathing()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var (column, row) = map.Where(2, corner => corner is { IsWater: true, CliffLevel: 1, IsRamp: false });
        var (x, y) = map.At(column, row);
        Assert.Equal(PathingRules.NotBuildable, map.Cells[map.CellAt(x, y)]);

        map.Stroke(GroundTool.Raise, new Brush(BrushShape.Square, 1, 60), map.At(column, row));

        Assert.Equal(PathingRules.NotFloatable, map.Cells[map.CellAt(x, y)] & PathingRules.NotFloatable);
        var written = map.Map.Save().Written;
        Assert.Contains("war3map.wpm", written);
        Assert.Contains("war3map.w3e", written);
        Assert.Equal(map.Cells, map.Saved("war3map.wpm", reader => reader.ReadMapPathingMap()).Cells.Select(cell => (byte)cell));
    }

    [InstallFact]
    public void A_cliff_up_makes_cliff_models_and_cliff_pathing_until_it_is_undone()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var (column, row) = map.Land(3);
        var pieces = map.State.CliffsIn(GraphicsMode.Sd).Pieces.Count;
        var cells = map.Cells.ToArray();

        map.Stroke(GroundTool.CliffUp, new Brush(BrushShape.Square, 2, 0), map.At(column, row));

        Assert.Equal(3, map.Corner(column, row).CliffLevel);
        Assert.True(map.State.CliffsIn(GraphicsMode.Sd).Pieces.Count > pieces);
        var (x, y) = map.At(column - 2, row - 2); // the tile between the corners raised and the land below them
        Assert.Equal(0xCA, map.Cells[map.CellAt(x, y)]);
        Assert.True(map.Map.Undo());
        Assert.Equal(2, map.Corner(column, row).CliffLevel);
        Assert.Equal(pieces, map.State.CliffsIn(GraphicsMode.Sd).Pieces.Count);
        Assert.Equal(cells, map.Cells);
        Assert.False(map.Dirty);
    }

    [InstallFact]
    public void Shallow_water_on_land_makes_a_pool_that_ships_do_not_cross()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var (x, y) = map.OpenGround();
        var level = map.State.Grid!.GroundAt(x, y);

        map.Stroke(GroundTool.ShallowWater, new Brush(BrushShape.Square, 5, 0), new MapPoint(x, y));

        Assert.Equal(level - 128f, map.State.Grid.GroundAt(x, y));
        Assert.Equal(38.4f, map.State.Grid.WaterAt(x, y)!.Value - map.State.Grid.GroundAt(x, y), 2);
        Assert.Equal(PathingRules.NotBuildable, map.Cells[map.CellAt(x, y)]);
    }

    // The page draws the parts a stroke changed over what it has, so they must be all that a whole new map would have there.
    [InstallTheory]
    [InlineData(GraphicsMode.Sd)]
    [InlineData(GraphicsMode.De)]
    public void What_changed_makes_the_whole_with_what_was_there(GraphicsMode mode)
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var drawn = new DrawnMap(map.Terrain, mode);
        var (column, row) = map.Land(8);
        (GroundTool Tool, int Size, int Right, int Up, string? Tile)[] strokes =
        [
            (GroundTool.Raise, 3, 0, 0, null), (GroundTool.Paint, 2, 1, 1, "Irbk"), (GroundTool.CliffUp, 3, 0, 0, null),
            (GroundTool.Ramp, 1, -3, 0, null), (GroundTool.DeepWater, 2, -6, 2, null), (GroundTool.Blight, 4, 2, -4, null),
            (GroundTool.Boundary, 2, -4, -4, null), (GroundTool.Noise, 5, 5, 5, null), (GroundTool.CliffDownTwo, 2, 8, 8, "Isnw"),
            (GroundTool.Smooth, 4, 3, 3, null), (GroundTool.CliffUpTwo, 4, 20, -10, null), (GroundTool.Lower, 8, 40, 30, null),
        ];
        foreach (var (tool, size, right, up, tile) in strokes)
        {
            map.Stroke(tool, new Brush(BrushShape.Circle, size, 2), tile, map.At(column + right, row + up));
            var changes = drawn.Follow();
            Assert.Null(changes.Scene);
            Assert.True(changes.Ground != null, $"{tool} sends no ground");
            Assert.True(changes.Ground.Length < 60_000, $"{tool} sends {changes.Ground.Length} bytes");
            drawn.AssertWhole();
        }

        while (map.Map.Undo())
        {
        }

        drawn.Follow();
        drawn.AssertWhole();
        Assert.False(map.Dirty);
        Assert.Equal((null, null, 0), (drawn.Follow().Ground, drawn.Follow().Cliffs, drawn.Follow().Things.Count));
    }

    // While a button is held a part of a stroke comes every 100 ms, and the page draws what came of it.
    [InstallFact]
    public void The_largest_map_is_painted_on_in_time()
    {
        const int Size = 481;
        var terrain = Grids.Flat(Size, Size);
        terrain.TerrainTypes.AddRange([TerrainType.L_Dirt, TerrainType.L_Grass]);
        terrain.CliffTypes.Add(CliffType.L_Dirt);
        for (var i = 0; i < terrain.TerrainTiles.Count; i++)
        {
            terrain.TerrainTiles[i].CliffLevel = 2 + (i / Size / 16 % 2);
        }

        using var made = new MadeMap();
        made.Put(terrain);
        made.Put(new MapPathingMap(MapPathingMapFormatVersion.v0)
        {
            Width = (Size - 1) * 4,
            Height = (Size - 1) * 4,
            Cells = [.. Enumerable.Repeat((PathingType)PathingRules.NotFloatable, (Size - 1) * (Size - 1) * 16)],
        });
        made.Put([.. Enumerable.Range(0, 5000).Select(at => new DoodadData
        {
            TypeId = "LTlt".FromRawcode(),
            Position = new System.Numerics.Vector3((at % 70 * 800) + 400, (at / 70 * 800) + 400, 0),
            Scale = System.Numerics.Vector3.One,
            State = DoodadState.Normal,
        })]);
        var number = made.Terrain.Drawn(GraphicsMode.De).Scene.Number;
        made.Terrain.Things(GraphicsMode.De);
        foreach (var tool in new[] { GroundTool.Raise, GroundTool.Paint, GroundTool.CliffUp })
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            const int Parts = 10;
            for (var part = 0; part < Parts; part++)
            {
                var at = new MapPoint(20000 + (part * 256), 20000);
                var tile = tool == GroundTool.Paint ? "Lgrs" : null;
                made.Terrain.Strokes.Go(new StrokeArgs((int)tool + 1, tool, [at], new Brush(BrushShape.Circle, 8, 1), tile));
                made.Map.State();
                number = made.Terrain.Since(number, GraphicsMode.De).Changes.Number;
            }

            output.WriteLine($"{tool}: {clock.ElapsedMilliseconds / Parts} ms a part");
            Assert.InRange(clock.ElapsedMilliseconds / Parts, 0, 2000);
        }
    }

    [InstallFact]
    public void A_page_that_is_too_far_behind_is_given_the_whole()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);

        var (changes, drawing) = map.Terrain.Since(5, GraphicsMode.Sd);

        Assert.Same(changes.Scene, drawing!.Scene);
        Assert.Empty(changes.Things); // they come with the scene
        Assert.Empty(changes.Gone);
    }

    [InstallFact]
    public void A_terrain_that_was_saved_elsewhere_meanwhile_is_not_edited()
    {
        using var made = new MadeMap(TestGame.Export);
        made.Put(Grids.Flat(33, 33));
        var points = new[] { new MapPoint(2000, 2000) };
        Assert.NotNull(made.Terrain.State.Ground);
        made.Put(Grids.Flat(65, 65));

        var refused = Assert.Throws<RefusedException>(
            () => made.Terrain.Strokes.Go(new StrokeArgs(1, GroundTool.Raise, points, new Brush(BrushShape.Circle, 3, 1))));

        Assert.Equal(MapError.ChangedOnDisk, refused.Code);
        Assert.Contains("war3map.w3e", refused.Message);
    }

    [InstallFact]
    public void Without_a_terrain_there_is_nothing_to_paint()
    {
        using var made = new MadeMap(TestGame.Export);
        var stroke = new StrokeArgs(1, GroundTool.Raise, [new MapPoint(0, 0)], One);

        Assert.Equal(TerrainError.NoTerrain, Assert.Throws<RefusedException>(() => made.Terrain.Strokes.Go(stroke)).Code);

        using var broken = new MadeMap(TestGame.Export);
        broken.Put(MapEnvironment.FileName, [1, 2, 3]);
        Assert.Equal(TerrainError.TerrainFile, Assert.Throws<RefusedException>(() => broken.Terrain.Strokes.Go(stroke)).Code);
    }

    [Theory]
    [InlineData(GroundTool.ShallowWater)]
    [InlineData(GroundTool.DeepWater)]
    public void Water_that_would_not_show_is_refused(GroundTool tool)
    {
        using var made = Land();
        Click(made, 1, GroundTool.CliffDownTwo, 5);
        var version = made.Map.VersionOf(made.Terrain);

        Assert.Equal(TerrainError.TooLow, Assert.Throws<RefusedException>(() => Click(made, 2, tool, 3)).Code);

        Assert.Equal((version, false), (made.Map.VersionOf(made.Terrain), made.Terrain.State.Ground!.Terrain.At(10, 10).IsWater));
    }

    [Fact]
    public void Cliff_up_goes_up_each_time_where_the_water_is_left()
    {
        using var made = Land();

        Click(made, 1, GroundTool.ShallowWater, 5);
        Click(made, 2, GroundTool.CliffUp, 2, keepWater: true);
        Assert.Equal((3, null), (LevelAt(made), made.Terrain.State.Grid!.WaterAt(1280, 1280)));
        Click(made, 3, GroundTool.CliffUp, 2, keepWater: true);

        Assert.Equal(4, LevelAt(made));
    }

    [Theory]
    [InlineData(GroundTool.CliffLevel, 1)]
    [InlineData(GroundTool.CliffUp, 2)]
    public void Ground_raised_out_of_the_water_is_land(GroundTool tool, int level)
    {
        using var made = Land();
        Click(made, 1, GroundTool.ShallowWater, 5);
        for (var stroke = 2; made.Terrain.State.Ground!.Terrain.At(10, 10).Height < 1.6f; stroke++)
        {
            Click(made, stroke, GroundTool.Raise, 3);
        }

        Assert.Null(made.Terrain.State.Grid!.WaterAt(1280, 1280));
        Click(made, 100, tool, 2);

        Assert.Equal(level, LevelAt(made));
    }

    [Theory]
    [InlineData(GroundTool.CliffDown, 1)]
    [InlineData(GroundTool.ShallowWater, 1)]
    [InlineData(GroundTool.DeepWater, 0)]
    [InlineData(GroundTool.CliffLevel, 2)]
    [InlineData(GroundTool.CliffUp, 3)]
    public void A_stroke_begun_in_a_lake_goes_by_the_level_of_the_land_however_deep_its_floor_is(GroundTool tool, int level)
    {
        using var made = Land();
        Click(made, 1, GroundTool.ShallowWater, 5);
        foreach (var stroke in Enumerable.Range(2, 5))
        {
            Click(made, stroke, GroundTool.Lower, 3);
        }

        Click(made, 7, tool, 3);

        Assert.Equal(level, LevelAt(made));
    }

    [Fact]
    public void Water_begun_in_a_lake_stands_as_high_as_the_lake()
    {
        using var made = Land();
        Click(made, 1, GroundTool.ShallowWater, 6);
        Click(made, 2, GroundTool.Raise, 4);
        Click(made, 3, GroundTool.DeepWater, 3);

        Assert.Equal(-89.6f, made.Terrain.State.Grid!.WaterAt(1280, 1280)!.Value, 2);
    }

    [Theory]
    [InlineData("war3map.doo", 0xCA)] // under a rock, whose pathing is in the map's
    [InlineData("war3map.w3i", 0xCE)] // outside the playable area
    public void A_stroke_keeps_the_pathing_that_comes_from_a_file_that_cannot_be_read(string name, byte cell)
    {
        using var made = new MadeMap(TestGame.Export) { GameFiles = new NoGameFiles() };
        made.Put(Grids.Flat(33, 33));
        made.Put(new MapPathingMap(MapPathingMapFormatVersion.v0)
        {
            Width = 128, Height = 128, Cells = [.. Enumerable.Repeat((PathingType)cell, 128 * 128)],
        });
        made.Put(name, [1, 2, 3]);

        made.Terrain.Strokes.Go(new StrokeArgs(1, GroundTool.Raise, [new MapPoint(2048, 2048)], new Brush(BrushShape.Circle, 3, 1)));

        Assert.Equal(0, made.Terrain.State.Ground!.Cells!.Count(now => now != cell));
    }

    [Fact]
    public void The_bend_of_a_ramp_follows_an_edit_two_corners_away()
    {
        using var made = new MadeMap(TestGame.Export) { GameFiles = new NoGameFiles() };
        var ground = Grids.Flat(17, 17);
        ground.CliffTypes.Add(CliffType.L_Dirt);
        made.Put(ground);
        made.Put(new MapPathingMap(MapPathingMapFormatVersion.v0) { Width = 64, Height = 64, Cells = [.. new PathingType[64 * 64]] });
        var state = made.Terrain.State;
        Go(1, GroundTool.ShallowWater, 5, 8, 8); // a lake from corner 4, 4 to 12, 12
        Go(2, GroundTool.Ramp, 1, 3.6f, 3.6f); // down into its corner
        state.PathingWith([]).All().CopyTo(state.Ground!.Cells!, 0); // the pathing of the whole map
        var (x, y) = (4 * 128f, 3.5f * 128f);
        var number = made.Terrain.Do(edit => ThingEdits.Place(
            edit, new PlaceArgs(ThingKind.Unit, "hfoo", 0, [new PlaceSpot(x, y, Variation: 0)], true)))[0];

        Go(3, GroundTool.DeepWater, 1, 4, 6); // or CliffUp

        Assert.Equal((state.Grid!.GroundAt(x, y), 0), (state.Things.Find(number)!.Position.Z, Wrong()));

        int Wrong() => state.PathingWith([]).All().Zip(state.Ground!.Cells!).Count(cell => cell.First != cell.Second);

        void Go(long stroke, GroundTool with, int size, float across, float up) => made.Terrain.Strokes.Go(new StrokeArgs(
            stroke, with, [new MapPoint(across * 128f, up * 128f)], new Brush(BrushShape.Square, size, 0)));
    }

    [Theory]
    [InlineData(4)]
    [InlineData(35)]
    public void Pathing_and_things_follow_the_ground_whatever_is_done_to_its_cliffs(int seed)
    {
        const int Across = 20;
        using var made = new MadeMap(TestGame.Export) { GameFiles = new NoGameFiles() };
        var ground = Grids.Flat(Across + 1, Across + 1);
        ground.CliffTypes.Add(CliffType.L_Dirt);
        made.Put(ground);
        made.Put(new MapPathingMap(MapPathingMapFormatVersion.v0)
        {
            Width = Across * 4, Height = Across * 4, Cells = [.. Enumerable.Repeat(PathingType.Water, Across * Across * 16)],
        });
        var state = made.Terrain.State;
        var spots = Enumerable.Range(0, Across * 2 * Across * 2)
            .Select(at => new PlaceSpot(((at % (Across * 2)) + 0.5f) * 64f, ((at / (Across * 2)) + 0.5f) * 64f, Variation: 0)).ToList();
        made.Terrain.Do(edit => ThingEdits.Place(edit, new PlaceArgs(ThingKind.Unit, "hfoo", 0, spots, true)));
        GroundTool[] tools = [GroundTool.CliffUp, GroundTool.CliffDown, GroundTool.Ramp, GroundTool.Ramp, GroundTool.ShallowWater, GroundTool.DeepWater];
        var random = new Random(seed);
        for (var stroke = 1; stroke <= 150; stroke++)
        {
            var (tool, size) = (tools[random.Next(tools.Length)], random.Next(1, 4));
            var at = new MapPoint(random.Next(2, Across - 1) * 128f, random.Next(2, Across - 1) * 128f);
            try
            {
                made.Terrain.Strokes.Go(new StrokeArgs(stroke, tool, [at], new Brush(BrushShape.Square, size, 0)));
            }
            catch (RefusedException refused) when (refused.Code is TerrainError.TooLow)
            {
                // Water begun by chance on land that has no level below it.
            }

            Assert.Equal(state.PathingWith([]).All(), state.Ground!.Cells!);
            Assert.All(state.Things.All.Values, thing =>
                Assert.Equal(state.Grid!.GroundAt(thing.Position.X, thing.Position.Y), thing.Position.Z, 0.5f));
        }
    }

    // Under a doodad of the map's own type, which nobody can tell any more that it blocks.
    [Fact]
    public void A_stroke_keeps_the_pathing_while_the_doodads_own_types_cannot_be_read()
    {
        using var made = new MadeMap(TestGame.Export) { GameFiles = new NoGameFiles() };
        made.Put(Grids.Flat(33, 33));
        made.Put(new MapPathingMap(MapPathingMapFormatVersion.v0)
        {
            Width = 128, Height = 128, Cells = [.. Enumerable.Repeat((PathingType)0xCA, 128 * 128)],
        });
        made.Put("war3map.w3d", [99, 0, 0, 0]);

        made.Terrain.Strokes.Go(new StrokeArgs(1, GroundTool.Raise, [new MapPoint(2048, 2048)], new Brush(BrushShape.Circle, 3, 1)));

        Assert.All(made.Terrain.State.Ground!.Cells!, cell => Assert.Equal(0xCA, cell));
        Assert.Contains(made.Terrain.Drawn(GraphicsMode.Sd).Scene.Problems, problem => problem.Contains("war3map.w3d"));
    }

    // Flat land of 20 by 20 tiles.
    private static MadeMap Land()
    {
        var made = new MadeMap(TestGame.Export) { GameFiles = new NoGameFiles() };
        var terrain = Grids.Flat(21, 21);
        terrain.TerrainTypes.Add(TerrainType.L_Dirt);
        terrain.CliffTypes.Add(CliffType.L_Dirt);
        made.Put(terrain);
        return made;
    }

    // Uses a tool once in the middle of it.
    private static void Click(MadeMap made, long stroke, GroundTool tool, int size, bool keepWater = false) => made.Terrain.Strokes.Go(
        new StrokeArgs(stroke, tool, [new MapPoint(1280, 1280)], new Brush(BrushShape.Circle, size, 1), KeepWater: keepWater));

    private static int LevelAt(MadeMap made) => made.Terrain.State.Ground!.Terrain.At(10, 10).CliffLevel;
}
