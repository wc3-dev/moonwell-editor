using System.Collections.Immutable;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.MapScript;
using MoonwellEditor.Objects;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Environment;
using War3Net.Build.Info;
using War3Net.Build.Widget;

namespace MoonwellEditor.Terrain;

/// <summary>
/// The open map's terrain as it is now, and what the game makes of it, which is worked out when it is asked for and kept until
/// the terrain changes. Only a <see cref="TerrainEdit"/> changes it.
/// </summary>
internal sealed class TerrainState
{
    /// <summary>The kinds of objects that a map of Reign of Chaos has none of its own of.</summary>
    public static readonly IReadOnlyList<ObjectKind> ExpansionKinds = [ObjectKind.Ability, ObjectKind.Buff, ObjectKind.Upgrade];

    private readonly TerrainFiles _files;
    private readonly IGameFiles _game;
    private readonly ObjectsPart _objects;
    private readonly Func<int> _looksVersion;
    private readonly Func<int> _importsVersion;
    private readonly Func<string, string?> _readOnly;
    private readonly Func<IReadOnlyList<string>> _sounds;
    private readonly Lazy<IReadOnlySet<int>> _named;

    // The creation numbers that the map's files had when they were read, and whether each is a doodad's.
    private readonly Lazy<HashSet<(bool Doodad, int Number)>> _first;
    private readonly Dictionary<GraphicsMode, CliffModels> _cliffModels = [];
    private readonly Dictionary<GraphicsMode, (IReadOnlyList<CliffPiece> Pieces, CliffTiles Tiles)> _cliffs = [];
    private readonly Dictionary<GraphicsMode, TerrainTextures> _textures = [];
    private readonly Dictionary<GraphicsMode, TypeLooks> _looks = [];

    // The highest creation numbers that things have had since the map was opened.
    private int _lastDoodad = -1;
    private int _lastUnit = -1;
    private int _looksOf;
    private int _texturesOf;
    private TerrainGrid? _grid;
    private MapWater? _water;

    /// <summary>The terrain of a map's files.</summary>
    /// <param name="files">The files.</param>
    /// <param name="game">The game's files.</param>
    /// <param name="objects">The map's objects.</param>
    /// <param name="looksVersion">
    /// A number that is another one once the objects, the strings that they are named by or the files that they name have changed.
    /// </param>
    /// <param name="importsVersion">A number that is another one once the map's own files for the game have changed.</param>
    /// <param name="readOnly">Says why a file cannot be written, by its name; null when it can.</param>
    /// <param name="sounds">Gives the names of the sounds that a region can play.</param>
    /// <param name="named">Gives the numbers of the placed things that the map's triggers and script name, be they there or not.</param>
    public TerrainState(
        TerrainFiles files,
        IGameFiles game,
        ObjectsPart objects,
        Func<int> looksVersion,
        Func<int> importsVersion,
        Func<string, string?> readOnly,
        Func<IReadOnlyList<string>> sounds,
        Func<IReadOnlySet<int>> named)
    {
        _files = files;
        _game = game;
        _objects = objects;
        _looksVersion = looksVersion;
        _importsVersion = importsVersion;
        _readOnly = readOnly;
        _sounds = sounds;
        _named = new Lazy<IReadOnlySet<int>>(named);
        _first = new Lazy<HashSet<(bool, int)>>(() =>
        [
            .. (files.Doodads?.Doodads ?? []).Select(doodad => (true, doodad.CreationNumber)),
            .. (files.Units?.Units ?? []).Select(unit => (false, unit.CreationNumber)),
        ]);
        Types = new GameTypes(game);
        Info = files.Info;
        Things = new Numbered<WidgetData>((files.Doodads?.Doodads ?? []).Concat<WidgetData>(files.Units?.Units ?? []));
        foreach (var thing in Things.All.Values)
        {
            ref var last = ref thing is DoodadData ? ref _lastDoodad : ref _lastUnit;
            last = Math.Max(last, thing.CreationNumber);
        }

        Regions = new Numbered<Region>(files.Regions?.Regions ?? []);
        Cameras = new Numbered<Camera>(files.Cameras?.Cameras ?? []);
        SpecialDoodads = files.Doodads?.SpecialDoodads ?? [];
        if (files.Terrain is { } terrain)
        {
            Ground = new Ground(terrain, files.Pathing is { } pathing ? [.. pathing.Cells.Select(cell => (byte)cell)] : null, files.Shadows);
        }

        Minimap = files.Bytes.GetValueOrDefault(TerrainFiles.MinimapName) is { } picture
            && files.Bytes.GetValueOrDefault(MapPreviewIcons.FileName) is { } marks
                ? new MinimapFiles(picture, marks)
                : null;
        Mended = Properties.Mend(this, () => readOnly(MapDoodads.FileName) == null);
        MinimapKept = KeptMarks.Of(this, files);
    }

