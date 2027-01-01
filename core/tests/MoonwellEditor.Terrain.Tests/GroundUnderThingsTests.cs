using System.Numerics;
using MoonwellEditor.Bridge;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Environment;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain.Tests;

/// <summary>
/// What stays where the ground becomes another one, here on a map of 8192 by 8192 from 0, 0, all of grass. All of it was tried in World
/// Editor 3.0.1 (2026-12-30).
/// </summary>
public sealed class GroundUnderThingsTests : IDisposable
{
    private const string Grass = "Lgrs", Bricks = "Klgb", Footman = "hfoo", Farm = "hhou";

    // The corner the brush is around, and the middle of the cliff to the west and to the east of what it raises there.
    private const float Middle = 3840, West = 3520, East = 4160;

    private static readonly Brush Three = new(BrushShape.Square, 3, 1);

    private readonly MadeMap _map = new();
    private readonly int _start;

    public GroundUnderThingsTests()
    {
        var terrain = Grids.Flat(65, 65);
        terrain.TerrainTypes.AddRange([(TerrainType)Grass.FromRawcode(), (TerrainType)Bricks.FromRawcode()]);
        terrain.CliffTypes.Add((CliffType)"CLgr".FromRawcode());
        _map.Put(terrain);
        _map.Put(new MapPathingMap(MapPathingMapFormatVersion.v0)
        {
            Width = 256,
            Height = 256,
            Cells = [.. Enumerable.Repeat((PathingType)0x40, 256 * 256)],
        });

        // A map without players has none to start anywhere, but this one can be moved.
        _map.Put(new UnitData { TypeId = "sloc".FromRawcode(), Position = new Vector3(1024, 1024, 0), Scale = Vector3.One });
        _start = Assert.Single(State.Things.All.Keys);
    }

    private TerrainState State => _map.Terrain.State;

    // All but the start location.
    private IEnumerable<int> Things => State.Things.All.Keys.Where(number => number != _start).Order();

    public void Dispose() => _map.Dispose();

    // The digits say whether it stays on the side of a cliff, in deep and in shallow water, on ground that is not built on and in the
    // boundary.
    [InstallTheory]
    [InlineData(ThingKind.Unit, Footman, "00110")]
    [InlineData(ThingKind.Unit, "nmyr", "01110")]
    [InlineData(ThingKind.Unit, "hgry", "11110")]
    [InlineData(ThingKind.Unit, Farm, "00000")]
    [InlineData(ThingKind.Unit, "ncnt", "11110")]
    [InlineData(ThingKind.Unit, "bDNR", "11110")]
    [InlineData(ThingKind.Item, "ratf", "00110")]
    [InlineData(ThingKind.Destructable, "LTlt", "01111")]
    [InlineData(ThingKind.Destructable, "LTbr", "11111")]
    [InlineData(ThingKind.Doodad, "LRrk", "11111")]
    [InlineData(ThingKind.Doodad, "DOch", "10011")]
    [InlineData(ThingKind.Doodad, "DObh", "00011")]
    [InlineData(ThingKind.StartLocation, "sloc", "11111")]
    public void A_stroke_takes_what_the_ground_is_barred_to_then(ThingKind kind, string type, string stays)
    {
        var strokes = new[]
        {
            (West, GroundTool.CliffUp, null), (Middle, GroundTool.DeepWater, null), (Middle, GroundTool.ShallowWater, null),
            (Middle, GroundTool.Paint, Bricks), (Middle, GroundTool.Boundary, (string?)null),
        };

        Assert.Equal(stays, string.Concat(strokes.Index().Select(each =>
        {
            var (at, tool, tile) = each.Item;
            var thing = Place(kind, type, at);
            var before = State.Need(thing);
            Stroke(each.Index, tool, tile, true, Middle);
            var left = State.Things.Find(thing) != null;

            Assert.True(_map.Map.Undo());
            Assert.Same(before, State.Need(thing));
            Assert.All(State.Ground!.Terrain.TerrainTiles, corner => Assert.Equal((2, 0, false), (corner.CliffLevel, corner.Texture, corner.IsWater)));
            Assert.True(_map.Map.Undo());
            return left ? '1' : '0';
        })));
    }

