using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Files.Sounds;
using MoonwellEditor.MapScript;
using MoonwellEditor.Objects;
using MoonwellEditor.Session;

namespace MoonwellEditor.MapTriggers;

/// <summary>What a map's script takes from its objects, each looked up once, and from sounds.</summary>
/// <param name="objects">The objects.</param>
/// <param name="sounds">The game's sounds.</param>
/// <param name="files">The sound files that the map has.</param>
internal sealed class ScriptObjects(ObjectsPart objects, GameSounds sounds, MapSoundFiles files)
{
    private readonly Dictionary<(ObjectKind Kind, string Id), Dictionary<string, string?>?> _values = [];
    private readonly HashSet<string> _unread = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The sounds' files that were asked for and that the game has, but that could not be read.</summary>
    public IReadOnlySet<string> Unread => _unread;

    /// <summary>The objects as the map had them before a save, for one that changes them.</summary>
    /// <param name="map">The open map.</param>
    /// <param name="game">The game's standard data.</param>
    /// <param name="sounds">The game's sounds.</param>
    /// <param name="read">Gives a file as it was before the save.</param>
    public static ScriptObjects Before(OpenMap map, GameData game, GameSounds sounds, Func<string, byte[]?> read) =>
        new(ObjectsOf(new MapOfFiles(map.Store, read), game), sounds, new MapSoundFiles(map.Store.ReadImport, map.ImportsWith));

    /// <summary>
    /// The objects as a save leaves them: the open map's, unless that save gives the map the mark of a melee map or takes it. Then they have
    /// other standard values, which the open map has only after it.
    /// </summary>
    /// <param name="map">The open map.</param>
    /// <param name="game">The game's standard data.</param>
    /// <param name="read">Gives a file as the save leaves it.</param>
    public static ObjectsPart After(OpenMap map, GameData game, Func<string, byte[]?> read)
    {
        var after = new MapOfFiles(map.Store, read);
        return MapOptions.Read(after) == map.Options ? map.Part<ObjectsPart>() : ObjectsOf(after, game);
    }

    /// <summary>The script's sources: some map files with these objects.</summary>
    public ScriptSources With(Func<string, byte[]?> read) => new(
        read,
        Value,
        id => objects.Find(ObjectKind.Destructable, id) != null)
    {
        BaseOf = BaseOf,
        IsAbility = id => objects.Find(ObjectKind.Ability, id) != null,
        // Without the tables every sound would lose the game's values.
        SoundLabel = name => sounds.HasLabels ? sounds.Label(name) : throw new InvalidDataException(Texts.Get("script.noSoundTables")),
        SoundLength = SoundLength,
    };

    // One that cannot be read is as one that is not there, or the script would have none of the map's sounds.
    private int SoundLength(string path)
    {
        try
        {
            return sounds.FileOf(path, files).Milliseconds;
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            _unread.Add(path);
            return 0;
        }
    }

    private static ObjectsPart ObjectsOf(MapOfFiles files, GameData game) =>
        new OpenMap(files, map => [new ObjectsPart(map, game), map.Strings]).Part<ObjectsPart>();

    private string? BaseOf(string ability) => objects.BaseOf(ObjectKind.Ability, ability) is var standard && standard != ability ? standard : null;

    // An object's value of a field, at its first level. The field's first letter says whose it is.
    private string? Value(string id, string field)
    {
        var kind = field[0] switch
        {
            'b' => ObjectKind.Destructable,
            'i' => ObjectKind.Item,
            'u' => ObjectKind.Unit,
            _ => ObjectKind.Ability,
        };
        if (!_values.TryGetValue((kind, id), out var values))
        {
            _values[(kind, id)] = values = objects.Find(kind, id)?.Fields
                .Where(each => each.Level <= 1)
                .GroupBy(each => each.Id, StringComparer.Ordinal)
                .ToDictionary(
                    each => each.Key,
                    each => each.First() is { Value.Length: 0, Changed: false } ? null : each.First().Value,
                    StringComparer.Ordinal);
        }

        // An order that a standard ability's data leaves out is that of the ability whose effect it has.
        return values?.GetValueOrDefault(field)
            ?? (field is "aoro" or "aorf" or "aoru" && BaseOf(id) == null && objects.EffectOf(id) is { } effect && effect != id
                ? Value(effect, field)
                : null);
    }

    // The map with its files as they are before a save or after it.
    private sealed class MapOfFiles(IMapStore store, Func<string, byte[]?> read) : IMapStore
    {
        public string Path => store.Path;

        public bool IsArchive => store.IsArchive;

        public byte[]? Read(string name) => read(name);

        public string? WriteProblem(string name) => null;

        public string Stamp(string name) => "";

        public void Write(IReadOnlyList<(string Name, byte[]? Bytes)> files, string? stamp = null) => throw new NotSupportedException();
    }
}
