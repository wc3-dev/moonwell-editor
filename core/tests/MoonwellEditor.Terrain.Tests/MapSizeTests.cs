using System.Numerics;
using MoonwellEditor.Bridge;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.Terrain.Tests;

/// <summary>Another size of a map, here one of 64 by 64 tiles from 0, 0, of which 4 on each side are not played on.</summary>
public sealed class MapSizeTests : IDisposable
{
    private const int Across = 64;

    private readonly MadeMap _map = new(TestGame.Export) { GameFiles = new NoGameFiles() };

    public MapSizeTests()
    {
        _map.Put(Grids.Flat(Across + 1, Across + 1));
        _map.Put(new MapPathingMap(MapPathingMapFormatVersion.v0)
        {
            Width = Across * 4, Height = Across * 4, Cells = [.. Enumerable.Repeat((PathingType)0x40, Across * Across * 16)],
        });
        _map.Put(new MapInfo(War3Net.Build.Info.MapInfoFormatVersion.v31)
        {
            GameVersion = new Version(1, 32, 0, 0),
            CameraBounds = new Quadrilateral(0, 0, 0, 0),
            CameraBoundsComplements = new RectangleMargins(4, 4, 4, 4),
        });
    }

    public void Dispose() => _map.Dispose();

    [Theory]
    [InlineData(64, -96)]
    [InlineData(-96, 64)]
    public void A_map_can_be_moved_off_all_that_it_was(int first, int last)
    {
        foreach (var args in new[] { new SetBoundsArgs(first, 0, last, 0, 0, 0, 0, 0), new SetBoundsArgs(0, first, 0, last, 0, 0, 0, 0) })
        {
            Set(args);
            var ground = _map.Terrain.State.Ground!;
            Assert.Equal(Across * (Across / 2) * 16, ground.Cells!.Length);
            Assert.DoesNotContain((byte)0, ground.Cells);
            Assert.True(_map.Map.Undo());
        }
    }

    [Theory]
    [InlineData(0, 32, 2048, 100)]
    [InlineData(0, -32, 2048, 100)]
    [InlineData(0, 0, 2048, 8000)]
    [InlineData(1, 0, 100, 2048)]
    [InlineData(1, 0, 8000, 2048)]
    public void A_start_location_moves_in_as_far_as_the_camera_goes(int side, int add, float x, float y)
    {
        _map.Put(new UnitData { TypeId = "sloc".FromRawcode(), Position = new Vector3(x, y, 0), Scale = Vector3.One });

        // 32 tiles go on the side where it stands.
        var low = side == 0 ? y < 4096 : x < 4096;
        Set(side == 0
            ? new SetBoundsArgs(add, low ? -32 : 0, 0, low ? 0 : -32, 4, 4, 4, 4)
            : new SetBoundsArgs(low ? -32 : 0, add, low ? 0 : -32, 0, 4, 4, 4, 4));

        var camera = _map.Terrain.State.Info!.CameraBounds;
        var start = Assert.Single(_map.Terrain.State.Things.All).Value.Position;
        if (side == 0)
        {
            Assert.Equal(low ? camera.BottomLeft.Y : camera.TopRight.Y, start.Y);
        }
        else
        {
            Assert.Equal(low ? camera.BottomLeft.X : camera.TopRight.X, start.X);
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-32)]
    public void Cells_that_another_program_made_stay_when_the_map_gets_another_place(int right)
    {
        // Uneven ground, and a wall in the pathing alone.
        var terrain = Grids.Flat(Across + 1, Across + 1);
        for (var index = 0; index < terrain.TerrainTiles.Count; index++)
        {
            terrain.TerrainTiles[index].Height = index % 7 / 16f;
        }

        _map.Put(terrain);
        _map.Put(new MapPathingMap(MapPathingMapFormatVersion.v0)
        {
            Width = Across * 4, Height = Across * 4,
            Cells = [.. Enumerable.Range(0, Across * Across * 16).Select(cell => (PathingType)(cell % (Across * 4) == 64 ? 0x4A : 0x40))],
        });

        Set(new SetBoundsArgs(32, 0, right, 0, 4, 4, 4, 4));

        Assert.Equal(Across * 4, _map.Terrain.State.Ground!.Cells!.Count(cell => cell == 0x4A));
    }

