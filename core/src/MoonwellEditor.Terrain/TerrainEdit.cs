using System.Numerics;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.MapScript;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Environment;
using War3Net.Build.Info;
using War3Net.Build.Widget;

namespace MoonwellEditor.Terrain;

/// <summary>
/// A step of an edit while it is made. It changes the terrain at once, and nothing in place: what it gives to change is a copy,
/// and the one before goes into the step. What follows from a change is done here once for every tool: things rise and sink
/// with the ground, blight grows around new undead buildings, the pathing under what changed is worked out again, and the map's
/// info knows where the players start, near whom, and whether the map needs the expansion.
/// </summary>
internal sealed class TerrainEdit
{
    // How many tiles away a corner is felt: its own by the pathing, two by a ramp's side, which is two tiles long.
    private const int CliffReach = 2;

    // And how far away the ground can move with it: in a ramp's bend a corner's height goes by the corners up to two away.
    private const int BendReach = 3;

    /// <summary>The most tiles a corner of a version 11 terrain file can name.</summary>
    public const int MostOldTiles = 16;

    // A thing moves with the ground when that moves by more than this.
    private const float Risen = 0.01f;

    private readonly TerrainState _state;
    private readonly TerrainGrid? _before;
    private readonly HashSet<(int Column, int Row)> _tiles = [];
    private readonly List<PathingStamp> _stamps = [];
    private readonly Dictionary<SpecialDoodadData, bool> _comeInPathing = new(ReferenceEqualityComparer.Instance);
    private TerrainStep _step;

    private TerrainEdit(TerrainState state)
    {
        _state = state;
        _before = state.Grid;
        _step = new TerrainStep(state.Ground?.Columns ?? 1);
    }

    /// <summary>
    /// Set by an edit that changes the ground in a way that leaves all the pathing as it is, though it could seem not to.
    /// </summary>
    public bool KeepsPathing { get; set; }

    /// <summary>
    /// The tiles whose pathing was worked out again as their ground is another one now, by column and row: known once the edit is made.
    /// </summary>
    public IReadOnlySet<(int Column, int Row)> Remade { get; private set; } = new HashSet<(int Column, int Row)>();

    /// <summary>The terrain, with what the edit has changed so far.</summary>
    public TerrainState State => _state;

    /// <summary>
    /// Makes a step of an edit: <paramref name="make"/> changes what the user asked for, and what follows from it is added.
    /// Null when it changed nothing. When it throws, all of it is taken back.
    /// </summary>
    public static TerrainStep? Make(TerrainState state, Action<TerrainEdit> make)
    {
        var edit = new TerrainEdit(state);
        try
        {
            make(edit);
            edit.Finish();
        }
        catch
        {
            state.Put(edit._step, false);
            throw;
        }

        return edit._step.Empty ? null : edit._step;
    }

    /// <summary>Has the pathing of some tiles worked out again, by their columns and rows, besides those that changes need.</summary>
    public void Repath(IEnumerable<(int Column, int Row)> tiles) => _tiles.UnionWith(tiles);

    /// <summary>Has the pathing under some pictures worked out again: those there were, and those there are in their place.</summary>
    public void Repath(IEnumerable<PathingStamp> stamps) => _stamps.AddRange(stamps);

    /// <summary>
    /// Puts another ground in the place of the map's. A ground's corners are numbered by its size, so this comes before they are
    /// changed.
    /// </summary>
    public void SetGround(Ground ground)
    {
        if (_step.Corners.Count > 0)
        {
            throw new InvalidOperationException("The corners changed so far are those of the ground before.");
        }

        _state.NeedFile(MapEnvironment.FileName);
        var before = _step.Ground?.Before ?? _state.NeedGround();
        _state.SetGround(ground);
        _step = new TerrainStep(ground.Columns) { Ground = new Swap<Ground>(before, ground), Info = _step.Info };
    }

    /// <summary>The corner with a number, to change.</summary>
    public TerrainTile Corner(int index)
    {
        var corners = _state.NeedGround().Terrain.TerrainTiles;
        if (!_step.Corners.TryGetValue(index, out var swap))
        {
            _state.NeedFile(MapEnvironment.FileName);
            swap = new Swap<TerrainTile>(corners[index], Copies.Of(corners[index]));
            _step.Corners[index] = swap;
            corners[index] = swap.After;
        }

        _state.HeightsChanged();
        return swap.After;
    }