    /// <summary>
    /// Whether some doodads are other ones than in the map's file since they were read (<see cref="Properties.Mend"/>). The next
    /// save of the map writes them.
    /// </summary>
    public bool Mended { get; }

    /// <summary>The tiles, cliff types and weathers the game has.</summary>
    public GameTypes Types { get; }

    /// <summary>The ground; null for a map without a terrain file.</summary>
    public Ground? Ground { get; private set; }

    /// <summary>The map's info; null without the file.</summary>
    public MapInfo? Info { get; set; }

    /// <summary>The minimap's files; null without both.</summary>
    public MinimapFiles? Minimap { get; set; }

    /// <summary>The placed things, those of the doodad file first.</summary>
    public Numbered<WidgetData> Things { get; }

    /// <summary>
    /// The doodads that belong to the cliffs, such as an entrance to a cave. The file has them in a list of its own, each on a corner by
    /// its column and row. The view does not show them, and only another size of the map changes them.
    /// </summary>
    public IReadOnlyList<SpecialDoodadData> SpecialDoodads { get; set; }

    /// <summary>
    /// The positions that were taken out of random groups since the map was opened, one after the other. What was copied before names one
    /// by the place that it had then.
    /// </summary>
    public ImmutableList<RemovePositionArgs> PositionsGone { get; set; } = [];

    /// <summary>The minimap's marks that stay as they are, for a map whose file has not all its units; null for any other.</summary>
    public KeptMarks? MinimapKept { get; }

    /// <summary>The regions.</summary>
    public Numbered<Region> Regions { get; }

    /// <summary>The cameras.</summary>
    public Numbered<Camera> Cameras { get; }

    /// <summary>The map's files as they were read, in the layout that its info asks for now.</summary>
    public TerrainFiles Files => _files.For(Info);

    /// <summary>Whether the doodads' file has room for a pitch and a roll.</summary>
    public bool Tilts => _files.Tilts;

    /// <summary>Whether the cameras' file has room for a local pitch, yaw and roll.</summary>
    public bool LocalAngles => Files.LocalAngles;

    /// <summary>The ground's heights; null without a ground.</summary>
    public TerrainGrid? Grid => Ground == null ? null : _grid ??= TerrainGrid.From(Ground.Terrain, MapWater.Height, Info);

    /// <summary>Where the water is.</summary>
    public MapWater MapWater => _water ??= WaterOf(NeedGround().Terrain);

    /// <summary>Where the water is on a terrain, by its tileset.</summary>
    public MapWater WaterOf(MapEnvironment terrain) => Water.On(terrain, _game);

    /// <summary>
    /// The files that the pathing is worked out from and that cannot be read: what stands on the map, what those things block, and how
    /// much of the map is played on. While there is one, the pathing stays as it is.
    /// </summary>
    public IReadOnlyList<string> PathingLacks =>
    [
        .. new[] { MapDoodads.FileName, MapInfo.FileName }.Where(name => !IsRead(name)),
        .. _objects.Unreadable(ObjectKind.Doodad), .. _objects.Unreadable(ObjectKind.Destructable),
    ];

    /// <summary>
    /// Whether the map has abilities, buffs or upgrades of its own or changes the game's, for which World Editor marks it as one that needs
    /// the expansion. Units, items, destructables and doodads are no matter: 61 of the game's own maps have some without the mark, and 3.0.1
    /// left it out of 8 more that it saved with some. All 108 of the game's maps with the others have it, and so have all 5 that it saved
    /// with them (2027-01-02).
    /// </summary>
    public bool ObjectsNeedExpansion => ExpansionKinds.Any(_objects.HasOwn);

    /// <summary>The ground, for what cannot be done without one. What changes it asks for its file too.</summary>
    /// <exception cref="RefusedException">
    /// <see cref="TerrainError.TerrainFile"/>: it cannot be read; <see cref="TerrainError.NoTerrain"/>: there is none.
    /// </exception>
    public Ground NeedGround()
    {
        if (Ground == null)
        {
            NeedRead(MapEnvironment.FileName);
        }

        return Ground ?? throw new RefusedException(TerrainError.NoTerrain, Texts.Get("terrain.none"));
    }

    /// <summary>The map's info, for what cannot be done without it.</summary>
    /// <exception cref="RefusedException"><see cref="TerrainError.NoInfo"/>.</exception>
    public MapInfo NeedInfo()
    {
        NeedFile(MapInfo.FileName);
        return Info ?? throw new RefusedException(TerrainError.NoInfo, Texts.Get("terrain.noInfo"));
    }

