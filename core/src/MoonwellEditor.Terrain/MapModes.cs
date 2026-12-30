using MoonwellEditor.Files.Game;
using War3Net.Build.Info;

namespace MoonwellEditor.Terrain;

/// <summary>Which graphics mode the game shows a map in.</summary>
internal static class MapModes
{
    /// <summary>
    /// The mode a map is shown in to a player who chose <paramref name="chosen"/>: that one where the map's options have it, else
    /// the nearest below it, else the nearest above. A map that has none of the three, or Classic and Reforged alone, as every map
    /// from before Definitive Edition, is shown in any. What stands on the map follows it too: its models and sizes are those of
    /// the mode the map is shown in, not of the one chosen. (Seen in the game, 3.0.1, every combination in every setting,
    /// 2026-12-23.)
    /// </summary>
    public static GraphicsMode Shown(MapInfo? info, GraphicsMode chosen)
    {
        if (info?.SupportedModes is not { } modes || modes is 0 or (SupportedModes.SD | SupportedModes.HD))
        {
            return chosen;
        }

        GraphicsMode[] has = [.. Enum.GetValues<GraphicsMode>().Where(mode => modes.HasFlag(Flag(mode)))];
        return has.Length == 0 ? chosen : has.Where(mode => mode <= chosen).DefaultIfEmpty(has[0]).Max();
    }

    private static SupportedModes Flag(GraphicsMode mode) => mode switch
    {
        GraphicsMode.Sd => SupportedModes.SD,
        GraphicsMode.Hd => SupportedModes.HD,
        _ => SupportedModes.DE,
    };
}
