using MoonwellEditor.Files;
using MoonwellEditor.MapScript;
using War3Net.Build.Widget;

namespace MoonwellEditor.Terrain;

/// <summary>
/// The things placed on a map, with what the view needs to draw them: each type's model, scale and tint from the map's
/// objects, unsaved changes included, and the name triggers use.
/// </summary>
/// <param name="looks">What their types look like.</param>
/// <param name="grid">The map's ground; null without it, and things then stand at their files' heights.</param>
/// <param name="cells">Where units can walk and ships float, a byte a cell; null for a map without the file.</param>
/// <param name="bridges">Whether bridges take up room too, which other things stand on.</param>
internal sealed class PlacedThings(TypeLooks looks, TerrainGrid? grid, byte[]? cells, bool bridges = false)
{
    private readonly List<CastShadow> _cast = [];
    private readonly PlacedDoodads _doodads = new(looks, grid, bridges);
    private readonly PlacedUnits _units = new(looks, grid, cells);

    /// <summary>The shadows that the buildings and destructables made so far cast on the ground in Classic.</summary>
    public IReadOnlyList<CastShadow> Cast => _cast;

    /// <summary>A thing by its number, as the view draws it.</summary>
    public PlacedThing Of(int number, WidgetData thing)
    {
        var (placed, shadow) = thing is DoodadData doodad ? _doodads.Of(number, doodad) : _units.Of(number, (UnitData)thing);
        if (shadow != null)
        {
            _cast.Add(shadow);
        }

        return placed;
    }

    /// <summary>
    /// Along one axis, where the game puts a building or a destructable whose pathing texture is <paramref name="cells"/>
    /// across: the 64 grid toward 0, then 32 further from 0 when half the cells is odd, a place of 0 counting as above (seen in
    /// the game, 2026-11-08, for CreateDestructable, and measured in 3.0.1 for those of the map's files).
    /// </summary>
    internal static float OnGrid(float at, int cells)
    {
        var grid = 64f * MathF.Truncate(at / 64f);
        return cells / 2 % 2 == 1 ? grid + (at < 0 ? -32f : 32f) : grid;
    }

    /// <summary>
    /// Along one axis, where the game puts a doodad whose pathing texture is <paramref name="cells"/> across, or such a
    /// destructable with the state's first flag: the nearest place of the 64 grid, or between two of them when half the cells is
    /// odd (measured in 3.0.1). In the middle between two of these it is the greater one, or the lesser when <paramref name="down"/>.
    /// </summary>
    internal static float Nearest(float at, int cells, bool down = false)
    {
        var off = cells / 2 % 2 == 1 ? 32f : 0f;
        var places = (at - off) / 64f;
        return (64f * (down ? MathF.Ceiling(places - 0.5f) : MathF.Floor(places + 0.5f))) + off;
    }

    /// <summary>The name of a type that stands for one picked by chance when the game starts; null for any other.</summary>
    internal static string? RandomName(string id) =>
        id == ThingRules.RandomUnit ? Texts.Get("terrain.randomUnit")
        : id == ThingRules.RandomBuilding ? Texts.Get("terrain.randomBuilding")
        : id == ThingRules.RandomItem ? Texts.Get("terrain.randomItem")
        : null;
}
