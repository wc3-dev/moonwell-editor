using MoonwellEditor.Files.Game;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain;

/// <summary>
/// What has changed of the terrain since the page last asked, all of it as it is now: what it need not draw again is left out.
/// </summary>
/// <param name="Number">The number of the last change, for the page to ask with the next time.</param>
/// <param name="Scene">
/// The whole scene, with its ground and its things (<see cref="Scene.Ground"/>), when the ground is another one (of another size,
/// tileset or list of tiles) or the changes since are not known any more. There is nothing else then.
/// </param>
/// <param name="Ground">The bytes of the corners changed and the tiles round them (<see cref="GroundRules"/>).</param>
/// <param name="Cliffs">The cliff and ramp models there, when they may be others.</param>
/// <param name="Pathing">The pathing there.</param>
/// <param name="Things">The placed things that are new, or drawn another way.</param>
/// <param name="Gone">The numbers of those that are not on the map any more.</param>
/// <param name="Regions">All the regions, when one changed.</param>
/// <param name="Cameras">All the cameras, when one changed.</param>
public sealed record TerrainChanges(
    int Number,
    Scene? Scene,
    byte[]? Ground,
    CliffPatch? Cliffs,
    PathingPatch? Pathing,
    IReadOnlyList<PlacedThing> Things,
    IReadOnlyList<int> Gone,
    IReadOnlyList<RegionMark>? Regions,
    IReadOnlyList<CameraMark>? Cameras)
{
    // How far a changed corner is seen: in the tiles round it; and where cliffs change further, as a cliff that names no type
    // takes one from two corners away and gives its ground to the tiles round it.
    private const int Reach = 1;
    private const int CliffReach = 4;

    // How many tiles from a changed corner things stand another way: a building is as high as the highest ground round it.
    private const int FootingReach = 3;

    /// <summary>What some steps changed, or the whole scene there is in their place.</summary>
    internal static TerrainChanges Of(
        TerrainState state, IReadOnlyList<TerrainStep> steps, Scene? scene, GraphicsMode mode, int number)
    {
        if (scene != null)
        {
            return new TerrainChanges(number, scene, null, null, null, [], [], null, null);
        }

        var placed = new PlacedThings(state.LooksIn(mode), state.Grid, state.Ground?.Cells);
        var changed = steps.SelectMany(step => step.Things.Keys).ToHashSet();
        var area = AreaOf(state, steps, mode);
        if (state.Ground is { } ground && Footing(steps) is { } footing)
        {
            foreach (var (each, thing) in state.Things.All)
            {
                var (column, row) = ground.TileAt(thing.Position.X, thing.Position.Y);
                if (footing.Holds(column, row))
                {
                    changed.Add(each);
                }
            }
        }

        // What walks and swims does the one or the other by the pathing that it stands on.
        if (state.Ground is { Cells: not null } swum && steps.SelectMany(step => step.Cells.Keys).ToHashSet() is { Count: > 0 } cells)
        {
            var looks = state.LooksIn(mode);
            changed.UnionWith(
                from each in state.Things.All
                where each.Value is UnitData && looks.Find(ObjectKind.Unit, each.Value.TypeId.ToRawcode())?.Text("umvt") == "amph"
                let at = placed.Of(each.Key, each.Value)
                where swum.CellAt(at.X, at.Y) is { } cell && cells.Contains(cell)
                select each.Key);
        }

        var things = changed.Order().Select(each => (Number: each, Thing: state.Things.Find(each))).ToList();
        return new TerrainChanges(
            number,
            null,
            area is { } corners ? Terrain.Scene.GroundOf(state, mode, corners) : null,
            area is { } round && steps.Any(step => step.ChangesCliffs) ? CliffPatch.Of(state.CliffsIn(mode).Pieces, round) : null,
            PathingPatch.Of(state, steps),
            [.. things.Where(each => each.Thing != null).Select(each => placed.Of(each.Number, each.Thing!))],
            [.. things.Where(each => each.Thing == null).Select(each => each.Number)],
            steps.Any(step => step.Regions.Count > 0) ? RegionMark.Of(state.Regions) : null,
            steps.Any(step => step.Cameras.Count > 0) ? CameraMark.Of(state.Cameras) : null);
    }

    // The corners to draw again: those changed and what is round them, and in Classic where things cast shadows on the ground.
    private static TileRect? AreaOf(TerrainState state, IReadOnlyList<TerrainStep> steps, GraphicsMode mode)
    {
        if (state.Ground is not { } ground)
        {
            return null;
        }

        var areas = steps.Select(step => step.Area?.Wider(step.ChangesCliffs ? CliffReach : Reach));
        if (mode == GraphicsMode.Sd)
        {
            var looks = state.LooksIn(mode);
            var placed = new PlacedThings(looks, state.Grid, ground.Cells);
            foreach (var thing in steps.SelectMany(step => step.Things.Values).SelectMany(swap => new[] { swap.Before, swap.After }))
            {
                if (thing != null)
                {
                    placed.Of(0, thing);
                }
            }

            areas = areas.Concat(placed.Cast.Select(cast => BakedShadows.AreaOf(cast, ground, looks)));
        }

        var all = areas.OfType<TileRect>().ToList();
        return all.Count == 0 ? null : all.Aggregate((one, other) => one.With(other)).On(ground.Columns, ground.Rows);
    }

    // The tiles whose things stand or look another way.
    private static TileRect? Footing(IReadOnlyList<TerrainStep> steps)
    {
        var areas = steps.Where(step => step.ChangesFooting).Select(step => step.Area!.Value).ToList();
        return areas.Count == 0 ? null : areas.Aggregate((one, other) => one.With(other)).Wider(FootingReach);
    }
}

