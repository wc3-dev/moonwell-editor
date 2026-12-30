using War3Net.Build.Info;

namespace MoonwellEditor.Terrain;

/// <summary>The map's fog, as its info has it.</summary>
/// <param name="Style">
/// 0 linear, 1 exponential, 2 exponential squared, 3 by height, 4 and 5 the two exponential ones between the start and the
/// end.
/// </param>
/// <param name="Start">How far away it begins.</param>
/// <param name="End">How far away it is at its thickest.</param>
/// <param name="Density">How dense it is, for the exponential styles.</param>
/// <param name="Color">Its colour, 0xRRGGBB.</param>
/// <param name="HeightStart">The height the fog by height begins at; it thickens downwards.</param>
/// <param name="HeightEnd">The height from which down it is at its thickest.</param>
/// <param name="LinearStart">How far away the linear fog that the one by height has with it begins.</param>
/// <param name="LinearEnd">How far away that one is at its thickest.</param>
/// <param name="Most">How thick the fog gets at most, 0 to 1; Classic does not go by it.</param>
public sealed record MapFog(
    int Style,
    float Start,
    float End,
    float Density,
    int Color,
    float HeightStart = 0,
    float HeightEnd = 0,
    float LinearStart = 0,
    float LinearEnd = 0,
    float Most = 1)
{
    /// <summary>
    /// A map's fog; null for none. A map whose flag does not turn its own on has the game's, which is none. Before the
    /// format of 3.0.0 a map had no fog by height and no limit to it.
    /// </summary>
    internal static MapFog? Of(MapInfo? info)
    {
        if (info == null || !info.MapFlags.HasFlag(MapFlags.HasTerrainFog))
        {
            return null;
        }

        var fog = new MapFog((int)info.FogStyle, info.FogStartZ, info.FogEndZ, info.FogDensity, info.FogColor.ToArgb() & 0xFFFFFF);
        return info.FormatVersion < MapInfoFormatVersion.v39
            ? fog
            : fog with
            {
                HeightStart = info.FogHeightStart,
                HeightEnd = info.FogHeightEnd,
                LinearStart = info.FogLinearStart,
                LinearEnd = info.FogLinearEnd,
                Most = info.FogMaxOpacity,
            };
    }
}