    [InstallFact]
    public void It_says_what_will_go_and_takes_what_it_leaves_so_at_its_end()
    {
        var (first, second, on) = (Place(ThingKind.Unit, Footman, East), Place(ThingKind.Unit, Farm, East + 512), Place(ThingKind.Unit, Farm, Middle));

        Assert.Equal([first], Stroke(1, GroundTool.CliffUp, null, false, Middle));
        Assert.Equal([second], Stroke(1, GroundTool.CliffUp, null, false, Middle + 128, Middle + 256, Middle + 384, Middle + 512));
        Assert.Equal([first, second, on], Things);
        Assert.Empty(Stroke(1, GroundTool.CliffUp, null, true));

        Assert.Equal([first, on], Things);
        Assert.True(_map.Map.Undo());
        Assert.Equal([first, second, on], Things);
        Assert.All(State.Ground!.Terrain.TerrainTiles, corner => Assert.Equal(2, corner.CliffLevel));
        Assert.True(_map.Map.Redo());
        Assert.Equal([first, on], Things);
    }

    // World Editor takes these too when the brush comes near. But it does not let them come to stand so, as "Allow overlap" does.
    [InstallFact]
    public void What_stands_in_something_else_stays_and_so_does_what_stood_badly_elsewhere()
    {
        var farms = new[] { Place(ThingKind.Unit, Farm, Middle), Place(ThingKind.Unit, Farm, Middle + 64) };
        var far = Place(ThingKind.Unit, Farm, 1024);
        State.Ground!.Cells![State.Ground.CellAt(1024, Middle)!.Value] = 0x48;

        Stroke(1, GroundTool.CliffUp, null, true, Middle);

        Assert.Equal([.. farms, far], Things);
    }

    // A bench is itself in the pathing, as what nothing walks on.
    [InstallFact]
    public void Ground_that_stays_open_takes_no_doodad_and_nothing_beside_it()
    {
        var (bench, footman) = (Place(ThingKind.Doodad, "DObh", Middle), Place(ThingKind.Unit, Footman, Middle));

        Stroke(1, GroundTool.CliffUp, null, true, Middle);
        Stroke(2, GroundTool.Raise, null, true, Middle);

        Assert.Equal([bench, footman], Things);
    }

    [InstallFact]
    public void Another_tile_all_over_the_map_takes_nothing()
    {
        var farm = Place(ThingKind.Unit, Farm, Middle);

        _map.Terrain.Do(edit => WholeGround.Replace(edit, new ReplaceTilesArgs(Grass, Bricks, false, false)));

        Assert.Equal(1, State.Ground!.Terrain.TerrainTiles[0].Texture);
        Assert.NotNull(State.Things.Find(farm));
    }

    [InstallFact]
    public void Ground_that_is_pasted_takes_what_it_is_barred_to()
    {
        Stroke(1, GroundTool.CliffUp, null, true, Middle);
        var copied = Place(ThingKind.Unit, Farm, Middle);
        var clip = TerrainClip.Of(State, new CopyThingsArgs([copied], new CornerArea(26, 26, 34, 34)));
        var (side, on) = (Place(ThingKind.Unit, Footman, West + 2048), Place(ThingKind.Unit, Footman, Middle + 2048 + 128));

        var pasted = Assert.Single(_map.Terrain.Paste(
            clip, new PasteArgs(Middle + 2048, Middle, new PasteParts(true, true, true, true, true))));

        Assert.Equal([copied, on, pasted], Things);
        Assert.True(_map.Map.Undo());
        Assert.Equal([copied, side, on], Things);
    }

