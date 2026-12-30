using MoonwellEditor.TerrainRules;
using War3Net.Build.Widget;

namespace MoonwellEditor.Terrain.Tests;

public sealed class TerrainClipTests
{
    private static readonly PasteParts All = new(true, true, true, true, true);

    [InstallFact]
    public void A_piece_of_the_ground_is_copied_turned_and_put_down_with_its_things_as_one_edit()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var (x, y) = map.OpenGround();
        var (column, row) = map.Ground.TileAt(x, y);
        map.Place(ThingKind.Unit, "hfoo", x + 128, y);
        var number = map.State.Things.All.Keys.Max();
        map.Stroke(GroundTool.Raise, new Brush(BrushShape.Square, 1, 20), map.At(column + 1, row));
        var raised = map.Corner(column + 1, row).Height;
        var drawn = new DrawnMap(map.Terrain, GraphicsMode.Sd);
        var count = map.State.Things.All.Count;
        var heights = map.Ground.Terrain.TerrainTiles.Select(corner => corner.Height).ToList();
        var cells = map.Cells.ToArray();
        var area = new CornerArea(column - 1, row - 1, column + 1, row + 1);

        var clip = TerrainClip.Of(map.State, new CopyThingsArgs([number], area)).Arranged(Arrangement.Left);

        var shown = map.Terrain.Clip(clip, GraphicsMode.Sd);
        Assert.Equal((3, 3, 1), (shown.Columns, shown.Rows, shown.Things.Count));
        Assert.Equal((0f, 128f, 0f), (MathF.Round(shown.Things[0].X, 2), shown.Things[0].Y, shown.Things[0].Z));
        var pasted = map.Do(edit => clip.Paste(edit, new PasteArgs(x + (10 * 128) + 5, y + 7, All)));

        Assert.Equal([number + 1], pasted);
        Assert.Equal((x + (10 * 128), y + 128), map.PlaceOf(pasted[0])); // east of the middle, turned to north of it
        Assert.Equal(raised, map.Corner(column + 10, row + 1).Height);
        drawn.Follow();
        drawn.AssertWhole();
        Assert.True(map.Map.Undo());
        Assert.Equal(count, map.State.Things.All.Count);
        Assert.Equal(heights, map.Ground.Terrain.TerrainTiles.Select(corner => corner.Height));
        Assert.Equal(cells, map.Cells);
        Assert.True(map.Map.Redo());
        Assert.Equal(raised, map.Corner(column + 10, row + 1).Height);
        Assert.Equal(count + 1, map.State.Things.All.Count);
        drawn.Follow();
        drawn.AssertWhole();
    }

    [InstallFact]
    public void A_piece_put_down_where_it_is_from_changes_nothing()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var (column, row) = map.Land(3);
        var (x, y) = map.At(column, row);
        var clip = TerrainClip.Of(map.State, new CopyThingsArgs([], new CornerArea(column - 1, row - 1, column + 1, row + 1)));

        map.Do(edit => { clip.Paste(edit, new PasteArgs(x, y, All)); });

        Assert.False(map.Map.State().CanUndo);
        Assert.False(map.Dirty);
    }

    [InstallFact]
    public void Only_the_parts_asked_for_are_put_down_and_nothing_outside_the_map()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var (column, row) = map.Land(8);
        map.Stroke(GroundTool.CliffUp, new Brush(BrushShape.Square, 2, 0), map.At(column, row));
        var (x, y) = map.At(column, row);
        var tree = map.Place(ThingKind.Destructable, "LTlt", x, y);
        var start = map.State.Things.All.First(thing => thing.Value.IsStart()).Key;
        var area = new CornerArea(column - 1, row - 1, column + 1, row + 1);
        var clip = TerrainClip.Of(map.State, new CopyThingsArgs([tree, start], area));
        Assert.Single(map.Terrain.Clip(clip, GraphicsMode.De).Things); // no start location
        var before = map.Corner(column + 6, row).CliffLevel;

        var none = map.Do(edit => clip.Paste(edit, new PasteArgs(x + (6 * 128), y, All with { Cliffs = false, Things = false })));

        Assert.Empty(none);
        Assert.Equal(before, map.Corner(column + 6, row).CliffLevel);
        map.Do(edit => { clip.Paste(edit, new PasteArgs(x + (6 * 128), y, All)); });
        Assert.Equal(3, map.Corner(column + 6, row).CliffLevel);
        var count = map.State.Things.All.Count;
        Assert.Empty(map.Do(edit => clip.Paste(edit, new PasteArgs(map.Ground.Terrain.Right + 4000, y, All))));
        Assert.Equal(count, map.State.Things.All.Count);
    }

    // The type of a cliff is that of the first of its corners that names one, so none that was there may stay.
    [InstallFact]
    public void A_copied_corner_that_names_no_cliff_type_names_none_where_it_is_put()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var (column, row) = map.Land(8);
        const int none = 15;
        map.Do(edit =>
        {
            edit.Corner((row * map.Ground.Columns) + column).CliffTexture = none;
            edit.Corner((row * map.Ground.Columns) + column + 1).CliffTexture = 1;
            foreach (var at in new[] { column + 5, column + 6 })
            {
                edit.Corner((row * map.Ground.Columns) + at).CliffTexture = 0;
            }
        });
        var clip = TerrainClip.Of(map.State, new CopyThingsArgs([], new CornerArea(column, row, column + 1, row + 1)));

        var (x, y) = map.At(column + 5, row);
        map.Do(edit => { clip.Paste(edit, new PasteArgs(x + 64, y + 64, All)); });

        Assert.Equal((none, 1), (map.Corner(column + 5, row).CliffTexture, map.Corner(column + 6, row).CliffTexture));
    }

    [InstallFact]
    public void A_copy_goes_to_another_map_with_its_tiles()
    {
        using var from = new EditedMap(InstallMaps.LostTemple);
        using var to = new EditedMap(InstallMaps.WarChasers);
        var tile = GameTypes.IdOf(from.Ground.Terrain.TerrainTypes[from.Corner(80, 80).Texture]);
        Assert.DoesNotContain(tile, to.Ground.Terrain.TerrainTypes.Select(GameTypes.IdOf));
        var clip = TerrainClip.Of(from.State, new CopyThingsArgs([], new CornerArea(80, 80, 82, 82)));

        to.Do(edit => { clip.Paste(edit, new PasteArgs(to.At(40, 40).X, to.At(40, 40).Y, All)); });

        Assert.Equal(tile, GameTypes.IdOf(to.Ground.Terrain.TerrainTypes[to.Corner(39, 39).Texture]));
    }

    // A destructable in the script has a state that keeps the game from making it: a trigger names it, not its copy.
    [InstallFact]
    public void A_copy_of_a_destructable_that_the_script_makes_is_the_games_unless_it_drops_items()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        var (x, y) = map.OpenGround();
        var tree = map.Place(ThingKind.Destructable, "LTlt", x, y);
        map.Do(edit => ThingEdits.Each(edit, [tree], thing => ((DoodadData)thing).State = 0));

        var clip = TerrainClip.Of(map.State, new CopyThingsArgs([tree]));
        var copy = map.Do(edit => clip.Paste(edit, new PasteArgs(x + 256, y, All)))[0];

        Assert.Equal(DoodadState.Normal, ((DoodadData)map.State.Things.Find(copy)!).State);
        Assert.Equal((x + 256, y), map.PlaceOf(copy));
    }
}
