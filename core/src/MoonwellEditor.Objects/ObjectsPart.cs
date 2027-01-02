using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Session;

namespace MoonwellEditor.Objects;

/// <summary>
/// The open map's objects: its object files with the game's standard data. The files are kept as read and edited in place;
/// an object's values are worked out each time they are asked for.
/// </summary>
public sealed partial class ObjectsPart : IMapPart
{
    private readonly OpenMap _map;
    private readonly GameData _game;
    private readonly Dictionary<ObjectKind, KindFiles> _kinds = [];

    // The object files that cannot be read, as they are damaged or War3Net does not know them, so what is in them is not known.
    private readonly List<(ObjectKind Kind, string File)> _unreadable = [];

    // The tables the map's game data option reads: the balance set its values come from (null for the base tables) and the
    // one that decides which standard objects exist. A melee map of The Frozen Throne, the one with those two different, has the
    // values of the base tables, but some texts of its own.
    private string? _valueSet;
    private string _objectSet;

    // Every object the map has records of, as Describe writes it, when the map was opened or last saved.
    private Dictionary<string, string> _saved;

    /// <summary>Reads the map's object files. A kind without files has only its standard objects.</summary>
    /// <exception cref="RefusedException">
    /// <see cref="MapError.MapFile"/>: a file cannot be read from the disk. One that is damaged in an archive only has its kind read only.
    /// </exception>
    public ObjectsPart(OpenMap map, GameData game)
        : this(map, game, (kind, bytes, name) => ObjectFile.ReadExact(kind, bytes, name))
    {
    }

    /// <summary>As the public one, with a reader that tests make fail as War3Net can.</summary>
    internal ObjectsPart(OpenMap map, GameData game, Func<ObjectKind, byte[], string, ObjectFile> read)
    {
        _map = map;
        _game = game;
        (_valueSet, _objectSet) = SetsOf(map.Options);
        var problems = new List<string>();
        foreach (var kind in Enum.GetValues<ObjectKind>())
        {
            var ofKind = new List<string>();
            var main = ReadFile(kind, false, ofKind, read);
            var skin = ReadFile(kind, true, ofKind, read);
            problems.AddRange(ofKind);
            _kinds[kind] = new KindFiles(kind, main, skin, ofKind.Count == 0 ? null : string.Join(" ", ofKind));
        }

        Problems = problems;
        _saved = Describe();
        _standardUsers = UsersOfNow();
    }

    /// <inheritdoc/>
    public string Name => "objects";

    /// <summary>
    /// One for each object file that is damaged, War3Net cannot read or write back exactly, or the map's store cannot write. Its kind is then
    /// read only.
    /// </summary>
    public IReadOnlyList<string> Problems { get; }

    /// <summary>The names of a kind's files that cannot be read: what the map has changed in its objects is not known then.</summary>
    public IEnumerable<string> Unreadable(ObjectKind kind) => _unreadable.Where(each => each.Kind == kind).Select(each => each.File);

    /// <summary>
    /// How many objects differ from the map as it was opened or last saved: a custom object that is new, deleted or has other
    /// modifications, and a standard object whose modifications are other. A <c>TRIGSTR_n</c> text counts by the text it
    /// stands for, so an object whose name changed only in <c>war3map.wts</c> counts too.
    /// </summary>
    public int Changes()
    {
        var now = Describe();
        return now.Count(pair => _saved.GetValueOrDefault(pair.Key) != pair.Value)
            + _saved.Keys.Count(key => !now.ContainsKey(key));
    }

    /// <inheritdoc/>
    public void Saved()
    {
        _saved = Describe();
        ChangedBySave = OptionsChanged();
    }

    /// <summary>Has the values and the objects of the tables that the game reads now.</summary>
    /// <inheritdoc/>
    public bool OptionsChanged()
    {
        var sets = SetsOf(_map.Options);
        if (sets == (_valueSet, _objectSet))
        {
            return false;
        }

        (_valueSet, _objectSet) = sets;
        _standardUsers = UsersOfNow();
        return true;
    }

    /// <summary>Whether the last save made the game read other tables, as the map is a melee map no longer or again.</summary>
    /// <inheritdoc/>
    public bool ChangedBySave { get; private set; }

    /// <summary>The kinds of which the map has custom objects, or changes standard ones.</summary>
    /// <inheritdoc/>
    public IReadOnlyList<string>? AgainstMelee() => _unreadable.Count > 0
        ? null
        :
        [
            .. from kind in ObjectRules.Kinds
               where HasOwn(kind)
               select DataOf(kind),
        ];

    /// <summary>Whether the map itself has custom objects of a kind, or changes standard ones.</summary>
    public bool HasOwn(ObjectKind kind) =>
        _kinds[kind].Customs().Any(custom => !IsOfCampaign(kind, custom) || IsChanged(kind, custom))
        || _kinds[kind].Originals().Any(original => IsChanged(kind, original));

