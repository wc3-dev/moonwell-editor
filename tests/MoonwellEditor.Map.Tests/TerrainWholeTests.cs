using MoonwellEditor.Files;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Map.Tests;

/// <summary>World Editor's Advanced menu, its map size dialog and its item tables and random groups.</summary>
public sealed class TerrainWholeTests(ITestOutputHelper output)
{
    [Fact]
    public void A_tile_replaced_is_gone_and_undo_brings_it_back_with_the_pathing()
    {
        if (EditedMap.Open(InstallMaps.LostTemple, output) is not var (folder, _, session, editor))
        {
            return;
        }

        using (folder)
        {
            var uses = editor.TilesetOf("sd").Tiles;
            var (from, to) = (uses.MaxBy(use => use.Corners)!, uses.MinBy(use => use.Corners)!);
            var cells = editor.Cells.ToArray();

            var changed = editor.ReplaceTiles(from.Id, to.Id, swap: false);

            Assert.Equal(from.Corners, changed);
            var after = editor.TilesetOf("sd").Tiles;
            Assert.Equal(0, after.Single(use => use.Id == from.Id).Corners);
            Assert.Equal(from.Corners + to.Corners, after.Single(use => use.Id == to.Id).Corners);
            var redrawn = editor.Redrawn("sd").Ground;
            Assert.True(redrawn.Columns > 0);
            Assert.Equal(0, editor.ReplaceTiles("Zzzz", to.Id, swap: false));

            Assert.True(session.Undo());
            Assert.Equal(uses, editor.TilesetOf("sd").Tiles);
            Assert.Equal(cells, editor.Cells);
            Assert.False(session.Dirty);
        }
    }

    [Fact]
    public void Another_tileset_converts_every_tile_and_cliff_and_the_info_names_it()
    {
        if (EditedMap.Open(InstallMaps.LostTemple, output) is not var (folder, store, session, editor))
        {
            return;
        }

        using (folder)
        {
            var edited = new EditedMap(folder, store, session, editor);
            var before = editor.TilesetOf("sd");
            var levels = editor.Terrain.TerrainTiles.Select(corner => corner.CliffLevel).ToList();

            editor.SetTileset(editor.Converted("L"));

            var after = editor.TilesetOf("sd");
            Assert.Equal("L", after.Tileset);
            Assert.Equal(Tilesets.Tiles(Tileset.LordaeronSummer), after.Tiles.Select(use => use.Id));
            Assert.Equal(["CLdi", "CLgr"], after.Cliffs.Select(use => use.Id));
            Assert.False(editor.Terrain.IsCustomTileset);
            Assert.All(editor.Terrain.TerrainTiles, corner => Assert.InRange(corner.Texture, 0, after.Tiles.Count - 1));
            Assert.Equal(levels, editor.Terrain.TerrainTiles.Select(corner => corner.CliffLevel));
            Assert.True(editor.Redrawn("sd").Ground.Tiles);
            Assert.Contains("war3map.w3i", session.Save().Written);
            Assert.Equal(Tileset.LordaeronSummer, edited.Saved("war3map.w3i", reader => reader.ReadMapInfo()).Tileset);

            Assert.True(session.Undo());
            after = editor.TilesetOf("sd");
            Assert.Equal(before.Tileset, after.Tileset);
            Assert.Equal(before.Tiles, after.Tiles);
            Assert.Equal(before.Cliffs, after.Cliffs);
        }
    }

    [Fact]
    public void A_list_of_more_than_16_tiles_is_kept_in_the_newer_file()
    {
        if (EditedMap.Open(InstallMaps.LostTemple, output) is not var (folder, store, session, editor))
        {
            return;
        }

        using (folder)
        {
            var edited = new EditedMap(folder, store, session, editor);
            var view = editor.TilesetOf("sd");
            var tiles = view.Tiles.Select(use => use.Id)
                .Concat(view.AllTiles.Select(tile => tile.Id)).Distinct().Take(20).ToList();
            var none = new Dictionary<string, string>();
            var held = editor.Terrain.TerrainTiles.Select(corner => corner.Texture).ToList();

            editor.SetTileset(new TilesetEdit(view.Tileset, tiles, view.Cliffs.Select(use => use.Id).ToList(), none, none));
            editor.ReplaceTiles(tiles[0], tiles[19], swap: false);
            session.Save();

            var saved = edited.Saved("war3map.w3e", reader => reader.ReadMapEnvironment());
            Assert.Equal((MapEnvironmentFormatVersion.v12, true, 20), (saved.FormatVersion, saved.IsCustomTileset, saved.TerrainTypes.Count));
            Assert.Equal(held.Select(texture => texture == 0 ? 19 : texture), saved.TerrainTiles.Select(corner => corner.Texture));
            Assert.Throws<ArgumentException>(() => editor.SetTileset(new TilesetEdit("L", ["Zzzz"], ["CLdi"], none, none)));
            Assert.Throws<ArgumentException>(() => editor.SetTileset(new TilesetEdit("L", ["Ldrt"], [], none, none)));
        }
    }

