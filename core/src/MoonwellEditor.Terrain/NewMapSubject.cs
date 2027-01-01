using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Imports;
using MoonwellEditor.MapScript;
using MoonwellEditor.Objects;
using MoonwellEditor.Session;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Common;

namespace MoonwellEditor.Terrain;

/// <summary>A tileset a new map can have.</summary>
/// <param name="Letter">Its letter, <c>L</c>.</param>
/// <param name="Name">Its name, <c>Lordaeron Summer</c>.</param>
/// <param name="Tiles">Its own tiles, one of which covers the map; World Editor takes the first until another is picked.</param>
/// <param name="Modes">The graphics modes that have its tiles' textures: four tilesets have none in Classic (3.0.1).</param>
public sealed record NewTileset(
    string Letter, string Name, IReadOnlyList<GroundTile> Tiles, IReadOnlyList<GraphicsMode> Modes);

/// <summary>Why no new map was made.</summary>
public enum NewMapError
{
    /// <summary>There is one already where the user typed that it goes.</summary>
    MapExists,

    /// <summary>It could not be written there.</summary>
    NotWritten,
}

/// <summary>What <c>newMap.campaign</c> takes. It gives the path of the new campaign.</summary>
/// <param name="Path">Where it goes, for a page with no window to ask in; null to ask the user.</param>
public sealed record NewCampaignArgs(string? Path = null);

/// <summary>
/// Makes new maps and campaigns. It does nothing to the open map: the page opens a new one with <c>map.open</c>, as any other.
/// </summary>
/// <param name="parts">Makes the parts of the map that a new one is made from, in the order a save writes them.</param>
/// <param name="game">The game's files, without those of the open map.</param>
/// <param name="dialogs">Asks the user where a map goes; null where there is no window.</param>
public sealed class NewMapSubject(Func<OpenMap, IReadOnlyList<IMapPart>> parts, IGameFiles game, IDialogs? dialogs = null)
    : Subject("newMap")
{
    private const string TriggersName = "war3map.wtg";

    private readonly CompositeMapMaker _maker = new(parts, game);

    /// <inheritdoc/>
    public override bool TouchesMap => false;

    /// <inheritdoc/>
    public override IReadOnlyList<Command> Commands =>
    [
        Command.Of<ViewArgs, IReadOnlyList<NewTileset>>("tilesets", args => TilesetsIn(args.Mode)),
        Command.OfNullable<NewMapArgs, string>("make", Make),
        Command.OfNullable<NewCampaignArgs, string>("campaign", MakeCampaign),
        Command.OfNullable<AskPiecesArgs, IReadOnlyList<string>>("askPieces", AskPieces),
        Command.Of<PieceArgs, PieceMap>("piece", args => _maker.Look(args.Path)),
        Command.OfNullable<CompositeMapArgs, CompositeMap>("composite", Composite),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Errors =>
    [
        typeof(NewMapError), typeof(TerrainError), typeof(DialogError), typeof(MapError), typeof(GameDataError), typeof(ObjectsError),
        typeof(ImportsError),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Rules => [typeof(NewMapRules), typeof(CompositeMapRules)];

    // World Editor offers every tileset but Misc, whose tiles belong to all.
    private List<NewTileset> TilesetsIn(GraphicsMode mode)
    {
        var types = new GameTypes(game);
        return
        [
            .. Tilesets.All(types.ModesOf)
                .Where(kind => kind.Letter[0] != (char)Tileset.Misc)
                .Select(kind => new NewTileset(kind.Letter, kind.Name, types.Tiles(kind.Tiles, mode), kind.Modes))
                .Where(tileset => tileset.Tiles.Count > 0),
        ];
    }

    // Makes the map and gives its path; null when the user did not say where it goes.
    private string? Make(NewMapArgs args)
    {
        NewMap.Check(args);
        if (Place(args.Path) is not { } place)
        {
            return null;
        }

        Write(place, args.Lua, map => map.Part<TerrainPart>().Do(edit => NewMap.Make(edit, args, game)));
        return place.Path;
    }

    // As above, for a campaign with no maps.
    private string? MakeCampaign(NewCampaignArgs args)
    {
        if (Place(args.Path, campaign: true) is not { } place)
        {
            return null;
        }

        OnDisk(() => CampaignFile.Make(place.Path));
        return place.Path;
    }

    // Null when the user did not say where it goes. What cannot be made is refused before that is asked.
    private CompositeMap? Composite(CompositeMapArgs args)
    {
        var laid = _maker.Lay(args.Pieces, args.Doodads, args.Blend);
        var tileset = WholeGround.TilesetOf(args.Tileset);
        if (Place(args.Path) is not { } place)
        {
            return null;
        }

        IReadOnlyList<string> notes = [];
        Write(place, args.Lua, map => notes = _maker.Make(map, laid, tileset));
        return new CompositeMap(place.Path, notes);
    }

    // Null when the user chose none.
    private IReadOnlyList<string>? AskPieces(AskPiecesArgs args)
    {
        var window = dialogs ?? throw new RefusedException(DialogError.NoDialogs, Texts.Get("choose.noDialogs"));
        return !args.Folder ? window.AskFiles(Texts.Get("choose.pieces"), [".w3x", ".w3m"])
            : window.AskFolder(Texts.Get("choose.folder")) is { } folder ? [folder]
            : null;
    }

    // Makes the blank map into another one, at a place.
    private void Write(MapPlace place, bool lua, Action<OpenMap> make) => OnDisk(() => MapCopy.Make(BlankMap.Bytes(lua), place, store =>
    {
        var map = new OpenMap(store, parts);
        make(map);
        var triggers = NewMap.Triggers(store.Read(TriggersName)!, Path.GetFileName(place.Path));
        return [.. map.Edited(), (TriggersName, triggers)];
    }));

    private static void OnDisk(Action write)
    {
        try
        {
            write();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or MapArchiveException)
        {
            throw new RefusedException(NewMapError.NotWritten, Texts.Get("newMap.notWritten", ("error", e.Message)), e);
        }
    }

    // Windows asks before a map is replaced, by the name the user gave it. Where the user types the path, none is.
    private MapPlace? Place(string? typed, bool campaign = false)
    {
        var extension = campaign ? CampaignStore.Extension : ".w3x";
        MapPlace? asked = null;
        if (typed == null)
        {
            asked = dialogs == null
                ? throw new RefusedException(DialogError.NoDialogs, Texts.Get("choose.noDialogs"))
                : dialogs.AskNewMap(campaign ? Texts.Get("choose.newCampaign") : Texts.Get("choose.newMap"), extension: extension);
            if (asked == null)
            {
                return null;
            }
        }

        MapPlace place;
        try
        {
            place = asked?.Named(extension) ?? new MapPlace(Path.GetFullPath(typed!), Folder: false).Named(extension);
        }
        catch (Exception e) when (e is ArgumentException or NotSupportedException or PathTooLongException)
        {
            throw new RefusedException(NewMapError.NotWritten, Texts.Get("newMap.notWritten", ("error", e.Message)), e);
        }

        return place != asked && Path.Exists(place.Path)
            ? throw new RefusedException(NewMapError.MapExists, Texts.Get("map.taken", ("path", place.Path)))
            : place;
    }
}
