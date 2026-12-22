using System.Numerics;
using MoonwellEditor.Files;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Map;

/// <summary>What a paste puts down of what was copied.</summary>
/// <param name="Tiles">The tiles, with their variations and blight.</param>
/// <param name="Heights">The heights.</param>
/// <param name="Cliffs">The cliff levels, cliff types and ramps.</param>
/// <param name="Water">The water.</param>
/// <param name="Things">The units, items, doodads and destructables.</param>
public sealed record PasteParts(bool Tiles = true, bool Heights = true, bool Cliffs = true, bool Water = true, bool Things = true);

/// <summary>What has been copied, for the page to show where a paste would put it.</summary>
/// <param name="Columns">How many columns of corners were copied; 0 without terrain.</param>
/// <param name="Rows">How many rows of corners were copied; 0 without terrain.</param>
/// <param name="Things">The things copied, placed about the copy's middle at 0, 0, their numbers from 1.</param>
public sealed record ClipView(int Columns, int Rows, IReadOnlyList<PlacedThing> Things);

/// <summary>
/// A piece of terrain and things copied from a map, to paste in it or in another: its tiles and cliff types by their ids,
/// so another map's list can take them. It is turned and mirrored on its own.
/// </summary>
public sealed class TerrainClip
{
    internal TerrainClip(int columns, int rows, ClipCorner[] corners, List<WidgetData> things)
    {
        (Columns, Rows, Corners, Things) = (columns, rows, corners, things);
    }

    // The corners row by row from the bottom left; none when only things were copied.
    internal int Columns { get; }

    internal int Rows { get; }

    internal ClipCorner[] Corners { get; }

    // The things, their places from the copy's middle and their z over the ground there.
    internal List<WidgetData> Things { get; }

    /// <summary>The same copy turned a quarter or mirrored about its middle.</summary>
    public TerrainClip Arranged(Arrangement how)
    {
        var turned = how is Arrangement.Left or Arrangement.Right;
        var (columns, rows) = turned ? (Rows, Columns) : (Columns, Rows);
        var corners = new ClipCorner[Corners.Length];
        for (var row = 0; row < Rows; row++)
        {
            for (var column = 0; column < Columns; column++)
            {
                var (i, j) = how switch
                {
                    Arrangement.Left => (Rows - 1 - row, column),
                    Arrangement.Right => (row, Columns - 1 - column),
                    Arrangement.MirrorX => (Columns - 1 - column, row),
                    _ => (column, Rows - 1 - row),
                };
                corners[(j * columns) + i] = Corners[(row * Columns) + column];
            }
        }

        return new TerrainClip(columns, rows, corners, Things.Select(thing =>
        {
            var copy = TerrainEditor.Copy(thing);
            var at = TerrainEditor.Arranged(new Vector2(thing.Position.X, thing.Position.Y), how);
            copy.Position = new Vector3(at.X, at.Y, thing.Position.Z);
            copy.Rotation = TerrainEditor.Arranged(thing.Rotation, how);
            return copy;
        }).ToList());
    }

    // One corner copied: its tile and cliff type by id.
    internal readonly record struct ClipCorner(
        string Tile,
        string Cliff,
        float Height,
        int Level,
        bool Ramp,
        bool Water,
        float WaterHeight,
        bool Blight,
        int Variation);
}