    [Fact]
    public void Cliff_levels_move_together_with_the_water_and_stop_at_the_lowest()
    {
        if (EditedMap.Open(InstallMaps.LostTemple, output) is not var (folder, _, session, editor))
        {
            return;
        }

        using (folder)
        {
            var corners = editor.Terrain.TerrainTiles;
            var depth = corners.Select(corner => corner.WaterHeight - corner.CliffLevel).ToList();
            var lowest = corners.Min(corner => corner.CliffLevel);
            var tree = editor.Doodads!.Doodads[0];
            var z = tree.Position.Z;

            Assert.Equal(2, editor.AdjustCliffs(2));

            Assert.Equal(lowest + 2, corners.Min(corner => corner.CliffLevel));
            Assert.Equal(depth, corners.Select(corner => corner.WaterHeight - corner.CliffLevel));
            Assert.Equal(z + 256, tree.Position.Z, 1); // it stands on the ground still
            Assert.Equal(-(lowest + 2), editor.AdjustCliffs(-9));
            Assert.True(session.Undo());
            Assert.True(session.Undo());
            Assert.Equal(z, tree.Position.Z);
            Assert.False(session.Dirty);
        }
    }

    [Fact]
    public void Heights_reset_flat_or_by_chance_within_an_area()
    {
        if (EditedMap.Open(InstallMaps.LostTemple, output) is not var (folder, _, session, editor))
        {
            return;
        }

        using (folder)
        {
            var corners = editor.Terrain.TerrainTiles;
            var columns = (int)editor.Terrain.Width + 1;
            var before = corners.Select(corner => corner.Height).ToList();

            editor.ResetHeights(64, 32, new CornerArea(40, 40, 60, 60));

            for (var index = 0; index < corners.Count; index++)
            {
                var (column, row) = (index % columns, index / columns);
                if (column is >= 40 and <= 60 && row is >= 40 and <= 60)
                {
                    Assert.InRange(corners[index].Height, 0.25f, 0.75f);
                }
                else
                {
                    Assert.Equal(before[index], corners[index].Height);
                }
            }

            editor.ResetHeights(0, 0);
            Assert.All(corners, corner => Assert.Equal(0, corner.Height));
            Assert.True(session.Undo());
            Assert.True(session.Undo());
            Assert.Equal(before, corners.Select(corner => corner.Height));
            Assert.False(session.Dirty);
        }
    }

    [Fact]
    public void A_larger_map_keeps_every_things_place_and_a_smaller_one_drops_what_falls_outside()
    {
        if (EditedMap.Open(InstallMaps.LostTemple, output) is not var (folder, store, session, editor))
        {
            return;
        }

        using (folder)
        {
            var edited = new EditedMap(folder, store, session, editor);
            var (terrain, bounds) = (editor.Terrain, editor.Bounds!);
            var (width, height, left, bottom) = (terrain.Width, terrain.Height, terrain.Left, terrain.Bottom);
            var cells = editor.Cells.ToArray();
            var things = editor.Things("sd").Select(thing => (thing.TypeId, thing.X, thing.Y, MathF.Round(thing.Z, 1))).ToList();
            var corner = terrain.TerrainTiles[(50 * ((int)width + 1)) + 40];

            editor.SetBounds(new BoundsEdit(32, 0, 0, 32, bounds.Left + 32, bounds.Bottom, bounds.Right, bounds.Top + 32));

            Assert.Equal((width + 32, height + 32, left - 4096, bottom), (terrain.Width, terrain.Height, terrain.Left, terrain.Bottom));
            Assert.Equal((terrain.Width + 1) * (terrain.Height + 1), (uint)terrain.TerrainTiles.Count);
            Assert.Equal(corner.Height, terrain.TerrainTiles[(50 * ((int)terrain.Width + 1)) + 72].Height);
            Assert.Equal(things, editor.Things("sd").Select(thing => (thing.TypeId, thing.X, thing.Y, MathF.Round(thing.Z, 1))));
            Assert.Equal(bounds.Playable, editor.Bounds!.Playable);
            Assert.Equal(bounds.Camera, editor.Bounds.Camera);
            Assert.Equal((int)(terrain.Width * terrain.Height * 16), editor.Cells.Count);
            Assert.Equal(cells[(200 * width * 4) + 160], editor.Cells[(int)((200 * terrain.Width * 4) + 160 + 128)]);
            Assert.Equal(0xCE, editor.Cells[0]);
            Assert.True(editor.Redrawn("sd").Ground.Tiles);

            session.Save();
            Assert.Equal(terrain.Width * 4, edited.Saved("war3map.wpm", reader => reader.ReadMapPathingMap()).Width);
            var info = edited.Saved("war3map.w3i", reader => reader.ReadMapInfo());
            Assert.Equal(bounds.Left + 32, info.CameraBoundsComplements!.Left);
            Assert.Equal((int)terrain.Width - bounds.Left - 32 - bounds.Right, info.PlayableMapAreaWidth);
            Assert.True(session.Undo());
            Assert.Equal((width, height, left), (terrain.Width, terrain.Height, terrain.Left));
            Assert.Same(corner, terrain.TerrainTiles[(50 * ((int)width + 1)) + 40]);
            Assert.Equal(cells, editor.Cells);

            editor.SetBounds(new BoundsEdit(-64, 0, 0, 0, 0, bounds.Bottom, bounds.Right, bounds.Top));
            Assert.True(editor.Things("sd").Count < things.Count);
            Assert.All(editor.Things("sd"), thing => Assert.True(thing.X >= terrain.Left));
            var starts = things.Count(thing => thing.TypeId == "sloc");
            Assert.Equal(starts, editor.Things("sd").Count(thing => thing.Kind == ThingKind.StartLocation));
            Assert.All(
                editor.Units!.Units.Where(unit => unit.TypeId == "sloc".FromRawcode()),
                unit => Assert.Equal(unit.Position.X, editor.Info!.Players.Single(player => player.Id == unit.OwnerId).StartPosition.X));
            Assert.True(session.Undo());
            Assert.Equal(things, editor.Things("sd").Select(thing => (thing.TypeId, thing.X, thing.Y, MathF.Round(thing.Z, 1))));
            Assert.Throws<ArgumentException>(() => editor.SetBounds(new BoundsEdit(5, 0, 0, 0, 0, 0, 0, 0)));
            Assert.Throws<ArgumentException>(() => editor.SetBounds(new BoundsEdit(0, 0, 0, 0, 90, 0, 60, 0)));
        }
    }

