using MoonwellEditor.TerrainRules;
using War3Net.Build.Info;

namespace MoonwellEditor.Terrain;

/// <summary>What the drawn map has of its info, besides what comes with its ground.</summary>
/// <param name="Water">How the water looks.</param>
/// <param name="Fog">The fog; null for none.</param>
/// <param name="Light">The tileset whose light the map has; 0 for its own tileset's.</param>
/// <param name="Modes">The graphics modes that the map can be shown in.</param>
/// <param name="FaintOutside">Whether what lies outside the playable area shows faintly.</param>
internal sealed record InfoLook((HdWater? Hd, int Tint) Water, MapFog? Fog, int Light, SupportedModes Modes, bool FaintOutside)
{
    /// <summary>What it has of an info.</summary>
    public static InfoLook Of(MapInfo info) => new(
        TerrainRules.Water.LookOf(info),
        MapFog.Of(info),
        (int)info.LightEnvironment,
        info.SupportedModes,
        info.MapFlags.HasFlag(MapFlags.MaskedAreasArePartiallyVisible));
}
