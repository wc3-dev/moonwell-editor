using MoonwellEditor.TerrainRules;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain;

/// <summary>
/// The pathing pictures of the map's doodads and walkable destructables (bridges), which World Editor bakes into the map's
/// pathing; other destructables are the game's when it runs.
/// </summary>
internal sealed class PlacedStamps(TypeLooks looks)
{
    /// <summary>A thing's picture where it stands; null when it has none in the map's pathing.</summary>
    public PathingStamp? Of(WidgetData? thing)
    {
        if (thing is not DoodadData doodad)
        {
            return null;
        }

        var id = thing.TypeId.ToRawcode();
        var destructable = looks.Find(ObjectKind.Destructable, id);
        var bridge = destructable?.Text("bwal") == "1";
        var footprint = destructable == null
            ? looks.FootprintOf(looks.Find(ObjectKind.Doodad, id), "dptx")
            : bridge ? looks.FootprintOf(destructable, "bptx") : null;
        return footprint == null
            ? null
            : new PathingStamp(thing.Position.X, thing.Position.Y, looks.FixedFacingOf(doodad) ?? thing.Rotation, footprint.Picture, bridge);
    }

    /// <summary>The pictures of some doodads and destructables.</summary>
    public IReadOnlyList<PathingStamp> On(IEnumerable<DoodadData> things) => [.. things.Select(Of).OfType<PathingStamp>()];

    /// <summary>How many tiles away from its place a picture can reach, whichever way it is turned.</summary>
    public int ReachOf(PathingStamp stamp) =>
        (int)MathF.Ceiling(Math.Max(stamp.Picture.Width, stamp.Picture.Height) / (float)(2 * Pathing.CellsAcross)) + 1;
}
