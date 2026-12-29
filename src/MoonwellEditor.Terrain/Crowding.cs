using System.Numerics;
using MoonwellEditor.Files.Game;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Widget;

namespace MoonwellEditor.Terrain;

/// <summary>
/// What stands on a part of the map and takes up room there (<see cref="Body"/>), to find what a thing would stand in. The page
/// has the same rule, to show where there is room (<c>terrain/room.ts</c>).
/// </summary>
internal sealed class Crowding
{
    // The side of the squares the things are kept in, so that only those near one are looked at.
    private const float Square = 512f;

    // Units that stand right beside each other come this near by the digits of their places alone, as when they are turned together.
    private const float Touching = 0.05f;

    // The facing at which a texture is not turned.
    private const float Unturned = 1.5f * MathF.PI;

    // A thing can stand up to a place of the grid, 64 off, from where the file has it, and as far from where it was asked to.
    private const float Beside = 128f;

    private readonly TerrainState _state;
    private readonly PlacedThings _drawn;
    private readonly Dictionary<(int X, int Y), List<PlacedThing>> _squares = [];
    private readonly IReadOnlyCollection<Vector2> _places;
    private readonly IReadOnlySet<int>? _besides;
    private readonly HashSet<int> _added = [];

    // How far the largest body of the map reaches from where it stands. A texture of the map's own can be of any size.
    private float _furthest;

    // How far from the places all is added that stands there.
    private float _seen;

    /// <summary>What stands near some places, as near as matters for what is asked about.</summary>
    /// <param name="state">The map's terrain.</param>
    /// <param name="places">The places.</param>
    /// <param name="besides">The numbers of the things that do not count.</param>
    public Crowding(TerrainState state, IReadOnlyCollection<Vector2> places, IReadOnlySet<int>? besides = null)
    {
        _state = state;
        _drawn = new PlacedThings(state.LooksIn(GraphicsMode.Sd), null, null);
        (_places, _besides) = (places, besides);
        if (places.Count > 0)
        {
            // The things of a type have the same body, but for a destructable without life.
            _furthest = state.Things.All.Values.DistinctBy(thing => (thing.TypeId, thing is DoodadData { Life: 0 }))
                .Select(thing => ReachOf(_drawn.Of(0, thing).Body)).DefaultIfEmpty().Max();
        }
    }

    /// <summary>Counts one more thing.</summary>
    public void Add(int number, WidgetData thing)
    {
        var placed = _drawn.Of(number, thing);
        if (_added.Add(number) && placed.Body != null)
        {
            _furthest = MathF.Max(_furthest, ReachOf(placed.Body));
            var square = SquareOf(placed.X, placed.Y);
            if (!_squares.TryGetValue(square, out var things))
            {
                _squares[square] = things = [];
            }

            things.Add(placed);
        }
    }

    /// <summary>The numbers of those that a thing stands in.</summary>
    public IEnumerable<int> Under(WidgetData thing)
    {
        var placed = _drawn.Of(0, thing);
        if (placed.Body == null)
        {
            yield break;
        }

        var reach = See(placed.Body);
        var (left, bottom) = SquareOf(placed.X - reach, placed.Y - reach);
        var (right, top) = SquareOf(placed.X + reach, placed.Y + reach);
        for (var y = bottom; y <= top; y++)
        {
            for (var x = left; x <= right; x++)
            {
                foreach (var other in _squares.GetValueOrDefault((x, y)) ?? [])
                {
                    if (Meet(placed, other))
                    {
                        yield return other.Number;
                    }
                }
            }
        }
    }

    /// <summary>Whether a destructable stands in a texture that would lie at a place.</summary>
    public bool AnyDestructableIn(Vector2 place, Body body)
    {
        See(body);
        var lie = Lie(place.X, place.Y, body, Unturned);
        return _squares.Values.SelectMany(things => things)
            .Any(thing => thing.Kind == ThingKind.Destructable && Meet(lie, body, Lie(thing), thing.Body!));
    }

    /// <summary>
    /// Whether some things that were changed stand in others now that they did not stand in before, be it others that were changed too.
    /// What a map's maker has put into each other can be moved on.
    /// </summary>
    /// <param name="state">The map's terrain, with the change.</param>
    /// <param name="before">The things as they were, by their numbers.</param>
    public static bool Came(TerrainState state, IReadOnlyDictionary<int, WidgetData> before)
    {
        var now = before.Keys.ToDictionary(number => number, state.Need);
        var others = new Crowding(
            state, [.. before.Values.Concat(now.Values).Select(ThingEdits.PlaceOf)], before.Keys.ToHashSet());
        return now.Any(thing => others.Under(thing.Value).Except(others.Under(before[thing.Key])).Any())
            || (now.Count > 1 && Pairs(state, now).Except(Pairs(state, before)).Any());
    }