/// <summary>Copying a piece of the terrain or some things, and pasting it, as World Editor's Edit menu does.</summary>
public sealed partial class TerrainEditor
{
    /// <summary>
    /// Copies the corners of <paramref name="area"/> (none without one) and the things numbered
    /// <paramref name="numbers"/>. A start location is left out: a player has one.
    /// </summary>
    /// <exception cref="ArgumentException">There is no such thing.</exception>
    public TerrainClip Copy(IReadOnlyList<int> numbers, CornerArea? area = null)
    {
        EndStroke();
        var corners = new List<TerrainClip.ClipCorner>();
        var (columns, rows) = (0, 0);
        var middle = Middle(numbers);
        if (area != null)
        {
            var (left, bottom) = (Math.Max(area.Left, 0), Math.Max(area.Bottom, 0));
            var (right, top) = (Math.Min(area.Right, (int)_terrain.Width), Math.Min(area.Top, (int)_terrain.Height));
            (columns, rows) = (Math.Max(right - left + 1, 0), Math.Max(top - bottom + 1, 0));
            middle = new Vector2(_terrain.Left + ((left + right) * 64f), _terrain.Bottom + ((bottom + top) * 64f));
            corners.AddRange(Corners(area).Select(index =>
            {
                var corner = _terrain.TerrainTiles[index];
                return new TerrainClip.ClipCorner(
                    corner.Texture < _terrain.TerrainTypes.Count ? FourCC.Text((int)_terrain.TerrainTypes[corner.Texture]) : "",
                    corner.CliffTexture < _terrain.CliffTypes.Count ? FourCC.Text((int)_terrain.CliffTypes[corner.CliffTexture]) : "",
                    corner.Height,
                    corner.CliffLevel,
                    corner.IsRamp,
                    corner.IsWater,
                    corner.WaterHeight,
                    corner.IsBlighted,
                    Map.Cliffs.Raw(corner));
            }));
        }

        var ground = TerrainGrid.From(_terrain, _waterLevel);
        var things = numbers.Select(WidgetOf).Where(thing => thing is not UnitData unit || !IsStart(unit)).Select(thing =>
        {
            var copy = Copy(thing);
            var at = thing.Position;
            copy.Position = new Vector3(at.X - middle.X, at.Y - middle.Y, at.Z - ground.GroundAt(at.X, at.Y));
            return copy;
        }).ToList();
        return new TerrainClip(columns, rows, [.. corners], things);
    }

    /// <summary>What was copied, as the view shows it before a paste, in a graphics mode.</summary>
    public ClipView Shown(TerrainClip clip, string mode)
    {
        var things = Drawn(
            NewDoodads(clip.Things.OfType<DoodadData>()), NewUnits(clip.Things.OfType<UnitData>()), mode);

        // A doodad's z is over the ground already; a unit's was put on the ground at 0, 0.
        var ground = TerrainGrid.From(_terrain, _waterLevel);
        return new ClipView(clip.Columns, clip.Rows, things.Select(thing => thing.Kind is ThingKind.Doodad or ThingKind.Destructable
            ? thing
            : thing with { Z = thing.Z - ground.GroundAt(thing.X, thing.Y) }).ToList());
    }

    /// <summary>
    /// Puts <paramref name="parts"/> of a copy down with its middle at <paramref name="x"/>, <paramref name="y"/> (the
    /// nearest that fits the grid, when it has terrain), as one undo step. Things outside the map are left out. Gives the
    /// new things' numbers.
    /// </summary>
    /// <exception cref="ArgumentException">The map's list of tiles is full, or a type copied is not in this map.</exception>
    public IReadOnlyList<int> Paste(TerrainClip clip, float x, float y, PasteParts parts)
    {
        EndStroke();
        var middle = new Vector2(x, y);
        List<(int, WidgetData, float, float)> rises = [];
        OpenStroke? stroke = null;
        if (clip.Corners.Length > 0 && (parts.Tiles || parts.Heights || parts.Cliffs || parts.Water))
        {
            var left = (int)MathF.Round(((x - _terrain.Left) / 128f) - ((clip.Columns - 1) / 2f));
            var bottom = (int)MathF.Round(((y - _terrain.Bottom) / 128f) - ((clip.Rows - 1) / 2f));
            middle = new Vector2(
                _terrain.Left + ((left + ((clip.Columns - 1) / 2f)) * 128f), _terrain.Bottom + ((bottom + ((clip.Rows - 1) / 2f)) * 128f));
            stroke = new OpenStroke(TileList.Of(_terrain), TerrainGrid.From(_terrain, _waterLevel), 0, 0);
            PutCorners(stroke, clip, left, bottom, parts);
            SyncTileset();
            Settle(stroke);
            rises = Shown(stroke, !stroke.Tiles.Same(TileList.Of(_terrain)));
        }

        var ground = TerrainGrid.From(_terrain, _waterLevel);
        var things = parts.Things ? clip.Things.Select(Copy).ToList() : [];
        var (doodad, unit) = (
            (_doodads?.Doodads ?? []).Select(each => each.CreationNumber).DefaultIfEmpty(-1).Max(),
            (_units?.Units ?? []).Select(each => each.CreationNumber).DefaultIfEmpty(-1).Max());
        var placed = new List<WidgetData>();
        foreach (var thing in things)
        {
            var (kind, id) = (KindOf(thing), thing.TypeId.ToRawcode());
            var (px, py) = Snapped(kind, id, middle.X + thing.Position.X, middle.Y + thing.Position.Y, thing.Rotation);
            if (px < _terrain.Left || py < _terrain.Bottom || px > _terrain.Right || py > _terrain.Top)
            {
                continue;
            }

            thing.Position = new Vector3(px, py, ground.GroundAt(px, py) + (IsFixed(thing) ? thing.Position.Z : 0));
            thing.CreationNumber = thing is DoodadData ? ++doodad : ++unit;
            if (thing is DoodadData copied)
            {
                Mark(copied, kind);
            }

            placed.Add(thing);
        }

        _unseen.Things |= placed.Count > 0;

        // The terrain and the things are one step: the terrain's record holds until the things' is made.
        if (stroke == null)
        {
            return placed.Count == 0 ? [] : Insert(placed);
        }

        var (before, after) = (Ground(stroke, rises, true), Ground(stroke, rises, false));
        Version++;
        if (placed.Count == 0)
        {
            _session.Record(() => Restore(before), () => Restore(after));
            return [];
        }

        return Insert(placed, () => Restore(before), () => Restore(after));
    }

