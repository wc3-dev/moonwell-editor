using System.Globalization;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Session;

namespace MoonwellEditor.Objects;

/// <summary>
/// Works out what one kind's objects show: each field's value is the map's modification when it has one, else the
/// standard value. A custom object takes its standard values from its standard base, never from the map's changes to
/// that base, as the game does.
/// </summary>
internal sealed class Resolver(ObjectKind kind, GameData game, MapStrings strings, string? valueSet)
{
    private const string KeyPrefix = "WESTRING_";

    // The metadata type of an ability's tooltips, the only fields of each level that no table has: they end at the levels they name.
    private const string Tooltip = "string";

    private readonly KindData _data = game.Kind(kind);
    private readonly IReadOnlyList<FieldInfo> _lists = [.. game.Kind(kind).Fields.Where(field => field.ListOf != null)];
    private readonly Dictionary<string, int> _lastLevels = new(StringComparer.Ordinal);

    /// <summary>
    /// The field that holds World Editor's suffix (<c>(Evil)</c>); null for doodads, which have none.
    /// </summary>
    private static string? SuffixField(ObjectKind kind) => kind switch
    {
        ObjectKind.Unit or ObjectKind.Item => "unsf",
        ObjectKind.Destructable => "bsuf",
        ObjectKind.Ability => "ansf",
        ObjectKind.Buff => "fnsf",
        ObjectKind.Upgrade => "gnsf",
        _ => null,
    };

    /// <summary>
    /// The field that holds the number of levels: the kind's level count, or a doodad's number of variations
    /// (<c>dvar</c>, as Moonwell's build counts them).
    /// </summary>
    private string? LevelField => _data.LevelField ?? (kind == ObjectKind.Doodad ? "dvar" : null);

    /// <summary>Whether a field holds the number of levels.</summary>
    public bool IsLevelCount(string field) => field == LevelField;

