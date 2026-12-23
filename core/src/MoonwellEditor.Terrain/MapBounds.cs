using War3Net.Build.Environment;
using War3Net.Build.Info;

namespace MoonwellEditor.Terrain;

/// <summary>A rectangle in the game's coordinates.</summary>
/// <param name="Left">Its left edge.</param>
/// <param name="Bottom">Its bottom edge.</param>
/// <param name="Right">Its right edge.</param>
/// <param name="Top">Its top edge.</param>
public sealed record MapRect(float Left, float Bottom, float Right, float Top);

/// <summary>How much of the map is played on, as <c>war3map.w3i</c> has it.</summary>
/// <param name="Playable">The playable area.</param>
/// <param name="Camera">Where the camera's target keeps to.</param>
public sealed record MapBounds(MapRect Playable, MapRect Camera)
{
    private const float TileSize = 128f;

    /// <summary>The bounds of a map; null without its info.</summary>
    internal static MapBounds? Of(MapEnvironment terrain, MapInfo? info)
    {
        if (info?.CameraBoundsComplements is not { } margins)
        {
            return null;
        }

        var camera = info.CameraBounds;
        return new MapBounds(
            new MapRect(
                terrain.Left + (margins.Left * TileSize),
                terrain.Bottom + (margins.Bottom * TileSize),
                terrain.Right - (margins.Right * TileSize),
                terrain.Top - (margins.Top * TileSize)),
            new MapRect(camera.BottomLeft.X, camera.BottomLeft.Y, camera.TopRight.X, camera.TopRight.Y));
    }
}
