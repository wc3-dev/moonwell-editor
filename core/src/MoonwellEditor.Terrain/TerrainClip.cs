using System.Collections.Immutable;
using System.Numerics;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files.Game;
using MoonwellEditor.MapScript;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Widget;

namespace MoonwellEditor.Terrain;

/// <summary>What to copy.</summary>
/// <param name="Numbers">The things, by their numbers. A start location is left out: a player has one.</param>
/// <param name="Area">The piece of the ground; null for none.</param>
public sealed record CopyThingsArgs(IReadOnlyList<int> Numbers, CornerArea? Area = null);

/// <summary>How to turn or mirror what was copied.</summary>
/// <param name="How">How.</param>
public sealed record ArrangeClipArgs(Arrangement How);

/// <summary>Where to put what was copied.</summary>
/// <param name="X">Where its middle goes; with a piece of the ground, the nearest place that fits the corners.</param>
/// <param name="Y">Where its middle goes.</param>
/// <param name="Parts">What of it to put there.</param>
/// <param name="Overlap">Whether its things may stand in others; else those that would are left out.</param>
public sealed record PasteArgs(float X, float Y, PasteParts Parts, bool Overlap = false);

/// <summary>What of a copy is put down.</summary>
/// <param name="Tiles">The tiles, with their variations and blight.</param>
/// <param name="Heights">The heights.</param>
/// <param name="Cliffs">The cliff levels, cliff types and ramps.</param>
/// <param name="Water">The water.</param>
/// <param name="Things">The placed things.</param>
public sealed record PasteParts(bool Tiles, bool Heights, bool Cliffs, bool Water, bool Things);

/// <summary>What was copied, for the page to show where a paste would put it.</summary>
/// <param name="Columns">Columns of corners; 0 without ground.</param>
/// <param name="Rows">Rows of corners; 0 without ground.</param>
/// <param name="Things">The things, about the copy's middle at 0, 0 and on a ground of height 0.</param>
public sealed record ClipView(int Columns, int Rows, IReadOnlyList<PlacedThing> Things);

/// <summary>
/// A piece of the ground and placed things copied from a map, to put down in it or in another one: it has its tiles and cliff
/// types by their ids, so that another map's lists can take them, and it remembers the tables and regions its things name.
/// </summary>
internal sealed class TerrainClip
{
    private readonly int _columns;
    private readonly int _rows;

    // Row by row from the bottom left; none when only things were copied.
    private readonly ClipCorner[] _corners;

    private readonly IReadOnlyList<ClipThing> _things;
    private readonly Origin _from;

    private TerrainClip(int columns, int rows, ClipCorner[] corners, IReadOnlyList<ClipThing> things, Origin from) =>
        (_columns, _rows, _corners, _things, _from) = (columns, rows, corners, things, from);

    /// <summary>The tiles that the map it is from lists, by their ids, in its order.</summary>
    public IReadOnlyList<string> Tiles { get; private init; } = [];

    /// <summary>The cliff types that the map lists.</summary>
    public IReadOnlyList<string> Cliffs { get; private init; } = [];

    /// <summary>The types and the skins of its things, each once.</summary>
    public IEnumerable<int> Types => _things.SelectMany(each => new[] { each.Thing.TypeId, each.Thing.SkinId }).Where(type => type != 0).Distinct();

    /// <summary>How many things it has.</summary>
    public int Things => _things.Count;

    /// <summary>A corner of its ground, by its column and row.</summary>
    public ClipCorner At(int column, int row) => _corners[(row * _columns) + column];

    /// <summary>The same with only some of the things.</summary>
    /// <param name="stays">Whether one stays, by its place from the middle.</param>
    public TerrainClip Where(Func<Vector2, bool> stays) =>
        With([.. _things.Where(each => stays(ThingEdits.PlaceOf(each.Thing)))]);

    /// <summary>The same without the things of some types, or with such a skin.</summary>
    public TerrainClip Without(IReadOnlySet<int> types) =>
        With([.. _things.Where(each => !types.Contains(each.Thing.TypeId) && !types.Contains(each.Thing.SkinId))]);

    /// <summary>
    /// The same with things of other types, for a map that has those by other ids. They drop nothing: what they dropped can be the map's
    /// own that they are from.
    /// </summary>
    /// <param name="typeOf">Gives the type, or the skin, that takes the place of one.</param>
    public TerrainClip As(Func<int, int> typeOf) => With([.. _things.Select(each =>
    {
        var copy = Copies.Of(each.Thing);
        (copy.TypeId, copy.SkinId) = (typeOf(copy.TypeId), copy.SkinId == 0 ? 0 : typeOf(copy.SkinId));
        copy.MapItemTableId = -1;
        copy.ItemTableSets.Clear();
        return each with { Thing = copy };
    })]);

