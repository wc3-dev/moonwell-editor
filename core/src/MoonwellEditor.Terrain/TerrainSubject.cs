using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Imports;
using MoonwellEditor.Objects;
using MoonwellEditor.Session;
using MoonwellEditor.TerrainRules;

namespace MoonwellEditor.Terrain;

/// <summary>The open map's terrain and the things placed on it: how the map view draws them, and what the user does to them.</summary>
/// <param name="map">The open map.</param>
/// <param name="parts">Makes the parts of a map whose terrain comes to the open one, in the order a save writes them.</param>
/// <param name="game">The game's files, without those of any map.</param>
public sealed class TerrainSubject(MapSubject map, Func<OpenMap, IReadOnlyList<IMapPart>> parts, IGameFiles game) : Subject("terrain")
{
    // A page that asks for another scene before it has the files of the one before still gets those.
    private const int DrawingsKept = 3;

    private readonly CompositeMapMaker _maker = new(parts, game);
    private readonly Lock _lock = new();
    private readonly Dictionary<int, Drawing> _drawings = [];
    private int _last;
    private volatile object? _mode;

    // What was copied stays when another map is opened, to be put down there.
    private TerrainClip? _clip;

    /// <inheritdoc/>
    public override IReadOnlyList<Command> Commands =>
    [
        Command.Of<ViewArgs, Scene>("scene", args =>
        {
            _mode = args.Mode;
            return Kept(Terrain.Drawn(args.Mode));
        }),
        Command.Of<ViewArgs, ThingTable>("things", args => ThingTable.Of(Terrain.Things(args.Mode))),
        Command.Of<ChangesArgs, TerrainChanges>("changes", args => ChangesSince(args.Since, args.Mode)),
        Command.Of<HourArgs, SceneLights>("lights", args => Terrain.Lights(args.Mode, args.Hour)),
        Command.Of<ViewArgs, Palette>("palette", args => Terrain.Palette(args.Mode)),
        Command.Of<StrokeArgs, IReadOnlyList<int>>("stroke", args => Terrain.Strokes.Go(args)),
        Command.Of("players", () => Terrain.Players()),
        Command.Of<PlaceTypeArgs, PlaceType>("placeType", args => Terrain.PlaceType(args)),
        Command.Of<PlaceArgs, IReadOnlyList<int>>("place", args => 
            Terrain.Do(edit => ThingEdits.Place(edit, args), args.Trail is { } trail ? (typeof(ThingEdits), trail) : null)),
        Command.Do<MoveArgs>("move", args => Terrain.Do(edit => ThingEdits.Move(edit, args))),
        Command.Of<DuplicateArgs, IReadOnlyList<int>>("duplicate", args => Terrain.Do(edit => ThingEdits.Duplicate(edit, args))),
        Command.Do<TurnArgs>("turn", args => Terrain.Do(edit => ThingEdits.Turn(edit, args))),
        Command.Do<ArrangeArgs>("arrange", args => Terrain.Do(edit => ThingEdits.Arrange(edit, args))),
        Command.Do<ResizeArgs>("resize", args => Terrain.Do(edit => ThingEdits.Resize(edit, args))),
        Command.Do<LiftArgs>("lift", args => Terrain.Do(edit => ThingEdits.Lift(edit, args))),
        Command.Do<SettleArgs>("settle", args => Terrain.Do(edit => ThingEdits.Settle(edit, args))),
        Command.Do<ThingsArgs>("remove", args => Terrain.Do(edit => ThingEdits.Remove(edit, args))),
        Command.Of<ReplaceThingsArgs, int>("replaceThings", args => Terrain.Do(edit => ThingEdits.Replace(edit, args))),
        Command.Of<ThingsArgs, SharedProperties>("properties", args => Terrain.Shared(args.Numbers)),
        Command.Do<SetPropertiesArgs>("setProperties", args => Terrain.Do(edit => Properties.Set(edit, args))),
        Command.Of<SetRegionArgs, int>("setRegion", args => Terrain.Do(edit => MarkEdits.Set(edit, args))),
        Command.Do<SetRegionsArgs>("setRegions", args => Terrain.Do(edit => MarkEdits.Set(edit, args))),
        Command.Of<SetCameraArgs, int>("setCamera", args => Terrain.Do(edit => MarkEdits.Set(edit, args))),
        Command.Do<MarksArgs>("removeMarks", args => Terrain.Do(edit => MarkEdits.Remove(edit, args))),
        Command.Of("weathers", () => Terrain.State.Types.Weathers()),
        Command.Of("sounds", () => Terrain.Sounds()),
        Command.Do<CopyThingsArgs>("copy", args => _clip = TerrainClip.Of(Terrain.State, args)),
        Command.OfNullable<ViewArgs, ClipView>("clip", args => _clip is { } clip ? Terrain.Clip(clip, args.Mode) : null),
        Command.Do<ArrangeClipArgs>("arrangeClip", args => _clip = Copied.Arranged(args.How)),
        Command.Of<PasteArgs, IReadOnlyList<int>>("paste", args => Terrain.Paste(Copied, args)),
        Command.Of<ViewArgs, TilesetView>("tileset", args => Terrain.TilesetOf(args.Mode)),
        Command.Of<TilesetArgs, TilesetPlan>("convertedTileset", args => WholeGround.Converted(Terrain.State, args.Tileset)),
        Command.Do<TilesetPlan>("setTileset", args => Terrain.Do(edit => WholeGround.SetTileset(edit, args))),
        Command.Of<ReplaceTilesArgs, int>("replaceTiles", args => Terrain.Do(edit => WholeGround.Replace(edit, args))),
        Command.Of<MoveCliffsArgs, int>("moveCliffs", args => Terrain.Do(edit => WholeGround.MoveCliffs(edit, args))),
        Command.Of<ResetHeightsArgs, int>("resetHeights", args => Terrain.Do(edit => WholeGround.ResetHeights(edit, args))),
        Command.Of<AreaArgs, int>("resetVariations", args => Terrain.Do(edit => WholeGround.ResetVariations(edit, args))),
        Command.Do<SetBoundsArgs>("setBounds", args => Terrain.Do(edit => MapSize.Set(edit, args))),
        Command.Of("piece", () => _maker.Look(map.Need())),
        Command.Of<CompositeOpenMapArgs, IReadOnlyList<string>>("composite", args => _maker.AddTo(map.Need(), _maker.Lay(map.Need(), args))),
        Command.Of("tables", () => MapTables.Of(Terrain.State.Info)),
        Command.Do<MapTables>("setTables", args => Terrain.Do(edit => MapTables.Set(edit, args))),
        Command.Do<RemovePositionArgs>("removePosition", args => Terrain.Do(edit => MapTables.RemovePosition(edit, args))),
        Command.Do<SetMinimapArgs>("setMinimap", args => Terrain.Do(edit => Minimap.Set(edit, args))),
        Command.Of("minimapIsOld", () => Terrain.MinimapIsOld()),
        Command.Do<SetMinimapArgs>("keepMinimap", args => Terrain.KeepMinimap(args)),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<FileAddress> Files =>
    [
        FileAddress.Of<DrawingArgs>("ground", args => Task.FromResult(Find(args.Number) is { } drawing ? Bytes(drawing.Ground) : null)),
        FileAddress.Of<DrawingArgs>("things", async args =>
            Find(args.Number) is { } drawing ? new PageFile("application/json", await drawing.Things) : null),
        FileAddress.Of<NoArgs>("pathing", _ => Task.Run(() => map.Current is null ? null : Bytes(Terrain.Pathing()))),
    ];

    /// <summary>The graphics mode the page asked for last; null before the first.</summary>
    public GraphicsMode? Mode => (GraphicsMode?)_mode;

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Errors =>
        [typeof(TerrainError), typeof(MapError), typeof(GameDataError), typeof(ObjectsError), typeof(ImportsError)];

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Rules => [typeof(GroundRules), typeof(PathingRules), typeof(ThingRules), typeof(ToolRules)];

    private TerrainPart Terrain => map.Need().Part<TerrainPart>();

    private TerrainClip Copied =>
        _clip ?? throw new RefusedException(TerrainError.NothingCopied, Texts.Get("terrain.nothingCopied"));

    private TerrainChanges ChangesSince(int number, GraphicsMode mode)
    {
        var (changes, drawing) = Terrain.Since(number, mode);
        return drawing == null ? changes : changes with { Scene = Kept(drawing) };
    }

    // A scene with the number its files are kept by.
    private Scene Kept(Drawing drawing)
    {
        lock (_lock)
        {
            _drawings[++_last] = drawing;
            _drawings.Remove(_last - DrawingsKept);
            return drawing.Scene with { Ground = _last };
        }
    }

    private Drawing? Find(int number)
    {
        lock (_lock)
        {
            return _drawings.GetValueOrDefault(number);
        }
    }

    private static PageFile Bytes(byte[] bytes) => new("application/octet-stream", bytes);
}

/// <summary>How the map is to be shown.</summary>
/// <param name="Mode">The graphics mode chosen.</param>
public sealed record ViewArgs(GraphicsMode Mode);

/// <summary>When the map is to be shown.</summary>
/// <param name="Mode">The graphics mode chosen.</param>
/// <param name="Hour">The hour of the game's day, 0 to 24.</param>
public sealed record HourArgs(GraphicsMode Mode, float Hour);

/// <summary>What the page has drawn.</summary>
/// <param name="Since">The number of the last change it has, from <c>terrain.scene</c> or <c>terrain.changes</c>.</param>
/// <param name="Mode">The graphics mode chosen.</param>
public sealed record ChangesArgs(int Since, GraphicsMode Mode);

/// <summary>
/// What <c>/terrain/ground</c> and <c>/terrain/things</c> take: a scene, as long as it is one of the last few asked for. The things
/// are what <c>terrain.things</c> answers.
/// </summary>
/// <param name="Number">The scene's <c>ground</c>.</param>
public sealed record DrawingArgs(int Number);
