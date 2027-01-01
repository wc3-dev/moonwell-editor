using System.Numerics;
using MoonwellEditor.Bridge;
using War3Net.Build.Environment;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain.Tests;

/// <summary>
/// What stands on which ground, here on a map of 4096 by 4096 from 0, 0, whose pathing is other ground every 512 to the east. From 2816 on
/// to the north it is plain, but for one cell at 1024, 3328 where nothing walks.
/// </summary>
public sealed class BarredGroundTests : IDisposable
{
    private const string Footman = "hfoo";
    private const int Cells = 128;

    // Where each ground begins, in the order of their cells.
    private const float Plain = 0, Unbuildable = 512, Unwalkable = 1024, Blight = 1536, Shallow = 2048, Deep = 2560, Cliff = 3072, Outside = 3584;

    private static readonly int[] Grounds = [0x40, 0x48, 0x4A, 0x60, 0x08, 0x0A, 0xCA, 0xCE];

    private readonly MadeMap _map = new();

    public BarredGroundTests()
    {
        _map.Put(Grids.Flat(33, 33));
        _map.Put(new MapPathingMap(MapPathingMapFormatVersion.v0)
        {
            Width = Cells,
            Height = Cells,
            Cells = [.. Enumerable.Range(0, Cells * Cells).Select(cell => (PathingType)(
                cell / Cells < 88 ? Grounds[cell % Cells / 16] : cell == (104 * Cells) + 32 ? 0x4A : 0x40))],
        });
    }

    public void Dispose() => _map.Dispose();

    // The digits say on which of the grounds it is placed: plain, unbuildable, unwalkable, blight, shallow, deep, cliff, outside. All of these
    // were tried in World Editor 3.0.1 with one of the kind, but for the chains, which follow from the barrel and the bench, and for what is
    // no unit outside.
    [InstallTheory]
    [InlineData(ThingKind.Unit, Footman, "11011000")]
    [InlineData(ThingKind.Unit, "hkni", "11011000")]
    [InlineData(ThingKind.Unit, "ewsp", "11011000")]
    [InlineData(ThingKind.Unit, "uDNR", "11011000")]
    [InlineData(ThingKind.Unit, "nmyr", "11111100")]
    [InlineData(ThingKind.Unit, "hbot", "00001100")]
    [InlineData(ThingKind.Unit, "hgry", "11111110")]
    [InlineData(ThingKind.Item, "ratf", "11011000")]
    [InlineData(ThingKind.Item, "iDNR", "11011000")]
    [InlineData(ThingKind.Unit, "hhou", "10010000")]
    [InlineData(ThingKind.Unit, "uzig", "10010000")]
    [InlineData(ThingKind.Unit, "etrp", "10010000")]
    [InlineData(ThingKind.Unit, "nntg", "11011000")]
    [InlineData(ThingKind.Unit, "hshy", "00001000")]
    [InlineData(ThingKind.Unit, "ncnt", "11111110")]
    [InlineData(ThingKind.Unit, "bDNR", "11111110")]
    [InlineData(ThingKind.Destructable, "LTlt", "11111101")]
    [InlineData(ThingKind.Destructable, "LTbr", "11111111")]
    [InlineData(ThingKind.Doodad, "LRrk", "11111111")]
    [InlineData(ThingKind.Doodad, "DOch", "11110011")]
    [InlineData(ThingKind.Doodad, "ISrb", "11110001")]
    [InlineData(ThingKind.Doodad, "DObh", "11110001")]
    public void A_thing_is_placed_on_the_ground_that_World_Editor_puts_it_on(ThingKind kind, string type, string stands)
    {
        var spots = Enumerable.Range(0, Grounds.Length).Select(ground => new Vector2((ground * 512) + 256, 1024)).ToList();

        Assert.Equal(stands, string.Concat(spots.Select(spot => Place(kind, type, spot.X, spot.Y).Count)));
        while (_map.Map.Undo())
        {
        }

        Assert.Equal(stands, string.Concat(spots.Select(spot => Place(kind, type, spot.X, 2048, overlap: true).Count)));
    }

