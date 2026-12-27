using System.Numerics;
using War3Net.Build.Common;
using War3Net.Build.Environment;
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

    private void Set(SetBoundsArgs args) => _map.Terrain.Do(edit => MapSize.Set(edit, args));
}
