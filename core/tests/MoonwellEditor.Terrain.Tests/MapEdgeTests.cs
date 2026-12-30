using System.Numerics;
using MoonwellEditor.Bridge;

namespace MoonwellEditor.Terrain.Tests;

/// <summary>Things at the edge of a map, here one of 4096 by 2048 from 0, 0.</summary>
public sealed class MapEdgeTests : IDisposable
{
    private readonly MadeMap _map = new();

    public MapEdgeTests() => _map.Put(Grids.Flat(33, 17));

    public void Dispose() => _map.Dispose();

    [InstallFact]
    public void What_would_be_placed_off_the_map_is_left_out()
    {
        var numbers = Place("hfoo", (4000, 2000), (4100, 2000), (4000, -1), (4096, 2048), (-9000, 9000));

        Assert.Equal([(4000, 2000), (4096, 2048)], PlacesOf(numbers));
        Assert.Equal(numbers, _map.Terrain.State.Things.All.Keys);
        Assert.Equal([0, 1], numbers.Select(number => _map.Terrain.State.Need(number).CreationNumber));
        Assert.Empty(Place("hfoo", (5000, 0)));
        Assert.True(_map.Map.Undo());
        Assert.False(_map.Map.State().CanUndo);
    }

    [InstallFact]
    public void A_thing_moved_off_the_map_stops_at_its_edge()
    {
        // A moon well stands between the lines of the grid, so its place nearest to the edge is 32 from it.
        int[] numbers = [.. Place("hfoo", (1000, 1000)), .. Place("emow", (2000, 1000))];

        Move(numbers, (9000, -50), (9000, 9000));

        Assert.Equal([(4096, 0), (4064, 2016)], PlacesOf(numbers));
        _map.Terrain.Do(edit => Properties.Set(edit, new SetPropertiesArgs(numbers, new ThingValues(X: -9000))));
        Assert.Equal([(0, 0), (32, 2016)], PlacesOf(numbers));
    }

    [InstallFact]
    public void A_thing_that_is_off_the_map_already_goes_no_further_off_it()
    {
        var numbers = Place("hfoo", (4000, 1000));
        _map.Terrain.Do(edit => ThingEdits.Each(edit, numbers, thing => thing.Position = new Vector3(4400, 1000, 0)));

        Move(numbers, (4336, 1000));
        Assert.Equal([(4336, 1000)], PlacesOf(numbers));
        Move(numbers, (4600, 1064));
        Assert.Equal([(4336, 1064)], PlacesOf(numbers));
    }

    [InstallFact]
    public void Things_turned_together_at_the_edge_all_move_back_alike()
    {
        var numbers = Place("hfoo", (4000, 500), (4000, 1500));

        _map.Terrain.Do(edit => ThingEdits.Arrange(edit, new ArrangeArgs(numbers, Arrangement.Left)));
        Assert.Equal([(4096, 1000), (3096, 1000)], PlacesOf(numbers));

        Assert.True(_map.Map.Undo());
        _map.Terrain.Do(edit => ThingEdits.Turn(edit, new TurnArgs(numbers, 90, true)));
        Assert.Equal([(4096, 1000), (3096, 1000)], PlacesOf(numbers));
    }

    [InstallFact]
    public void Things_too_far_apart_for_the_map_are_not_turned_together()
    {
        var numbers = Place("hfoo", (100, 1000), (4000, 1000));

        var refused = Assert.Throws<RefusedException>(
            () => _map.Terrain.Do(edit => ThingEdits.Turn(edit, new TurnArgs(numbers, 90, true))));

        Assert.Equal(TerrainError.NoRoom, refused.Code);
        Assert.Equal([(100, 1000), (4000, 1000)], PlacesOf(numbers));
        _map.Terrain.Do(edit => ThingEdits.Arrange(edit, new ArrangeArgs(numbers, Arrangement.MirrorX)));
        Assert.Equal([(4000, 1000), (100, 1000)], PlacesOf(numbers));
    }

    private IReadOnlyList<int> Place(string type, params (int X, int Y)[] places) => _map.Terrain.Do(edit =>
        ThingEdits.Place(edit, new PlaceArgs(ThingKind.Unit, type, 0, [.. places.Select(place => new PlaceSpot(place.X, place.Y))])));

    private void Move(IReadOnlyList<int> numbers, params (int X, int Y)[] places) => _map.Terrain.Do(edit =>
        ThingEdits.Move(edit, new MoveArgs([.. numbers.Zip(places, (number, place) => new ThingSpot(number, place.X, place.Y))])));

    private IEnumerable<(int X, int Y)> PlacesOf(IEnumerable<int> numbers) =>
        numbers.Select(number => _map.Terrain.State.Need(number).Position).Select(at => ((int)MathF.Round(at.X), (int)MathF.Round(at.Y)));
}
