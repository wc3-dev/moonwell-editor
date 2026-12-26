using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Session;
using MoonwellEditor.TerrainRules;

namespace MoonwellEditor.Terrain;

/// <summary>The open map's terrain and the things placed on it: how the map view draws them, and what the user does to them.</summary>
public sealed class TerrainSubject(MapSubject map) : Subject("terrain")
{
    // A page that asks for another scene before it has the ground of the one before still gets that.
    private const int GroundsKept = 3;

    private readonly Lock _lock = new();
    private readonly Dictionary<int, byte[]> _grounds = [];
    private int _last;

    // What was copied stays when another map is opened, to be put down there.
    private TerrainClip? _clip;

    /// <inheritdoc/>
    public override IReadOnlyList<Command> Commands =>
    [
        Command.Of<ViewArgs, Scene>("scene", args => Kept(Terrain.Scene(args.Mode))),
        Command.Of<ViewArgs, IReadOnlyList<PlacedThing>>("things", args => Terrain.Things(args.Mode)),
        Command.Of<ChangesArgs, TerrainChanges>("changes", args => ChangesSince(args.Since, args.Mode)),
        Command.Of<HourArgs, SceneLights>("lights", args => Terrain.Lights(args.Mode, args.Hour)),
        Command.Of<ViewArgs, Palette>("palette", args => Terrain.Palette(args.Mode)),
        Command.Do<StrokeArgs>("stroke", args => Terrain.Strokes.Go(args)),
        Command.Of("players", () => Terrain.Players()),
        Command.Of<PlaceTypeArgs, PlaceType>("placeType", args => Terrain.PlaceType(args)),
        Command.Of<PlaceArgs, IReadOnlyList<int>>("place", args => 
            Terrain.Do(edit => ThingEdits.Place(edit, args), args.Trail is { } trail ? (typeof(ThingEdits), trail) : null)),
        Command.Do<MoveArgs>("move", args => Terrain.Do(edit => ThingEdits.Move(edit, args))),
        Command.Do<TurnArgs>("turn", args => Terrain.Do(edit => ThingEdits.Turn(edit, args))),
        Command.Do<ArrangeArgs>("arrange", args => Terrain.Do(edit => ThingEdits.Arrange(edit, args))),
        Command.Do<ResizeArgs>("resize", args => Terrain.Do(edit => ThingEdits.Resize(edit, args))),
        Command.Do<LiftArgs>("lift", args => Terrain.Do(edit => ThingEdits.Lift(edit, args))),
        Command.Do<SettleArgs>("settle", args => Terrain.Do(edit => ThingEdits.Settle(edit, args))),
        Command.Do<OwnArgs>("own", args => Terrain.Do(edit => ThingEdits.Own(edit, args))),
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
        Command.Of<PasteArgs, IReadOnlyList<int>>("paste", args => Terrain.Do(edit => Copied.Paste(edit, args))),
        Command.Of<ViewArgs, TilesetView>("tileset", args => Terrain.TilesetOf(args.Mode)),
        Command.Of<TilesetArgs, TilesetPlan>("convertedTileset", args => WholeGround.Converted(Terrain.State, args.Tileset)),
        Command.Do<TilesetPlan>("setTileset", args => Terrain.Do(edit => WholeGround.SetTileset(edit, args))),
        Command.Of<ReplaceTilesArgs, int>("replaceTiles", args => Terrain.Do(edit => WholeGround.Replace(edit, args))),
        Command.Of<MoveCliffsArgs, int>("moveCliffs", args => Terrain.Do(edit => WholeGround.MoveCliffs(edit, args))),
        Command.Of<ResetHeightsArgs, int>("resetHeights", args => Terrain.Do(edit => WholeGround.ResetHeights(edit, args))),
        Command.Of<AreaArgs, int>("resetVariations", args => Terrain.Do(edit => WholeGround.ResetVariations(edit, args))),
        Command.Do<SetBoundsArgs>("setBounds", args => Terrain.Do(edit => MapSize.Set(edit, args))),
        Command.Of("tables", () => MapTables.Of(Terrain.State.Info)),
        Command.Do<MapTables>("setTables", args => Terrain.Do(edit => MapTables.Set(edit, args))),
        Command.Do<SetMinimapArgs>("setMinimap", args => Terrain.Do(edit => Minimap.Set(edit, args))),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<FileAddress> Files =>
    [
        FileAddress.Of<GroundArgs>("ground", args => Task.FromResult(GroundOf(args.Number))),
        FileAddress.Of<NoArgs>("pathing", _ => Task.Run(() => map.Current is null ? null : Bytes(Terrain.Pathing()))),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Errors => [typeof(TerrainError), typeof(MapError)];

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Rules => [typeof(GroundRules), typeof(PathingRules), typeof(ThingRules), typeof(ToolRules)];

    private TerrainPart Terrain => map.Need().Part<TerrainPart>();

    private TerrainClip Copied =>
        _clip ?? throw new RefusedException(TerrainError.NothingCopied, Texts.Get("terrain.nothingCopied"));

    private TerrainChanges ChangesSince(int number, GraphicsMode mode)
    {
        var (changes, ground) = Terrain.Since(number, mode);
        return changes.Scene is { } scene ? changes with { Scene = Kept((scene, ground!)) } : changes;
    }

    // A scene with the number its ground is kept by.
    private Scene Kept((Scene Scene, byte[] Ground) made)
    {
        lock (_lock)
        {
            _grounds[++_last] = made.Ground;
            _grounds.Remove(_last - GroundsKept);
            return made.Scene with { Ground = _last };
        }
    }

    private PageFile? GroundOf(int number)
    {
        lock (_lock)
        {
            return _grounds.TryGetValue(number, out var bytes) ? Bytes(bytes) : null;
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

/// <summary>What <c>/terrain/ground</c> takes: a scene's ground, as long as it is one of the last few asked for.</summary>
/// <param name="Number">The scene's <c>ground</c>.</param>
public sealed record GroundArgs(int Number);