    [Fact]
    public void New_ground_beside_blight_has_the_blight_in_its_pathing_too()
    {
        // At the left and at the bottom side.
        _map.Terrain.Strokes.Go(new StrokeArgs(1, GroundTool.Blight, [new MapPoint(0, 4096), new MapPoint(4096, 0)], new Brush(BrushShape.Square, 3, 1), Last: true));
        var old = _map.Terrain.State.Ground!.Cells!.ToArray();

        Set(new SetBoundsArgs(32, 32, 0, 0, 36, 36, 4, 4));

        var ground = _map.Terrain.State.Ground!;
        Assert.True(ground.Terrain.At(10, 64).IsBlighted);
        Assert.Equal((0xEE, 0xEE, 0xCE), (CellAt(10, 64), CellAt(64, 10), CellAt(10, 10)));
        Assert.Equal(old, Enumerable.Range(0, old.Length).Select(cell => ground.Cells![
            (((cell / (Across * 4)) + 128) * ground.CellsAcross) + (cell % (Across * 4)) + 128]));

        int CellAt(int column, int row) => ground.Cells![(row * 4 * ground.CellsAcross) + (column * 4)];
    }

    [Fact]
    public void A_special_doodad_keeps_its_place_on_the_ground()
    {
        var file = new MapDoodads(MapWidgetsFormatVersion.v8, MapWidgetsSubVersion.v11, true);
        file.SpecialDoodads.Add(new SpecialDoodadData { TypeId = "ZCv1".FromRawcode(), Position = new System.Drawing.Point(40, 20) });
        _map.Put(file);

        Set(new SetBoundsArgs(32, 32, 0, 0, 4, 4, 4, 4));
        _map.Map.Save();

        using var reader = new BinaryReader(File.OpenRead(Path.Combine(_map.Folder, MapDoodads.FileName)));
        Assert.Equal(new System.Drawing.Point(72, 52), Assert.Single(reader.ReadMapDoodads().SpecialDoodads).Position);
    }

    [Theory]
    [InlineData("war3map.wpm")]
    [InlineData("war3map.doo")] // which the pathing is worked out from
    [InlineData("war3map.w3b")]
    public void A_map_whose_pathing_cannot_be_read_or_made_keeps_its_size(string name)
    {
        _map.Put(name, [99, 0, 0, 0]);

        var refused = Assert.Throws<RefusedException>(() => Set(new SetBoundsArgs(32, 0, 0, 0, 4, 4, 4, 4)));

        Assert.Equal(TerrainError.TerrainFile, refused.Code);
    }

    [Fact]
    public void What_is_on_a_ramp_that_is_cut_through_follows_the_ground()
    {
        var terrain = Grids.Flat(Across + 1, Across + 1);
        foreach (var row in Enumerable.Range(0, Across + 1))
        {
            foreach (var column in Enumerable.Range(33, 32))
            {
                terrain.At(column, row).CliffLevel = 3;
            }

            foreach (var column in Enumerable.Range(31, 3))
            {
                terrain.At(column, row).IsRamp = row is >= 20 and <= 24;
            }
        }

        _map.Put(terrain);
        var state = _map.Terrain.State;
        state.PathingWith([]).All().CopyTo(state.Ground!.Cells!, 0); // the pathing of the whole map
        var number = _map.Terrain.Do(edit => ThingEdits.Place(
            edit, new PlaceArgs(ThingKind.Doodad, "ZPlp", 0, [new PlaceSpot(4064, 22 * 128, 0, Variation: 0)])))[0];
        Assert.Equal((0, 0), (Above(), Wrong()));

        Set(new SetBoundsArgs(0, 0, -32, 0, 4, 4, 0, 4)); // the 32 columns on the right go

        Assert.Equal((0, 0), (Above(), Wrong()));

        float Above() => state.Need(number).Position is var at ? at.Z - state.Grid!.GroundAt(at.X, at.Y) : 0;
        int Wrong() => state.PathingWith([]).All().Zip(state.Ground!.Cells!).Count(cell => cell.First != cell.Second);
    }

    [Theory]
    [InlineData(0, 5)] // 5 tiles on the left that are not played on
    [InlineData(32, 4)] // 32 tiles more on the right
    public void What_lay_beside_the_map_already_stays_when_nothing_is_cut(int addRight, int left)
    {
        var tree = "LTlt".FromRawcode();
        _map.Put(new DoodadData
        {
            TypeId = tree, SkinId = tree, Position = new Vector3(-200, 1000, 0), Scale = Vector3.One, Life = 100, MapItemTableId = -1,
        });
        var regions = new MapRegions(MapRegionsFormatVersion.v5);
        regions.Regions.Add(new Region { Name = "Beside", Left = -512, Right = -128, Bottom = 0, Top = 128, AmbientSound = "" });
        _map.Put(regions);

        Set(new SetBoundsArgs(0, 0, addRight, 0, left, 4, 4, 4));

        Assert.Equal((1, 1), (_map.Terrain.State.Things.All.Count, _map.Terrain.State.Regions.All.Count));
    }

