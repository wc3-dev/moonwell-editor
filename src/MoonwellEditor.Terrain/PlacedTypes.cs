using MoonwellEditor.Files.Game;
using MoonwellEditor.MapScript;
using MoonwellEditor.Session;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain;

/// <summary>
/// What the terrain has of the types of the things on it: the pathing pictures under them, and how they look on the minimap. Two of
/// these, from before an edit of the types and from after it, tell what the edit changes there.
/// </summary>
internal sealed class PlacedTypes
{
    // The fields that say how a type looks from above.
    private static readonly string[] DestructableFields = ["btxf", "bvcr", "bvcg", "bvcb", "bmis", "bmas", "bfxr", "btco"];
    private static readonly string[] DoodadFields = ["dvr1", "dvg1", "dvb1", "ddes", "dmis", "dmas", "dfxr", "dflt", "dtco"];

    private readonly Dictionary<int, PathingStamp> _stamps = [];
    private readonly HashSet<string> _looks = [];

    /// <summary>What the terrain has of the types now.</summary>
    /// <param name="state">The terrain.</param>
    /// <param name="only">The one type that matters; null for all, of which the looks are not asked for.</param>
    public PlacedTypes(TerrainState state, EditedObject? only)
    {
        var looks = state.LooksIn(GraphicsMode.Sd);
        var stamps = new PlacedStamps(looks);
        var seen = new HashSet<(int Type, int Skin, int Variation)>();
        foreach (var (number, thing) in state.Things.All)
        {
            if (only != null && thing.TypeId.ToRawcode() != only.Id && thing.SkinId.ToRawcode() != only.Id)
            {
                continue;
            }

            if (stamps.Of(thing) is { } stamp)
            {
                _stamps[number] = stamp;
            }

            if (only != null && seen.Add((thing.TypeId, thing.SkinId, thing.Variation)))
            {
                _looks.Add($"{thing.TypeId} {thing.SkinId} {thing.Variation} {LookOf(state, looks, thing)}");
            }
        }
    }

    /// <summary>Whether what is placed looks the same on the minimap.</summary>
    public bool LooksAs(PlacedTypes other) => _looks.SetEquals(other._looks);

    /// <summary>The pathing pictures here that are other ones there, or that are not there.</summary>
    public IEnumerable<PathingStamp> Without(PlacedTypes other) =>
        Changed(other).Select(number => _stamps[number]);

    /// <summary>The numbers of the things with pathing pictures here that are other ones there, or that are not there.</summary>
    public IEnumerable<int> Changed(PlacedTypes other) =>
        _stamps.Where(each => !Same(each.Value, other._stamps.GetValueOrDefault(each.Key))).Select(each => each.Key);

    private static bool Same(PathingStamp one, PathingStamp? other) => other != null
        && (one.X, one.Y, one.Facing, one.Bridge, one.Picture.Width, one.Picture.Height)
            == (other.X, other.Y, other.Facing, other.Bridge, other.Picture.Width, other.Picture.Height)
        && one.Picture.Pixels.AsSpan().SequenceEqual(other.Picture.Pixels);

    // A unit is a mark there or nothing.
    private static string LookOf(TerrainState state, TypeLooks looks, WidgetData thing)
    {
        if (thing is UnitData unit)
        {
            return $"{Minimap.KindOf(state, unit)}";
        }

        var id = thing.TypeId.ToRawcode();
        var (kind, prefix, fields) = looks.Find(ObjectKind.Destructable, id) != null
            ? (ObjectKind.Destructable, "b", DestructableFields)
            : (ObjectKind.Doodad, "d", DoodadFields);
        var look = (thing.SkinId == 0 ? null : looks.Find(kind, thing.SkinId.ToRawcode())) ?? looks.Find(kind, id);
        return string.Join('|', [
            kind.ToString(), looks.ModelOf(look, prefix, thing.Variation), .. fields.Select(field => look?.Text(field, thing.Variation + 1))]);
    }
}
