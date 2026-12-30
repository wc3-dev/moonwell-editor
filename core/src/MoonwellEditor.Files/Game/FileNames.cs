namespace MoonwellEditor.Files.Game;

/// <summary>
/// The names World Editor shows a game file by: a field with an icon, a model or a texture shows every standard object that has
/// the same file in a field of that sort (the Paladin's icon is "Paladin, Admiral Proudmoore, ..."), some tagged by the field
/// ("Holy Light &lt;Research&gt;"). A file that no object has is shown by its path (World Editor's screens, 2026-10-27).
/// </summary>
public sealed class FileNames
{
    // World Editor cuts a long list of names after the last one that fits (seen: 118 characters kept, 130 cut).
    private const int NamesLimit = 128;

    // The kinds whose objects name files, in the order World Editor lists them (its units before its destructables, abilities
    // before their buffs), with the fields it names them by and the tag it puts after the name. Seen on its screens: a unit's
    // Icon - Score Screen, Caster Upgrade Art and Special; an ability's Icon - Normal and Research, Target and Missile Art; a
    // buff's Target; a destructable's and a doodad's Model File, Replaceable Texture File and Pathing Texture (Base). The other
    // tags follow the same pattern. A unit's portrait and upgrade models, a buff's icon and a destructable's dead pathing
    // texture are not named (the Town Hall's portrait shows its path). Nor are upgrades: an upgrade's icon shows the items that
    // share it (Iron Forged Swords' is Steel Sword).
    private static readonly (ObjectKind Kind, (string Field, string Tag)[] Fields)[] Named =
    [
        (ObjectKind.Unit,
        [
            ("uico", ""), ("ussi", Texts.Get("fileTag.scoreScreen")), ("ucua", Texts.Get("fileTag.caster")), ("umdl", ""),
            ("ua1m", ""), ("ua2m", ""), ("uspa", Texts.Get("fileTag.special")), ("utaa", Texts.Get("fileTag.target")),
            ("upat", ""), ("ushb", ""), ("uubs", ""),
        ]),
        (ObjectKind.Item, [("iico", ""), ("ifil", "")]),
        (ObjectKind.Destructable,
        [
            ("bfil", Texts.Get("fileTag.base")), ("btxf", Texts.Get("fileTag.base")), ("bptx", Texts.Get("fileTag.base")),
            ("bshd", ""),
        ]),
        (ObjectKind.Doodad, [("dfil", Texts.Get("fileTag.base")), ("dptx", Texts.Get("fileTag.base"))]),
        (ObjectKind.Ability,
        [
            ("aart", Texts.Get("fileTag.normal")), ("arar", Texts.Get("fileTag.research")),
            ("auar", Texts.Get("fileTag.turnOff")), ("acat", Texts.Get("fileTag.caster")),
            ("atat", Texts.Get("fileTag.target")), ("asat", Texts.Get("fileTag.special")),
            ("aeat", Texts.Get("fileTag.effect")), ("aaea", Texts.Get("fileTag.areaEffect")),
            ("amat", Texts.Get("fileTag.missile")),
        ]),
        (ObjectKind.Buff,
        [
            ("ftat", Texts.Get("fileTag.target")), ("fsat", Texts.Get("fileTag.special")),
            ("feat", Texts.Get("fileTag.effect")), ("fmat", Texts.Get("fileTag.missile")),
        ]),
    ];

    private readonly Dictionary<(string Sort, string Key), List<string>> _names = [];

    /// <summary>Reads the names from the standard objects.</summary>
    public FileNames(GameData game)
    {
        foreach (var (kind, named) in Named)
        {
            var data = game.Kind(kind);
            var fields =
                (from each in named
                 let info = data.Field(each.Field)
                 let sort = info == null ? null : SortOf(info.Meta)
                 where sort != null
                 select (Info: info, Sort: sort, Tag: each.Tag == "" ? "" : $" <{each.Tag}>")).ToList();

            // World Editor leaves out the abilities Reforged added: it names Iron Forged Swords' icon by the Steel Sword alone,
            // not by the seventy such abilities that share it.
            foreach (var standard in data.Objects
                .Where(standard => kind != ObjectKind.Ability || standard.Version != "2")
                .OrderBy(standard => standard.Row))
            {
                foreach (var (info, sort, tag) in fields)
                {
                    // A unit with other models by version (its Model File - Extra Versions is set) is not named by its model: the
                    // Priest's shows its path.
                    var value = standard.Values.GetValueOrDefault(info.PerLevel ? info.Id + ":1" : info.Id, "");
                    if (value.Trim().Length > 0
                        && (info.Id != "umdl" || standard.Values.GetValueOrDefault("uver", "0") is "0" or ""))
                    {
                        Add(sort, value, NameOf(standard) + tag);
                    }
                }
            }
        }
    }

    /// <summary>The names of every standard object that has a file, in World Editor's order.</summary>
    /// <param name="type">The metadata type of the field that holds the file (<see cref="FieldInfo.Meta"/>).</param>
    /// <param name="path">The file, as the field has it.</param>
    public IReadOnlyList<string> Of(string type, string path) =>
        SortOf(type) is { } sort ? _names.GetValueOrDefault((sort, Key(path))) ?? [] : [];

    /// <summary>
    /// The text World Editor shows for a file; null when it shows the path, or the field holds no file.
    /// </summary>
    /// <param name="type">The metadata type of the field that holds the file (<see cref="FieldInfo.Meta"/>).</param>
    /// <param name="path">The file, as the field has it.</param>
    public string? Shown(string type, string path) => Of(type, path) is { Count: > 0 } names ? Joined(names, NamesLimit) : null;

    /// <summary>
    /// What tells files apart: the path in lower case with backslashes, without the extension of a model, image or texture
    /// (<c>units\human\peasant\peasant</c>), as World Editor takes <c>Peasant.mdl</c> for <c>Peasant</c>.
    /// </summary>
    internal static string Key(string path)
    {
        var key = path.Trim().Replace('/', '\\').ToLowerInvariant();
        var dot = key.LastIndexOf('.');
        return dot > key.LastIndexOf('\\') && key[dot..] is ".mdl" or ".mdx" or ".blp" or ".dds" or ".tga" ? key[..dot] : key;
    }

    /// <summary>A standard object's name with its suffix; one the tables have no name for goes by its id, as in the tree.</summary>
    internal static string NameOf(StandardObject standard)
    {
        var name = standard.Name.Length > 0 ? standard.Name : standard.Id;
        return standard.Suffix.Length > 0 ? $"{name} {standard.Suffix}" : name;
    }

    /// <summary>Names as World Editor lists them, cut before the first that would make the text longer than a limit.</summary>
    internal static string Joined(IEnumerable<string> names, int limit)
    {
        var text = "";
        foreach (var name in names)
        {
            var next = text.Length == 0 ? name : $"{text}, {name}";
            if (text.Length > 0 && next.Length > limit)
            {
                return text + ", ...";
            }

            text = next;
        }

        return text;
    }

    // Fields of one sort share their names.
    private static string? SortOf(string type) => type switch
    {
        "icon" => "icon",
        "model" or "modelList" => "model",
        "pathingTexture" => "pathing",
        OfferedLists.Shadow => "shadow",
        OfferedLists.Splat => "splat",
        "texture" => "texture",
        _ => null,
    };

    private void Add(string sort, string path, string name)
    {
        var key = (sort, Key(path));
        if (!_names.TryGetValue(key, out var names))
        {
            _names[key] = names = [];
        }

        names.Add(name);
    }
}