/// <summary>The cliff and ramp models on some of the map's tiles, in place of those that were there.</summary>
/// <param name="Left">The first tile's column.</param>
/// <param name="Bottom">The first tile's row.</param>
/// <param name="Right">The last tile's column.</param>
/// <param name="Top">The last tile's row.</param>
/// <param name="Pieces">The models, each by its first tile.</param>
public sealed record CliffPatch(int Left, int Bottom, int Right, int Top, IReadOnlyList<CliffPiece> Pieces)
{
    /// <summary>The models on the tiles between some corners.</summary>
    internal static CliffPatch Of(IReadOnlyList<CliffPiece> pieces, TileRect corners)
    {
        var tiles = corners with { Right = corners.Right - 1, Top = corners.Top - 1 };
        return new CliffPatch(
            tiles.Left, tiles.Bottom, tiles.Right, tiles.Top, [.. pieces.Where(piece => tiles.Holds(piece.Column, piece.Row))]);
    }
}

/// <summary>The pathing's cells of a part of the map.</summary>
/// <param name="Left">The first cell's column.</param>
/// <param name="Bottom">The first cell's row.</param>
/// <param name="Columns">Cells a row.</param>
/// <param name="Rows">Rows of cells.</param>
/// <param name="Cells">The cells, a byte each, row by row from the bottom left (<see cref="PathingRules"/>).</param>
public sealed record PathingPatch(int Left, int Bottom, int Columns, int Rows, byte[] Cells)
{
    /// <summary>The cells some steps changed, and those between them; null for none.</summary>
    internal static PathingPatch? Of(TerrainState state, IReadOnlyList<TerrainStep> steps)
    {
        var changed = steps.SelectMany(step => step.Cells.Keys).ToList();
        if (changed.Count == 0 || state.Ground is not { Cells: { } cells } ground)
        {
            return null;
        }

        var (across, bottom, top) = (ground.CellsAcross, changed.Min() / ground.CellsAcross, changed.Max() / ground.CellsAcross);
        var (left, right) = (changed.Min(cell => cell % across), changed.Max(cell => cell % across));
        var columns = right - left + 1;
        var part = Enumerable.Range(bottom, top - bottom + 1).SelectMany(row => cells.AsSpan((row * across) + left, columns).ToArray());
        return new PathingPatch(left, bottom, columns, top - bottom + 1, [.. part]);
    }
}