    /// <summary>The kind's name in an object's chain.</summary>
    private static string KindName(ObjectKind kind) => kind switch
    {
        ObjectKind.Unit => "Unit",
        ObjectKind.Item => "Item",
        ObjectKind.Destructable => "Destructable",
        ObjectKind.Doodad => "Doodad",
        ObjectKind.Ability => "Ability",
        ObjectKind.Buff => "Buff",
        ObjectKind.Upgrade => "Upgrade",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    /// <summary>
    /// The object's view. <paramref name="standard"/> is the standard object (a custom object's base), null only for a
    /// custom object based on an id the game does not have, which then shows no fields. <paramref name="ofBase"/> has the map's changes
    /// to a custom object's base, which can have another name.
    /// </summary>
    public ObjectView View(string id, StandardObject? standard, MapObject? map, string? readOnly, MapObject? ofBase = null)
    {
        map = map?.Indexed();
        var own = standard == null ? null : _data.ByOwnId(standard, id);
        var baseId = map is { Custom: true } ? map.BaseId : null;
        var name = Name(own, map, id);
        var levels = Levels(own, map);
        List<FieldView> fields = own == null ? [] : [.. Fields(own, map, levels)];
        return new ObjectView(
            kind,
            id,
            baseId,
            name,
            [.. Chain(id, name, baseId, own, ofBase)],
            levels,
            readOnly,
            fields,
            own == null ? new Dictionary<string, string>() : OtherNumbers(own, levels));
    }

    /// <summary>
    /// The object's fields that list others, as its <see cref="View"/> shows them, without the rest of that: each field at each
    /// level by its label, with what it lists and its value.
    /// </summary>
    public IEnumerable<(string Label, ListOf Of, string Value)> Lists(string id, StandardObject? standard, MapObject? map)
    {
        // Which fields of an upgrade list others goes by the effects it has.
        if (kind == ObjectKind.Upgrade)
        {
            return View(id, standard, map, null).Fields
                .Where(field => field.ListOf != null).Select(field => (field.Label, field.ListOf!.Value, field.Value));
        }

        if (standard == null)
        {
            return [];
        }

        map = map?.Indexed();
        var own = _data.ByOwnId(standard, id);
        var levels = Levels(own, map);
        return from field in _lists
               where _data.Applies(field, own)
               from level in LevelsOf(field, levels)
               select (field.Label, field.ListOf!.Value, MapValue(field, level, map) ?? StandardValue(field, level, own));
    }

    // The fields an object has, each at each of its levels. One that an upgrade's effect does not use shows when the map changes it.
    private IEnumerable<FieldView> Fields(StandardObject standard, MapObject? map, int levels) =>
        from field in _data.Fields
        where _data.Applies(field, standard)
        let used = OfEffect(field, number => Effect(number, standard, map))
        from level in LevelsOf(field, levels)
        let view = Field(used ?? field, level, standard, map)
        where used != null || view.Changed
        select view;

    // The numbers that no field shows, at each level.
    private Dictionary<string, string> OtherNumbers(StandardObject standard, int levels)
    {
        var numbers = standard.OtherNumbersIn(valueSet) ?? new Dictionary<string, string>();
        return new(from column in numbers.Keys.Select(key => key[..key.IndexOf(':')]).Distinct()
                   from level in Enumerable.Range(1, levels)
                   let text = OfTable(numbers.GetValueOrDefault, column, level, standard)
                   where text != null
                   select KeyValuePair.Create(column + level, Real(float.Parse(text, CultureInfo.InvariantCulture))));
    }

    // The levels a field has a value for: 0 for the one value of a field that is the same at every level.
    private static IEnumerable<int> LevelsOf(FieldInfo field, int levels) => field.PerLevel ? Enumerable.Range(1, levels) : [0];

    // What an object is, from its kind to itself.
    private IEnumerable<ChainLink> Chain(string id, string name, string? baseId, StandardObject? standard, MapObject? ofBase)
    {
        yield return new ChainLink(KindName(kind), "");
        if (kind == ObjectKind.Unit && standard is { Hero: true })
        {
            yield return new ChainLink("Hero", "");
        }
        else if (kind == ObjectKind.Unit && standard is { Building: true })
        {
            yield return new ChainLink("Building", "");
        }

        if (baseId != null)
        {
            yield return new ChainLink(Name(standard, ofBase, baseId), baseId);
        }

        yield return new ChainLink(name, id);
    }

    /// <summary>
    /// The object's name: the map's (from its name fields) when it sets one, else the standard object's, else
    /// <paramref name="fallback"/>.
    /// </summary>
    public string Name(StandardObject? standard, MapObject? map, string fallback)
    {
        foreach (var id in ObjectRules.NameFields[kind])
        {
            var field = _data.Field(id);
            var value = field == null ? null : MapValue(field, field.PerLevel ? 1 : 0, map);
            if (!string.IsNullOrEmpty(value))
            {
                return value;
            }
        }

        return standard is { Name.Length: > 0 } ? standard.Name : fallback;
    }

    /// <summary>
    /// A standard object with the name and the suffix that it has in the map's balance set, for the few that have others there: the
    /// Fel Orc Grunt is the Fel Grunt under Reign of Chaos.
    /// </summary>
    public StandardObject InSet(StandardObject standard)
    {
        if (valueSet == null || standard.Sets?.GetValueOrDefault(valueSet) is not { Count: > 0 } set)
        {
            return standard;
        }

        string? Own(IEnumerable<string?> ids)
        {
            var fields = ids.Select(id => id == null ? null : _data.Field(id)).OfType<FieldInfo>().Select(field => (Field: field, Level: field.PerLevel ? 1 : 0)).ToList();
            return fields.Any(each => set.ContainsKey(Key(each.Field, each.Level)))
                ? fields.Select(each => StandardValue(each.Field, each.Level, standard)).FirstOrDefault(value => value.Length > 0) ?? ""
                : null;
        }

        // A campaign hero goes by its proper name.
        var name = standard is { Campaign: true, Hero: true } ? null : Own(ObjectRules.NameFields[kind]);
        var suffix = Own([SuffixField(kind)]);
        return name == null && suffix == null ? standard
            : standard with { Name = name ?? standard.Name, Suffix = suffix ?? standard.Suffix };
    }

    /// <summary>
    /// The path of the object's icon (its Art field; an upgrade's at level 1): the map's when it sets one, else the
    /// standard object's; empty for a kind without icons.
    /// </summary>
    public string Icon(StandardObject? standard, MapObject? map) => IconOf(standard, map).Path;

    /// <summary>
    /// The icon's path in each graphics mode when the standard object's differs by mode and the map does not set one (the
    /// Priest: <c>BTNPriest</c> in Classic, <c>BTNPriestV1</c> otherwise); null when one path serves every mode.
    /// </summary>
    public IReadOnlyDictionary<GraphicsMode, string>? IconModes(StandardObject? standard, MapObject? map) =>
        IconOf(standard, map).Modes;

    private (string Path, IReadOnlyDictionary<GraphicsMode, string>? Modes) IconOf(StandardObject? standard, MapObject? map)
    {
        var id = kind switch
        {
            ObjectKind.Unit => "uico",
            ObjectKind.Item => "iico",
            ObjectKind.Ability => "aart",
            ObjectKind.Buff => "fart",
            ObjectKind.Upgrade => "gar1",
            _ => null,
        };
        var field = id == null ? null : _data.Field(id);
        if (field == null)
        {
            return ("", null);
        }

        var level = field.PerLevel ? 1 : 0;
        var value = MapValue(field, level, map);
        if (!string.IsNullOrEmpty(value))
        {
            return (value, null);
        }

        return standard == null
            ? ("", null)
            : (StandardValue(field, level, standard), Modes(field, level, standard));
    }

    /// <summary>The object's suffix: the map's when it sets one, be it to none, else the standard object's.</summary>
    public string Suffix(StandardObject? standard, MapObject? map)
    {
        var id = SuffixField(kind);
        var field = id == null ? null : _data.Field(id);
        var value = field == null ? null : MapValue(field, field.PerLevel ? 1 : 0, map);
        return value ?? standard?.Suffix ?? "";
    }

    /// <summary>
    /// The number of levels: the map's level count when it sets one, else the standard object's; else 0. Of more than
    /// <see cref="ObjectRules.MostLevels"/>, only so many are shown and edited.
    /// </summary>
    internal int Levels(StandardObject? standard, MapObject? map)
    {
        var id = LevelField;
        var field = id == null ? null : _data.Field(id);
        if (field == null)
        {
            return 0;
        }

        return LevelsIn(MapValue(field, 0, map) ?? (standard == null ? "" : StandardValue(field, 0, standard)));
    }

    /// <summary>How many variations a doodad or a destructable has, as its field says; 1 for any other object.</summary>
    internal int Variations(StandardObject? standard, MapObject? map)
    {
        var field = ModelVariations.FieldsOf(kind) is { } fields ? _data.Field(fields.Count) : null;
        var text = field == null ? null : MapValue(field, 0, map) ?? (standard == null ? "" : StandardValue(field, 0, standard));
        return text == null ? 1 : Math.Max(LevelsIn(text), 1);
    }

    /// <summary>The number of levels that a level count's text gives an object, as <see cref="Levels"/> counts them.</summary>
    internal static int LevelsIn(string text) => Math.Min(CountIn(text), ObjectRules.MostLevels);

    /// <summary>One field of an object at a level, as <see cref="View"/> shows it.</summary>
    internal FieldView Field(FieldInfo field, int level, StandardObject standard, MapObject? map)
    {
        var standardValue = StandardValue(field, level, standard);
        var mapValue = MapValue(field, level, map);
        var modes = Modes(field, level, standard)?.ToDictionary(
            each => each.Key, each => new ModeValue(each.Value, game.FileNames.Shown(field.Meta, each.Value)));
        var standardNames = game.FileNames.Shown(field.Meta, standardValue);
        return new FieldView(
            field.Id,
            field.Label,
            field.Category,
            field.Sort,
            field.Type,
            field.Choice,
            field.ListOf,
            level,
            mapValue ?? standardValue,
            standardValue,
            mapValue != null,
            field.Skin,
            mapValue == null ? null : WarningOf(field, mapValue),
            modes,
            field.Asset,
            field.Meta,
            field.Pointer,
            field.MaxLength,
            mapValue == null ? standardNames : game.FileNames.Shown(field.Meta, mapValue),
            standardNames);
    }

    /// <summary>
    /// A field as World Editor shows it for an upgrade's effects: Effect N's Base, Mod and Code take the label and type of the effect
    /// that Effect N names (<c>Effect 1 - Attack Dice Bonus - Base</c>, a whole number). Null for one that the effect does not use.
    /// Any other field is as it is.
    /// </summary>
    /// <param name="field">The field.</param>
    /// <param name="effect">Gives the effect of a number.</param>
    internal FieldInfo? OfEffect(FieldInfo field, Func<string, string> effect)
    {
        var (number, dataType) = _data.Effects.Count == 0 ? (null, "")
            : EffectNumber(field.Id, "gba") is { } baseNumber ? (baseNumber, "Base")
            : EffectNumber(field.Id, "gmo") is { } modNumber ? (modNumber, "Mod")
            : EffectNumber(field.Id, "gco") is { } codeNumber ? (codeNumber, "Code")
            : (null, "");
        if (number == null)
        {
            return field;
        }

        return _data.Effects.GetValueOrDefault(effect(number))?.FirstOrDefault(each => each.DataType == dataType) is { } used
            ? field with
            {
                Label = Texts.Get("field.effect", ("number", number), ("label", used.Label)),
                Type = used.Type,
                Choice = used.Choice,
                ListOf = used.ListOf,
                Meta = CamelCaseEnums.NameOf(used.Type),
            }
            : null;
    }

    /// <summary>The field that names an upgrade's effect of a number.</summary>
    internal static string EffectField(string number) => "gef" + number;

    /// <summary>An upgrade's effect of a number (<c>ratd</c>); empty for none.</summary>
    internal string Effect(string number, StandardObject standard, MapObject? map) => _data.Field(EffectField(number)) is { } field
        ? MapValue(field, 0, map) ?? StandardValue(field, 0, standard)
        : "";

    /// <summary>The effect number of an upgrade field <c>prefix</c>N (<c>gba1</c> is 1); null for any other field.</summary>
    private static string? EffectNumber(string id, string prefix) =>
        id.Length == 4 && id.StartsWith(prefix, StringComparison.Ordinal) && char.IsAsciiDigit(id[3]) ? id[3..] : null;

    // The warning for a value the map sets, and that not all levels show when it gives the object too many.
    private string? WarningOf(FieldInfo field, string value)
    {
        var warning = Warning(field, value);
        return IsLevelCount(field.Id) && CountIn(value) > ObjectRules.MostLevels
            ? $"{warning} {Texts.Get("limit.levels", ("limit", Number(ObjectRules.MostLevels)))}".TrimStart()
            : warning;
    }

    private static int CountIn(string text) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var count) && count > 0 ? count : 0;

