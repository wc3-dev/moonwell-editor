using System.Globalization;
using System.Numerics;
using System.Text.Json.Serialization;
using MoonwellEditor.Files;
using MoonwellEditor.Model;
using War3Net.Build.Common;
using War3Net.Build.Extensions;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Map;

/// <summary>A player a placed unit can belong to: one of the map's, or a neutral one.</summary>
/// <param name="Number">The player's number in the unit file: 0 for player 1, 24 Neutral Hostile, 27 Neutral Passive.</param>
/// <param name="Name">The player's name: the map's, or the neutral player's.</param>
public sealed record PlacePlayer(int Number, string Name);

/// <summary>What kind of thing can be placed; it goes to and from the page by its name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PlaceKind>))]
public enum PlaceKind
{
    /// <summary>A unit, in <c>war3mapUnits.doo</c>.</summary>
    Unit,

    /// <summary>An item, in <c>war3mapUnits.doo</c>.</summary>
    Item,

    /// <summary>A destructable, in <c>war3map.doo</c>.</summary>
    Destructable,

    /// <summary>A doodad, in <c>war3map.doo</c>.</summary>
    Doodad,

    /// <summary>A player's start location, in <c>war3mapUnits.doo</c>.</summary>
    StartLocation,
}

/// <summary>A place for a new thing, and how it stands there.</summary>
/// <param name="X">Where it goes.</param>
/// <param name="Y">Where it goes.</param>
/// <param name="Facing">Its facing in degrees, counter-clockwise from east.</param>
/// <param name="ScaleX">A doodad's or destructable's scale along x.</param>
/// <param name="ScaleY">Its scale along y.</param>
/// <param name="ScaleZ">Its scale along z.</param>
/// <param name="Variation">Its variation; null for one by chance.</param>
public sealed record PlaceSpot(
    float X, float Y, float Facing = 270, float ScaleX = 1, float ScaleY = 1, float ScaleZ = 1, int? Variation = null);

/// <summary>Where a thing moves to.</summary>
/// <param name="Number">The thing's number.</param>
/// <param name="X">Where it goes.</param>
/// <param name="Y">Where it goes.</param>
public sealed record ThingSpot(int Number, float X, float Y);

/// <summary>How a group of things, or the clipboard, is turned or mirrored; it comes from the page by its name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Arrangement>))]
public enum Arrangement
{
    /// <summary>A quarter turn counter-clockwise.</summary>
    Left,

    /// <summary>A quarter turn clockwise.</summary>
    Right,

    /// <summary>East and west change places.</summary>
    MirrorX,

    /// <summary>North and south change places.</summary>
    MirrorY,
}

/// <summary>What the page needs to show a type before it is placed, and to place it as World Editor would.</summary>
/// <param name="Name">The type's name.</param>
/// <param name="MinScale">The least scale World Editor gives it by chance.</param>
/// <param name="MaxScale">The most scale World Editor gives it by chance.</param>
/// <param name="FixedFacing">The facing the type always has, in degrees; -1 for none.</param>
/// <param name="CellsX">Its pathing picture's cells along x, whose middle keeps to the 64 grid; 0 for no picture.</param>
/// <param name="CellsY">Its pathing picture's cells along y; 0 for no picture.</param>
/// <param name="Samples">One of each of its variations at 0, 0, as the view draws it, z over the ground, in their order.</param>
public sealed record PlaceType(
    string Name, float MinScale, float MaxScale, float FixedFacing, int CellsX, int CellsY, IReadOnlyList<PlacedThing> Samples);

/// <summary>
/// The placed things: the doodad file's doodads and destructables, then the unit file's units, items and start locations,
/// numbered from 1 in that order (as <see cref="Placed.Things"/> numbers them). Each change, to one or to many, is one undo
/// step, and the pathing cells under a doodad's or a bridge's picture, where it was and where it is, are worked out again
/// with it. A new thing takes World Editor's values (read from Blizzard's maps): facing 270°, scale 1, the next creation
/// number in its file, the ground's height; a doodad life 255, a destructable life 100; a unit 12500 gold and hero level
/// 1, an item Neutral Passive. A type with a pathing picture keeps to the 64 grid, as World Editor keeps it.
/// </summary>
public sealed partial class TerrainEditor
{
    private const string DoodadsFile = "war3map.doo";
    private const string UnitsFile = "war3mapUnits.doo";
    private const string StartLocation = "sloc";
    private const int NeutralHostile = 24;
    private const int NeutralPassive = 27;

    /// <summary>The doodads and destructables as edited; null when the map has none.</summary>
    public MapDoodads? Doodads => _doodads;