    /// <summary>What lays blight on the ground as the edit has it now, as long as that keeps its heights, its cliffs and its water.</summary>
    public Blight Blight()
    {
        var terrain = _state.NeedGround().Terrain;
        return new Blight(terrain, _state.PathingWith([]), _state.Types.BlightTileOf(terrain));
    }

    /// <summary>How high the ground is at a point, as the edit has it now.</summary>
    public float GroundAt(float x, float y)
    {
        _state.NeedGround();
        return _state.Grid!.GroundAt(x, y);
    }

    /// <summary>The place of a tile in the map's list, which it joins at the end when it is not there.</summary>
    /// <exception cref="RefusedException"><see cref="TerrainError.NoType"/> or <see cref="TerrainError.TileCount"/>.</exception>
    public int TileOf(string id)
    {
        var ground = _state.NeedGround();
        var tile = _state.Types.Tile(id);
        var at = ground.Terrain.TerrainTypes.IndexOf(tile);
        if (at >= 0)
        {
            return at;
        }

        if (ground.Terrain.TerrainTypes.Count >= ToolRules.MostTiles)
        {
            throw new RefusedException(
                TerrainError.TileCount, Texts.Get("terrain.tooManyTiles", ("most", ToolRules.MostTiles)));
        }

        var terrain = Copies.Of(ground.Terrain);
        terrain.TerrainTypes.Add(tile);
        terrain.IsCustomTileset |= !terrain.IsDefaultTileset();
        Listed(terrain);
        SetGround(ground with { Terrain = terrain });
        return terrain.TerrainTypes.Count - 1;
    }

    /// <summary>Gives a terrain the version of its file that its list of tiles needs.</summary>
    public static void Listed(MapEnvironment terrain)
    {
        if (terrain.TerrainTypes.Count > MostOldTiles)
        {
            terrain.FormatVersion = MapEnvironmentFormatVersion.v12;
        }
    }

    /// <summary>A thing, to look at: change a copy, and put that in its place.</summary>
    /// <exception cref="RefusedException"><see cref="TerrainError.NoThing"/>.</exception>
    public WidgetData Thing(int number) => _state.Need(number);

    /// <summary>Puts a new thing on the map and gives its number.</summary>
    public int Add(WidgetData thing)
    {
        var number = _state.Things.Next();
        Set(number, thing);
        return number;
    }

    /// <summary>Puts a new region on the map and gives its number.</summary>
    public int Add(Region region)
    {
        var number = _state.Regions.Next();
        Set(number, region);
        return number;
    }

    /// <summary>Puts a new camera on the map and gives its number.</summary>
    public int Add(Camera camera)
    {
        var number = _state.Cameras.Next();
        Set(number, camera);
        return number;
    }

    /// <summary>Puts a changed copy of a thing in its place, or takes the thing away.</summary>
    public void Set(int number, WidgetData? thing)
    {
        _state.NeedFile(ThingEdits.FileOf(thing ?? _state.Things.Find(number)));
        Set(_state.Things, _step.Things, number, thing);
    }

    /// <summary>Puts a changed copy of a region in its place, or takes the region away.</summary>
    public void Set(int number, Region? region)
    {
        _state.NeedFile(MapRegions.FileName);
        Set(_state.Regions, _step.Regions, number, region);
    }

    /// <summary>Puts a changed copy of a camera in its place, or takes the camera away.</summary>
    public void Set(int number, Camera? camera)
    {
        _state.NeedFile(MapCameras.FileName);
        Set(_state.Cameras, _step.Cameras, number, camera);
    }

    /// <summary>Changes the map's info, of which <paramref name="change"/> is given a copy.</summary>
    public void SetInfo(Action<MapInfo> change)
    {
        var info = Copies.Of(_state.NeedInfo());
        change(info);
        SetInfo(info);
    }