    /// <summary>
    /// Puts only its things down, on ground that is there already, and gives how many did not go where they were, as something else stands
    /// there. Those of the copy may stand in each other, as they did. Each is as high over the ground as it was: one that floats on the
    /// water has the height of that in its file.
    /// </summary>
    /// <param name="edit">The edit.</param>
    /// <param name="middle">Where its middle goes.</param>
    public int PutThings(TerrainEdit edit, Vector2 middle) =>
        _things.Count - PutThings(edit, middle, overlap: false, sameGround: false, keepsHeights: true).Numbers.Count;

    private TerrainClip With(IReadOnlyList<ClipThing> things) => new(_columns, _rows, _corners, things, _from) { Tiles = Tiles, Cliffs = Cliffs };

    /// <summary>Copies a piece of a map.</summary>
    public static TerrainClip Of(TerrainState state, CopyThingsArgs args)
    {
        var ground = state.NeedGround();
        var terrain = ground.Terrain;
        var types = state.Placing;
        var chosen = args.Numbers.Distinct().Select(state.Need).Where(thing => !thing.IsStart())
            .Select(thing => (Thing: thing, At: types.PlaceOf(thing))).ToList();
        var middle = ThingEdits.MiddleOf(chosen.Select(each => each.At));
        var (columns, rows) = (0, 0);
        ClipCorner[] corners = [];
        if (args.Area != null)
        {
            var (left, bottom, right, top) = CornerArea.On(ground, args.Area);
            (columns, rows) = (right - left + 1, top - bottom + 1);
            middle = new Vector2(terrain.Left, terrain.Bottom) + (new Vector2(left + right, bottom + top) * GroundRules.TileSize / 2f);
            var tiles = terrain.TerrainTypes.Select(GameTypes.IdOf).ToList();
            var cliffs = terrain.CliffTypes.Select(GameTypes.IdOf).ToList();
            corners =
            [
                .. from row in Enumerable.Range(bottom, rows)
                   from column in Enumerable.Range(left, columns)
                   let corner = terrain.TerrainTiles[(row * ground.Columns) + column]
                   select new ClipCorner(corner, tiles.ElementAtOrDefault(corner.Texture), CliffOf(corner)),
            ];

            // One past the list counts as its last, but for the number that names none.
            string? CliffOf(TerrainTile corner) => corner.CliffTexture == ToolRules.MostCliffTypes || cliffs.Count == 0 ? null
                : cliffs[Math.Min(corner.CliffTexture, cliffs.Count - 1)];
        }

        return new TerrainClip(columns, rows, corners, [.. chosen.Select(each =>
        {
            var copy = Copies.Of(each.Thing);
            var over = copy.Position.Z - state.Grid!.GroundAt(copy.Position.X, copy.Position.Y);
            copy.Position = new Vector3(each.At - middle, copy.IsFixed() ? over : 0);
            return new ClipThing(copy, over, copy is DoodadData doodad && Tilts.Leans(doodad)
                ? Tilts.TopOf(types.Faced(doodad), doodad.Pitch, doodad.Roll)
                : null);
        })], new Origin(state))
        {
            Tiles = [.. terrain.TerrainTypes.Select(GameTypes.IdOf)],
            Cliffs = [.. terrain.CliffTypes.Select(GameTypes.IdOf)],
        };
    }

    /// <summary>The same turned a quarter or mirrored about its middle.</summary>
    public TerrainClip Arranged(Arrangement how)
    {
        var turned = how is Arrangement.Left or Arrangement.Right;
        var (columns, rows) = turned ? (_rows, _columns) : (_columns, _rows);
        var corners = new ClipCorner[_corners.Length];
        for (var at = 0; at < _corners.Length; at++)
        {
            corners[To(at % _columns, at / _columns, _columns - 1, _rows - 1)] = _corners[at];
        }

        // A cliff's type is that of its tile, which the corner at the bottom left of it has: another one of its corners now. What the last
        // corners on the right and at the top have is for tiles that are not in the piece.
        for (var row = 0; row < _rows - 1; row++)
        {
            for (var column = 0; column < _columns - 1; column++)
            {
                var to = To(column, row, _columns - 2, _rows - 2);
                corners[to] = corners[to] with { Cliff = _corners[(row * _columns) + column].Cliff };
            }
        }

        var turn = ThingTurn.Of(how);
        return new TerrainClip(columns, rows, corners, [.. _things.Select(each =>
        {
            var copy = Copies.Of(each.Thing);
            copy.Position = turn.Of(copy.Position);
            if (copy is DoodadData doodad)
            {
                Tilts.Turn(doodad, turn);
            }
            else if (copy is UnitData unit && !unit.IsItem())
            {
                copy.Rotation = turn.Of(copy.Rotation);
            }

            return new ClipThing(copy, each.Over, each.Top is { } top ? turn.Of(top) : null);
        })], _from) { Tiles = Tiles, Cliffs = Cliffs };

        // Where the corner or the tile at a column and a row comes to be, by the last column and row of those.
        int To(int column, int row, int right, int top)
        {
            var (i, j) = how switch
            {
                Arrangement.Left => (top - row, column),
                Arrangement.Right => (row, right - column),
                Arrangement.MirrorX => (right - column, row),
                _ => (column, top - row),
            };
            return (j * columns) + i;
        }
    }