    /// <summary>The units, items and start locations as edited; null when the map has none.</summary>
    public MapUnits? Units => _units;

    /// <summary>The placed things as the view draws them, in a graphics mode.</summary>
    public IReadOnlyList<PlacedThing> Things(string mode) => Drawn(_doodads, _units, mode);

    /// <summary>The players a placed unit can belong to: the map's, then Neutral Hostile and Neutral Passive.</summary>
    public IReadOnlyList<PlacePlayer> Players()
    {
        var players = (_info?.Players ?? []).OrderBy(player => player.Id)
            .Select(player => new PlacePlayer(player.Id, string.IsNullOrWhiteSpace(player.Name)
                ? Texts.Get("app.terrain.player", ("number", (player.Id + 1).ToString(CultureInfo.InvariantCulture)))
                : _session.Text(player.Name)))
            .ToList();
        players.Add(new PlacePlayer(NeutralHostile, Texts.Get("app.folder.hostile")));
        players.Add(new PlacePlayer(NeutralPassive, Texts.Get("app.folder.passive")));
        return players;
    }

    /// <summary>What the page needs to show and place a type, in a graphics mode; <paramref name="owner"/> gives its colour.</summary>
    /// <exception cref="ArgumentException">There is no such type.</exception>
    public PlaceType TypeOf(PlaceKind kind, string typeId, int owner, string mode)
    {
        var view = ViewOf(kind, typeId);
        var prefix = kind == PlaceKind.Destructable ? "b" : "d";
        var doodad = kind is PlaceKind.Destructable or PlaceKind.Doodad;
        float Field(string id, float fallback) =>
            view != null && float.TryParse(Placed.Text(view, id, mode, 0), NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
                ? value
                : fallback;
        var count = doodad ? Variations(kind, typeId) : 1;
        var spots = Enumerable.Range(0, count).Select(variation => new PlaceSpot(0, 0, Variation: variation));
        var samples = doodad
            ? Drawn(NewDoodads([.. spots.Select((spot, at) => NewDoodad(kind, typeId, spot, 0, at))]), null, mode)
            : Drawn(null, NewUnits([NewUnit(kind, typeId, new PlaceSpot(0, 0), 0, owner, 0)]), mode);
        var ground = doodad ? 0 : TerrainGrid.From(_terrain, _waterLevel).GroundAt(0, 0);
        var (across, up) = CellsOf(kind, typeId);
        var (least, most) = doodad ? (Field(prefix + "mis", 1), Field(prefix + "mas", 1)) : (1, 1);
        return new PlaceType(
            samples[0].Name, least, Math.Max(least, most), doodad ? Field(prefix + "fxr", -1) : -1, across, up,
            samples.Select(sample => sample with { Z = sample.Z - ground }).ToList());
    }

    /// <summary>
    /// Places a <paramref name="kind"/> of type <paramref name="typeId"/> at each of <paramref name="spots"/>, as one undo
    /// step; a unit belongs to <paramref name="owner"/>. A player's start location moves to the first spot, as a player has
    /// one. Gives the new things' numbers.
    /// </summary>
    /// <exception cref="ArgumentException">There is no such type.</exception>
    public IReadOnlyList<int> Place(PlaceKind kind, string typeId, int owner, IReadOnlyList<PlaceSpot> spots)
    {
        EndStroke();
        if (spots.Count == 0)
        {
            return [];
        }

        if (kind == PlaceKind.StartLocation)
        {
            typeId = StartLocation;
            spots = [spots[0]];
            var at = Widgets().ToList().FindIndex(each => each is UnitData unit && unit.OwnerId == owner && IsStart(unit));
            if (at >= 0)
            {
                return Move([new ThingSpot(at + 1, spots[0].X, spots[0].Y)]);
            }
        }

        if (ViewOf(kind, typeId) == null && !IsRandom(kind, typeId) && kind != PlaceKind.StartLocation)
        {
            throw new ArgumentException(Texts.Get("app.terrain.noType", ("id", typeId)));
        }

        var ground = TerrainGrid.From(_terrain, _waterLevel);
        spots = spots.Select(spot =>
        {
            var (x, y) = Snapped(kind, typeId, spot.X, spot.Y, spot.Facing * MathF.PI / 180f);
            return spot with { X = x, Y = y };
        }).ToList();
        if (kind is PlaceKind.Destructable or PlaceKind.Doodad)
        {
            var doodads = (_doodads ??= NewDoodads([])).Doodads;
            var next = doodads.Count == 0 ? 0 : doodads.Max(each => each.CreationNumber) + 1;
            return Insert(spots.Select((spot, at) => (WidgetData)NewDoodad(kind, typeId, spot, ground.GroundAt(spot.X, spot.Y), next + at)).ToList());
        }

        var units = (_units ??= NewUnits([])).Units;
        var first = units.Count == 0 ? 0 : units.Max(each => each.CreationNumber) + 1;
        return Insert(spots.Select((spot, at) => (WidgetData)NewUnit(kind, typeId, spot, ground.GroundAt(spot.X, spot.Y), owner, first + at)).ToList());
    }

    /// <summary>Places one thing, facing south; see <see cref="Place(PlaceKind, string, int, IReadOnlyList{PlaceSpot})"/>.</summary>
    public int Place(PlaceKind kind, string typeId, float x, float y, int owner) =>
        Place(kind, typeId, owner, [new PlaceSpot(x, y)])[0];

    /// <summary>
    /// Moves things, as one undo step: each to its spot, on the ground there. A doodad whose height is fixed keeps its
    /// height over the ground. Gives their numbers.
    /// </summary>
    /// <exception cref="ArgumentException">There is no such thing.</exception>
    public IReadOnlyList<int> Move(IReadOnlyList<ThingSpot> spots)
    {
        EndStroke();
        var ground = TerrainGrid.From(_terrain, _waterLevel);
        return Alter(spots.Select(spot =>
        {
            var thing = WidgetOf(spot.Number);
            var (kind, id) = (KindOf(thing), thing.TypeId.ToRawcode());
            var (x, y) = Snapped(kind, id, spot.X, spot.Y, thing.Rotation);
            var over = IsFixed(thing) ? thing.Position.Z - ground.GroundAt(thing.Position.X, thing.Position.Y) : 0;
            return (spot.Number, Stance.Of(thing) with { Position = new Vector3(x, y, ground.GroundAt(x, y) + over) });
        }));
    }

    /// <summary>Moves one thing; see <see cref="Move(IReadOnlyList{ThingSpot})"/>.</summary>
    public void Move(int number, float x, float y) => Move([new ThingSpot(number, x, y)]);

    /// <summary>
    /// Turns things by <paramref name="degrees"/>, counter-clockwise: each where it stands, or, when
    /// <paramref name="together"/>, all of them about their middle.
    /// </summary>
    /// <exception cref="ArgumentException">There is no such thing.</exception>
    public IReadOnlyList<int> Turn(IReadOnlyList<int> numbers, float degrees, bool together = false)
    {
        EndStroke();
        var by = degrees * MathF.PI / 180f;
        var ground = TerrainGrid.From(_terrain, _waterLevel);
        var middle = Middle(numbers);
        return Alter(numbers.Select(number =>
        {
            var thing = WidgetOf(number);
            var stance = Stance.Of(thing) with { Rotation = Turned(thing.Rotation + by) };
            if (together)
            {
                var away = new Vector2(thing.Position.X, thing.Position.Y) - middle;
                var (sine, cosine) = MathF.SinCos(by);
                stance = stance with { Position = Stood(thing, middle + new Vector2((away.X * cosine) - (away.Y * sine), (away.X * sine) + (away.Y * cosine)), stance.Rotation, ground) };
            }

            return (number, stance);
        }));
    }

    /// <summary>Turns one thing; see <see cref="Turn(IReadOnlyList{int}, float, bool)"/>.</summary>
    public void Turn(int number, float degrees) => Turn([number], degrees);

    /// <summary>Gives things one facing, in degrees counter-clockwise from east.</summary>
    /// <exception cref="ArgumentException">There is no such thing.</exception>
    public IReadOnlyList<int> Face(IReadOnlyList<int> numbers, float degrees) =>
        Alter(numbers.Select(number => (number, Stance.Of(WidgetOf(number)) with { Rotation = Turned(degrees * MathF.PI / 180f) })));

    /// <summary>Turns things a quarter, or mirrors them, about their middle.</summary>
    /// <exception cref="ArgumentException">There is no such thing.</exception>
    public IReadOnlyList<int> Arrange(IReadOnlyList<int> numbers, Arrangement how)
    {
        EndStroke();
        var ground = TerrainGrid.From(_terrain, _waterLevel);
        var middle = Middle(numbers);
        return Alter(numbers.Select(number =>
        {
            var thing = WidgetOf(number);
            var away = Arranged(new Vector2(thing.Position.X, thing.Position.Y) - middle, how);
            var facing = Arranged(thing.Rotation, how);
            return (number, Stance.Of(thing) with { Position = Stood(thing, middle + away, facing, ground), Rotation = facing });
        }));
    }

    /// <summary>
    /// Gives doodads and destructables a scale along each axis, or, when <paramref name="times"/>, multiplies the one each
    /// has; a unit or item is left as it is.
    /// </summary>
    /// <exception cref="ArgumentException">There is no such thing.</exception>
    public IReadOnlyList<int> Resize(IReadOnlyList<int> numbers, float x, float y, float z, bool times = false) =>
        Alter(numbers.Where(number => WidgetOf(number) is DoodadData).Select(number =>
        {
            var stance = Stance.Of(WidgetOf(number));
            var scale = new Vector3(x, y, z) * (times ? stance.Scale : Vector3.One);
            return (number, stance with { Scale = Vector3.Clamp(scale, new Vector3(0.1f), new Vector3(10f)) });
        }));

    /// <summary>Gives one doodad or destructable a scale; see <see cref="Resize(IReadOnlyList{int}, float, float, float, bool)"/>.</summary>
    public void Resize(int number, float scale) => Resize([number], scale, scale, scale);

    /// <summary>
    /// Moves doodads and destructables up by <paramref name="by"/> game units, or down when negative, and fixes their height
    /// there; a unit or item is left as it is.
    /// </summary>
    /// <exception cref="ArgumentException">There is no such thing.</exception>
    public IReadOnlyList<int> Lift(IReadOnlyList<int> numbers, float by) =>
        Alter(numbers.Where(number => WidgetOf(number) is DoodadData).Select(number =>
        {
            var stance = Stance.Of(WidgetOf(number));
            return (number, stance with { Position = stance.Position + new Vector3(0, 0, by), State = stance.State | DoodadState.WithZ });
        }));

    /// <summary>Puts doodads and destructables back on the ground, their heights fixed no more; all of them without a list.</summary>
    /// <exception cref="ArgumentException">There is no such thing.</exception>
    public IReadOnlyList<int> Settle(IReadOnlyList<int>? numbers = null)
    {
        EndStroke();
        var ground = TerrainGrid.From(_terrain, _waterLevel);
        return Alter((numbers ?? Enumerable.Range(1, _doodads?.Doodads.Count ?? 0)).Where(number => IsFixed(WidgetOf(number))).Select(number =>
        {
            var stance = Stance.Of(WidgetOf(number));
            var z = ground.GroundAt(stance.Position.X, stance.Position.Y);
            return (number, stance with { Position = stance.Position with { Z = z }, State = stance.State & ~DoodadState.WithZ });
        }));
    }

    /// <summary>
    /// Gives units and items to <paramref name="owner"/>, as one undo step; a doodad is left as it is, and so is a start
    /// location whose new player has one.
    /// </summary>
    /// <exception cref="ArgumentException">There is no such thing.</exception>
    public IReadOnlyList<int> Own(IReadOnlyList<int> numbers, int owner)
    {
        EndStroke();
        var taken = _units?.Units.Any(unit => IsStart(unit) && unit.OwnerId == owner) == true;
        var units = numbers.Select(WidgetOf).OfType<UnitData>()
            .Where(unit => unit.OwnerId != owner && !unit.IsItem() && !(IsStart(unit) && (taken || owner >= NeutralHostile)))
            .Select(unit => (Unit: unit, Before: unit.OwnerId)).ToList();
        if (units.Count > 0)
        {
            Change(
                () => units.ForEach(each => each.Unit.OwnerId = owner),
                () => units.ForEach(each => each.Unit.OwnerId = each.Before),
                []);
        }

        return numbers;
    }

    /// <summary>Gives one unit to <paramref name="owner"/>; see <see cref="Own(IReadOnlyList{int}, int)"/>.</summary>
    public void Own(int number, int owner) => Own([number], owner);

    /// <summary>Removes things, as one undo step.</summary>
    /// <exception cref="ArgumentException">There is no such thing.</exception>
    public void Remove(IReadOnlyList<int> numbers)
    {
        EndStroke();
        var gone = numbers.Select(WidgetOf).ToHashSet();
        if (gone.Count == 0)
        {
            return;
        }

        var doodads = _doodads?.Doodads ?? [];
        var units = _units?.Units ?? [];
        var (allDoodads, allUnits) = (doodads.ToList(), units.ToList());
        Change(
            () =>
            {
                doodads.RemoveAll(gone.Contains);
                units.RemoveAll(gone.Contains);
            },
            () =>
            {
                Refill(doodads, allDoodads);
                Refill(units, allUnits);
            },
            gone.OfType<DoodadData>().SelectMany(doodad => Footprints(doodad)).ToList());
    }

    /// <summary>Removes one thing; see <see cref="Remove(IReadOnlyList{int})"/>.</summary>
    public void Remove(int number) => Remove([number]);

    /// <summary>
    /// Makes the things of type <paramref name="from"/> type <paramref name="to"/>, and with <paramref name="swap"/> the
    /// other way round too: those of <paramref name="numbers"/>, or all of them without a list. A thing whose variation the
    /// new type lacks, and each one when <paramref name="vary"/>, gets one by chance. Gives how many changed.
    /// </summary>
    /// <exception cref="ArgumentException">There is no such type, or no such thing.</exception>
    public int ReplaceThings(PlaceKind kind, string from, string to, bool swap, bool vary, IReadOnlyList<int>? numbers = null)
    {
        EndStroke();
        if (ViewOf(kind, to) == null && !IsRandom(kind, to))
        {
            throw new ArgumentException(Texts.Get("app.terrain.noType", ("id", to)));
        }

        var doodad = kind is PlaceKind.Destructable or PlaceKind.Doodad;
        var (old, next) = (from.FromRawcode(), to.FromRawcode());
        var changes = new List<(WidgetData Thing, (int Type, int Skin, int Variation) Before, (int Type, int Skin, int Variation) After)>();
        var counts = doodad ? (Variations(kind, from), Variations(kind, to)) : (1, 1);
        foreach (var thing in numbers == null ? Widgets() : numbers.Select(WidgetOf))
        {
            if (thing is DoodadData != doodad || (thing.TypeId != old && !(swap && thing.TypeId == next)) || old == next)
            {
                continue;
            }

            var type = thing.TypeId == old ? next : old;
            var count = thing.TypeId == old ? counts.Item2 : counts.Item1;
            var skin = thing.SkinId == thing.TypeId || thing.SkinId == 0 ? type : thing.SkinId;
            var variation = doodad && (vary || thing.Variation >= count) ? Random.Shared.Next(count) : thing.Variation;
            changes.Add((thing, (thing.TypeId, thing.SkinId, thing.Variation), (type, skin, variation)));
        }

        if (changes.Count == 0)
        {
            return 0;
        }

        _unseen.Things = true;

        // The footprints of both types: the old one's now, the new one's as it will be.
        var areas = changes.Select(each => each.Thing).OfType<DoodadData>().SelectMany(each => Footprints(each)).ToList();
        void Make()
        {
            foreach (var (thing, _, after) in changes)
            {
                (thing.TypeId, thing.SkinId, thing.Variation) = after;
            }
        }

        void Unmake()
        {
            foreach (var (thing, before, _) in changes)
            {
                (thing.TypeId, thing.SkinId, thing.Variation) = before;
            }
        }

        Make();
        areas.AddRange(changes.Select(each => each.Thing).OfType<DoodadData>().SelectMany(each => Footprints(each)));
        Unmake();
        Change(Make, Unmake, areas);
        return changes.Count;
    }

    // Puts new things at the ends of their files' lists, as one undo step, and gives their numbers. `undoGround` and
    // `redoGround` take back and make again a change to the ground that is part of the step and is made already.
    private List<int> Insert(IReadOnlyList<WidgetData> things, Action? undoGround = null, Action? redoGround = null)
    {
        var doodads = things.OfType<DoodadData>().ToList();
        var units = things.OfType<UnitData>().ToList();
        if (doodads.Count > 0)
        {
            _doodads ??= NewDoodads([]);
        }

        if (units.Count > 0)
        {
            _units ??= NewUnits([]);
        }

        var (d, u) = (_doodads?.Doodads.Count ?? 0, _units?.Units.Count ?? 0);
        Change(
            () =>
            {
                _doodads?.Doodads.AddRange(doodads);
                _units?.Units.AddRange(units);
            },
            () =>
            {
                _doodads?.Doodads.RemoveRange(d, doodads.Count);
                _units?.Units.RemoveRange(u, units.Count);
            },
            doodads.SelectMany(doodad => Footprints(doodad)).ToList(),
            undoGround,
            redoGround);
        return [.. Enumerable.Range(d + 1, doodads.Count), .. Enumerable.Range(d + doodads.Count + u + 1, units.Count)];
    }

    // Gives things their new stances as one undo step; those that keep theirs are left out of it.
    private List<int> Alter(IEnumerable<(int Number, Stance After)> stances)
    {
        EndStroke();
        var all = stances.Select(each => (each.Number, Thing: WidgetOf(each.Number), each.After))
            .Select(each => (each.Number, each.Thing, Before: Stance.Of(each.Thing), each.After)).ToList();
        var changed = all.Where(each => each.Before != each.After).ToList();
        if (changed.Count > 0)
        {
            Change(
                () => changed.ForEach(each => each.After.Put(each.Thing)),
                () => changed.ForEach(each => each.Before.Put(each.Thing)),
                changed.Where(each => each.Thing is DoodadData)
                    .SelectMany(each => Footprints((DoodadData)each.Thing).Concat(Footprints((DoodadData)each.Thing, each.After.Position)))
                    .ToList());
        }

        return all.Select(each => each.Number).ToList();
    }

    // The thing numbered `number`: a doodad file's entry, then a unit file's.
    private WidgetData WidgetOf(int number)
    {
        var doodads = _doodads?.Doodads.Count ?? 0;
        if (number >= 1 && number <= doodads)
        {
            return _doodads!.Doodads[number - 1];
        }

        var index = number - doodads - 1;
        return _units != null && index >= 0 && index < _units.Units.Count
            ? _units.Units[index]
            : throw new ArgumentException(Texts.Get("app.terrain.noThing", ("number", number.ToString(CultureInfo.InvariantCulture))));
    }

    // The tiles a doodad's pathing picture can cover at `at` (its place when null), whichever way it turns; none when it
    // has no picture.
    private List<(int Left, int Bottom, int Right, int Top)> Footprints(DoodadData doodad, Vector3? at = null)
    {
        if (PictureOf(doodad) is not var (picture, _))
        {
            return [];
        }

        var (x, y) = ((at ?? doodad.Position).X, (at ?? doodad.Position).Y);
        var reach = (int)MathF.Ceiling(Math.Max(picture.Width, picture.Height) / 8f) + 1;
        var column = (int)MathF.Floor((x - _terrain.Left) / 128f);
        var row = (int)MathF.Floor((y - _terrain.Bottom) / 128f);
        return [(column - reach, row - reach, column + reach, row + reach)];
    }

    // Makes a change to the things as one undo step: `apply` makes it and `revert` takes it back. The pathing cells of
    // `areas` (tiles) are worked out again after it, and kept as they were before it and after it for undo and redo.
    private void Change(
        Action apply,
        Action revert,
        IReadOnlyList<(int Left, int Bottom, int Right, int Top)> areas,
        Action? undoGround = null,
        Action? redoGround = null)
    {
        var cells = new Dictionary<int, byte>();
        var tiles = new HashSet<(int, int)>();
        if (_pathingFile != null)
        {
            foreach (var (left, bottom, right, top) in areas)
            {
                for (var row = Math.Max(bottom, 0); row <= Math.Min(top, (int)_terrain.Height - 1); row++)
                {
                    for (var column = Math.Max(left, 0); column <= Math.Min(right, (int)_terrain.Width - 1); column++)
                    {
                        if (tiles.Add((column, row)))
                        {
                            ForCells(column, row, column, row, index => cells.TryAdd(index, _cells[index]));
                        }
                    }
                }
            }
        }

        apply();
        SyncStarts();
        if (tiles.Count > 0)
        {
            _stamps = StampsOf();
            _pathing = MakePathing();
            _pathing.Rebuild(
                _cells,
                tiles.Min(tile => tile.Item1),
                tiles.Min(tile => tile.Item2),
                tiles.Max(tile => tile.Item1),
                tiles.Max(tile => tile.Item2),
                (column, row) => tiles.Contains((column, row)));
        }

        var before = cells;
        var after = cells.Keys.ToDictionary(index => index, index => _cells[index]);
        Version++;
        _session.Record(
            () =>
            {
                Put(revert, before);
                undoGround?.Invoke();
            },
            () =>
            {
                redoGround?.Invoke();
                Put(apply, after);
            });
    }

    // An undo or redo of a change to the things: the change, then the pathing cells as they were on that side of it.
    private void Put(Action change, IReadOnlyDictionary<int, byte> cells)
    {
        change();
        SyncStarts();
        _stamps = StampsOf();
        _pathing = MakePathing();
        foreach (var (index, cell) in cells)
        {
            _cells[index] = cell;
        }

        _unseen.Things = true;
        Version++;
    }

    // The map's info holds each player's start location too, which the game's script takes.
    private void SyncStarts()
    {
        foreach (var unit in _units?.Units.Where(IsStart) ?? [])
        {
            var at = new Vector2(unit.Position.X, unit.Position.Y);
            if (_info?.Players.FirstOrDefault(player => player.Id == unit.OwnerId) is { } player && player.StartPosition != at)
            {
                player.StartPosition = at;
                _infoEdited = true;
            }
        }
    }

    // The things of some files as the view draws them.
    private IReadOnlyList<PlacedThing> Drawn(MapDoodads? doodads, MapUnits? units, string mode) => Placed.Things(
        new MapFiles(_terrain, doodads, units, null, null, _info, null, []),
        TerrainGrid.From(_terrain, _waterLevel),
        _session,
        _files,
        mode);

    private DoodadData NewDoodad(PlaceKind kind, string typeId, PlaceSpot spot, float z, int creation) => new()
    {
        TypeId = typeId.FromRawcode(),
        SkinId = typeId.FromRawcode(),
        Variation = spot.Variation ?? Random.Shared.Next(Variations(kind, typeId)),
        Position = new Vector3(spot.X, spot.Y, z),
        Rotation = Turned(spot.Facing * MathF.PI / 180f),
        Scale = Vector3.Clamp(new Vector3(spot.ScaleX, spot.ScaleY, spot.ScaleZ), new Vector3(0.1f), new Vector3(10f)),
        State = DoodadState.Normal,
        Life = kind == PlaceKind.Destructable ? (byte)100 : (byte)255,
        MapItemTableId = -1,
        CreationNumber = creation,
    };

    private static UnitData NewUnit(PlaceKind kind, string typeId, PlaceSpot spot, float z, int owner, int creation)
    {
        var (item, start) = (kind == PlaceKind.Item, kind == PlaceKind.StartLocation);
        return new UnitData
        {
            TypeId = typeId.FromRawcode(),
            SkinId = typeId.FromRawcode(),
            Position = new Vector3(spot.X, spot.Y, z),
            Rotation = Turned(spot.Facing * MathF.PI / 180f),
            Scale = Vector3.One,
            Flags = 2,
            OwnerId = item ? NeutralPassive : owner,
            HP = -1,
            MP = item || start ? 0 : -1,
            GoldAmount = item || start ? 0 : 12500,
            TargetAcquisition = item || start ? 0 : -1,
            HeroLevel = item || start ? 0 : 1,
            MapItemTableId = -1,
            CustomPlayerColorId = -1,
            WaygateDestinationRegionId = -1,
            RandomData = new RandomUnitAny { Level = 1, Class = ItemClass.Permanent },
            CreationNumber = creation,
        };
    }

    private static MapDoodads NewDoodads(IEnumerable<DoodadData> doodads)
    {
        var file = new MapDoodads(MapWidgetsFormatVersion.v8, MapWidgetsSubVersion.v11, true);
        file.Doodads.AddRange(doodads);
        return file;
    }

    private static MapUnits NewUnits(IEnumerable<UnitData> units)
    {
        var file = new MapUnits(MapWidgetsFormatVersion.v8, MapWidgetsSubVersion.v11, true);
        file.Units.AddRange(units);
        return file;
    }

    private ObjectView? ViewOf(PlaceKind kind, string typeId) => kind switch
    {
        PlaceKind.Unit => _session.Object(ObjectKind.Unit, typeId),
        PlaceKind.Item => _session.Object(ObjectKind.Item, typeId),
        PlaceKind.Destructable => _session.Object(ObjectKind.Destructable, typeId),
        PlaceKind.Doodad => _session.Object(ObjectKind.Doodad, typeId),
        _ => null,
    };

    private PlaceKind KindOf(WidgetData thing) => thing switch
    {
        DoodadData => _session.Object(ObjectKind.Destructable, thing.TypeId.ToRawcode()) != null ? PlaceKind.Destructable : PlaceKind.Doodad,
        UnitData unit when IsStart(unit) => PlaceKind.StartLocation,
        UnitData unit when unit.IsItem() => PlaceKind.Item,
        _ => PlaceKind.Unit,
    };

    // The types that stand for one picked by chance when the game starts, which the object data does not list.
    private static bool IsRandom(PlaceKind kind, string typeId) =>
        (kind == PlaceKind.Unit && typeId is RandomUnit or RandomBuilding) || (kind == PlaceKind.Item && typeId == RandomItem);

    private static bool IsStart(UnitData unit) => unit.TypeId == StartLocation.FromRawcode();

    private static bool IsFixed(WidgetData thing) => thing is DoodadData { State: var state } && state.HasFlag(DoodadState.WithZ);

    // How many variations a doodad or destructable type has, at least one.
    private int Variations(PlaceKind kind, string typeId) =>
        ViewOf(kind, typeId) is { } view
        && int.TryParse(Placed.Text(view, kind == PlaceKind.Destructable ? "bvar" : "dvar", "sd", 0), out var count)
            ? Math.Max(count, 1)
            : 1;

    // The cells of a type's pathing picture, when World Editor keeps the type to the grid: a doodad's, a destructable's
    // or a building's; 0, 0 for any other.
    private (int Across, int Up) CellsOf(PlaceKind kind, string typeId)
    {
        var field = kind switch
        {
            PlaceKind.Unit => "upat",
            PlaceKind.Destructable => "bptx",
            PlaceKind.Doodad => "dptx",
            _ => null,
        };
        if (field == null || ViewOf(kind, typeId) is not { } view || (kind == PlaceKind.Unit && Placed.Text(view, "ubdg", "sd", 0) != "1"))
        {
            return (0, 0);
        }

        var path = Placed.Text(view, field, "sd", 0);
        return string.IsNullOrEmpty(path) || path == "_" || PictureAt(path) is not { } picture ? (0, 0) : (picture.Width, picture.Height);
    }

    // Where a thing of a type stands when it is put at a point: a type with a pathing picture on the 64 grid, its middle
    // 32 off it along an axis with an odd number of 64s.
    private (float X, float Y) Snapped(PlaceKind kind, string typeId, float x, float y, float facing)
    {
        var (across, up) = CellsOf(kind, typeId);
        if (across == 0 || up == 0)
        {
            return (x, y);
        }

        // A picture lies turned a quarter at 0 and 180 degrees (see Pathing's stamps).
        if ((int)MathF.Round(facing / (MathF.PI / 2)) % 2 == 0)
        {
            (across, up) = (up, across);
        }

        static float Near(float at, int cells) => cells / 2 % 2 == 1
            ? (MathF.Floor(at / 64f) * 64f) + 32f
            : MathF.Round(at / 64f) * 64f;
        return (Near(x, across), Near(y, up));
    }

    // Where a thing stands when it is moved to `at`, facing `facing`: on the grid and the ground, a fixed height kept.
    private Vector3 Stood(WidgetData thing, Vector2 at, float facing, TerrainGrid ground)
    {
        var (x, y) = Snapped(KindOf(thing), thing.TypeId.ToRawcode(), at.X, at.Y, facing);
        var over = IsFixed(thing) ? thing.Position.Z - ground.GroundAt(thing.Position.X, thing.Position.Y) : 0;
        return new Vector3(x, y, ground.GroundAt(x, y) + over);
    }

    // The middle of the box around things.
    private Vector2 Middle(IReadOnlyList<int> numbers)
    {
        var places = numbers.Select(number => WidgetOf(number).Position).ToList();
        return places.Count == 0
            ? Vector2.Zero
            : new Vector2((places.Min(at => at.X) + places.Max(at => at.X)) / 2f, (places.Min(at => at.Y) + places.Max(at => at.Y)) / 2f);
    }

    internal static Vector2 Arranged(Vector2 away, Arrangement how) => how switch
    {
        Arrangement.Left => new Vector2(-away.Y, away.X),
        Arrangement.Right => new Vector2(away.Y, -away.X),
        Arrangement.MirrorX => new Vector2(-away.X, away.Y),
        _ => new Vector2(away.X, -away.Y),
    };

    internal static float Arranged(float facing, Arrangement how) => Turned(how switch
    {
        Arrangement.Left => facing + (MathF.PI / 2f),
        Arrangement.Right => facing - (MathF.PI / 2f),
        Arrangement.MirrorX => MathF.PI - facing,
        _ => -facing,
    });

    // An angle in radians brought into 0 to 2π.
    private static float Turned(float angle)
    {
        var turned = angle % (2f * MathF.PI);
        return turned < 0 ? turned + (2f * MathF.PI) : turned;
    }

    private static void Refill<T>(List<T> list, List<T> with)
    {
        list.Clear();
        list.AddRange(with);
    }

    // How a thing stands.
    private readonly record struct Stance(Vector3 Position, float Rotation, Vector3 Scale, DoodadState State)
    {
        public static Stance Of(WidgetData thing) =>
            new(thing.Position, thing.Rotation, thing.Scale, thing is DoodadData doodad ? doodad.State : default);

        public void Put(WidgetData thing)
        {
            (thing.Position, thing.Rotation, thing.Scale) = (Position, Rotation, Scale);
            if (thing is DoodadData doodad)
            {
                doodad.State = State;
            }
        }
    }
}