    [Fact]
    public void The_size_that_the_map_has_is_no_edit()
    {
        Set(new SetBoundsArgs(32, 0, 0, 0, 4, 4, 4, 4));
        Set(new SetBoundsArgs(0, 0, 0, 0, 4, 4, 4, 4));

        Assert.True(_map.Map.Undo());

        Assert.Equal(Across + 1, _map.Terrain.State.Ground!.Columns); // 97: the undo took back the second one
    }

    [Fact]
    public void A_pathing_file_of_another_size_is_told_of_and_left_as_it_is()
    {
        var pathing = new MapPathingMap(MapPathingMapFormatVersion.v0) { Width = 128, Height = 128, Cells = [.. new PathingType[128 * 128]] };
        _map.Put(pathing);
        var bytes = File.ReadAllBytes(Path.Combine(_map.Folder, MapPathingMap.FileName));

        Assert.Contains(_map.Terrain.Drawn(GraphicsMode.Sd).Scene.Problems, problem => problem.Contains(MapPathingMap.FileName));
        Assert.Equal(TerrainError.TerrainFile, Assert.Throws<RefusedException>(() => Set(new SetBoundsArgs(32, 0, 0, 0, 4, 4, 4, 4))).Code);
        _map.Terrain.Do(edit => edit.Corner(500).Height += 1);
        _map.Map.Save();

        Assert.Equal(bytes, File.ReadAllBytes(Path.Combine(_map.Folder, MapPathingMap.FileName)));
    }

    [Fact]
    public void A_special_doodad_goes_with_its_ground_and_comes_back_with_an_undo()
    {
        var file = new MapDoodads(MapWidgetsFormatVersion.v8, MapWidgetsSubVersion.v11, true);
        file.SpecialDoodads.Add(new SpecialDoodadData { TypeId = "ZCv1".FromRawcode(), Position = new System.Drawing.Point(10, 20) });
        file.SpecialDoodads.Add(new SpecialDoodadData { TypeId = "ZCv2".FromRawcode(), Position = new System.Drawing.Point(40, 20) });
        _map.Put(file);

        Set(new SetBoundsArgs(-32, 0, 0, 0, 4, 4, 4, 4));

        Assert.Equal(new System.Drawing.Point(8, 20), Assert.Single(_map.Terrain.State.SpecialDoodads).Position);
        Assert.True(_map.Map.Undo());
        Assert.Equal([10, 40], _map.Terrain.State.SpecialDoodads.Select(doodad => doodad.Position.X));
        Assert.False(_map.Map.State().Dirty);
    }

    [Theory]
    [InlineData(-32, 0, 0, 0)]
    [InlineData(0, 0, -32, -32)]
    public void Pathing_and_things_fit_the_ground_of_another_size(int left, int bottom, int right, int top)
    {
        var terrain = Grids.Flat(Across + 1, Across + 1);
        terrain.CliffTypes.Add(CliffType.L_Dirt);
        _map.Put(terrain);
        var random = new Random(5);
        GroundTool[] tools = [GroundTool.CliffUp, GroundTool.Ramp, GroundTool.CliffDown, GroundTool.Ramp, GroundTool.ShallowWater];
        for (var stroke = 1; stroke <= 400; stroke++)
        {
            // Most of them near the middle, where the map is cut.
            var (along, across) = (random.Next(Across + 1) * 128f, random.Next((Across / 2) - 4, (Across / 2) + 5) * 128f);
            var at = stroke % 2 == 0 ? new MapPoint(along, across) : new MapPoint(across, along);
            try
            {
                _map.Terrain.Strokes.Go(new StrokeArgs(stroke, tools[stroke % tools.Length], [at], new Brush(BrushShape.Square, random.Next(1, 4), 0)));
            }
            catch (RefusedException refused) when (refused.Code is TerrainError.TooLow)
            {
                // Water begun by chance on land that has no level below it.
            }
        }

        var state = _map.Terrain.State;
        state.PathingWith([]).All().CopyTo(state.Ground!.Cells!, 0);
        var spots = Enumerable.Range(0, Across * Across).Select(at => new PlaceSpot(((at % Across) + 0.5f) * 128f, (at / Across) * 128f, Variation: 0));
        _map.Terrain.Do(edit => ThingEdits.Place(edit, new PlaceArgs(ThingKind.Unit, "hfoo", 0, [.. spots], true)));

        Set(new SetBoundsArgs(left, bottom, right, top, 0, 0, 0, 0));

        Assert.Equal(state.PathingWith([]).All(), state.Ground!.Cells!);
        Assert.All(state.Things.All.Values, thing =>
            Assert.Equal(state.Grid!.GroundAt(thing.Position.X, thing.Position.Y), thing.Position.Z, 0.5f));
    }

    private void Set(SetBoundsArgs args) => _map.Terrain.Do(edit => MapSize.Set(edit, args));
}