    [Theory]
    [InlineData(InstallMaps.LostTemple)]
    [InlineData(InstallMaps.Stromguarde)]
    public void The_minimap_gets_its_picture_and_World_Editors_marks(string map)
    {
        if (EditedMap.Open(map, output) is not var (folder, store, session, editor))
        {
            return;
        }

        using (folder)
        {
            var edited = new EditedMap(folder, store, session, editor);
            var pixels = Enumerable.Range(0, 256 * 256).SelectMany(at => new byte[] { (byte)(at % 256), (byte)(at / 256), 40, 255 }).ToArray();
            string Mark(PreviewIcon icon) => $"{icon.IconType} {icon.X} {icon.Y} {icon.Color.ToArgb():X}";
            var before = edited.Saved("war3map.mmp", reader => reader.ReadMapPreviewIcons()).Icons.Select(Mark).Order().ToList();
            Assert.Equal(before, editor.MinimapMarks().Select(Mark).Order());

            editor.SetMinimap(pixels);
            Assert.Contains("war3mapMap.blp", session.Save().Written);

            var picture = MoonwellEditor.Assets.Textures.Decode(MapStore.Open(store.Path).Read("war3mapMap.blp")!)!;
            Assert.Equal((256, 256), (picture.Width, picture.Height));
            var far = Enumerable.Range(0, pixels.Length).Max(at => Math.Abs(pixels[at] - picture.Pixels[at]));
            output.WriteLine($"The farthest colour is {far} off");
            Assert.InRange(far, 0, 24);
        }
    }

    [Fact]
    public void Item_tables_and_random_groups_are_written_to_the_info()
    {
        if (EditedMap.Open(InstallMaps.LostTemple, output) is not var (folder, store, session, editor))
        {
            return;
        }

        using (folder)
        {
            var edited = new EditedMap(folder, store, session, editor);
            var before = editor.Tables();
            var table = new ItemTable(7, "Boss", [new DropSet([new Chance("ratf", 60), new Chance("YkI3", 40)])]);
            var group = new RandomGroup(3, "Camp", ["Unit", "Item"], [new GroupLine(50, ["nfsp", "ratf"]), new GroupLine(50, ["ngna", ""])]);

            editor.SetTables(new MapTables([table], [group]));
            session.Save();

            var info = edited.Saved("war3map.w3i", reader => reader.ReadMapInfo());
            var items = Assert.Single(info.RandomItemTables!);
            Assert.Equal((7, "Boss", 2), (items.Index, items.Name, Assert.Single(items.ItemSets).Items.Count));
            var units = Assert.Single(info.RandomUnitTables!);
            Assert.Equal([WidgetType.Unit, WidgetType.Item], units.Types);
            Assert.Equal(["nfsp".FromRawcode(), "ratf".FromRawcode()], units.UnitSets[0].UnitIds);
            Assert.True(session.Undo());
            Assert.Equal(before.Items.Count, editor.Tables().Items.Count);
            Assert.Throws<ArgumentException>(() => editor.SetTables(new MapTables([table with { Sets = [new DropSet([new Chance("abc", 1)])] }], [])));
        }
    }
}