    // Which of some things stand in each other.
    private static IEnumerable<(int, int)> Pairs(TerrainState state, IReadOnlyDictionary<int, WidgetData> things)
    {
        var all = new Crowding(state, []);
        foreach (var (number, thing) in things)
        {
            all.Add(number, thing);
        }

        return things.SelectMany(thing => all.Under(thing.Value).Where(under => under > thing.Key).Select(under => (thing.Key, under)));
    }

    // Adds what stands so near to the places that it can meet a body there, and gives how far from its middle that is at most.
    private float See(Body body)
    {
        var reach = ReachOf(body) + _furthest;
        if (_places.Count == 0 || reach <= _seen)
        {
            return reach;
        }

        _seen = reach;
        var far = new Vector2(reach + Beside);
        var (least, most) = (_places.Aggregate(Vector2.Min) - far, _places.Aggregate(Vector2.Max) + far);
        foreach (var (number, thing) in _state.Things.All)
        {
            var at = ThingEdits.PlaceOf(thing);
            if (at.X >= least.X && at.Y >= least.Y && at.X <= most.X && at.Y <= most.Y
                && !_added.Contains(number) && _besides?.Contains(number) != true)
            {
                Add(number, thing);
            }
        }

        return reach;
    }

    // How far a body reaches from where it stands, along an axis.
    private static float ReachOf(Body? body) =>
        body == null ? 0 : MathF.Max(body.Radius, Math.Max(body.Across, body.Up) * PathingRules.CellSize / 2f);

    private static (int X, int Y) SquareOf(float x, float y) => ((int)MathF.Floor(x / Square), (int)MathF.Floor(y / Square));

    private bool Meet(PlacedThing one, PlacedThing other) => (one.Body!.Across > 0, other.Body!.Across > 0) switch
    {
        (true, true) => Meet(Lie(one), one.Body, Lie(other), other.Body),
        (true, false) => Meet(other, Lie(one), one.Body),
        (false, true) => Meet(one, Lie(other), other.Body),
        _ => one.Body.Air == other.Body.Air
            && Vector2.Distance(new Vector2(one.X, one.Y), new Vector2(other.X, other.Y)) < one.Body.Radius + other.Body.Radius - Touching,
    };

    // Two textures.
    private static bool Meet(PictureLie one, Body body, PictureLie other, Body otherBody)
    {
        for (var y = Math.Max(one.Bottom, other.Bottom); y < Math.Min(one.Bottom + one.Up, other.Bottom + other.Up); y++)
        {
            for (var x = Math.Max(one.Left, other.Left); x < Math.Min(one.Left + one.Across, other.Left + other.Across); x++)
            {
                if (Cell(one, body, x, y) != '0' && Cell(other, otherBody, x, y) != '0')
                {
                    return true;
                }
            }
        }

        return false;
    }

    // A unit's circle and a texture.
    private bool Meet(PlacedThing unit, PictureLie lie, Body body)
    {
        if (unit.Body!.Air)
        {
            return false;
        }

        var side = (float)PathingRules.CellSize;
        var terrain = _state.NeedGround().Terrain;
        var (at, radius) = (new Vector2(unit.X - terrain.Left, unit.Y - terrain.Bottom), unit.Body.Radius);
        for (var y = Math.Max(lie.Bottom, (int)MathF.Floor((at.Y - radius) / side)); y < lie.Bottom + lie.Up && y * side < at.Y + radius; y++)
        {
            for (var x = Math.Max(lie.Left, (int)MathF.Floor((at.X - radius) / side)); x < lie.Left + lie.Across && x * side < at.X + radius; x++)
            {
                var corner = new Vector2(x, y) * side;
                if (Cell(lie, body, x, y) == '2'
                    && Vector2.Distance(at, Vector2.Clamp(at, corner, corner + new Vector2(side))) < radius - Touching)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static char Cell(PictureLie lie, Body body, int x, int y)
    {
        var (column, row) = lie.PixelAt(x, y);
        return body.Cells[(row * body.Across) + column];
    }

    // A building's texture lies the same whichever way it faces.
    private PictureLie Lie(PlacedThing thing) => Lie(thing.X, thing.Y, thing.Body!, thing.Kind == ThingKind.Unit ? Unturned : thing.Facing);

    private PictureLie Lie(float x, float y, Body body, float facing)
    {
        var terrain = _state.NeedGround().Terrain;
        return PictureLie.Of(body.Across, body.Up, x - terrain.Left, y - terrain.Bottom, facing);
    }
}
