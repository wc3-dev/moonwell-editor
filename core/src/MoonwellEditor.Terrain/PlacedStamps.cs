using MoonwellEditor.TerrainRules;
using War3Net.Build.Environment;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain;

/// <summary>
/// The pathing pictures of the map's doodads and walkable destructables (bridges), which World Editor bakes into the map's
/// pathing; other destructables are the game's when it runs. A bridge without life lies there with the texture of a broken one (all
/// 353 of the install's maps whose pathing one of the two explains, 5 of them by that one alone, 3.0.1).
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
            : bridge ? looks.FootprintOf(destructable, doodad.Life == 0 ? "bptd" : "bptx") : null;
        return footprint == null
            ? null
            : new PathingStamp(thing.Position.X, thing.Position.Y, looks.FixedFacingOf(doodad) ?? thing.Rotation, footprint.Picture, bridge);
    }

    /// <summary>The pictures of some doodads and destructables.</summary>
    public IReadOnlyList<PathingStamp> On(IEnumerable<DoodadData> things) => [.. things.Select(Of).OfType<PathingStamp>()];

    /// <summary>
    /// The pictures of a doodad that belongs to the cliffs (<see cref="TerrainState.SpecialDoodads"/>), such as the mouth of a cave. What it
    /// covers is no cliff any more, as under a bridge, and then bars what its picture bars. That lies with its lower left on the doodad's
    /// corner: so 608 of the 629 in the game's maps have all the cells that their map has (2027-01-02). None for a doodad without a picture.
    /// </summary>
    /// <param name="doodad">The doodad.</param>
    /// <param name="terrain">The terrain it is on.</param>
    public IReadOnlyList<PathingStamp> Of(SpecialDoodadData doodad, MapEnvironment terrain)
    {
        var type = looks.Find(ObjectKind.Doodad, doodad.TypeId.ToRawcode());
        if (looks.FootprintOf(type, "dptx") is not { Picture: var picture })
        {
            return [];
        }

        // All the game's own face south.
        var facing = type!.Number("dfxr", -1f) is >= 0f and var degrees ? degrees * MathF.PI / 180f : MathF.PI * 1.5f;
        var lie = PictureLie.Of(picture.Width, picture.Height, 0, 0, facing);
        var (x, y) = (
            terrain.Left + (doodad.Position.X * GroundRules.TileSize) + (lie.Across * PathingRules.CellSize / 2f),
            terrain.Bottom + (doodad.Position.Y * GroundRules.TileSize) + (lie.Up * PathingRules.CellSize / 2f));
        return [new PathingStamp(x, y, facing, picture, true), new PathingStamp(x, y, facing, picture, false)];
    }

    /// <summary>
    /// Which of the doodads that belong to the cliffs are in the map's pathing. World Editor leaves some out, and nobody knows by what: three
    /// of the twelve caves in Nerubian Passage in one save, five in another (3.0.1, 2027-01-02). So each is to stay as the map has it. All
    /// are in that of a map without pathing.
    /// </summary>
    public IReadOnlyList<SpecialDoodadData> InPathing(TerrainState state)
    {
        if (state.SpecialDoodads.Count == 0 || state.Ground is not { Cells: { } cells } ground)
        {
            return state.SpecialDoodads;
        }

        var terrain = ground.Terrain;
        var all = state.SpecialDoodads.Select(doodad => (Doodad: doodad, Stamps: Of(doodad, terrain)))
            .Where(each => each.Stamps.Count > 0).Select(each => (each.Doodad, each.Stamps, Cells: CellsOf(each.Stamps[0]))).ToList();
        var pathing = state.PathingWith([.. all.SelectMany(each => each.Stamps)]);
        var made = pathing.Over([.. all.SelectMany(each => each.Cells).Select(cell => (cell.X / Pathing.CellsAcross, cell.Y / Pathing.CellsAcross)).Distinct()]);
        return [.. all.Where(each => HasMost(each.Cells)).Select(each => each.Doodad)];

        // Only the cells tell that are not the same without it. Another doodad can stand on some.
        bool HasMost(List<(int X, int Y)> under)
        {
            var told = under.Where(cell => !Pathing.AreAlike(made(cell.X, cell.Y), pathing.Bare(cell.X, cell.Y))).ToList();
            return told.Count(cell => Pathing.AreAlike(cells[(cell.Y * ground.CellsAcross) + cell.X], made(cell.X, cell.Y))) * 2 > told.Count;
        }

        List<(int X, int Y)> CellsOf(PathingStamp stamp)
        {
            var lie = PictureLie.Of(
                stamp.Picture.Width, stamp.Picture.Height, stamp.X - terrain.Left, stamp.Y - terrain.Bottom, stamp.Facing);
            return
            [
                .. from y in Enumerable.Range(lie.Bottom, lie.Up)
                   from x in Enumerable.Range(lie.Left, lie.Across)
                   where x >= 0 && y >= 0 && x < ground.CellsAcross && y < (ground.Rows - 1) * Pathing.CellsAcross
                   select (x, y),
            ];
        }
    }

    /// <summary>The pictures of those that are in the map's pathing (<see cref="InPathing"/>).</summary>
    public IReadOnlyList<PathingStamp> OfThoseInPathing(TerrainState state) =>
        [.. InPathing(state).SelectMany(doodad => Of(doodad, state.NeedGround().Terrain))];

    /// <summary>How many tiles away from its place a picture can reach, whichever way it is turned.</summary>
    public int ReachOf(PathingStamp stamp) =>
        (int)MathF.Ceiling(Math.Max(stamp.Picture.Width, stamp.Picture.Height) / (float)(2 * Pathing.CellsAcross)) + 1;
}
