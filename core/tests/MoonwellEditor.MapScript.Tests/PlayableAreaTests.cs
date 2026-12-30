using MoonwellEditor.Files;
using War3Net.Build.Extensions;
using War3Net.Build.Info;

namespace MoonwellEditor.MapScript.Tests;

public sealed class PlayableAreaTests
{
    [Fact]
    public void The_playable_area_is_the_terrain_without_the_margins_of_the_map_info()
    {
        var terrain = Grids.Flat(columns: 65, rows: 33);
        using var reader = new BinaryReader(new MemoryStream(SmallMap.File(MapInfo.FileName)));
        var info = reader.ReadMapInfo();
        info.CameraBoundsComplements = new(6, 5, 4, 3); // left, right, bottom, top

        Assert.Equal(
            new PlayableArea(terrain.Left + (6 * 128), terrain.Bottom + (4 * 128), terrain.Right - (5 * 128), terrain.Top - (3 * 128)),
            PlayableArea.Of(terrain, info));

        info.CameraBoundsComplements = null;
        Assert.Null(PlayableArea.Of(terrain, info));
    }
}
