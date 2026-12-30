using System.Numerics;
using MoonwellEditor.Bridge;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain.Tests;

/// <summary>Things that take up room, here on flat ground of 4096 by 4096 from 0, 0.</summary>
public sealed class CrowdingTests : IDisposable
{
    private const string Tree = "LTlt"; // 4 by 4 cells
    private const string Footman = "hfoo";

    private readonly MadeMap _map = new();

    public CrowdingTests() => _map.Put(Grids.Flat(33, 33));

    public void Dispose() => _map.Dispose();

    [InstallFact]
    public void A_tree_is_not_placed_in_another_but_right_beside_it()
    {
        Place(ThingKind.Destructable, Tree, 1024, 1024);

        Assert.Empty(Place(ThingKind.Destructable, Tree, 1024, 1024));
        Assert.Empty(Place(ThingKind.Destructable, Tree, 1088, 1088));
        Assert.Single(Place(ThingKind.Destructable, Tree, 1152, 1024));
        Assert.Single(Place(ThingKind.Destructable, Tree, 1088, 1152));
    }

    [InstallFact]
    public void Of_those_placed_at_once_the_ones_that_would_stand_in_each_other_are_left_out()
    {
        var numbers = _map.Terrain.Do(edit => ThingEdits.Place(edit, new PlaceArgs(
            ThingKind.Destructable, Tree, 0, [new PlaceSpot(1024, 1024), new PlaceSpot(1088, 1024), new PlaceSpot(1152, 1024)])));

        Assert.Equal([1024f, 1152f], numbers.Select(number => PlaceOf(number).X));
        Assert.Equal([0, 1], numbers.Select(number => _map.Terrain.State.Need(number).CreationNumber));
    }

    // A unit's pathing texture never turns, and a building goes to the grid by it as it is.
    [InstallTheory]
    [InlineData(0f)]
    [InlineData(90f)]
    [InlineData(180f)]
    public void A_building_takes_the_same_room_whichever_way_it_faces(float facing)
    {
        var looks = _map.Terrain.State.LooksIn(GraphicsMode.Sd);
        var type = TestGame.Install.Kind(ObjectKind.Unit).Objects.Select(type => type.Id).First(id =>
            looks.Find(ObjectKind.Unit, id) is { } look && look.Text("ubdg") == "1" && looks.FootprintOf(look, "upat")?.Body is { } body
            && body.Cells != string.Concat(body.Cells.Reverse()));
        IReadOnlyList<int> Under(float turned)
        {
            var building = _map.Terrain.Do(edit => ThingEdits.Place(
                edit, new PlaceArgs(ThingKind.Unit, type, 0, [new PlaceSpot(2048, 2048, turned, Variation: 0)], Overlap: true)))[0];
            var at = PlaceOf(building);
            var free = (
                from up in Enumerable.Range(-20, 40)
                from across in Enumerable.Range(-20, 40)
                where Place(ThingKind.Unit, Footman, at.X + (across * 32) + 16, at.Y + (up * 32) + 16) is [var footman] && _map.Map.Undo()
                select (up * 100) + across).ToList();
            Assert.True(_map.Map.Undo());
            return free;
        }

        Assert.Equal(Under(270), Under(facing));
    }

    [InstallFact]
    public void Things_are_placed_in_others_when_that_is_asked_for()
    {
        Place(ThingKind.Destructable, Tree, 1024, 1024);

        Assert.Single(Place(ThingKind.Destructable, Tree, 1024, 1024, overlap: true));
    }

    [InstallFact]
    public void Units_stand_no_nearer_than_their_circles()
    {
        var radius = BodyOf(Assert.Single(Place(ThingKind.Unit, Footman, 1024, 1024))).Radius;
        Assert.InRange(radius, 8f, 64f);

        Assert.Empty(Place(ThingKind.Unit, Footman, 1024 + (2 * radius) - 1, 1024));
        Assert.Single(Place(ThingKind.Unit, Footman, 1024 + (2 * radius), 1024));
    }

    [InstallFact]
    public void A_unit_on_the_ground_stands_beside_a_tree_and_one_that_flies_over_it()
    {
        Place(ThingKind.Destructable, Tree, 1024, 1024);

        Assert.Empty(Place(ThingKind.Unit, Footman, 1024, 1024));
        Assert.Empty(Place(ThingKind.Unit, Footman, 1024 + 64 + 4, 1024));
        Assert.Single(Place(ThingKind.Unit, Footman, 1024 + 64 + 40, 1024));
        var gryphon = Assert.Single(Place(ThingKind.Unit, "hgry", 1024, 1024));
        Assert.True(BodyOf(gryphon).Air);
        Assert.Empty(Place(ThingKind.Unit, "hgry", 1030, 1024));
        Assert.Empty(Place(ThingKind.Destructable, Tree, 1024, 1024));
    }