    [InstallFact]
    public void Tiles_that_are_pasted_with_things_decide_where_they_can_stand()
    {
        var farm = Place(ThingKind.Unit, Farm, 1024);
        var grassWithFarm = TerrainClip.Of(State, new CopyThingsArgs([farm], new CornerArea(6, 30, 10, 34)));
        Stroke(1, GroundTool.Paint, Bricks, true, Middle);
        var tilesAndThings = new PasteParts(Tiles: true, Heights: false, Cliffs: false, Water: false, Things: true);

        // Buildable grass replaces unbuildable bricks underneath, so the farm stays.
        var pastedFarm = Assert.Single(_map.Terrain.Paste(grassWithFarm, new PasteArgs(Middle, Middle, tilesAndThings)));
        Assert.NotNull(State.Things.Find(pastedFarm));

        // Same grass pasted onto a grass cliff keeps the cliff, so a footman must not land on it.
        var footman = Place(ThingKind.Unit, Footman, 1024);
        var grassWithFootman = TerrainClip.Of(State, new CopyThingsArgs([footman], new CornerArea(6, 30, 10, 34)));
        Stroke(2, GroundTool.CliffUp, null, true, West + 2048);

        Assert.Empty(_map.Terrain.Paste(grassWithFootman, new PasteArgs(West + 2048, Middle, tilesAndThings)));
    }

    [InstallTheory]
    [InlineData("DObh")]
    [InlineData("ISrb")]
    public void Doodads_with_pathing_pasted_with_tiles_stay_on_plain_ground_and_are_refused_on_a_cliff(string doodad)
    {
        var tilesAndThings = new PasteParts(Tiles: true, Heights: false, Cliffs: false, Water: false, Things: true);
        var placed = Place(ThingKind.Doodad, doodad, 1024);
        var grassWithDoodad = TerrainClip.Of(State, new CopyThingsArgs([placed], new CornerArea(6, 28, 10, 32)));
        Stroke(1, GroundTool.CliffUp, null, true, Middle + 2048);

        var onPlain = Assert.Single(_map.Terrain.Paste(grassWithDoodad, new PasteArgs(Middle - 1024, Middle, tilesAndThings)));
        Assert.NotNull(State.Things.Find(onPlain));
        // Even corner 43 (5504) sits inside the cliff side raised around 5888 (46).
        Assert.Empty(_map.Terrain.Paste(grassWithDoodad, new PasteArgs(West + 2048 - 64, Middle, tilesAndThings)));
    }

    [InstallFact]
    public void A_footman_pasted_with_tiles_onto_a_bridge_over_deep_water_stays()
    {
        var tilesAndThings = new PasteParts(Tiles: true, Heights: false, Cliffs: false, Water: false, Things: true);
        var footman = Place(ThingKind.Unit, Footman, 1024);
        var grassWithFootman = TerrainClip.Of(State, new CopyThingsArgs([footman], new CornerArea(6, 28, 10, 32)));
        Stroke(1, GroundTool.DeepWater, null, true, Middle + 2048);
        var bridge = Place(ThingKind.Destructable, "LT06", Middle + 2048);

        // Existing bridge over deep water: pasting grass + footman onto it keeps the footman.
        var onBridge = Assert.Single(_map.Terrain.Paste(grassWithFootman, new PasteArgs(Middle + 2048, Middle, tilesAndThings)));
        Assert.NotNull(State.Things.Find(onBridge));

        // Piece holding both a bridge and a footman pasted onto deep water keeps both.
        var withBridge = TerrainClip.Of(State, new CopyThingsArgs([bridge, onBridge], new CornerArea(44, 28, 48, 32)));
        Stroke(2, GroundTool.DeepWater, null, true, Middle);
        var pasted = _map.Terrain.Paste(withBridge, new PasteArgs(Middle, Middle, new PasteParts(true, true, true, true, true)));
        Assert.Equal(2, pasted.Count);
    }

    // World Editor lets a Footman be put on a bridge, and its heights take nothing (3.0.1, 2026-12-30).
    [InstallTheory]
    [InlineData(GroundTool.Raise, null)]
    [InlineData(GroundTool.Lower, null)]
    [InlineData(GroundTool.Smooth, null)]
    [InlineData(GroundTool.Paint, Bricks)]
    [InlineData(GroundTool.DeepWater, null)]
    [InlineData(GroundTool.CliffDown, null)]
    public void What_stands_on_a_bridge_stays_when_the_ground_under_it_changes(GroundTool tool, string? tile)
    {
        Stroke(1, GroundTool.DeepWater, null, true, Middle);
        var things = new[]
        {
            Place(ThingKind.Destructable, "LT06", Middle), Place(ThingKind.Unit, Footman, Middle), Place(ThingKind.Item, "ratf", Middle + 64),
        };

        Assert.Empty(Stroke(2, tool, tile, false, Middle));
        Stroke(2, tool, tile, true);

        Assert.Equal(things, Things);
    }

