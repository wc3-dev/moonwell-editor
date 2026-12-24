using War3Net.Build.Environment;
using War3Net.Build.Info;

namespace MoonwellEditor.MapScript;

/// <summary>The part of a map that is played on, in the game's coordinates.</summary>
/// <param name="Left">Its left edge.</param>
/// <param name="Bottom">Its bottom edge.</param>
/// <param name="Right">Its right edge.</param>
/// <param name="Top">Its top edge.</param>
public sealed record PlayableArea(float Left, float Bottom, float Right, float Top)
{
    private const float TileSize = 128f;

    /// <summary>The terrain without the margins in <c>war3map.w3i</c>; null where that has none.</summary>
    public static PlayableArea? Of(MapEnvironment terrain, MapInfo info) => info.CameraBoundsComplements is { } margins
        ? new PlayableArea(
            terrain.Left + (margins.Left * TileSize),
            terrain.Bottom + (margins.Bottom * TileSize),
            terrain.Right - (margins.Right * TileSize),
            terrain.Top - (margins.Top * TileSize))
        : null;
}