    /// <summary>
    /// What is wrong with a value the map sets, by the field's rules (World Editor's limits); null when nothing is. A
    /// value past a limit is kept: World Editor allows it too (Shift+Enter). A number below 0 in a field that never
    /// allows one is below a limit of 0.
    /// </summary>
    internal static string? Warning(FieldInfo field, string value)
    {
        var warnings = new List<string>();
        if (field.Type is FieldType.Int or FieldType.Float
            && double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
        {
            var min = field.Min ?? (field.NoNegative ? 0 : null);
            if (field.Max is { } max && number > max)
            {
                warnings.Add(Texts.Get("limit.above", ("limit", Number(max))));
            }

            if (min is { } low && number < low)
            {
                warnings.Add(Texts.Get("limit.below", ("limit", Number(low))));
            }
        }

        if (field.MaxLength is { } length && value.Length > length)
        {
            warnings.Add(Texts.Get("limit.tooLong", ("limit", Number(length))));
        }

        // A list's entries are separated by commas.
        if (field.MaxEntries is { } entries && value.Length > 0 && value.Split(',').Length > entries)
        {
            warnings.Add(Texts.Get("limit.tooMany", ("limit", Number(entries))));
        }

        if (field.Required && value.Length == 0)
        {
            warnings.Add(Texts.Get("limit.empty"));
        }

        return warnings.Count == 0 ? null : string.Join(" ", warnings);
    }

    private static string Number(double number) => number.ToString(CultureInfo.InvariantCulture);

    /// <summary>The map's value of a field (at level 1 for a field of each level), as text; null when it sets none.</summary>
    internal string? MapText(string fieldId, MapObject map)
    {
        var field = _data.Field(fieldId);
        return field == null ? null : MapValue(field, field.PerLevel ? 1 : 0, map);
    }

    // The map's value of a field at a level, shown as text; null when the map has no modification of it. The file the
    // field belongs to (skin or main) is looked at first. A modification matches by field and level, whatever its data
    // pointer.
    private string? MapValue(FieldInfo field, int level, MapObject? map)
    {
        if (map == null)
        {
            return null;
        }

        var mod = map.Find(field.Skin, field.Id, level) ?? map.Find(!field.Skin, field.Id, level);
        return mod == null ? null : Show(mod.Value);
    }

    /// <summary>
    /// The standard value of a field at a level in each graphics mode, under the map's balance set; null when it is the same in all.
    /// </summary>
    internal IReadOnlyDictionary<GraphicsMode, string>? Modes(FieldInfo field, int level, StandardObject standard) =>
        standard.ModesIn(valueSet).GetValueOrDefault(Key(field, level));

    /// <summary>
    /// The standard value of a field at a level, shown as text; empty when the object has none. A real number is
    /// written as a map's is, and a name or a suffix that the data leaves as a <c>WESTRING_</c> key is shown as the tree does.
    /// </summary>
    internal string StandardValue(FieldInfo field, int level, StandardObject standard)
    {
        var text = Standard(standard, Key(field, level)) ?? "";
        if (text.Length == 0 && level > 0 && kind == ObjectKind.Ability && field.Meta != Tooltip)
        {
            text = OfTable(key => Standard(standard, key) is { Length: > 0 } value ? value : null, field.Id, level, standard) ?? "";
        }

        if (field.Store is FieldStore.Real or FieldStore.Unreal
            && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
        {
            return Real(number);
        }

        if (text.StartsWith(KeyPrefix, StringComparison.Ordinal))
        {
            return ObjectRules.NameFields[kind].Contains(field.Id) ? standard.Name : field.Id == SuffixField(kind) ? standard.Suffix : text;
        }

        return text;
    }

    // The map's balance set's value where it has its own (World Editor shows the values the map's data set reads; mdlsvensson,
    // 2026-10-27), else the base tables'. Null when neither has one.
    private string? Standard(StandardObject standard, string key) =>
        (valueSet == null ? null : standard.Sets?.GetValueOrDefault(valueSet)?.GetValueOrDefault(key)) ?? standard.Values.GetValueOrDefault(key);

    // A value of an ability at a level. The game takes those past the last level of its tables from that one.
    private string? OfTable(Func<string, string?> read, string field, int level, StandardObject standard) =>
        Moonwell.GameData.StandardObjects.ValueAt(read, field, Math.Min(level, LastLevel(standard)));

    // The last level that an object's standard values have anything for.
    private int LastLevel(StandardObject standard)
    {
        if (!_lastLevels.TryGetValue(standard.Id, out var last))
        {
            var sets = valueSet == null ? null : standard.Sets?.GetValueOrDefault(valueSet);
            _lastLevels[standard.Id] = last = standard.Values.Keys.Concat(sets?.Keys ?? [])
                .Max(key => key.IndexOf(':') is > 0 and var colon ? int.Parse(key.AsSpan(colon + 1), CultureInfo.InvariantCulture) : 0);
        }

        return last;
    }

    /// <summary>
    /// A modification's value as text; a <c>TRIGSTR_n</c> shows the strings file's text when it has it.
    /// </summary>
    internal string Show(FieldValue value) => value switch
    {
        FieldValue.Int number => number.Value.ToString(CultureInfo.InvariantCulture),
        FieldValue.Real real => Real(real.Value),
        FieldValue.Unreal unreal => Real(unreal.Value),
        FieldValue.Text text => strings.Shown(text.Value),
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null),
    };

    private static string Real(float number) => number.ToString("R", CultureInfo.InvariantCulture);

    /// <summary>The key of a field's standard value: its id, or <c>id:level</c> for a level.</summary>
    internal static string Key(FieldInfo field, int level) =>
        level == 0 ? field.Id : field.Id + ":" + level.ToString(CultureInfo.InvariantCulture);
}
