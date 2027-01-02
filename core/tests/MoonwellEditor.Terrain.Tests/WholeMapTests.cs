using MoonwellEditor.Bridge;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Common.Extensions;
using War3Net.IO.Mpq;
using Xunit.Abstractions;

namespace MoonwellEditor.Terrain.Tests;

/// <summary>What World Editor's Advanced menu does, its dialogs for the map's size and tables, and the minimap.</summary>
public sealed class WholeMapTests(ITestOutputHelper output)
{
    private static readonly IReadOnlyDictionary<string, string> None = new Dictionary<string, string>();

    [InstallFact]
    public void A_tile_put_in_the_place_of_another_leaves_none_of_it()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var drawn = new DrawnMap(map.Terrain, GraphicsMode.De);
        IReadOnlyList<TypeUse> Uses() => map.Terrain.TilesetOf(GraphicsMode.Sd).Tiles;
        var uses = Uses();
        var (from, to) = (uses.MaxBy(use => use.Corners)!, uses.MinBy(use => use.Corners)!);
        var cells = map.Cells.ToArray();
        int Replace(string one, string other, bool swap, CornerArea? area = null) =>
            map.Do(edit => WholeGround.Replace(edit, new ReplaceTilesArgs(one, other, false, swap, area)));

        Assert.Equal(from.Corners, Replace(from.Id, to.Id, swap: false));