    /// <summary>
    /// Puts another info in the place of the map's. The files whose layout goes by it are written again with it (<see cref="PlacedLayout"/>).
    /// </summary>
    /// <exception cref="RefusedException"><see cref="TerrainError.TerrainFile"/>: one of those cannot be written.</exception>
    public void SetInfo(MapInfo info)
    {
        var before = _state.NeedInfo();
        foreach (var name in PlacedLayout.Of(before).Differing(PlacedLayout.Of(info)))
        {
            _state.NeedRaised(name);
        }

        _step.Info = new Swap<MapInfo>(_step.Info?.Before ?? before, info);
        _state.Info = info;
        _state.HeightsChanged();
    }

    /// <summary>Gives the map other doodads that belong to its cliffs. Another ground comes before that.</summary>
    /// <param name="doodads">All of them.</param>
    /// <param name="come">Those that come from another map, and whether the pathing is to have them, which the cells there do not say yet.</param>
    public void SetSpecialDoodads(
        IReadOnlyList<SpecialDoodadData> doodads, IEnumerable<(SpecialDoodadData Doodad, bool IsInPathing)>? come = null)
    {
        foreach (var (doodad, isInPathing) in come ?? [])
        {
            _comeInPathing[doodad] = isInPathing;
        }

        _state.NeedFile(MapDoodads.FileName);
        _step.SpecialDoodads = new(_step.SpecialDoodads?.Before ?? _state.SpecialDoodads, doodads);
        _state.SpecialDoodads = doodads;
    }

    /// <summary>Notes that a position was taken out of a random group.</summary>
    public void PositionGone(RemovePositionArgs position)
    {
        var before = _state.PositionsGone;
        _step.PositionsGone = new(before, _state.PositionsGone = before.Add(position));
    }

    /// <summary>Gives the map another picture and other marks for its minimap.</summary>
    public void SetMinimap(MinimapFiles minimap)
    {
        _step.Minimap = new Swap<MinimapFiles?>(_state.Minimap, minimap);
        _state.Minimap = minimap;
    }

    private static void Set<T>(Numbered<T> all, Dictionary<int, Swap<T?>> step, int number, T? value)
        where T : class
    {
        step[number] = new Swap<T?>(step.TryGetValue(number, out var swap) ? swap.Before : all.Find(number), value);
        all.Set(number, value);
    }

    private void Finish()
    {
        DropSameCorners();
        DropSame(_state.Things, _step.Things);
        DropSame(_state.Regions, _step.Regions);
        DropSame(_state.Cameras, _step.Cameras);
        if (_step.ChangesCliffs)
        {
            _state.CliffsChanged();
        }

        // On a ground of another size or in another place the tool that made it has seen to the things.
        if (_step.Corners.Count > 0 && SamePlace)
        {
            Rise();
        }

        ClearBlight();
        GrowBlight();
        Bound();
        Repath();
        Start();
        Prioritize();
        Expand();
    }

    private void DropSameCorners()
    {
        foreach (var (index, swap) in _step.Corners.Where(each => TerrainStep.Same(each.Value.Before, each.Value.After)).ToList())
        {
            _step.Corners.Remove(index);
            _state.Ground!.Terrain.TerrainTiles[index] = swap.Before;
        }
    }

    // What was put back as it was did not change.
    private static void DropSame<T>(Numbered<T> all, Dictionary<int, Swap<T?>> step)
        where T : class
    {
        foreach (var (number, swap) in step.Where(each => Copies.Same(each.Value.Before, each.Value.After)).ToList())
        {
            step.Remove(number);
            all.Set(number, swap.Before);
        }
    }

    // Moves the things over the corners changed as far as the ground under them moved. A doodad whose height is fixed stays, and
    // so does what the edit put there itself.
    private void Rise()
    {
        var ground = _state.Ground!;
        var near = new HashSet<(int Column, int Row)>();
        foreach (var index in _step.Corners.Keys)
        {
            Around(near, index % ground.Columns, index / ground.Columns, BendReach);
        }

        var now = _state.Grid!;
        foreach (var (number, thing) in _state.Things.All.ToList())
        {
            var (x, y) = (thing.Position.X, thing.Position.Y);
            if (_step.Things.ContainsKey(number) || thing.IsFixed() || !near.Contains(ground.TileAt(x, y)))
            {
                continue;
            }

            Rise(number, thing, now.GroundAt(x, y) - _before!.GroundAt(x, y));
        }
    }