    // The two sides of a change already made to the ground.
    private State Ground(OpenStroke stroke, List<(int Number, WidgetData Thing, float Before, float After)> rises, bool before) => before
        ? new State(stroke.Tiles, stroke.Corners, stroke.Cells, rises.Select(rise => (rise.Thing, rise.Before)).ToList())
        : new State(
            TileList.Of(_terrain),
            stroke.Corners.Keys.ToDictionary(index => index, index => CornerState.Of(_terrain.TerrainTiles[index])),
            stroke.Cells.Keys.ToDictionary(index => index, index => _cells[index]),
            rises.Select(rise => (rise.Thing, rise.After)).ToList());

    // Gives the corners from `left`, `bottom` on what a copy holds of `parts`; the cliffs around follow.
    private void PutCorners(OpenStroke stroke, TerrainClip clip, int left, int bottom, PasteParts parts)
    {
        var columns = (int)_terrain.Width + 1;
        var moved = new Queue<int>();
        for (var row = 0; row < clip.Rows; row++)
        {
            for (var column = 0; column < clip.Columns; column++)
            {
                var (i, j) = (left + column, bottom + row);
                if (i < 0 || j < 0 || i > _terrain.Width || j > _terrain.Height)
                {
                    continue;
                }

                var index = (j * columns) + i;
                var corner = _terrain.TerrainTiles[index];
                var copied = clip.Corners[(row * clip.Columns) + column];
                stroke.Touch(_terrain, index, true);
                if (parts.Tiles && copied.Tile != "")
                {
                    corner.Texture = TextureOf(copied.Tile);
                    corner.IsBlighted = copied.Blight;
                    GroundTools.Vary(corner, copied.Variation);
                }

                corner.Height = parts.Heights ? copied.Height : corner.Height;
                if (parts.Cliffs)
                {
                    (corner.CliffLevel, corner.IsRamp) = (copied.Level, copied.Ramp);
                    corner.CliffTexture = copied.Cliff == "" ? corner.CliffTexture : CliffOf(copied.Cliff);
                    moved.Enqueue(index);
                }

                if (parts.Water)
                {
                    (corner.IsWater, corner.WaterHeight) = (copied.Water, copied.WaterHeight);
                }
            }
        }

        GroundTools.Follow(_terrain, moved, index => stroke.Touch(_terrain, index, true));
    }

    // The number of a cliff type in the map's list; the first when the map does not list it.
    private int CliffOf(string id) => Math.Max(_terrain.CliffTypes.FindIndex(type => FourCC.Text((int)type) == id), 0);
}
