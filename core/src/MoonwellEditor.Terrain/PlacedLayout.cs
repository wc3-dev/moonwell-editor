using MoonwellEditor.MapScript;
using War3Net.Build.Environment;
using War3Net.Build.Info;
using War3Net.Build.Widget;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.Terrain;

/// <summary>
/// How a map's info says that the files of the placed things and of the cameras are laid out. Older ones do not say it themselves, so with an
/// info that says something else they have to be written again.
/// </summary>
/// <param name="Players">How many players there can be, whose numbers the neutral ones come right after (<see cref="UnitOwner.Players"/>).</param>
/// <param name="Skins">Whether what is placed has a skin.</param>
/// <param name="LocalAngles">Whether a camera has a local pitch, yaw and roll.</param>
/// <param name="Expansion">Whether a unit has a hero's own attributes and can drop from a table of the map.</param>
internal readonly record struct PlacedLayout(int Players, bool Skins, bool LocalAngles, bool Expansion)
{
    // World Editor's first build that is known to write skins, of 1.32. The last one without is 6072, of 1.31.
    private const int WithSkins = 6092;

    /// <summary>The layout that an info says.</summary>
    public static PlacedLayout Of(MapInfo info) =>
        new(
            UnitOwner.Players(info), (int)info.EditorVersion >= WithSkins, CamerasFile.HasLocalAngles(info),
            info.MapFlags.HasFlag(MapFlags.RequiresExpansion));

    /// <summary>The files that are other ones in another layout, by their names.</summary>
    public IEnumerable<string> Differing(PlacedLayout other)
    {
        if (Skins != other.Skins)
        {
            yield return MapDoodads.FileName;
        }

        if (Skins != other.Skins || Players != other.Players || Expansion != other.Expansion)
        {
            yield return MapUnits.FileName;
        }

        if (LocalAngles != other.LocalAngles)
        {
            yield return MapCameras.FileName;
        }
    }
}