    [InstallFact]
    public void A_start_location_goes_anywhere()
    {
        _map.Put(new UnitData { TypeId = "sloc".FromRawcode(), Position = new Vector3(256, 256, 0), Scale = Vector3.One });

        Assert.All(Grounds.Index(), ground =>
        {
            var start = Assert.Single(Place(ThingKind.StartLocation, "sloc", (ground.Index * 512) + 256, 1024));
            Assert.Equal((ground.Index * 512) + 256, _map.Terrain.State.Need(start).Position.X);
        });
    }

    // A bridge leaves none of its ground's bits on a cell, but blight is a mark of its own.
    [InstallTheory]
    [InlineData(0x00)]
    [InlineData(0x20)]
    public void What_stands_in_no_water_is_placed_on_a_bridge(byte cell)
    {
        Array.Fill(_map.Terrain.State.Ground!.Cells!, cell);

        Assert.Single(Place(ThingKind.Doodad, "DOch", 1024, 1024));
    }

    // It reaches as far along both axes at once: no circle.
    [InstallTheory]
    [InlineData(ThingKind.Unit, Footman, 31)]
    [InlineData(ThingKind.Unit, "uabo", 48)]
    [InlineData(ThingKind.Item, "ratf", 16)]
    public void A_unit_or_an_item_keeps_the_square_around_it_off_such_ground(ThingKind kind, string type, float reach)
    {
        Assert.Empty(Place(kind, type, Unwalkable - reach + 1, 1024));
        Assert.Single(Place(kind, type, Unwalkable - reach, 1024));

        Assert.Empty(Place(kind, type, 1024 - reach + 1, 3328 - reach + 1));
        Assert.Single(Place(kind, type, 1024 - reach, 3328 - reach + 1));
    }

    [InstallFact]
    public void A_building_keeps_every_cell_of_its_texture_off_such_ground()
    {
        // Four cells across, all of its texture.
        Assert.Empty(Place(ThingKind.Unit, "hhou", Unbuildable, 1024));
        Assert.Empty(Place(ThingKind.Unit, "hhou", Unbuildable - 32, 1024));
        Assert.Single(Place(ThingKind.Unit, "hhou", Unbuildable - 64, 1024));
    }

    [InstallFact]
    public void One_that_is_moved_turned_or_copied_onto_it_stays_where_it_was()
    {
        var footman = Assert.Single(Place(ThingKind.Unit, Footman, 256, 1024));

        Assert.Equal(TerrainError.Barred, Refused(edit => ThingEdits.Move(edit, new MoveArgs([new ThingSpot(footman, Cliff + 256, 1024)], Overlap: true))));
        Assert.Equal(TerrainError.Barred, Refused(edit => ThingEdits.Duplicate(edit, new DuplicateArgs([footman], Cliff))));
        Assert.Equal(256, _map.Terrain.State.Need(footman).Position.X);

        // What a doodad makes of the pathing does not count, but not for that doodad itself.
        var bench = Assert.Single(Place(ThingKind.Doodad, "DObh", 256, 512));
        Assert.Equal(TerrainError.Barred, Refused(edit => ThingEdits.Move(edit, new MoveArgs([new ThingSpot(bench, Cliff + 256, 512)]))));

        // About their middle, at 640, 2048.
        var pair = Place(ThingKind.Unit, Footman, 640, 1600).Concat(Place(ThingKind.Unit, Footman, 640, 2496)).ToList();
        Assert.Equal(TerrainError.Barred, Refused(edit => ThingEdits.Turn(edit, new TurnArgs(pair, 90, true))));
        Assert.Equal(TerrainError.Barred, Refused(edit => ThingEdits.Arrange(edit, new ArrangeArgs(pair, Arrangement.Left))));
    }