        Assert.Equal(0, Uses().Single(use => use.Id == from.Id).Corners);
        Assert.Equal(from.Corners + to.Corners, Uses().Single(use => use.Id == to.Id).Corners);
        Assert.Null(drawn.Follow().Scene);
        drawn.AssertWhole();
        Assert.Equal(0, Replace("Ldrt", to.Id, swap: false));
        Assert.True(map.Map.Undo());
        Assert.Equal(uses, Uses());
        Assert.Equal(cells, map.Cells);
        Assert.False(map.Dirty);
        Assert.Equal(from.Corners + to.Corners, Replace(from.Id, to.Id, swap: true));
        Assert.Equal((to.Corners, from.Corners), (Uses().Single(use => use.Id == from.Id).Corners, Uses().Single(use => use.Id == to.Id).Corners));
        Assert.InRange(Replace(from.Id, to.Id, swap: true, new CornerArea(40, 40, 60, 60)), 0, 21 * 21);
        Assert.Equal(TerrainError.NoType, Assert.Throws<RefusedException>(() => Replace("Zzzz", to.Id, swap: false)).Code);
    }

    [InstallTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_type_that_the_map_lists_twice_is_replaced_at_both_places(bool cliffs)
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        IReadOnlyList<TypeUse> Uses() => map.Terrain.TilesetOf(GraphicsMode.Sd) is var view && cliffs ? view.Cliffs : view.Tiles;
        var (first, second) = (Uses()[0], Uses()[1]);
        map.Do(edit =>
        {
            var ground = edit.State.NeedGround();
            var terrain = Copies.Of(ground.Terrain);
            if (cliffs)
            {
                terrain.CliffTypes.Add(terrain.CliffTypes[0]);
            }
            else
            {
                terrain.TerrainTypes.Add(terrain.TerrainTypes[0]);
            }

            edit.SetGround(ground with { Terrain = terrain });
            var corner = edit.Corner(terrain.TerrainTiles.FindIndex(each => (cliffs ? each.CliffTexture : each.Texture) == 0));
            (corner.Texture, corner.CliffTexture) = cliffs
                ? (corner.Texture, terrain.CliffTypes.Count - 1)
                : (terrain.TerrainTypes.Count - 1, corner.CliffTexture);
        });
        Assert.Equal(1, Uses()[^1].Corners);
        int Replace(string from, string to) =>
            map.Do(edit => WholeGround.Replace(edit, new ReplaceTilesArgs(from, to, cliffs, Swap: true)));

        Assert.Equal(first.Corners + second.Corners, Replace(first.Id, second.Id));

        Assert.Equal((second.Corners, first.Corners, 0), (Uses()[0].Corners, Uses()[1].Corners, Uses()[^1].Corners));
    }

    [InstallFact]
    public void Another_tileset_takes_every_tile_and_cliff_along_and_the_maps_info_names_it()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var drawn = new DrawnMap(map.Terrain, GraphicsMode.Sd);
        var before = map.Terrain.TilesetOf(GraphicsMode.Sd);
        var levels = map.Ground.Terrain.TerrainTiles.Select(corner => corner.CliffLevel).ToList();

        map.Do(edit => WholeGround.SetTileset(edit, WholeGround.Converted(map.State, "L")));

        var after = map.Terrain.TilesetOf(GraphicsMode.Sd);
        Assert.Equal("L", after.Tileset);
        Assert.Equal(Tilesets.Tiles(Tileset.LordaeronSummer), after.Tiles.Select(use => use.Id));
        Assert.Equal(["CLdi", "CLgr"], after.Cliffs.Select(use => use.Id));
        Assert.False(map.Ground.Terrain.IsCustomTileset);
        Assert.All(map.Ground.Terrain.TerrainTiles, corner => Assert.InRange(corner.Texture, 0, after.Tiles.Count - 1));
        Assert.Equal(levels, map.Ground.Terrain.TerrainTiles.Select(corner => corner.CliffLevel));
        Assert.NotNull(drawn.Follow().Scene);
        drawn.AssertWhole();
        Assert.Contains("war3map.w3i", map.Map.Save().Written);
        Assert.Equal(Tileset.LordaeronSummer, map.Saved("war3map.w3i", reader => reader.ReadMapInfo()).Tileset);

        Assert.True(map.Map.Undo());
        var undone = map.Terrain.TilesetOf(GraphicsMode.Sd);
        Assert.Equal(before.Tileset, undone.Tileset);
        Assert.Equal(before.Tiles, undone.Tiles);
        Assert.Equal(before.Cliffs, undone.Cliffs);
        Assert.Equal("I", ((char)map.State.Info!.Tileset).ToString());
        drawn.Follow();
        drawn.AssertWhole();
        Assert.Equal(
            TerrainError.NoType, Assert.Throws<RefusedException>(() => WholeGround.Converted(map.State, "?")).Code);
    }

    [InstallFact]
    public void The_graphics_modes_that_have_a_texture_are_told_of_each_tile_and_cliff_type()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var view = map.Terrain.TilesetOf(GraphicsMode.Sd);
        var tiles = view.AllTiles.ToDictionary(tile => tile.Id, tile => tile.Modes);

        // A tileset has the modes that all of its tiles have.
        Assert.All(view.Tilesets, kind => Assert.Equal(
            kind.Modes,
            Enum.GetValues<GraphicsMode>().Where(mode => kind.Tiles.Where(tiles.ContainsKey).All(id => tiles[id].Contains(mode)))));
        Assert.Equal(Enum.GetValues<GraphicsMode>(), tiles["Ldrt"]);
        Assert.Contains(view.AllTiles, tile => tile.Modes.Count > 0 && !tile.Modes.Contains(GraphicsMode.Sd));
        Assert.Contains(view.AllCliffs, cliff => cliff.Modes.Count > 0 && !cliff.Modes.Contains(GraphicsMode.Sd));
        Assert.Contains(view.AllCliffs, cliff => cliff.Modes.Contains(GraphicsMode.Sd));
    }

    [InstallFact]
    public void A_list_of_more_than_16_tiles_is_kept_in_the_newer_file()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var view = map.Terrain.TilesetOf(GraphicsMode.Sd);
        var tiles = view.Tiles.Select(use => use.Id).Concat(view.AllTiles.Select(tile => tile.Id)).Distinct().Take(20).ToList();
        var cliffs = view.Cliffs.Select(use => use.Id).ToList();
        var held = map.Ground.Terrain.TerrainTiles.Select(corner => corner.Texture).ToList();
        void Set(params TilesetPlan[] plans) => map.Do(edit => plans.ToList().ForEach(plan => WholeGround.SetTileset(edit, plan)));
        TerrainError Refused(TilesetPlan plan) => (TerrainError)Assert.Throws<RefusedException>(() => Set(plan)).Code;

        Set(new TilesetPlan(view.Tileset, tiles, cliffs, None, None));
        map.Do(edit => WholeGround.Replace(edit, new ReplaceTilesArgs(tiles[0], tiles[19], false, false)));
        map.Map.Save();

        var saved = map.Saved("war3map.w3e", reader => reader.ReadMapEnvironment());
        Assert.Equal(
            (MapEnvironmentFormatVersion.v12, true, 20), (saved.FormatVersion, saved.IsCustomTileset, saved.TerrainTypes.Count));
        Assert.Equal(held.Select(texture => texture == 0 ? 19 : texture), saved.TerrainTiles.Select(corner => corner.Texture));
        Assert.Equal(TerrainError.NoType, Refused(new TilesetPlan("L", ["Zzzz"], ["CLdi"], None, None)));
        Assert.Equal(TerrainError.TileCount, Refused(new TilesetPlan("L", ["Ldrt"], [], None, None)));
        Assert.Equal(
            TerrainError.TileCount,
            Refused(new TilesetPlan("L", [.. view.AllTiles.Take(65).Select(tile => tile.Id)], ["CLdi"], None, None)));
    }

    [InstallFact]
    public void Cliff_levels_move_with_the_water_and_stop_at_the_lowest()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var drawn = new DrawnMap(map.Terrain, GraphicsMode.De);
        IReadOnlyList<TerrainTile> Corners() => map.Ground.Terrain.TerrainTiles;
        var depths = Corners().Select(corner => corner.WaterHeight - corner.CliffLevel).ToList();
        var lowest = Corners().Min(corner => corner.CliffLevel);
        float Z() => map.State.Things.Find(1)!.Position.Z;
        var z = Z();
        var cells = map.Cells.ToArray();
        int Move(int by) => map.Do(edit => WholeGround.MoveCliffs(edit, new MoveCliffsArgs(by)));

        Assert.Equal(2, Move(2));

        Assert.Equal(lowest + 2, Corners().Min(corner => corner.CliffLevel));
        Assert.Equal(depths, Corners().Select(corner => corner.WaterHeight - corner.CliffLevel));
        Assert.Equal(z + 256, Z(), 1); // it stands on the ground still
        Assert.Equal(cells, map.Cells);
        drawn.Follow();
        drawn.AssertWhole();
        Assert.Equal(-(lowest + 2), Move(-9));
        Assert.Equal(0, Move(-1));
        Assert.True(map.Map.Undo());
        Assert.True(map.Map.Undo());
        Assert.False(map.Map.State().CanUndo);
        Assert.Equal(z, Z());
        Assert.False(map.Dirty);
    }

    [InstallFact]
    public void The_pathing_follows_water_that_cannot_go_up_as_far_as_the_ground()
    {
        using var map = new MadeMap();
        var terrain = Grids.Flat(5, 5);
        foreach (var corner in terrain.TerrainTiles)
        {
            // 1 is 128: the water of one half is shallow at the highest that it can be, and that of the other lower.
            (corner.CliffLevel, corner.Height, corner.IsWater) = (12, 0, true);
            corner.WaterHeight = 11;
        }

        for (var row = 0; row < 5; row++)
        {
            (terrain.At(4, row).WaterHeight, terrain.At(4, row).Height) = (14, 3);
        }

        map.Put(terrain);
        map.Put(new MapPathingMap(MapPathingMapFormatVersion.v0) { Width = 16, Height = 16, Cells = [.. Enumerable.Repeat((PathingType)0x11, 256)] });
        byte[] Cells() => map.Terrain.State.Ground!.Cells!;

        Assert.Equal(3, map.Terrain.Do(edit => WholeGround.MoveCliffs(edit, new MoveCliffsArgs(3))));

        // Only round the corners whose water stayed behind: what is kept of the others is what was there.
        Assert.Equal(0x11, Cells()[0]);
        Assert.NotEqual(0x11, Cells()[15]);
        Assert.True(map.Map.Undo());
        Assert.All(Cells(), cell => Assert.Equal(0x11, cell));
    }

    [InstallFact]
    public void Water_becomes_Outlands_abyss_with_the_tileset()
    {
        using var map = new MadeMap();
        var terrain = Grids.Flat(5, 5);
        (terrain.Tileset, terrain.IsCustomTileset) = (Tileset.LordaeronSummer, false);
        terrain.TerrainTypes.AddRange(Tilesets.Tiles(Tileset.LordaeronSummer).Select(id => (TerrainType)id.FromRawcode()));
        terrain.CliffTypes.AddRange(Tilesets.Cliffs(Tileset.LordaeronSummer).Select(id => (CliffType)id.FromRawcode()));
        foreach (var corner in terrain.TerrainTiles)
        {
            (corner.IsWater, corner.WaterHeight) = (true, 6);
        }

        map.Put(terrain);
        map.Put(new MapPathingMap(MapPathingMapFormatVersion.v0) { Width = 16, Height = 16, Cells = [.. Enumerable.Repeat((PathingType)0x08, 256)] });

        map.Terrain.Do(edit => WholeGround.SetTileset(edit, WholeGround.Converted(map.Terrain.State, "O")));

        Assert.All(map.Terrain.State.Ground!.Cells!, cell => Assert.Equal(0xCA, cell));
        Assert.True(map.Map.Undo());
        Assert.All(map.Terrain.State.Ground!.Cells!, cell => Assert.Equal(0x08, cell));
    }

    [InstallFact]
    public void Heights_are_reset_flat_or_by_chance_and_variations_leave_the_pathing_alone()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        IReadOnlyList<float> Heights() => [.. map.Ground.Terrain.TerrainTiles.Select(corner => corner.Height)];
        var before = Heights();
        void Reset(float height, float noise, CornerArea? area = null) =>
            map.Do(edit => { WholeGround.ResetHeights(edit, new ResetHeightsArgs(height, noise, area)); });

        Reset(64, 32, new CornerArea(40, 40, 60, 60));

        for (var index = 0; index < before.Count; index++)
        {
            var (column, row) = (index % map.Ground.Columns, index / map.Ground.Columns);
            var height = map.Ground.Terrain.TerrainTiles[index].Height;
            if (column is >= 40 and <= 60 && row is >= 40 and <= 60)
            {
                Assert.InRange(height, 0.25f, 0.75f);
            }
            else
            {
                Assert.Equal(before[index], height);
            }
        }

        Reset(0, 0);
        Assert.All(Heights(), height => Assert.Equal(0, height));
        Assert.True(map.Map.Undo());
        Assert.True(map.Map.Undo());
        Assert.Equal(before, Heights());
        Assert.False(map.Dirty);

        map.Cells[5000] ^= 0x02; // as another program could have painted it
        var cells = map.Cells.ToArray();
        Assert.Equal(before.Count, map.Do(edit => WholeGround.ResetVariations(edit, new AreaArgs())));
        Assert.Equal(cells, map.Cells);
    }

    [InstallFact]
    public void A_larger_map_keeps_every_things_place_and_a_smaller_one_drops_what_falls_outside()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var drawn = new DrawnMap(map.Terrain, GraphicsMode.Sd);
        var (old, bounds) = (map.Ground, MapBounds.Of(map.Ground.Terrain, map.State.Info)!);
        var margins = map.State.Info!.CameraBoundsComplements!;
        var cells = map.Cells.ToArray();
        IReadOnlyList<(string, float, float, float)> Things() =>
            [.. map.Terrain.Things(GraphicsMode.Sd).Select(thing => (thing.TypeId, thing.X, thing.Y, MathF.Round(thing.Z, 1)))];
        var things = Things();
        void Set(SetBoundsArgs args) => map.Do(edit => MapSize.Set(edit, args));

        Set(new SetBoundsArgs(32, 0, 0, 32, margins.Left + 32, margins.Bottom, margins.Right, margins.Top + 32));

        var terrain = map.Ground.Terrain;
        Assert.Equal((old.Columns + 32, old.Rows + 32), (map.Ground.Columns, map.Ground.Rows));
        Assert.Equal((old.Terrain.Left - 4096, old.Terrain.Bottom), (terrain.Left, terrain.Bottom));
        Assert.Equal(map.Ground.Columns * map.Ground.Rows, terrain.TerrainTiles.Count);
        Assert.Equal(old.Terrain.At(40, 50).Height, map.Corner(72, 50).Height);
        Assert.Equal(things, Things());
        Assert.Equal(bounds, MapBounds.Of(terrain, map.State.Info));
        Assert.Equal((map.Ground.Columns - 1) * (map.Ground.Rows - 1) * 16, map.Cells.Length);
        Assert.Equal(cells[(200 * old.CellsAcross) + 160], map.Cells[(200 * map.Ground.CellsAcross) + 160 + 128]);
        Assert.Equal(0xCE, map.Cells[0]);
        Assert.NotNull(drawn.Follow().Scene);
        drawn.AssertWhole();

        map.Map.Save();
        Assert.Equal(map.Ground.CellsAcross, (int)map.Saved("war3map.wpm", reader => reader.ReadMapPathingMap()).Width);
        var info = map.Saved("war3map.w3i", reader => reader.ReadMapInfo());
        Assert.Equal(margins.Left + 32, info.CameraBoundsComplements!.Left);
        Assert.Equal((int)terrain.Width - margins.Left - 32 - margins.Right, info.PlayableMapAreaWidth);
        Assert.True(map.Map.Undo());
        Assert.Same(old.Terrain, map.Ground.Terrain);
        Assert.Equal(cells, map.Cells);

        Set(new SetBoundsArgs(-64, 0, 0, 0, 0, margins.Bottom, margins.Right, margins.Top));
        Assert.True(Things().Count < things.Count);
        Assert.All(Things(), thing => Assert.True(thing.Item2 >= map.Ground.Terrain.Left));
        var starts = map.State.Things.All.Values.Where(thing => thing.IsStart()).Cast<War3Net.Build.Widget.UnitData>().ToList();
        Assert.Equal(things.Count(thing => thing.Item1 == "sloc"), starts.Count);
        Assert.All(starts, start => Assert.Equal(
            start.Position.X, map.State.Info!.Players.Single(player => player.Id == start.OwnerId).StartPosition.X));
        drawn.Follow();
        drawn.AssertWhole();
        Assert.True(map.Map.Undo());
        Assert.Equal(things, Things());
        drawn.Follow();
        drawn.AssertWhole();
        foreach (var bad in new[] { new SetBoundsArgs(5, 0, 0, 0, 0, 0, 0, 0), new SetBoundsArgs(0, 0, 0, 0, 90, 0, 60, 0) })
        {
            Assert.Equal(TerrainError.BadSize, Assert.Throws<RefusedException>(() => Set(bad)).Code);
        }
    }

    [InstallTheory]
    [InlineData(InstallMaps.LostTemple)]
    [InlineData(InstallMaps.Stromguarde)]
    [InlineData("Maps/ForsakenKingdom/Scenario/(1)SilverpineSprint.w3x")] // with 24 players
    public void The_minimap_gets_its_picture_and_World_Editors_marks(string path)
    {
        using var map = new EditedMap(path);
        var pixels = Enumerable.Range(0, 256 * 256).SelectMany(at => new byte[] { (byte)(at % 256), (byte)(at / 256), 40, 255 }).ToArray();
        static string Mark(PreviewIcon icon) => $"{icon.IconType} {icon.X} {icon.Y} {icon.Color.ToArgb():X}";
        var before = map.Saved("war3map.mmp", reader => reader.ReadMapPreviewIcons()).Icons.Select(Mark).Order().ToList();
        Assert.Equal(before, Minimap.MarksOf(map.State).Select(Mark).Order());

        map.Do(edit => Minimap.Set(edit, new SetMinimapArgs(pixels)));

        Assert.Contains("war3mapMap.blp", map.Map.Save().Written);
        var picture = map.Saved("war3mapMap.blp", reader => Textures.Decode(reader.ReadBytes((int)reader.BaseStream.Length)))!;
        Assert.Equal((256, 256), (picture.Width, picture.Height));
        var far = pixels.Zip(picture.Pixels).Max(pair => Math.Abs(pair.First - pair.Second));
        output.WriteLine($"The farthest colour is {far} off");
        Assert.InRange(far, 0, 24);
        Assert.Throws<RefusedException>(() => map.Do(edit => Minimap.Set(edit, new SetMinimapArgs([1, 2, 3]))));
        map.Map.Undo();
        Assert.True(map.Dirty);
    }

    // As World Editor, which makes both files anew each time it saves (3.0.1).
    [InstallFact]
    public void A_save_has_the_minimap_as_the_map_is_then()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var pixels = Enumerable.Repeat((byte)90, 256 * 256 * 4).ToArray();
        map.Do(edit => edit.SetInfo(info => info.MapName = "Another"));
        Assert.False(map.Terrain.MinimapIsOld());
        var (number, start) = map.State.Things.All.First(thing => thing.Value.IsStart());
        map.Do(edit => ThingEdits.Move(edit, new MoveArgs([new ThingSpot(number, start.Position.X + 512, start.Position.Y)])));
        Assert.True(map.Terrain.MinimapIsOld());

        // The marks are right without the page, which makes the picture.
        var written = map.Map.Save().Written;
        Assert.Contains("war3map.mmp", written);
        Assert.DoesNotContain("war3mapMap.blp", written);
        var marks = map.Saved("war3map.mmp", reader => reader.ReadMapPreviewIcons()).Icons;
        Assert.Equal(Minimap.MarksOf(map.State).Select(mark => (mark.X, mark.Y)), marks.Select(mark => (mark.X, mark.Y)));
        Assert.True(map.Terrain.MinimapIsOld());
        Assert.False(map.Dirty);

        map.Stroke(GroundTool.Raise, new Brush(BrushShape.Circle, 3, 1), map.At(80, 80));
        map.Terrain.KeepMinimap(new SetMinimapArgs(pixels));
        written = map.Map.Save().Written;
        Assert.Contains("war3mapMap.blp", written);
        Assert.DoesNotContain("war3map.mmp", written);

        // It is no edit of its own: the first undo has the stroke, and the ground is another one than the picture's again.
        var height = map.Corner(80, 80).Height;
        Assert.True(map.Map.Undo());
        Assert.NotEqual(height, map.Corner(80, 80).Height);
        Assert.True(map.Terrain.MinimapIsOld());
    }

    [InstallFact]
    public void A_picture_made_before_a_type_looked_another_way_is_old_after_the_save_too()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var pixels = new byte[ToolRules.MinimapSize * ToolRules.MinimapSize * 4];
        var objects = map.Map.Part<ObjectsPart>();
        var tree = map.State.Things.All.Values.Select(each => each.TypeId.ToRawcode())
            .First(type => objects.NameOf(ObjectKind.Destructable, type) != null);
        map.Stroke(GroundTool.Raise, new Brush(BrushShape.Circle, 3, 1), map.At(80, 80));
        map.Terrain.KeepMinimap(new SetMinimapArgs(pixels));

        objects.Set(ObjectKind.Destructable, tree, [new NewValue("bvcr", 0, "20")]);
        map.Map.Save();
        Assert.True(map.Terrain.MinimapIsOld());

        map.Terrain.KeepMinimap(new SetMinimapArgs(pixels));
        map.Map.Save();
        Assert.False(map.Terrain.MinimapIsOld());
    }

    [InstallFact]
    public void A_picture_for_a_save_that_did_not_come_is_not_left_once_the_map_is_as_on_disk()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var pixels = new byte[ToolRules.MinimapSize * ToolRules.MinimapSize * 4];
        var own = map.State.Minimap;

        map.Stroke(GroundTool.Raise, new Brush(BrushShape.Circle, 3, 1), map.At(80, 80));
        map.Terrain.KeepMinimap(new SetMinimapArgs(pixels));
        Array.Fill(pixels, (byte)7);
        map.Terrain.KeepMinimap(new SetMinimapArgs(pixels));
        Assert.NotEqual(own, map.State.Minimap);
        Assert.True(map.Map.Undo());

        Assert.Equal(own, map.State.Minimap);
        Assert.False(map.Dirty);

        // And one that comes too late, when nothing is edited any more, is not kept.
        map.Terrain.KeepMinimap(new SetMinimapArgs(pixels));
        Assert.False(map.Dirty);
        Assert.Empty(map.Map.Save().Written);
    }

    [InstallFact]
    public void Marks_that_cannot_be_written_are_left_as_they_are()
    {
        using var source = TempMap.OfInstall(InstallMaps.LostTemple);
        var before = MapStore.Open(source.Map);
        var names = before.Sizes().Keys.Where(name => name.StartsWith("war3map", StringComparison.OrdinalIgnoreCase)).ToList();
        var path = Path.Combine(source.Folder, "german.w3x");
        using (var file = File.Create(path))
        {
            var files = names.Select(name => MpqFile.New(
                new MemoryStream(before.Read(name)!), name, name == "war3map.mmp" ? (MpqLocale)0x407 : MpqLocale.Neutral));
            MpqArchive.Create(file, files, new MpqArchiveCreateOptions(), leaveOpen: true).Dispose();
        }

        var map = MadeMap.Open(MapStore.Open(path), TestGame.Install, TestGame.Files);
        var terrain = map.Part<TerrainPart>();
        var (number, start) = terrain.State.Things.All.First(thing => thing.Value.IsStart());
        terrain.Do(edit => ThingEdits.Move(edit, new MoveArgs([new ThingSpot(number, start.Position.X + 512, start.Position.Y)])));

        Assert.False(terrain.MinimapIsOld());
        var written = map.Save().Written;

        Assert.Contains("war3mapUnits.doo", written);
        Assert.DoesNotContain("war3map.mmp", written);
    }

    [InstallFact]
    public void A_picture_that_the_author_imported_for_the_minimap_stays()
    {
        using var made = new MadeMap();
        made.Put(Grids.Flat(33, 33));
        made.Put("war3map.imp", ImportList.Changed(null, [], ["war3mapMap.blp"])!);
        made.Terrain.Strokes.Go(new StrokeArgs(1, GroundTool.Raise, [new MapPoint(2000, 2000)], new Brush(BrushShape.Circle, 3, 1)));

        Assert.True(made.Map.State().Dirty);
        Assert.False(made.Terrain.MinimapIsOld());
    }

    [InstallFact]
    public void Item_tables_and_random_groups_are_written_to_the_info()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var before = MapTables.Of(map.State.Info);
        var table = new ItemTable(7, "Boss", [new DropSet([new Chance("ratf", 60), new Chance("YkI3", 40)])]);
        var group = new RandomGroup(
            3, "Camp", [GroupPosition.Unit, GroupPosition.Item], [new GroupLine(50, ["nfsp", "ratf"]), new GroupLine(50, ["ngna"])]);
        void Set(params ItemTable[] tables) => map.Do(edit => MapTables.Set(edit, new MapTables(tables, [group])));

        Set(table);
        map.Map.Save();

        var info = map.Saved("war3map.w3i", reader => reader.ReadMapInfo());
        var items = Assert.Single(info.RandomItemTables!);
        Assert.Equal((7, "Boss", 2), (items.Index, items.Name, Assert.Single(items.ItemSets).Items.Count));
        var units = Assert.Single(info.RandomUnitTables!);
        Assert.Equal([WidgetType.Unit, WidgetType.Item], units.Types);
        Assert.Equal(["nfsp".FromRawcode(), "ratf".FromRawcode()], units.UnitSets[0].UnitIds);
        Assert.Equal(["ngna".FromRawcode(), 0], units.UnitSets[1].UnitIds);
        Assert.Equal(["ngna", ""], MapTables.Of(info).Groups[0].Lines[1].Ids);
        Assert.True(map.Map.Undo());
        Assert.Equal(before.Items.Count, MapTables.Of(map.State.Info).Items.Count);
        var bad = table with { Sets = [new DropSet([new Chance("abc", 1)])] };
        Assert.Equal(TerrainError.NoType, Assert.Throws<RefusedException>(() => Set(bad)).Code);
    }

    [Theory]
    [InlineData("war3map.w3i")]
    [InlineData("war3map.wpm")]
    [InlineData("war3map.shd")]
    public void A_map_grows_only_when_all_its_files_can_be_written(string german)
    {
        using var source = TempMap.Of("small-terrain");
        var terrain = OpenedWith(german, source);

        var refused = Assert.Throws<RefusedException>(
            () => terrain.Do(edit => MapSize.Set(edit, new SetBoundsArgs(16, 20, 0, 0, 1, 1, 0, 0))));

        Assert.Equal(TerrainError.TerrainFile, refused.Code);
    }

    [Theory]
    [InlineData("war3map.w3i")]
    [InlineData("war3map.w3e")]
    public void A_map_with_a_file_that_is_read_only_still_shows(string german)
    {
        using var source = TempMap.Of("small-terrain");

        Assert.Equal(17, OpenedWith(german, source).Drawn(GraphicsMode.Sd).Scene.Columns);
    }

    // The files of a map in an archive, one of them under the German locale.
    private static TerrainPart OpenedWith(string german, TempMap source)
    {
        var before = MapStore.Open(source.Map);
        var path = Path.Combine(source.Root, "german.w3x");
        using (var file = File.Create(path))
        {
            var files = before.Sizes().Keys.Where(name => name.StartsWith("war3map", StringComparison.OrdinalIgnoreCase)).ToList()
                .Select(name => MpqFile.New(new MemoryStream(before.Read(name)!), name, name == german ? (MpqLocale)0x407 : MpqLocale.Neutral));
            MpqArchive.Create(file, files, new MpqArchiveCreateOptions(), leaveOpen: true).Dispose();
        }

        return MadeMap.Open(MapStore.Open(path), TestGame.Export, new NoGameFiles()).Part<TerrainPart>();
    }
}
