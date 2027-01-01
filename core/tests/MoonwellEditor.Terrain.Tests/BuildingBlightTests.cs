using System.Numerics;
using MoonwellEditor.Bridge;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Environment;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain.Tests;

/// <summary>
/// The blight around buildings, here on a map of 8192 by 8192 from 0, 0, all of grass. All of these were tried in World Editor 3.0.1
/// (2026-12-30).
/// </summary>
public sealed class BuildingBlightTests : IDisposable
{
    private const string Ziggurat = "uzig", Grass = "Lgrs", RoughDirt = "Ldro";
    private const int Small = 768, Large = 960;
    private const byte Plain = 0x40, Blighted = 0x60;

    private readonly MadeMap _map = new();

    public BuildingBlightTests()
    {
        var terrain = Grids.Flat(65, 65);
        terrain.TerrainTypes.AddRange([(TerrainType)Grass.FromRawcode(), (TerrainType)RoughDirt.FromRawcode()]);
        terrain.CliffTypes.Add((CliffType)"CLgr".FromRawcode());
        _map.Put(terrain);
        _map.Put(new MapPathingMap(MapPathingMapFormatVersion.v0)
        {
            Width = 256,
            Height = 256,
            Cells = [.. Enumerable.Repeat((PathingType)Plain, 256 * 256)],
        });
    }

    private TerrainState State => _map.Terrain.State;

    public void Dispose() => _map.Dispose();

    [InstallTheory]
    [InlineData(Ziggurat, Small)]
    [InlineData("usep", Small)]
    [InlineData("ugol", Small)]
    [InlineData("unpl", Large)]
    [InlineData("unp2", Large)]
    [InlineData("hhou", 0)]
    [InlineData("etol", 0)]
    [InlineData("uaco", 0)]
    public void A_building_that_grows_blight_has_it_around_it_as_far_as_its_ability_says(string type, int reach)
    {
        var building = Place(type, 4032, 4032);

        Assert.Equal(Around((building, reach)), Blight());
        Assert.All(Blight(), corner => Assert.Equal(1, State.Ground!.Terrain.TerrainTiles[corner].Texture));
        Assert.Equal(Around((building, reach)).Count * 16, State.Ground!.Cells!.Count(cell => cell == Blighted));
        Assert.True(_map.Map.Undo());
        Assert.Empty(State.Things.All);
        Assert.Empty(Blight());
        Assert.All(State.Ground!.Terrain.TerrainTiles, corner => Assert.Equal(0, corner.Texture));
        Assert.All(State.Ground.Cells!, cell => Assert.Equal(Plain, cell));
    }

    [InstallTheory]
    [InlineData("hhou", "Abgs", Small)]
    [InlineData("hhou", "Abgs,Abgl", Large)]
    [InlineData("hhou", "AHhb, Abgl", Large)]
    [InlineData("hfoo", "Abgs", 0)]
    [InlineData(Ziggurat, "", 0)]
    public void Of_a_type_of_the_maps_own_its_abilities_count(string from, string abilities, int reach) =>
        Assert.Equal(Around((Place(Made(from, abilities), 4032, 4032), reach)), Blight());

    [InstallFact]
    public void The_abilitys_area_is_the_maps_but_one_made_from_it_does_nothing()
    {
        var own = _map.Objects.Create(ObjectKind.Ability, "Abgs");
        _map.Objects.Set(ObjectKind.Ability, "Abgs", [new NewValue("aare", 1, "448")]);

        var first = Place(Ziggurat, 2048, 4032);
        Place(Made("hhou", own), 6016, 4032);

        Assert.Equal(Around((first, 448)), Blight());
    }

    [InstallFact]
    public void One_that_is_moved_copied_or_pasted_has_it_there_too_and_leaves_it_where_it_was()
    {
        var first = Place(Ziggurat, 1536, 1536);
        var before = Around((first, Small));
        _map.Terrain.Do(edit => ThingEdits.Move(edit, new MoveArgs([new ThingSpot(first, 1536, 3072)])));
        before.UnionWith(Around((first, Small)));
        Assert.Equal(before, Blight());

        var second = Assert.Single(_map.Terrain.Do(edit => ThingEdits.Duplicate(edit, new DuplicateArgs([first], 2048))));
        before.UnionWith(Around((second, Small)));
        Assert.Equal(before, Blight());

        var clip = TerrainClip.Of(State, new CopyThingsArgs([first]));
        var third = Assert.Single(_map.Terrain.Do(edit => clip.Paste(edit, new PasteArgs(5632, 5632, new PasteParts(false, false, false, false, true)))));
        before.UnionWith(Around((third, Small)));
        Assert.Equal(before, Blight());

        _map.Terrain.Do(edit => ThingEdits.Remove(edit, new ThingsArgs([first, second, third])));
        Assert.Equal(before, Blight());
    }

