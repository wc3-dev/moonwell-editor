using System.Numerics;
using MoonwellEditor.Files.Game;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Environment;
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

    // A thing can stand up to a place of the grid, 64 off, from where the file has it, and as far from where it was asked to.
    private const float Beside = 128f;

    private static readonly Body OneCell = new(PathingRules.CellSize / 2f);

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
    /// <param name="bridges">Whether bridges take up room too.</param>
    public Crowding(
        TerrainState state, IReadOnlyCollection<Vector2> places, IReadOnlySet<int>? besides = null, bool bridges = false)
    {
        _state = state;
        _drawn = new PlacedThings(state.LooksIn(GraphicsMode.Sd), null, null, bridges);
        (_places, _besides) = (places, besides);
        if (places.Count > 0)
        {
            _furthest = FurthestOf(state, _drawn);
        }
    }

    /// <summary>How far the largest body of a map reaches from where it stands, along an axis.</summary>
    /// <param name="state">The map's terrain.</param>
    /// <param name="drawn">What its things look like.</param>
    public static float FurthestOf(TerrainState state, PlacedThings drawn) =>
        // The things of a type have the same body, but for a destructable without life.
        state.Things.All.Values.DistinctBy(thing => (thing.TypeId, thing is DoodadData { Life: 0 }))
            .Select(thing => ReachOf(drawn.Of(0, thing).Body)).DefaultIfEmpty().Max();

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
        return placed.Body == null
            ? []
            : Near(placed.X, placed.Y, See(placed.Body)).Where(other => Meet(placed, other)).Select(other => other.Number);
    }

    /// <summary>Whether a destructable stands in a texture that would lie at a place.</summary>
    public bool AnyDestructableIn(Vector2 place, Body body)
    {
        // Each of the two textures lies on whole cells, up to half of one from where it would.
        var lie = CellsUnder.Lie(place.X, place.Y, body, CellsUnder.Unturned, Terrain);
        return Near(place.X, place.Y, See(body) + PathingRules.CellSize)
            .Any(thing => thing.Kind == ThingKind.Destructable && Meet(lie, body, Lie(thing), thing.Body!));
    }

    /// <summary>Whether a doodad's texture covers a cell of the map's pathing that a thing at one of the places covers.</summary>
    public bool HasDoodadOn(PlacedThing thing, int column, int row)
    {
        See(thing.Body ?? OneCell);
        var at = new Vector2(Terrain.Left, Terrain.Bottom) + ((new Vector2(column, row) + new Vector2(0.5f)) * PathingRules.CellSize);
        return Near(at.X, at.Y, See(OneCell)).Any(other => other.Kind == ThingKind.Doodad && Covers(Lie(other), other.Body!));

        bool Covers(PictureLie lie, Body body) =>
            column >= lie.Left && column < lie.Left + lie.Across && row >= lie.Bottom && row < lie.Bottom + lie.Up
            && CellsUnder.On(lie, body, column, row) != '0';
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

    private MapEnvironment Terrain => _state.NeedGround().Terrain;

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

    // Those no further from a place than that along either axis, and some more.
    private IEnumerable<PlacedThing> Near(float x, float y, float reach)
    {
        var (left, bottom) = SquareOf(x - reach, y - reach);
        var (right, top) = SquareOf(x + reach, y + reach);
        return
            from row in Enumerable.Range(bottom, top - bottom + 1)
            from column in Enumerable.Range(left, right - left + 1)
            from thing in _squares.GetValueOrDefault((column, row)) ?? []
            select thing;
    }

    // How far a body reaches from where it stands, along an axis.
    private static float ReachOf(Body? body) =>
        body == null ? 0 : MathF.Max(body.Radius, Math.Max(body.Across, body.Up) * PathingRules.CellSize / 2f);

    private static (int X, int Y) SquareOf(float x, float y) => ((int)MathF.Floor(x / Square), (int)MathF.Floor(y / Square));

    private bool Meet(PlacedThing one, PlacedThing other) => (one.Body!.Across > 0, other.Body!.Across > 0) switch
    {
        (true, true) => Meet(Lie(one), one.Body, Lie(other), other.Body),
        (true, false) => MeetsTexture(other, one),
        (false, true) => MeetsTexture(one, other),
        _ => one.Body.Air == other.Body.Air
            && Vector2.Distance(new Vector2(one.X, one.Y), new Vector2(other.X, other.Y)) < one.Body.Radius + other.Body.Radius - CellsUnder.Touching,
    };

    // Two textures.
    private static bool Meet(PictureLie one, Body body, PictureLie other, Body otherBody)
    {
        for (var y = Math.Max(one.Bottom, other.Bottom); y < Math.Min(one.Bottom + one.Up, other.Bottom + other.Up); y++)
        {
            for (var x = Math.Max(one.Left, other.Left); x < Math.Min(one.Left + one.Across, other.Left + other.Across); x++)
            {
                if (CellsUnder.On(one, body, x, y) != '0' && CellsUnder.On(other, otherBody, x, y) != '0')
                {
                    return true;
                }
            }
        }

        return false;
    }

    // A unit or an item and a texture: what flies meets only a doodad's, where nothing flies.
    private bool MeetsTexture(PlacedThing unit, PlacedThing thing)
    {
        if (unit.Body!.Air && thing.Kind != ThingKind.Doodad)
        {
            return false;
        }

        var (lie, body) = (Lie(thing), thing.Body!);
        var (left, bottom, right, top) = CellsUnder.SquareOf(unit, Terrain);
        for (var y = Math.Max(bottom, lie.Bottom); y <= Math.Min(top, lie.Bottom + lie.Up - 1); y++)
        {
            for (var x = Math.Max(left, lie.Left); x <= Math.Min(right, lie.Left + lie.Across - 1); x++)
            {
                if (((CellsUnder.On(lie, body, x, y) - '0') & (unit.Body.Air ? Body.NoFlying : Body.NoWalking)) != 0)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private PictureLie Lie(PlacedThing thing) => CellsUnder.Lie(thing, Terrain);
}