    [InstallFact]
    public void Nothing_flies_over_rock_spires()
    {
        Place(ThingKind.Doodad, "ORrs", 1024, 1024);

        Assert.Empty(Place(ThingKind.Unit, "hgry", 1024, 1024));
        Assert.Single(Place(ThingKind.Unit, "hgry", 1536, 1024));
    }

    // The circles of two units come nearer slantwise than those of a unit and a tree, whose cells count in the square around it.
    [InstallFact]
    public void A_unit_stands_as_far_from_the_corner_of_a_tree_as_from_its_side()
    {
        const float Corner = 1024 + 64;
        Place(ThingKind.Destructable, Tree, 1024, 1024);

        Assert.Empty(Place(ThingKind.Unit, Footman, Corner + 26, Corner + 26));
        Assert.Single(Place(ThingKind.Unit, Footman, Corner + 32, Corner + 26));
        Assert.Single(Place(ThingKind.Unit, Footman, Corner + 32 + 45, Corner + 26 + 45));
    }

    [InstallFact]
    public void An_item_takes_up_the_room_of_a_small_unit()
    {
        const string Item = "ratf";
        Place(ThingKind.Destructable, Tree, 1024, 1024);
        Assert.Equal(new Body(16), BodyOf(Assert.Single(Place(ThingKind.Item, Item, 2048, 1024))));

        Assert.Empty(Place(ThingKind.Item, Item, 1024, 1024));
        Assert.Empty(Place(ThingKind.Item, Item, 2048 + 25, 1024));
        Assert.Single(Place(ThingKind.Item, Item, 2048 + 32, 1024));
        Assert.Empty(Place(ThingKind.Unit, Footman, 2048, 1024));
        Assert.Single(Place(ThingKind.Unit, "hgry", 2048, 1024));
    }

    [InstallFact]
    public void A_start_location_takes_up_no_room()
    {
        _map.Put(new UnitData { TypeId = "sloc".FromRawcode(), Position = new Vector3(512, 1024, 0), Scale = Vector3.One });
        Place(ThingKind.Destructable, Tree, 1024, 1024);
        Assert.Single(Place(ThingKind.Item, "ratf", 512, 1024));

        var start = Assert.Single(Place(ThingKind.StartLocation, "sloc", 1024, 1024));
        Assert.Equal(1024, PlaceOf(start).X);
        Assert.Null(BodyOrNull(start));
    }

    [InstallFact]
    public void A_tree_has_the_cells_of_its_texture_and_a_stump_none()
    {
        var tree = Assert.Single(Place(ThingKind.Destructable, Tree, 1024, 1024));
        Assert.Equal(new Body(0, false, 4, 4, new string('2', 16)), BodyOf(tree));

        _map.Terrain.Do(edit => ThingEdits.Each(edit, [tree], thing => ((DoodadData)thing).Life = 0));

        Assert.Null(BodyOrNull(tree));
        Assert.Single(Place(ThingKind.Destructable, Tree, 1024, 1024));
    }

    [InstallFact]
    public void A_thing_moved_or_turned_into_another_stays_where_it_was()
    {
        Place(ThingKind.Destructable, Tree, 1024, 1024);
        var footman = Assert.Single(Place(ThingKind.Unit, Footman, 2048, 1024));

        Assert.Equal(TerrainError.Taken, Refused(edit => ThingEdits.Move(edit, new MoveArgs([new ThingSpot(footman, 1024, 1024)]))));
        Assert.Equal(2048, PlaceOf(footman).X);
        _map.Terrain.Do(edit => ThingEdits.Move(edit, new MoveArgs([new ThingSpot(footman, 1024, 1024)], Overlap: true)));
        Assert.Equal(1024, PlaceOf(footman).X);

        // Two that turn about their middle, at 1536, 1024, one of them into the tree.
        var pair = Place(ThingKind.Unit, Footman, 1536, 512).Concat(Place(ThingKind.Unit, Footman, 1536, 1536)).ToList();
        Assert.Equal(TerrainError.Taken, Refused(edit => ThingEdits.Arrange(edit, new ArrangeArgs(pair, Arrangement.Left))));
        Assert.Equal(TerrainError.Taken, Refused(edit => ThingEdits.Turn(edit, new TurnArgs(pair, 90, true))));
        Assert.Null(Refused(edit => ThingEdits.Turn(edit, new TurnArgs(pair, 45, true))));
        Assert.True(_map.Map.Undo());
        Assert.Null(Refused(edit => ThingEdits.Arrange(edit, new ArrangeArgs(pair, Arrangement.Left, Overlap: true))));
    }