    [InstallFact]
    public void One_that_stands_there_already_can_be_moved_on()
    {
        _map.Put(new UnitData
        {
            TypeId = Footman.FromRawcode(), Position = new Vector3(Deep + 256, 1024, 0), Scale = Vector3.One, HeroLevel = 1,
            RandomData = new RandomUnitAny(),
        });
        var footman = Assert.Single(_map.Terrain.State.Things.All.Keys);

        Assert.Null(Refused(edit => ThingEdits.Move(edit, new MoveArgs([new ThingSpot(footman, Cliff + 256, 1024)]))));
        Assert.Null(Refused(edit => ThingEdits.Duplicate(edit, new DuplicateArgs([footman], 128))));
        Assert.Null(Refused(edit => ThingEdits.Move(edit, new MoveArgs([new ThingSpot(footman, 256, 1024)]))));
        Assert.Equal(TerrainError.Barred, Refused(edit => ThingEdits.Move(edit, new MoveArgs([new ThingSpot(footman, Cliff + 256, 1024)]))));
    }

    [InstallFact]
    public void A_copy_is_put_down_without_what_is_barred_unless_its_ground_comes_along()
    {
        var pair = Place(ThingKind.Unit, Footman, 128, 1024).Concat(Place(ThingKind.Unit, Footman, 384, 1024)).ToList();
        var things = TerrainClip.Of(_map.Terrain.State, new CopyThingsArgs(pair));
        var piece = TerrainClip.Of(_map.Terrain.State, new CopyThingsArgs(pair, new CornerArea(0, 6, 4, 10)));
        IReadOnlyList<int> Paste(TerrainClip clip, float x, bool ground) => _map.Terrain.Do(edit =>
            clip.Paste(edit, new PasteArgs(x, 2048, new PasteParts(false, ground, ground, ground, true))));

        Assert.Equal(Unwalkable - 128, _map.Terrain.State.Need(Assert.Single(Paste(things, Unwalkable, ground: false))).Position.X);
        Assert.Equal(TerrainError.Barred, Assert.Throws<RefusedException>(() => Paste(things, Cliff + 256, ground: false)).Code);
        Assert.Equal(TerrainError.Barred, Assert.Throws<RefusedException>(() => Paste(piece, Cliff + 256, ground: false)).Code);
        Assert.Equal(2, Paste(piece, Cliff + 256, ground: true).Count);
    }

    // The map's pathing has the cells of a doodad like those of a cliff.
    [InstallFact]
    public void The_pathing_of_the_doodads_there_bars_nothing()
    {
        const string Bench = "DObh"; // which goes on no cliff
        var bench = Assert.Single(Place(ThingKind.Doodad, Bench, 256, 1024));
        Assert.Equal(0xCA, _map.Terrain.State.Ground!.Cells![_map.Terrain.State.Ground.CellAt(256, 1024)!.Value]);

        Assert.Single(Place(ThingKind.Doodad, Bench, 256, 1024, overlap: true));
        Assert.Single(Place(ThingKind.Unit, Footman, 256, 1024, overlap: true));
        Assert.True(_map.Map.Undo() && _map.Map.Undo());
        Assert.Null(Refused(edit => ThingEdits.Move(edit, new MoveArgs([new ThingSpot(bench, 352, 1024)]))));
        Assert.Equal(352, _map.Terrain.State.Need(bench).Position.X);
    }

    private IReadOnlyList<int> Place(ThingKind kind, string type, float x, float y, bool overlap = false) => _map.Terrain.Do(edit =>
        ThingEdits.Place(edit, new PlaceArgs(kind, type, 0, [new PlaceSpot(x, y, Variation: 0)], overlap)));

    private Enum? Refused(Action<TerrainEdit> edit)
    {
        try
        {
            _map.Terrain.Do(edit);
            return null;
        }
        catch (RefusedException refused)
        {
            return refused.Code;
        }
    }
}
