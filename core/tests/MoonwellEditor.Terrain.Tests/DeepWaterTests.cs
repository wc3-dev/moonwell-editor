using System.Numerics;
using MoonwellEditor.Bridge;
using War3Net.Build.Environment;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain.Tests;

/// <summary>Who can stand in deep water, here on a map of 4096 by 4096 from 0, 0, where only ships go from 2048 on to the east.</summary>
public sealed class DeepWaterTests : IDisposable
{
    private const string Footman = "hfoo";
    private const int Cells = 128;

    private readonly MadeMap _map = new();

    public DeepWaterTests()
    {
        _map.Put(Grids.Flat(33, 33));
        _map.Put(new MapPathingMap(MapPathingMapFormatVersion.v0)
        {
            Width = Cells,
            Height = Cells,
            Cells = [.. Enumerable.Range(0, Cells * Cells).Select(cell => (PathingType)(cell % Cells < Cells / 2 ? 0x40 : 0x0A))],
        });
    }

    public void Dispose() => _map.Dispose();

    // What walks, rides, hovers or is picked by chance; what swims, floats or flies; a building.
    [InstallTheory]
    [InlineData(Footman, false)]
    [InlineData("hkni", false)]
    [InlineData("ewsp", false)]
    [InlineData("uDNR", false)]
    [InlineData("nmyr", true)]
    [InlineData("hbot", true)]
    [InlineData("hgry", true)]
    [InlineData("nmh0", true)]
    public void Only_what_neither_walks_nor_hovers_is_placed_there(string type, bool stands)
    {
        Assert.Equal(stands ? 1 : 0, Place(ThingKind.Unit, type, 3072, 1024).Count);
        Assert.Equal(stands ? 1 : 0, Place(ThingKind.Unit, type, 3072, 2048, overlap: true).Count);
        Assert.Equal(!stands, Thing(Assert.Single(Place(ThingKind.Unit, type, 1024, 1024))).Limits?.Walks == true);
    }

    [InstallFact]
    public void Trees_doodads_and_items_are_placed_there()
    {
        Assert.Single(Place(ThingKind.Destructable, "LTlt", 3072, 1024));
        Assert.Single(Place(ThingKind.Doodad, "LRrk", 3072, 2048));
        Assert.Single(Place(ThingKind.Item, "ratf", 3072, 3072));
    }

    [InstallFact]
    public void A_unit_keeps_its_whole_circle_out_of_it()
    {
        var radius = Thing(Assert.Single(Place(ThingKind.Unit, Footman, 512, 512))).Body!.Radius;

        Assert.Empty(Place(ThingKind.Unit, Footman, 2048 - radius + 1, 1024));
        Assert.Single(Place(ThingKind.Unit, Footman, 2048 - radius, 1024));
    }

    [InstallFact]
    public void One_that_is_moved_turned_or_copied_into_it_stays_where_it_was()
    {
        var footman = Assert.Single(Place(ThingKind.Unit, Footman, 1024, 1024));

        Assert.Equal(TerrainError.TooDeep, Refused(edit => ThingEdits.Move(edit, new MoveArgs([new ThingSpot(footman, 3072, 1024)], Overlap: true))));
        Assert.Equal(TerrainError.TooDeep, Refused(edit => ThingEdits.Duplicate(edit, new DuplicateArgs([footman], 2048))));
        Assert.Equal(1024, _map.Terrain.State.Need(footman).Position.X);

        // About their middle, at 1984, 1984.
        var pair = Place(ThingKind.Unit, Footman, 1984, 1536).Concat(Place(ThingKind.Unit, Footman, 1984, 2432)).ToList();
        Assert.Equal(TerrainError.TooDeep, Refused(edit => ThingEdits.Turn(edit, new TurnArgs(pair, 90, true))));
        Assert.Equal(TerrainError.TooDeep, Refused(edit => ThingEdits.Arrange(edit, new ArrangeArgs(pair, Arrangement.Left))));
    }

    [InstallFact]
    public void One_that_stands_there_already_can_be_moved_on()
    {
        _map.Put(new UnitData
        {
            TypeId = Footman.FromRawcode(), Position = new Vector3(3072, 1024, 0), Scale = Vector3.One, HeroLevel = 1,
            RandomData = new RandomUnitAny(),
        });
        var footman = Assert.Single(_map.Terrain.State.Things.All.Keys);

        Assert.Null(Refused(edit => ThingEdits.Move(edit, new MoveArgs([new ThingSpot(footman, 3200, 1024)]))));
        Assert.Null(Refused(edit => ThingEdits.Duplicate(edit, new DuplicateArgs([footman], 128))));
        Assert.Null(Refused(edit => ThingEdits.Move(edit, new MoveArgs([new ThingSpot(footman, 1024, 1024)]))));
        Assert.Equal(TerrainError.TooDeep, Refused(edit => ThingEdits.Move(edit, new MoveArgs([new ThingSpot(footman, 3200, 1024)]))));
    }

    [InstallFact]
    public void A_copy_is_put_down_without_what_would_walk_in_it_unless_its_ground_comes_along()
    {
        var pair = Place(ThingKind.Unit, Footman, 1024, 1024).Concat(Place(ThingKind.Unit, Footman, 1280, 1024)).ToList();
        var things = TerrainClip.Of(_map.Terrain.State, new CopyThingsArgs(pair));
        var piece = TerrainClip.Of(_map.Terrain.State, new CopyThingsArgs(pair, new CornerArea(6, 6, 12, 10)));
        IReadOnlyList<int> Paste(TerrainClip clip, float x, bool ground) => _map.Terrain.Do(edit =>
            clip.Paste(edit, new PasteArgs(x, 2048, new PasteParts(false, ground, ground, ground, true))));

        Assert.Equal(1920, _map.Terrain.State.Need(Assert.Single(Paste(things, 2048, ground: false))).Position.X);
        Assert.Equal(TerrainError.TooDeep, Assert.Throws<RefusedException>(() => Paste(things, 3072, ground: false)).Code);
        Assert.Equal(TerrainError.TooDeep, Assert.Throws<RefusedException>(() => Paste(piece, 3072, ground: false)).Code);
        Assert.Equal(2, Paste(piece, 3072, ground: true).Count);
    }

    private PlacedThing Thing(int number) => _map.Terrain.Things(GraphicsMode.Sd).Single(thing => thing.Number == number);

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