    /// <summary>
    /// Puts each kind's files. A read-only kind's are never written: what is in memory may not be what they hold. A file with
    /// no records, or only with empty ones of objects that the map had before, is written only over one the map has.
    /// </summary>
    public void Write(SaveFiles save)
    {
        foreach (var (kind, files) in _kinds)
        {
            if (files.Problem != null)
            {
                continue;
            }

            foreach (var skin in new[] { false, true })
            {
                var name = KindFiles.NameOf(kind, skin);
                var file = files.File(skin) ?? ObjectFile.Empty(kind);
                if (file.Original.Count > 0 || file.Custom.Any(entry => IsNews(kind, entry)) || save.Before(name) != null)
                {
                    save.Put(name, file.ToBytes());
                }
            }
        }
    }

    /// <summary>
    /// The kind's tree: the map's custom objects first, under Custom in the folders World Editor files them in and in its
    /// order (see <see cref="Folders.AsFiled"/>), then every standard object in World Editor's folder order. One whose id a custom
    /// object has too is left out, as <see cref="Object"/> gives the custom one for it.
    /// </summary>
    public IReadOnlyList<TreeEntry> Tree(ObjectKind kind)
    {
        var files = _kinds[kind];
        var data = _game.Kind(kind);
        var resolver = ResolverOf(kind);
        var tree = new List<TreeEntry>();
        var customs = files.Customs()
            .Select(custom =>
            {
                var standard = StandardOf(kind, custom.BaseId);
                var filed = Folders.AsFiled(
                    kind,
                    custom.Id,
                    resolver.Name(standard, custom, custom.Id),
                    resolver.Suffix(standard, custom),
                    standard,
                    field => resolver.MapText(field, custom));
                return (Custom: custom, Standard: standard, Filed: filed);
            })
            .ToDictionary(each => each.Filed.Id, StringComparer.Ordinal);
        foreach (var filed in Folders.Sorted(kind, customs.Values.Select(each => each.Filed)).OrderBy(filed => IsOfCampaign(kind, customs[filed.Id].Custom)))
        {
            var (custom, standard, _) = customs[filed.Id];
            tree.Add(new TreeEntry(
                custom.Id,
                custom.BaseId,
                filed.Name,
                filed.Suffix,
                [IsOfCampaign(kind, custom) ? Folders.CampaignData : Folders.Custom, .. Folders.Of(kind, filed)],
                IsChanged(kind, custom),
                resolver.Icon(standard, custom),
                resolver.IconModes(standard, custom)));
        }

        var originals = files.Originals().ToDictionary(original => original.Id, StringComparer.Ordinal);
        foreach (var standard in Folders.Sorted(kind, data.Objects.Where(each => Exists(each) && !customs.ContainsKey(each.Id)).Select(resolver.InSet)))
        {
            var changes = originals.GetValueOrDefault(standard.Id);
            tree.Add(new TreeEntry(
                standard.Id,
                null,
                resolver.Name(standard, changes, standard.Id),
                resolver.Suffix(standard, changes),
                Folders.Of(kind, standard),
                changes != null && IsChanged(kind, changes),
                resolver.Icon(standard, changes),
                resolver.IconModes(standard, changes),
                standard.Hidden));
        }

        return tree;
    }

    /// <summary>
    /// A custom object of the map or a standard object, with every field that applies to it. One of a read-only kind is shown
    /// too: it says why it cannot be edited.
    /// </summary>
    /// <exception cref="RefusedException"><see cref="ObjectsError.NoObject"/>.</exception>
    public ObjectView Object(ObjectKind kind, string id) => Find(kind, id) ?? throw NoObject(kind, id);

    /// <summary>An object as <see cref="Object"/> gives it; null when the kind has no such object.</summary>
    public ObjectView? Find(ObjectKind kind, string id) => Seek(kind, id) is var (found, standard)
        ? OverCampaign(ResolverOf(kind).View(
            id, standard, found, _kinds[kind].ReadOnly(found), found is { Custom: true } ? _kinds[kind].OriginalOf(found.BaseId) : null), standard)
        : null;

    /// <summary>
    /// An object's name with World Editor's suffix, by which those of one name are told apart: Arthas (Evil). Null when the kind has no
    /// such object.
    /// </summary>
    public string? NameOf(ObjectKind kind, string id)
    {
        if (Seek(kind, id) is not var (found, standard))
        {
            return null;
        }

        return NameOf(kind, id, standard, found);
    }

    /// <summary>How many levels an object has, 0 for one of a kind without.</summary>
    /// <exception cref="RefusedException"><see cref="ObjectsError.NoObject"/>.</exception>
    public int LevelsOf(ObjectKind kind, string id)
    {
        var (found, standard) = Locate(kind, id);
        return ResolverOf(kind).Levels(standard, found);
    }

