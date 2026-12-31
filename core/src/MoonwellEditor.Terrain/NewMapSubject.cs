using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.MapScript;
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

/// <summary>
/// Makes new maps. It does nothing to the open map: the page opens a new one with <c>map.open</c>, as any other.
/// </summary>
/// <param name="parts">Makes the parts of the map that a new one is made from, in the order a save writes them.</param>
/// <param name="game">The game's files, without those of the open map.</param>
/// <param name="dialogs">Asks the user where a map goes; null where there is no window.</param>
public sealed class NewMapSubject(Func<OpenMap, IReadOnlyList<IMapPart>> parts, IGameFiles game, IDialogs? dialogs = null)
    : Subject("newMap")
{
    private const string TriggersName = "war3map.wtg";

    /// <inheritdoc/>
    public override bool TouchesMap => false;

    /// <inheritdoc/>
    public override IReadOnlyList<Command> Commands =>
    [
        Command.Of<ViewArgs, IReadOnlyList<NewTileset>>("tilesets", args => TilesetsIn(args.Mode)),
        Command.OfNullable<NewMapArgs, string>("make", Make),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Errors =>
        [typeof(NewMapError), typeof(TerrainError), typeof(DialogError), typeof(MapError), typeof(GameDataError)];

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Rules => [typeof(NewMapRules)];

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

        try
        {
            MapCopy.Make(BlankMap.Bytes(args.Lua), place, store =>
            {
                var map = new OpenMap(store, parts);
                map.Part<TerrainPart>().Do(edit => NewMap.Make(edit, args, game));
                var triggers = NewMap.Triggers(store.Read(TriggersName)!, Path.GetFileName(place.Path));
                return [.. map.Edited(), (TriggersName, triggers)];
            });
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or MapArchiveException)
        {
            throw new RefusedException(NewMapError.NotWritten, Texts.Get("newMap.notWritten", ("error", e.Message)), e);
        }

        return place.Path;
    }

    // Windows asks before a map is replaced, by the name the user gave it. Where the user types the path, none is.
    private MapPlace? Place(string? typed)
    {
        MapPlace? asked = null;
        if (typed == null)
        {
            asked = dialogs == null
                ? throw new RefusedException(DialogError.NoDialogs, Texts.Get("choose.noDialogs"))
                : dialogs.AskNewMap(Texts.Get("choose.newMap"));
            if (asked == null)
            {
                return null;
            }
        }

        MapPlace place;
        try
        {
            place = asked?.Named() ?? new MapPlace(Path.GetFullPath(typed!), Folder: false).Named();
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