    [InstallFact]
    public void Water_takes_what_stands_beside_a_bridge_and_not_what_stands_on_it()
    {
        var (bridge, on) = (Place(ThingKind.Destructable, "LT06", Middle), Place(ThingKind.Unit, Footman, Middle));
        var beside = Assert.Single(_map.Terrain.Do(edit =>
            ThingEdits.Place(edit, new PlaceArgs(ThingKind.Unit, Footman, 0, [new PlaceSpot(Middle, Middle + 352)], true))));
        void Draw(bool last, params MapPoint[] points) => Assert.Equal(
            last ? [] : [beside], _map.Terrain.Strokes.Go(new StrokeArgs(1, GroundTool.DeepWater, points, new Brush(BrushShape.Square, 8, 1), Last: last)));

        Draw(false, new MapPoint(Middle, Middle));
        Draw(true);

        Assert.Equal([bridge, on], Things);
        Assert.True(_map.Map.Undo());
        Assert.Equal([bridge, on, beside], Things);
        Assert.True(_map.Map.Redo());
        Assert.Equal([bridge, on], Things);
    }

    [InstallFact]
    public void A_piece_of_a_river_is_pasted_on_dry_land_with_what_stands_on_its_bridge()
    {
        Stroke(1, GroundTool.DeepWater, null, true, Middle + 2048);
        var river = new[] { Place(ThingKind.Destructable, "LT06", Middle + 2048), Place(ThingKind.Unit, Footman, Middle + 2048) };
        var clip = TerrainClip.Of(State, new CopyThingsArgs(river, new CornerArea(40, 24, 52, 36)));

        var pasted = _map.Terrain.Paste(clip, new PasteArgs(Middle - 1024, Middle, new PasteParts(true, true, true, true, true)));

        Assert.Equal(2, pasted.Count);
        Assert.Equal([.. river, .. pasted], Things);
        Assert.True(_map.Map.Undo());
        Assert.Equal(river, Things);
        Assert.True(_map.Map.Redo());
        Assert.Equal([.. river, .. pasted], Things);
    }

    [InstallFact]
    public void Pasting_tiles_with_a_doodad_elsewhere_keeps_cells_the_map_opened()
    {
        var tilesAndThings = new PasteParts(Tiles: true, Heights: false, Cliffs: false, Water: false, Things: true);
        var bench = Place(ThingKind.Doodad, "DObh", 960);
        var footman = Place(ThingKind.Unit, Footman, 1216);
        var clip = TerrainClip.Of(State, new CopyThingsArgs([bench, footman], new CornerArea(6, 28, 12, 32)));
        Stroke(1, GroundTool.CliffUp, null, true, Middle + 2048);

        // Open the cliff side cells where the footman will land (5568, 3840), 256 to the right of the bench (5312, 3840).
        var (column, row) = State.Ground!.TileAt(5568, Middle);
        for (var y = (row - 1) * Pathing.CellsAcross; y < (row + 2) * Pathing.CellsAcross; y++)
        {
            for (var x = (column - 1) * Pathing.CellsAcross; x < (column + 2) * Pathing.CellsAcross; x++)
            {
                State.Ground.Cells![(y * State.Ground.CellsAcross) + x] = 0x40;
            }
        }

        // Clip middle is corner (9, 30) = (1152, 3840), so pasting at 5504 puts the bench at 5312 (col 41) and the footman at 5568 (col 43).
        var pasted = _map.Terrain.Paste(clip, new PasteArgs(5504, Middle, tilesAndThings));
        Assert.Equal(2, pasted.Count);
    }

    private int Place(ThingKind kind, string type, float x) => Assert.Single(_map.Terrain.Do(edit =>
        ThingEdits.Place(edit, new PlaceArgs(kind, type, 0, [new PlaceSpot(x, Middle, Variation: 0)], true))));

    private IReadOnlyList<int> Stroke(long number, GroundTool tool, string? tile, bool last, params float[] along) =>
        _map.Terrain.Strokes.Go(new StrokeArgs(number, tool, [.. along.Select(x => new MapPoint(x, Middle))], Three, tile, Last: last));
}
