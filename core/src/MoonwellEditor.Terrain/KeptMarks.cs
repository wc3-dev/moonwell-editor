using System.Numerics;
using War3Net.Build.Environment;
using War3Net.Build.Info;
using War3Net.Build.Widget;

namespace MoonwellEditor.Terrain;

/// <summary>A mark for the minimap where it is on the map.</summary>
/// <param name="Kind">What it shows.</param>
/// <param name="Color">Its colour, 0xRRGGBB.</param>
/// <param name="At">Its place, in the game's coordinates.</param>
internal readonly record struct MinimapMark(PreviewIconType Kind, int Color, Vector2 At);

/// <summary>
/// The minimap's marks of a map whose file has not all its units. An optimised or protected map has its units in the script alone, and
/// its units' file, which only World Editor reads, is not there or has a start location at most. So the marks that it has are kept, and
/// only what is placed since adds others. All 21 such maps among some 660 have a player without a start location in that file, and no
/// other map does.
/// </summary>
/// <param name="Marks">The marks of the file that no unit of the map makes.</param>
/// <param name="Without">The marks that units made as the map was read, and that the file does not have.</param>
internal sealed record KeptMarks(IReadOnlyList<MinimapMark> Marks, IReadOnlySet<MinimapMark> Without)
{
    /// <summary>The marks to keep of a map that was just read; null when its units' file has all its units.</summary>
    public static KeptMarks? Of(TerrainState state, TerrainFiles files)
    {
        if (state.Ground == null || HasAll(files.Units, files.Info) || files.Unreadable.ContainsKey(MapUnits.FileName)
            || Minimap.Read(files.Bytes.GetValueOrDefault(MapPreviewIcons.FileName)) is not { } icons)
        {
            return null;
        }

        var bounds = Minimap.BoundsOf(state);
        var (marks, without) = (icons.Select(icon => Minimap.MarkOf(icon, bounds)).ToList(), new HashSet<MinimapMark>());
        foreach (var made in Minimap.MarksOfUnits(state))
        {
            var icon = Minimap.Key(Minimap.IconOf(made, bounds));
            var at = marks.FindIndex(mark => Minimap.Key(Minimap.IconOf(mark, bounds)) == icon);
            if (at < 0)
            {
                without.Add(made);
            }
            else
            {
                marks.RemoveAt(at);
            }
        }

        return new KeptMarks(marks, without);
    }

    private static bool HasAll(MapUnits? units, MapInfo? info)
    {
        var starts = (units?.Units ?? []).Where(unit => unit.IsStart()).Select(unit => unit.OwnerId).ToHashSet();
        return units != null && (info?.Players ?? []).All(player => starts.Contains(player.Id));
    }
}