    /// <summary>Moves a thing up as far as the ground under it rose, or down when that is below 0.</summary>
    public void Rise(int number, WidgetData thing, float by)
    {
        if (!thing.IsFixed() && MathF.Abs(by) > Risen)
        {
            var risen = Copies.Of(thing);
            risen.Position = risen.Position with { Z = risen.Position.Z + by };
            Set(number, risen);
        }
    }

    // Whether the corners are where they were, so that each has the number that it had.
    private bool SamePlace => _state.Grid is var now && (_before?.Columns, _before?.Rows, _before?.Left, _before?.Bottom)
        == (now?.Columns, now?.Rows, now?.Left, now?.Bottom);

    // The corners that differ from those there were.
    private IEnumerable<int> Differing(Func<TerrainTile, TerrainTile, bool> differ)
    {
        if (KeepsPathing || !SamePlace || _state.Ground is not { Terrain.TerrainTiles: var after })
        {
            return [];
        }

        var before = _step.Ground?.Before.Terrain.TerrainTiles ?? after;
        var changed = _step.Ground == null ? _step.Corners.Keys : Enumerable.Range(0, after.Count);
        return changed.Where(index => differ(_step.Corners.TryGetValue(index, out var swap) ? swap.Before : before[index], after[index]));
    }

    // The corners the pathing goes by that are other ones than before, but for their blight: that is a mark of its own on it.
    private IEnumerable<int> Walked()
    {
        if (_state.Ground is not { Terrain: var after })
        {
            return [];
        }

        var before = _step.Ground?.Before.Terrain ?? after;
        var (grounds, wereGrounds) = (_state.Grounds(after), _state.Grounds(before));

        // Another tileset can have other water: Outland's is an abyss.
        var flows = _step.Ground != null && _state.WaterOf(before) != _state.WaterOf(after);
        return Differing((was, now) => (flows && (was.IsWater || now.IsWater)) || WalkOf(was, wereGrounds) != WalkOf(now, grounds));

        static (float, int, bool, bool, float, bool, byte?) WalkOf(TerrainTile corner, IReadOnlyList<byte> grounds) => (
            corner.Height, corner.CliffLevel, corner.IsRamp, corner.IsWater, corner.WaterHeight, corner.IsBoundary,
            corner.Texture < grounds.Count ? grounds[corner.Texture] : null);
    }

    // The tiles whose pathing goes by those.
    private HashSet<(int Column, int Row)> WalkedTiles()
    {
        var (tiles, bends) = (new HashSet<(int Column, int Row)>(), new HashSet<(int Column, int Row)>());
        var cliffs = _step.ChangesCliffs;
        var columns = _state.Ground?.Columns ?? 1;
        foreach (var index in Walked())
        {
            Around(tiles, index % columns, index / columns, cliffs ? CliffReach : 1);
            Around(bends, index % columns, index / columns, cliffs ? BendReach : 0);
        }

        tiles.UnionWith(bends.Where(Moved));
        return tiles;
    }

    // Takes the blight off the ground changed where it cannot lie any more, as beside a cliff or in water.
    private void ClearBlight()
    {
        if (_state.Ground is not { Terrain.TerrainTiles: var corners } ground || !corners.Exists(corner => corner.IsBlighted))
        {
            return;
        }

        var blighted = WalkedTiles().SelectMany(CornersOf).Distinct()
            .Where(corner => corner.Column >= 0 && corner.Row >= 0 && corner.Column < ground.Columns && corner.Row < ground.Rows
                && corners[(corner.Row * ground.Columns) + corner.Column].IsBlighted)
            .ToList();
        if (blighted.Count == 0)
        {
            return;
        }

        var pathing = _state.PathingWith([]);
        foreach (var (column, row) in blighted.Where(corner => !pathing.TakesBlight(corner.Column, corner.Row)))
        {
            Corner((row * ground.Columns) + column).IsBlighted = false;
        }
    }