    /// <summary>What it looks like on the map it would be put in, in a graphics mode that map has.</summary>
    public ClipView Shown(TerrainState state, GraphicsMode mode)
    {
        var looks = state.LooksIn(mode);
        var (drawn, types) = (new PlacedThings(looks, null, null), new ThingTypes(looks));
        return new ClipView(_columns, _rows, [.. _things.Select(each => each.In(state, types)).Select((thing, at) =>
            drawn.Of(at + 1, thing) with { X = thing.Position.X, Y = thing.Position.Y })]);
    }

    /// <summary>
    /// Puts it down with its middle at a point, and gives the new things' numbers. What would be outside the map is left out, and so
    /// is a thing that would stand in one that is there, unless it may, or on ground that is barred to it; those of the copy may stand
    /// in each other, as they did.
    /// </summary>
    /// <exception cref="RefusedException">
    /// <see cref="TerrainError.Taken"/> or <see cref="TerrainError.Barred"/>: that leaves nothing to put down, and nothing of the ground was asked for or copied.
    /// </exception>
    public IReadOnlyList<int> Paste(TerrainEdit edit, PasteArgs args)
    {
        var middle = new Vector2(args.X, args.Y);
        if (_corners.Length > 0)
        {
            var terrain = edit.State.NeedGround().Terrain;
            var least = new Vector2(terrain.Left, terrain.Bottom);
            var half = new Vector2(_columns - 1, _rows - 1) / 2f;
            var first = ((middle - least) / GroundRules.TileSize) - half;
            var (left, bottom) = ((int)MathF.Round(first.X), (int)MathF.Round(first.Y));
            middle = least + ((new Vector2(left, bottom) + half) * GroundRules.TileSize);
            PutCorners(edit, left, bottom, args.Parts);
        }

        if (!args.Parts.Things)
        {
            return [];
        }

        // Where the ground comes along, its pathing is only known once the edit ends.
        var sameGround = _corners.Length == 0 || args.Parts is { Tiles: false, Heights: false, Cliffs: false, Water: false };
        var (numbers, refusal) = PutThings(edit, middle, args.Overlap, sameGround);
        return refusal != null && numbers.Count == 0 && sameGround ? throw refusal : numbers;
    }