    /// <summary>Whether a save could write a file, so that what is in it can be changed.</summary>
    public bool Writes(string name) => _readOnly(name) == null;

    /// <summary>
    /// Refuses to change what is in a file that a save could not write, or that could not be read, as the save would lose what it
    /// holds.
    /// </summary>
    /// <exception cref="RefusedException"><see cref="TerrainError.TerrainFile"/>.</exception>
    public void NeedFile(string name)
    {
        if (_readOnly(name) is { } why)
        {
            throw new RefusedException(TerrainError.TerrainFile, why);
        }
    }

    /// <summary>Refuses an info with which a file gets another layout, when a save could not write that.</summary>
    /// <exception cref="RefusedException"><see cref="TerrainError.TerrainFile"/>.</exception>
    public void NeedRaised(string name)
    {
        if (_readOnly(name) is { } why)
        {
            throw new RefusedException(TerrainError.TerrainFile, Texts.Get("terrain.notRaised", ("reason", why)));
        }
    }

    /// <summary>Whether a file could be read, or is not there.</summary>
    public bool IsRead(string name) => !_files.Unreadable.ContainsKey(name);

    /// <summary>Refuses what needs all that a file holds when that could not be read.</summary>
    /// <exception cref="RefusedException"><see cref="TerrainError.TerrainFile"/>.</exception>
    public void NeedRead(string name)
    {
        if (_files.Unreadable.TryGetValue(name, out var why))
        {
            throw new RefusedException(TerrainError.TerrainFile, why);
        }
    }

    /// <summary>The name of a sound for a region to play, which is a variable in the script; empty for none.</summary>
    /// <exception cref="RefusedException"><see cref="TerrainError.NoType"/>: the map has no such sound.</exception>
    public string Sound(string name) => name.Length == 0 || _sounds().Contains(name)
        ? name
        : throw new RefusedException(TerrainError.NoType, Texts.Get("terrain.noSound", ("name", name)));

    /// <summary>The cliff and ramp models of the ground in a graphics mode, and the tiles they cover.</summary>
    public (IReadOnlyList<CliffPiece> Pieces, CliffTiles Tiles) CliffsIn(GraphicsMode mode)
    {
        if (!_cliffs.TryGetValue(mode, out var cliffs))
        {
            cliffs = _cliffs[mode] = Cliffs.Of(NeedGround().Terrain, CliffModelsIn(mode));
        }

        return cliffs;
    }

    /// <summary>The cliff and ramp models that the game has in a graphics mode.</summary>
    public CliffModels CliffModelsIn(GraphicsMode mode) =>
        _cliffModels.TryGetValue(mode, out var models) ? models : _cliffModels[mode] = new CliffModels(_game, mode);

    /// <summary>The ground's textures in a graphics mode.</summary>
    public TerrainTextures TexturesIn(GraphicsMode mode)
    {
        // The map can have a texture of its own in the place of one of the game's.
        if (_texturesOf != _importsVersion())
        {
            _textures.Clear();
            _texturesOf = _importsVersion();
        }

        if (!_textures.TryGetValue(mode, out var textures))
        {
            textures = _textures[mode] = TerrainTextures.Read(NeedGround().Terrain, _game, mode);
        }

        return textures;
    }

    /// <summary>What the types of things look like in a graphics mode, as the map's objects are now.</summary>
    public TypeLooks LooksIn(GraphicsMode mode)
    {
        if (_looksOf != _looksVersion())
        {
            _looks.Clear();
            _looksOf = _looksVersion();
        }

        if (!_looks.TryGetValue(mode, out var looks))
        {
            looks = _looks[mode] = new TypeLooks(_objects, _game, mode, Ground == null ? null : ((char)Ground.Terrain.Tileset).ToString());
        }

        return looks;
    }

    /// <summary>The standard type that a type of units is made from; the type itself for any other.</summary>
    public string BaseOf(string unit) => _objects.BaseOf(ObjectKind.Unit, unit);

    /// <summary>A placed thing.</summary>
    /// <exception cref="RefusedException"><see cref="TerrainError.NoThing"/>.</exception>
    public WidgetData Need(int thing) => Things.Find(thing)
        ?? throw new RefusedException(TerrainError.NoThing, Texts.Get("terrain.noThing", ("number", thing)));

    /// <inheritdoc cref="TerrainFiles.KeepsSkin"/>
    public bool KeepsSkin(WidgetData thing) => Files.KeepsSkin(thing);