    [InstallFact]
    public void What_stands_in_something_already_can_be_moved_on_but_not_into_anything_else()
    {
        var first = Assert.Single(Place(ThingKind.Destructable, Tree, 1024, 1024));
        var second = Assert.Single(Place(ThingKind.Destructable, Tree, 1024, 1024, overlap: true));
        Place(ThingKind.Destructable, Tree, 1216, 1024);

        _map.Terrain.Do(edit => ThingEdits.Move(edit, new MoveArgs([new ThingSpot(second, 1088, 1024)])));
        Assert.Equal(1088, PlaceOf(second).X);
        Assert.Equal(TerrainError.Taken, Refused(edit => ThingEdits.Move(edit, new MoveArgs([new ThingSpot(second, 1152, 1024)]))));

        // Those that move together do not get in each other's way.
        _map.Terrain.Do(edit => ThingEdits.Move(edit, new MoveArgs([new ThingSpot(first, 2048, 1024), new ThingSpot(second, 2112, 1024)])));
        Assert.Equal(2112, PlaceOf(second).X);
    }

    [InstallFact]
    public void A_copy_is_put_down_without_what_has_no_room()
    {
        var numbers = Place(ThingKind.Destructable, Tree, 1024, 1024).Concat(Place(ThingKind.Destructable, Tree, 1280, 1024)).ToList();
        var clip = TerrainClip.Of(_map.Terrain.State, new CopyThingsArgs(numbers));
        IReadOnlyList<int> Paste(float x, bool overlap = false) => _map.Terrain.Do(edit =>
            clip.Paste(edit, new PasteArgs(x, 1024, new PasteParts(false, false, false, false, true), overlap)));

        Assert.Equal(1536, PlaceOf(Assert.Single(Paste(1408))).X);
        Assert.Equal(TerrainError.Taken, Assert.Throws<RefusedException>(() => Paste(1408)).Code);
        Assert.Equal(2, Paste(2048).Count);
        Assert.Equal(2, Paste(2048, overlap: true).Count);
    }

    [InstallFact]
    public void A_duplicate_stands_in_its_original_only_where_it_goes_nowhere_or_when_that_is_asked_for()
    {
        var tree = Assert.Single(Place(ThingKind.Destructable, Tree, 1024, 1024));
        IReadOnlyList<int> Duplicate(float x, bool overlap = false) =>
            _map.Terrain.Do(edit => ThingEdits.Duplicate(edit, new DuplicateArgs([tree], x, Overlap: overlap)));

        Assert.Equal(1024, PlaceOf(Assert.Single(Duplicate(0))).X);
        Assert.True(_map.Map.Undo());
        Assert.Equal(TerrainError.Taken, Assert.Throws<RefusedException>(() => Duplicate(64)).Code);
        Assert.Single(_map.Terrain.State.Things.All);
        Assert.Equal(1152, PlaceOf(Assert.Single(Duplicate(128))).X);
        Assert.Equal(1088, PlaceOf(Assert.Single(Duplicate(64, overlap: true))).X);
    }

    [InstallFact]
    public void The_parts_of_a_drag_are_one_edit()
    {
        foreach (var (x, trail) in new[] { (1024, 1L), (1152, 1L), (1280, 2L) })
        {
            _map.Terrain.Do(
                edit => ThingEdits.Place(edit, new PlaceArgs(ThingKind.Destructable, Tree, 0, [new PlaceSpot(x, 1024)], Trail: trail)),
                (typeof(ThingEdits), trail));
        }

        Assert.True(_map.Map.Undo());
        Assert.Equal(2, _map.Terrain.State.Things.All.Count);
        Assert.True(_map.Map.Undo());
        Assert.Empty(_map.Terrain.State.Things.All);
    }

    private IReadOnlyList<int> Place(ThingKind kind, string type, float x, float y, bool overlap = false) => _map.Terrain.Do(edit =>
        ThingEdits.Place(edit, new PlaceArgs(kind, type, 0, [new PlaceSpot(x, y, Variation: 0)], overlap)));

    private Vector3 PlaceOf(int number) => _map.Terrain.State.Need(number).Position;

    private Body? BodyOrNull(int number) => _map.Terrain.Things(GraphicsMode.Sd).Single(thing => thing.Number == number).Body;

    private Body BodyOf(int number) => BodyOrNull(number)!;

    private Enum? Refused(Action<TerrainEdit> edit) => (Record.Exception(() => _map.Terrain.Do(edit)) as RefusedException)?.Code;
}