    private void PutCorners(TerrainEdit edit, int left, int bottom, PasteParts parts)
    {
        var ground = edit.State.NeedGround();
        var inside = _corners
            .Select((corner, at) => (Corner: corner, Column: left + (at % _columns), Row: bottom + (at / _columns)))
            .Where(each => each.Column >= 0 && each.Row >= 0 && each.Column < ground.Columns && each.Row < ground.Rows)
            .Select(each => (each.Corner, Index: (each.Row * ground.Columns) + each.Column)).ToList();

        // The tiles first: one that joins the map's list gives it another ground.
        var tiles = !parts.Tiles
            ? []
            : inside.Select(each => each.Corner.Tile).OfType<string>().Distinct().ToDictionary(id => id, edit.TileOf);
        var terrain = edit.State.NeedGround().Terrain;
        var cliffs = terrain.CliffTypes.Select(GameTypes.IdOf).ToList();
        var (moved, flooded) = (new Queue<int>(), new List<int>());
        foreach (var (copied, index) in inside)
        {
            var corner = edit.Corner(index);
            var from = copied.Corner;
            if (parts.Tiles && copied.Tile is { } tile)
            {
                (corner.Texture, corner.IsBlighted) = (tiles[tile], from.IsBlighted);
                GroundTools.Vary(corner, GroundTools.VariationOf(from));
            }

            if (parts.Heights)
            {
                corner.Height = from.Height;
            }

            if (parts.Cliffs)
            {
                (corner.CliffLevel, corner.IsRamp) = (from.CliffLevel, from.IsRamp);

                // A cliff goes by the first of its corners that names a type, so one that names none does so here too.
                corner.CliffTexture = copied.Cliff is { } cliff ? Math.Max(cliffs.IndexOf(cliff), 0) : ToolRules.MostCliffTypes;
                moved.Enqueue(index);
            }

            if (parts.Water && (corner.IsWater, corner.WaterHeight) != (from.IsWater, from.WaterHeight))
            {
                (corner.IsWater, corner.WaterHeight) = (from.IsWater, from.WaterHeight);
                flooded.Add(index);
            }
        }

        GroundTools.Follow(terrain, moved, edit.Corner);

        // The dry corners in the piece came with heights of their own.
        var pasted = inside.Select(each => each.Index).ToHashSet();
        GroundTools.LevelShore(terrain, flooded, pasted.Contains, edit.Corner);

        // But where the piece ends in water that was there, they are the shore of that, unless the piece has water beside them itself.
        var dry = flooded.Where(index => !terrain.TerrainTiles[index].IsWater && !Around(index).Any(IsWet)).ToHashSet();
        GroundTools.LevelShore(terrain, dry.SelectMany(Around).Distinct(), index => !dry.Contains(index), edit.Corner);

        bool IsWet(int index) => pasted.Contains(index) && terrain.TerrainTiles[index].IsWater;

        IEnumerable<int> Around(int index) =>
            from row in Enumerable.Range((index / ground.Columns) - 1, 3)
            from column in Enumerable.Range((index % ground.Columns) - 1, 3)
            where row >= 0 && column >= 0 && row < ground.Rows && column < ground.Columns
            select (row * ground.Columns) + column;
    }

    // Gives the numbers of the new things, and why one was left out, as something else stands there or the ground is barred to it.
    private (IReadOnlyList<int> Numbers, RefusedException? Refusal) PutThings(
        TerrainEdit edit, Vector2 middle, bool overlap, bool sameGround, bool keepsHeights = false)
    {
        var ground = edit.State.NeedGround();
        var types = edit.State.Placing;
        var (tables, positionOf, regions) = _from.KeptIn(edit.State);
        middle += _corners.Length > 0 ? Vector2.Zero : ToGrid(edit.State, middle);
        var numbers = new List<int>();
        var places = _things.Select(each => middle + ThingEdits.PlaceOf(each.Thing)).ToList();
        var there = overlap ? null : new Crowding(edit.State, places);
        var barred = sameGround ? new BarredGround(edit.State, places) : null;
        RefusedException? refusal = null;
        var come = new List<WidgetData>();
        foreach (var each in _things)
        {
            var thing = each.In(edit.State, types);
            var at = types.Snapped(thing, middle + ThingEdits.PlaceOf(thing));
            if (!ground.Has(at))
            {
                continue;
            }

            thing.Position = new Vector3(at, edit.GroundAt(at.X, at.Y) + (thing.IsFixed() || keepsHeights ? each.Over : 0));
            if (barred?.Has(thing) == true)
            {
                refusal ??= BarredGround.Refused();
                continue;
            }

            if (there?.Under(thing).Any() == true)
            {
                refusal ??= ThingEdits.Taken();
                continue;
            }

            come.Add(thing);
        }

        // Not before all were looked at: a large one makes more of the map count, and the copy's own would be among that.
        foreach (var thing in come)
        {
            thing.CreationNumber = edit.State.NextCreation(thing is DoodadData);
            _from.Tables.Move(thing, tables, positionOf);
            Properties.Mark(thing);
            if (!_from.Is(edit.State))
            {
                ThingEdits.Ungroup(thing);
            }

            if (thing is UnitData copied)
            {
                copied.WaygateDestinationRegionId = regions.GetValueOrDefault(copied.WaygateDestinationRegionId, -1);
                if (!ThingEdits.HasPlayer(edit.State, types.KindOf(copied), UnitOwner.Of(copied)))
                {
                    UnitOwner.Give(copied, PlayerRules.NeutralPassive);
                }
            }

            numbers.Add(edit.Add(thing));
        }

        return (numbers, refusal);
    }

    // How far a copy without ground goes from a point for its things to stand on the grid: all as far as the first of those that keep to it,
    // so that they keep their places to each other.
    private Vector2 ToGrid(TerrainState state, Vector2 middle)
    {
        var types = state.Placing;
        foreach (var thing in _things.Select(each => each.In(state, types)).Where(thing => types.LieOf(thing) is { Across: > 0, Up: > 0 }))
        {
            var at = middle + ThingEdits.PlaceOf(thing);
            return types.Snapped(thing, at) - at;
        }

        return Vector2.Zero;
    }