    // Lays blight around the undead buildings that are new, came to another place or are of another type now. As in World Editor what
    // they leave behind stays (tried in 3.0.1, 2026-12-30: placed, pasted, moved and deleted ones). When the map gets another size
    // nothing was put anywhere.
    private void GrowBlight()
    {
        if (_state.Ground is not { } ground || !SamePlace || !_state.Writes(MapEnvironment.FileName) || !_state.Writes(MapPathingMap.FileName))
        {
            return;
        }

        var types = _state.Placing;
        var corners = _step.Things.Values
            .Where(swap => swap.After is { } now
                && (swap.Before is not { } was || was.TypeId != now.TypeId || types.PlaceOf(was) != types.PlaceOf(now)))
            .Select(swap => (At: types.PlaceOf(swap.After!), Reach: types.BlightAround(swap.After!)))
            .Where(building => building.Reach > 0)
            .SelectMany(building => ground.CornersAround(building.At, building.Reach)).ToHashSet();
        if (corners.Count > 0)
        {
            Blight().Lay(corners, Corner);
        }
    }

    // Works the pathing out again round the corners changed, and under the doodads and bridges changed, where they were and where
    // they are. Where only the blight changed the cells get or lose its mark alone. The other cells stay as they are, whoever made
    // them so (mdlsvensson, 2026-11-07), and so do all of them while a file that they come from cannot be read.
    private void Repath()
    {
        if (_state.Ground is not { Cells: { } cells } ground || _state.PathingLacks.Count > 0)
        {
            return;
        }

        var tiles = _tiles;
        Remade = WalkedTiles();
        tiles.UnionWith(Remade);
        var stamps = new PlacedStamps(_state.LooksIn(GraphicsMode.Sd));
        foreach (var swap in _step.Things.Values)
        {
            var (was, now) = (stamps.Of(swap.Before), stamps.Of(swap.After));
            _stamps.AddRange(was == now ? [] : new[] { was, now }.OfType<PathingStamp>());
        }

        var come = _comeInPathing.Where(each => each.Value).Select(each => each.Key).ToList();
        _stamps.AddRange(come.SelectMany(doodad => stamps.Of(doodad, ground.Terrain)));
        foreach (var stamp in _stamps)
        {
            var (column, row) = ground.TileAt(stamp.X, stamp.Y);
            Around(tiles, column, row, stamps.ReachOf(stamp));
        }

        tiles.RemoveWhere(tile => tile.Column < 0 || tile.Row < 0 || tile.Column >= ground.Columns - 1 || tile.Row >= ground.Rows - 1);
        var blighted = Differing((was, now) => was.IsBlighted != now.IsBlighted).ToList();
        if (tiles.Count == 0 && blighted.Count == 0)
        {
            return;
        }

        var inCliffs = stamps.InPathing(_state).Where(doodad => !_comeInPathing.ContainsKey(doodad)).Concat(come)
            .SelectMany(doodad => stamps.Of(doodad, ground.Terrain));
        var pathing = _state.PathingWith([.. stamps.On(_state.Things.All.Values.OfType<DoodadData>()), .. inCliffs]);
        var before = tiles.SelectMany(tile => CellsOf(ground, tile)).Concat(blighted.SelectMany(pathing.CellsBy)).Distinct()
            .Select(index => (Index: index, Cell: cells[index])).ToList();
        pathing.Rebuild(cells, tiles);
        blighted.ForEach(corner => pathing.Mark(cells, corner));
        foreach (var (index, cell) in before)
        {
            if (cells[index] != cell)
            {
                _step.Cells[index] = new Swap<byte>(cell, cells[index]);
            }
        }

        // Only now is it known that the pathing changes. What is refused is taken back, these cells too.
        if (_step.Cells.Count > 0)
        {
            _state.NeedFile(MapPathingMap.FileName);
        }
    }

    // Whether the ground of a tile is higher or lower than before at one of its corners.
    private bool Moved((int Column, int Row) tile)
    {
        var (before, now) = (_before!, _state.Grid!);
        return tile.Column >= 0 && tile.Row >= 0 && tile.Column < now.Columns - 1 && tile.Row < now.Rows - 1
            && CornersOf(tile).Any(corner => before.Ground(corner.Column, corner.Row) != now.Ground(corner.Column, corner.Row));
    }