    /// <summary>
    /// The name of a standard object as the game has it, whatever the map changes of it. An object that is based on it and has no name
    /// of its own has this one.
    /// </summary>
    public string? StandardNameOf(ObjectKind kind, string id) =>
        StandardOf(kind, id) is { } standard ? NameOf(kind, id, standard, null) : null;

    /// <summary>The standard object that a custom object of the map is based on; <paramref name="id"/> itself for any other.</summary>
    public string BaseOf(ObjectKind kind, string id) => _kinds[kind].Find(id) is { Custom: true } found ? found.BaseId : id;

    /// <summary>The standard ability whose effect an ability has: Slow for Item Slow. Null for none.</summary>
    public string? EffectOf(string ability) => _game.Kind(ObjectKind.Ability).Object(BaseOf(ObjectKind.Ability, ability))?.Code;

    /// <summary>A kind's main or skin file as edited; null when there is none.</summary>
    internal ObjectFile? FileOf(ObjectKind kind, bool skin) => _kinds[kind].File(skin);

    // World Editor does not list an object the option's tables leave out (the High Elf Archmage under Reign of Chaos).
    private bool Exists(StandardObject standard) => standard.MissingFrom?.Contains(_objectSet) != true;

    // Whether a file that the map does not have is needed for a custom object's record in it: one that says something, or that of a
    // new object, which World Editor has in both files.
    private bool IsNews(ObjectKind kind, ObjectEntry custom) => custom.Mods.Count > 0 || !_saved.ContainsKey(CustomKey(kind, custom.Id));

    // A standard object as the map's balance set names it.
    private StandardObject? StandardOf(ObjectKind kind, string id) =>
        _game.Kind(kind).Object(id) is { } standard ? ResolverOf(kind).InSet(standard) : null;

    // What World Editor calls a map's own objects of a kind.
    private static string DataOf(ObjectKind kind) => kind switch
    {
        ObjectKind.Unit => Texts.Get("melee.unit"),
        ObjectKind.Item => Texts.Get("melee.item"),
        ObjectKind.Destructable => Texts.Get("melee.destructable"),
        ObjectKind.Doodad => Texts.Get("melee.doodad"),
        ObjectKind.Ability => Texts.Get("melee.ability"),
        ObjectKind.Buff => Texts.Get("melee.buff"),
        ObjectKind.Upgrade => Texts.Get("melee.upgrade"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    private static (string? Values, string Objects) SetsOf(MapOptions? options) => (
        options switch
        {
            { Values: "base", Objects: not "base" } => StandardObject.MeleeFrozenThrone,
            { Values: not "base" } => options.Values,
            _ => null,
        },
        options?.Objects ?? "base");

    private Lazy<StandardUsers> UsersOfNow() => new(() => new StandardUsers(_game, ResolverOf));

    private Resolver ResolverOf(ObjectKind kind) => new(kind, _game, _map.Strings, _valueSet);

    private string NameOf(ObjectKind kind, string id, StandardObject? standard, MapObject? changes)
    {
        var resolver = ResolverOf(kind);
        return $"{resolver.Name(standard, changes, id)} {resolver.Suffix(standard, changes)}".TrimEnd();
    }

    // The map's records of an object and its standard object: a custom object's base, which is null when the game has no
    // object of that id. Refused when the kind has no such object.
    private (MapObject? Found, StandardObject? Standard) Locate(ObjectKind kind, string id) =>
        Seek(kind, id) ?? throw NoObject(kind, id);

    private (MapObject? Found, StandardObject? Standard)? Seek(ObjectKind kind, string id)
    {
        var data = _game.Kind(kind);
        var found = _kinds[kind].Find(id);
        var standard = StandardOf(kind, found is { Custom: true } ? found.BaseId : id);
        return standard != null || found is { Custom: true }
            ? (found, standard == null ? null : data.ByOwnId(standard, id))
            : null;
    }

    private static RefusedException NoObject(ObjectKind kind, string id) =>
        new(ObjectsError.NoObject, Texts.Get("error.noObject", ("kind", Kinds.Key(kind)), ("id", id)));

    // Reads one object file; null when the map has none. A file War3Net read but cannot write back exactly is still
    // returned, to show; one it cannot read gives null.
    private ObjectFile? ReadFile(
        ObjectKind kind,
        bool skin,
        List<string> problems,
        Func<ObjectKind, byte[], string, ObjectFile> read)
    {
        var name = KindFiles.NameOf(kind, skin);
        ObjectFile? file = null;
        if (!_map.TryRead(name, out var bytes))
        {
            problems.Add(Texts.Get("map.damagedFile", ("name", name)));
            _unreadable.Add((kind, name));
        }
        else if (bytes != null)
        {
            try
            {
                file = read(kind, bytes, name);
            }
            catch (ObjectFileException e)
            {
                problems.Add(e.Message);
                file = e.Parsed;
                if (file == null)
                {
                    _unreadable.Add((kind, name));
                }
            }
        }

        if (_map.Store.WriteProblem(name) is { } problem)
        {
            problems.Add(problem);
        }

        return file;
    }
}