    // A thing, and the way its top points if it leans: a type can keep it from facing the way it was turned, and which type that is goes
    // by the map it is put in. Its place is from the copy's middle, and over the ground if its height is fixed, else 0; how high it was over
    // the ground is known of each.
    private sealed record ClipThing(WidgetData Thing, float Over, Vector3? Top)
    {
        // A copy of it as a map's file has room for it: without a skin of its own or a tilt it is shown, and saved, like others.
        public WidgetData In(TerrainState state, ThingTypes types)
        {
            var thing = Copies.Of(Thing);
            thing.SkinId = state.KeepsSkin(thing) ? thing.SkinId : thing.TypeId;

            // World Editor puts one on its grid by the facing in the file, before it gives it the type's own: a bridge that was turned went
            // 32 aside, with the pathing under it (3.0.1).
            if (thing is DoodadData kept && types.TurningOf(kept) == Turning.Never)
            {
                kept.Rotation = types.Faced(kept);
            }

            if (thing is DoodadData doodad && Top is { } top)
            {
                if (state.Tilts)
                {
                    Tilts.Point(doodad, types.Faced(doodad), top);
                }
                else
                {
                    (doodad.Pitch, doodad.Roll) = (0, 0);
                }
            }

            return thing;
        }
    }

    // The map it is from, whose tables and regions its things name by their numbers. In another map a number is something else, and in the
    // same one it can be given again once what had it is gone.
    private sealed class Origin(TerrainState state)
    {
        // It does not keep a map that was closed.
        private readonly WeakReference<TerrainState> _state = new(state);

        // By the numbers that they keep as long as the map is open.
        private readonly IReadOnlyList<(int Number, (int, string, float, float, float, float) Region)> _regions =
            [.. state.Regions.All.Select(region => (region.Key, Of(region.Value)))];

        private readonly ImmutableList<RemovePositionArgs> _gone = state.PositionsGone;

        public MapTables Tables { get; } = MapTables.Of(state.Info);

        // Whether a map is the one they are from, open since then.
        public bool Is(TerrainState map) => _state.TryGetTarget(out var from) && from == map;

        // What the things can go on naming in a map: in the one they are from, what is still there, and in another one, such as a later
        // version of it, what is the very same there. The regions are given by the numbers that waygates had for them, and the positions of
        // random groups by the group and the place that they had.
        public (MapTables Tables, Func<int, int, int?> PositionOf, IReadOnlyDictionary<int, int> Regions) KeptIn(TerrainState map)
        {
            var same = Is(map);
            var there = map.Regions.All.Values.Select(Of).ToHashSet();
            var regions = new Dictionary<int, int>();
            foreach (var (number, region) in _regions)
            {
                var led = region.Item1;
                if (same ? map.Regions.Find(number) != null : there.Contains(region))
                {
                    regions.TryAdd(led, same ? map.Regions.Find(number)!.CreationNumber : led);
                }
            }

            var tables = MapTables.Of(map.Info);
            return same
                ? (tables.NamedAs(Tables), (group, position) => PositionIn(map, group, position), regions)
                : (tables.SharedWith(Tables), (_, position) => position, regions);
        }

        // Where a position of a random group is now in the map they are from; null when it was taken out since. An undo can have brought back
        // those that were gone.
        private int? PositionIn(TerrainState map, int group, int position)
        {
            var alike = _gone.Zip(map.PositionsGone).TakeWhile(gone => gone.First == gone.Second).Count();
            foreach (var back in _gone.Skip(alike).Reverse().Where(back => back.Group == group && back.Position <= position))
            {
                position++;
            }

            foreach (var gone in map.PositionsGone.Skip(alike).Where(gone => gone.Group == group))
            {
                if (gone.Position == position)
                {
                    return null;
                }

                position -= gone.Position < position ? 1 : 0;
            }

            return position;
        }

        private static (int, string, float, float, float, float) Of(Region region) =>
            (region.CreationNumber, region.Name, region.Left, region.Bottom, region.Right, region.Top);
    }
}

/// <summary>A corner that was copied, whose lists are those of the map it is from.</summary>
/// <param name="Corner">The corner, which is that map's own: a copy is changed, never this.</param>
/// <param name="Tile">Its tile, by its id; null for none.</param>
/// <param name="Cliff">Its cliff type, by its id; null for none.</param>
internal readonly record struct ClipCorner(TerrainTile Corner, string? Tile, string? Cliff);