    /// <summary>What placing things goes by.</summary>
    public ThingTypes Placing => new(LooksIn(GraphicsMode.Sd));

    /// <summary>The number of a player's start location; null without one.</summary>
    public int? StartOf(int player) => Things.All
        .Where(each => each.Value.IsStart() && ((UnitData)each.Value).OwnerId == player).Select(each => (int?)each.Key).FirstOrDefault();

    /// <summary>
    /// A creation number for a new thing, which is its own in its file. The thing's name in the script is made of it, so it is none that
    /// another had since the map was opened, nor one that the triggers or the script name: they would come to mean the new thing.
    /// </summary>
    /// <param name="doodad">Whether it is a doodad or destructable, else a unit, an item or a start location.</param>
    public int NextCreation(bool doodad)
    {
        ref var last = ref doodad ? ref _lastDoodad : ref _lastUnit;
        return last = NumberAfter(last, number => _named.Value.Contains(number) || _first.Value.Contains((doodad, number)));
    }

    /// <summary>The first number after another one that is not taken. After the highest there is come those from 0 on.</summary>
    public static int NumberAfter(int last, Func<int, bool> isTaken)
    {
        do
        {
            last = last == int.MaxValue ? 0 : last + 1;
        }
        while (isTaken(last));

        return last;
    }

    /// <summary>What works out where units can walk, fly and build on the ground as it is now.</summary>
    /// <param name="stamps">The pathing pictures on it, as many as matter.</param>
    public Pathing PathingWith(IReadOnlyList<PathingStamp> stamps)
    {
        // Which tiles are cliffs to walk against is the same in every graphics mode.
        var cliffs = _cliffs.Count > 0 ? _cliffs.Values.First() : CliffsIn(GraphicsMode.Sd);
        var terrain = NeedGround().Terrain;
        return new Pathing(
            terrain, Info?.CameraBoundsComplements, Grid!, cliffs.Tiles, MapWater, Grounds(terrain), stamps);
    }

    /// <summary>The pathing cell each of a terrain's tiles makes where it is dry, in the order of its list.</summary>
    public IReadOnlyList<byte> Grounds(MapEnvironment terrain) =>
        [.. terrain.TerrainTypes.Select(type => Pathing.GroundOf(column => Types.OfTile(GameTypes.IdOf(type), column)))];

    /// <summary>Puts another ground in the place of the map's.</summary>
    public void SetGround(Ground ground)
    {
        Ground = ground;
        _water = null;
        _textures.Clear();
        _looks.Clear();
        HeightsChanged();
        CliffsChanged();
    }

    /// <summary>Forgets what the types of things look like, for an edit that is being made has changed the objects or their files.</summary>
    public void TypesChanged() => _looks.Clear();

    /// <summary>Forgets the heights, for corners were changed.</summary>
    public void HeightsChanged() => _grid = null;

    /// <summary>Forgets the cliffs, for corners were changed that make them.</summary>
    public void CliffsChanged() => _cliffs.Clear();

    /// <summary>Puts back what a step of an edit changed, as it was before the step or after it.</summary>
    public void Put(TerrainStep step, bool after)
    {
        if (step.Ground is { } ground && after)
        {
            SetGround(ground.After);
        }

        foreach (var (index, corner) in step.Corners)
        {
            Ground!.Terrain.TerrainTiles[index] = TerrainStep.Pick(corner, after);
        }

        foreach (var (index, cell) in step.Cells)
        {
            Ground!.Cells![index] = TerrainStep.Pick(cell, after);
        }

        if (step.Ground is { } whole && !after)
        {
            SetGround(whole.Before);
        }

        Put(Things, step.Things);
        Put(Regions, step.Regions);
        Put(Cameras, step.Cameras);
        SpecialDoodads = step.SpecialDoodads is { } special ? TerrainStep.Pick(special, after) : SpecialDoodads;
        Info = step.Info is { } info ? TerrainStep.Pick(info, after) : Info;
        Minimap = step.Minimap is { } minimap ? TerrainStep.Pick(minimap, after) : Minimap;
        PositionsGone = step.PositionsGone is { } gone ? TerrainStep.Pick(gone, after) : PositionsGone;
        if (step.Corners.Count > 0 || step.Info != null)
        {
            HeightsChanged();
        }

        if (step.ChangesCliffs)
        {
            CliffsChanged();
        }

        void Put<T>(Numbered<T> all, Dictionary<int, Swap<T?>> changed)
            where T : class
        {
            foreach (var (number, each) in changed)
            {
                all.Set(number, TerrainStep.Pick(each, after));
            }
        }
    }
}