    [InstallFact]
    public void One_that_only_gets_other_values_lays_none()
    {
        var ziggurat = Place(Ziggurat, 4032, 4032);
        _map.Terrain.Strokes.Go(new StrokeArgs(1, GroundTool.BlightRemove, [new MapPoint(4096, 4096)], new Brush(BrushShape.Square, 8, 1)));
        Assert.Empty(Blight());

        _map.Terrain.Do(edit => Properties.Set(edit, new SetPropertiesArgs([ziggurat], new ThingValues(Owner: 15))));
        _map.Terrain.Do(edit => ThingEdits.Move(edit, new MoveArgs([new ThingSpot(ziggurat, 4032, 4032)])));

        Assert.Empty(Blight());
    }

    [InstallFact]
    public void The_pathing_around_it_only_gets_the_mark_whoever_made_it()
    {
        const byte Made = 0x4A;
        var (near, far) = (State.Ground!.CellAt(4500, 4000)!.Value, State.Ground.CellAt(5500, 4000)!.Value);
        State.Ground.Cells![near] = State.Ground.Cells[far] = Made;

        Place(Ziggurat, 4032, 4032);

        Assert.Equal((Made | 0x20, Made), (State.Ground.Cells[near], State.Ground.Cells[far]));
    }

    // Raising a plateau: what lies beside its cliffs goes, and what is on it stays, as in World Editor.
    [InstallFact]
    public void A_cliff_takes_the_blight_beside_it_off_and_that_on_it_stays()
    {
        Place("unpl", 4096, 4096);
        var before = Blight();
        var tiles = State.Ground!.Terrain.TerrainTiles.Select(corner => corner.Texture).ToList();
        var (x, y) = (4096 - 256, 4096 + 128);

        _map.Terrain.Strokes.Go(new StrokeArgs(1, GroundTool.CliffUp, [new MapPoint(x, y)], new Brush(BrushShape.Square, 3, 1)));

        // The plateau is five by five corners, and the cliffs around it lie between its outermost and those one further out.
        var middle = State.Ground.Nearest(x, y);
        var gone = before.Except(Blight()).Select(corner =>
            Math.Max(Math.Abs((corner % 65) - (middle % 65)), Math.Abs((corner / 65) - (middle / 65)))).ToList();
        Assert.Equal([(2, 16), (3, 24)], gone.CountBy(each => each).Select(each => (each.Key, each.Value)).Order());
        Assert.Equal(tiles, State.Ground.Terrain.TerrainTiles.Select(corner => corner.Texture));

        // The brush lays none there either.
        _map.Terrain.Strokes.Go(new StrokeArgs(2, GroundTool.Blight, [new MapPoint(x, y)], new Brush(BrushShape.Square, 5, 1)));
        Assert.Equal(before.Count - 40, Blight().Intersect(before).Count());
        Assert.True(_map.Map.Undo() && _map.Map.Undo());
        Assert.Equal(before, Blight());
    }

    private int Place(string type, float x, float y) => Assert.Single(_map.Terrain.Do(edit =>
        ThingEdits.Place(edit, new PlaceArgs(ThingKind.Unit, type, 15, [new PlaceSpot(x, y)]))));

    private string Made(string from, string abilities)
    {
        var type = _map.Objects.Create(ObjectKind.Unit, from);
        _map.Objects.Set(ObjectKind.Unit, type, [new NewValue("uabi", 0, abilities)]);
        return type;
    }

    private SortedSet<int> Blight() => [.. State.Ground!.Terrain.TerrainTiles.Index().Where(corner => corner.Item.IsBlighted).Select(corner => corner.Index)];

    // The corners at most so far from each building.
    private SortedSet<int> Around(params (int Building, int Reach)[] buildings) =>
    [
        .. Enumerable.Range(0, 65 * 65).Where(corner => buildings.Any(each =>
            each.Reach > 0 && Vector2.Distance(ThingEdits.PlaceOf(State.Need(each.Building)), new Vector2(corner % 65, corner / 65) * 128) <= each.Reach)),
    ];
}