    // World Editor marks each thing outside the playable area, and the game makes such a destructable like a doodad (all 1,739,000 doodads
    // and destructables and 81,000 units, items and start locations of the install's maps, 3.0.1). So what is new or came there or from
    // there gets or loses the mark, also when the area is another one now, and what the script made until now: that had another mark. The
    // marks of what stays inside or outside are left as the map has them.
    private void Bound()
    {
        var (area, before) = (PlayedOn(_state.Ground, _state.Info), PlayedOn(_step.Ground?.Before ?? _state.Ground, _step.Info?.Before ?? _state.Info));
        var changed = area == before ? _step.Things.Keys.ToList() : [.. _state.Things.All.Keys];
        foreach (var number in changed)
        {
            if (_state.Things.Find(number) is not { } thing || IsScripts(thing))
            {
                continue;
            }

            var was = _step.Things.TryGetValue(number, out var swap) ? swap.Before : thing;
            var outside = Outside(area, thing);
            if ((was == null || IsScripts(was) || Outside(before, was) != outside) && thing.IsMarkedOutside() != outside)
            {
                var marked = Copies.Of(thing);
                marked.MarkOutside(outside);
                Set(number, marked);
            }
        }

        static PlayableArea? PlayedOn(Ground? ground, MapInfo? info) => ground == null || info == null ? null : PlayableArea.Of(ground.Terrain, info);

        static bool IsScripts(WidgetData thing) => thing is DoodadData doodad && ScriptMade.Is(doodad);

        static bool Outside(PlayableArea? area, WidgetData thing) => area?.Has(thing.Position.X, thing.Position.Y) == false;
    }

    // The map's info holds each player's start location too, which the game's script takes.
    private void Start()
    {
        foreach (var start in _step.Things.Values.Select(swap => swap.After).OfType<UnitData>().Where(unit => unit.IsStart()))
        {
            var at = new Vector2(start.Position.X, start.Position.Y);
            if (_state.Info?.Players.FindIndex(player => player.Id == start.OwnerId) is >= 0 and var player
                && _state.Info.Players[player].StartPosition != at)
            {
                SetInfo(info =>
                {
                    info.Players[player] = Copies.Of(info.Players[player]);
                    info.Players[player].StartPosition = at;
                });
            }
        }
    }

    // Whom each user starts near goes by where all of them start. World Editor works it out at each save; here a map keeps what it has until
    // one of them starts somewhere else, comes or goes.
    private void Prioritize()
    {
        if (_step.Info is { Before: var before, After: var after } && !StartPriorities.AreOwn(after)
            && !StartPriorities.Starts(before).SequenceEqual(StartPriorities.Starts(after)))
        {
            SetInfo(StartPriorities.WorkOut);
        }
    }

    // World Editor marks a map as one that needs the expansion when it has such a thing or such objects, and lays out its units' file so
    // (all of the install's maps, 3.0.1). The objects can have been there before, so no edit is refused for them.
    private void Expand()
    {
        if (_state.Info is { } info && !info.MapFlags.HasFlag(MapFlags.RequiresExpansion)
            && (_step.Things.Values.Any(swap => swap.After is UnitData unit && unit.NeedsExpansion())
                || (_state.ObjectsNeedExpansion && _state.Writes(MapInfo.FileName) && _state.Writes(MapUnits.FileName))))
        {
            SetInfo(changed => changed.MapFlags |= MapFlags.RequiresExpansion);
        }
    }

    // Adds the tiles round a corner, by how many each way.
    private static void Around(HashSet<(int Column, int Row)> tiles, int column, int row, int reach)
    {
        for (var up = -reach; up < reach; up++)
        {
            for (var right = -reach; right < reach; right++)
            {
                tiles.Add((column + right, row + up));
            }
        }
    }

    private static IEnumerable<(int Column, int Row)> CornersOf((int Column, int Row) tile) =>
        Enumerable.Range(0, 4).Select(corner => (tile.Column + (corner % 2), tile.Row + (corner / 2)));

    private static IEnumerable<int> CellsOf(Ground ground, (int Column, int Row) tile) =>
        from up in Enumerable.Range(tile.Row * Pathing.CellsAcross, Pathing.CellsAcross)
        from right in Enumerable.Range(tile.Column * Pathing.CellsAcross, Pathing.CellsAcross)
        select (up * ground.CellsAcross) + right;
}
