using System.Globalization;
using Moonwell.GameData;
using MoonwellObject = Moonwell.GameData.StandardObject;

namespace MoonwellEditor.Files.Game;

/// <summary>
/// Makes the game data with Moonwell's game-data reader (the <c>Moonwell.GameData</c> package), calling it in the order
/// Moonwell's generator does (its <c>GeneratedObjects.Make</c>), and adds what the editor needs that the reader's
/// records lack.
/// </summary>
internal static class Builder
{
    // The name Moonwell gives the field that holds an object's number of levels (alev, glvl).
    private const string LevelCountName = "LevelCount";
    private const string KeyPrefix = "WESTRING_";
    private const string BaseTables = StandardObject.Base;

    // What the column of a field of each level ends with (Dur{level}).
    private const string LevelMark = "{level}";

    // The table World Editor files and sorts the units by (mdlsvensson, 2026-10-27).
    private const string UnitUi = "units/unitui.slk";
    private static readonly string[] UnitUiColumns = ["campaign", "special", "unitClass", "hostilePal", "hiddenInEditor"];

    // The fields each upgrade effect uses, which World Editor labels and shows by the effect an upgrade names.
    private const string UpgradeEffects = "units/upgradeeffectmetadata.slk";

    // Lists World Editor names that uniteditordata.txt does not hold: the tilesets by their letters, in World Editor's
    // order (its names for P, e, R and u read off its screen, 2026-10-27), and the destructable and doodad categories.
    private static readonly (string Value, string Key)[] Tilesets =
    [
        ("*", "WESTRING_LOCALE_ALL"), ("L", "WESTRING_LOCALE_LORDAERON_SUMMER"),
        ("F", "WESTRING_LOCALE_LORDAERON_FALL"), ("W", "WESTRING_LOCALE_LORDAERON_WINTER"),
        ("B", "WESTRING_LOCALE_BARRENS"), ("A", "WESTRING_LOCALE_ASHENVALE"), ("C", "WESTRING_LOCALE_FELWOOD"),
        ("N", "WESTRING_LOCALE_NORTHREND"), ("Y", "WESTRING_LOCALE_CITYSCAPE"), ("V", "WESTRING_LOCALE_VILLAGE"),
        ("Q", "WESTRING_LOCALE_VILLAGEFALL"), ("D", "WESTRING_LOCALE_DUNGEON"), ("G", "WESTRING_LOCALE_DUNGEON2"),
        ("X", "WESTRING_LOCALE_DALARAN"), ("Z", "WESTRING_LOCALE_RUINS"), ("I", "WESTRING_LOCALE_ICECROWN"),
        ("O", "WESTRING_LOCALE_OUTLAND"), ("K", "WESTRING_LOCALE_BLACKCITADEL"), ("J", "WESTRING_LOCALE_DALARANRUINS"),
        ("P", "WESTRING_LOCALE_CITYSCAPE_RUINS"), ("e", "WESTRING_LOCALE_LORDAERON_CAPITAL"),
        ("R", "WESTRING_LOCALE_LORDAERON_CAPITAL_RUINS"), ("u", "WESTRING_LOCALE_UNDERCITY"),
    ];

    private static readonly (string Value, string Key)[] DestructableCategories =
    [
        ("D", "WESTRING_DTYPE_DESTRUCTABLE"), ("P", "WESTRING_DTYPE_PATHING"), ("B", "WESTRING_DTYPE_BRIDGE"),
    ];

    private static readonly (string Value, string Key)[] DoodadCategories =
    [
        ("O", "WESTRING_DTYPE_PROPS"), ("S", "WESTRING_DTYPE_STRUCTURES"), ("W", "WESTRING_DTYPE_WATER"),
        ("C", "WESTRING_DTYPE_CLIFF"), ("E", "WESTRING_DTYPE_ENVIRONMENT"), ("Z", "WESTRING_DTYPE_CINEMATIC"),
    ];

    // The metadata types the editor gives a list of its own (above), as a choice.
    private static readonly string[] OwnLists = ["tilesetList", "destructableCategory", "doodadCategory"];

    /// <summary>
    /// Makes the game data from the tables, with the rows of the two tables Moonwell's records do not use
    /// (<see cref="UnitUi"/>, <see cref="UpgradeEffects"/>).
    /// </summary>
    /// <param name="tables">The install's tables.</param>
    /// <param name="source">The install's folder.</param>
    /// <param name="read">Reads a file of the game, as <see cref="SettingTables"/> has it.</param>
    public static GameData Build(GameTables tables, string source, Func<string, string?, byte[]?> read)
    {
        var listed = Listed(tables);
        var fieldsOf = new Dictionary<Kind, IReadOnlyList<Field>>();
        var objectsOf = new Dictionary<Kind, IReadOnlyList<MoonwellObject>>();
        foreach (var kind in Enum.GetValues<Kind>())
        {
            fieldsOf[kind] = Fields.Of(tables, kind, null, listed);
            objectsOf[kind] = StandardObjects.Of(tables, kind, fieldsOf[kind]);
        }

        // A bit the game's own data uses is one of its type's values, and a negative it holds is allowed (as Moonwell).
        var kindsOf = fieldsOf.Keys.Select(kind => (fieldsOf[kind], objectsOf[kind])).ToList();
        var choices = Choices.WithStandardBits(listed, kindsOf);
        var lists = new SortedDictionary<string, ChoiceList>(StringComparer.Ordinal)
        {
            [SettingLists.Tilesets] = OwnList(tables, true, Tilesets),
            ["destructableCategory"] = OwnList(tables, false, DestructableCategories),
            ["doodadCategory"] = OwnList(tables, false, DoodadCategories),
        };
        foreach (var (type, choice) in choices)
        {
            lists.TryAdd(type, ChoiceListOf(choice));
        }

        var kinds = new Dictionary<Kind, KindData>();
        foreach (var kind in Enum.GetValues<Kind>())
        {
            var fields = Fields.WithStandardNegatives(fieldsOf[kind], objectsOf[kind])
                .Select(field => field.Choice == null ? field : field with { Choice = choices[field.Choice.Type] })
                .ToList();
            kinds[kind] = KindDataOf(
                tables,
                kind,
                fields,
                objectsOf[kind],
                kind == Kind.Unit ? UnitUiOf(tables.Table(UnitUi)) : [],
                kind == Kind.Upgrade ? EffectsOf(tables, tables.Table(UpgradeEffects), lists) : null);
        }

        lists[OfferedLists.Shadow] = OfferedLists.Shadows(kinds[Kind.Unit], kinds[Kind.Destructable]);
        if (tables.Table(OfferedLists.SplatTable) is { } splats)
        {
            lists[OfferedLists.Splat] = OfferedLists.Splats(splats, tables.Label);
        }

        var settings = new SettingTables(tables, read);
        foreach (var (key, list) in settings.Lists())
        {
            lists.TryAdd(key, list);
        }

        return new GameData(source, tables.Build?.Version, kinds, lists, settings.Settings());
    }

    /// <summary>
    /// The lists World Editor offers for the types of the fields, and for those that only an upgrade's effects have. Moonwell
    /// (<c>Choices.All</c>) names each value by the letters A to Z of its label, and cannot name those of a game in another alphabet.
    /// The editor needs no names, so the values get their labels here, and made-up ones there.
    /// </summary>
    private static Dictionary<string, ChoiceType> Listed(GameTables tables)
    {
        var listed = new Dictionary<string, ChoiceType>(StringComparer.Ordinal);
        foreach (var kind in Enum.GetValues<Kind>())
        {
            var types = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var row in tables.Meta(kind))
            {
                types[row.Id] = Cell(row, "type");
            }

            foreach (var field in Fields.Of(tables, kind, null, listed))
            {
                Add(types[field.Id], field.Store);
            }
        }

        foreach (var row in tables.Table(UpgradeEffects) ?? [])
        {
            Add(Cell(row, "type"), "int");
        }

        return listed;

        void Add(string type, string store)
        {
            if (listed.ContainsKey(type) || tables.Choices(type) is not { } entries)
            {
                return;
            }

            var made = Choices.Make(
                type, store, [.. entries.Select((entry, place) => entry with { Label = $"Value{place}" })], label => label);
            listed[type] = made with
            {
                Members = [.. made.Members.Zip(entries, (member, entry) => member with { Label = ChoiceLabel(tables, entry.Label) })],
            };
        }
    }

    // World Editor's text for a value of a list: one can name another key (that of AGI is WESTRING_AGILITY), and has a mark for the
    // key that chooses it, some after the text without it ("Air, &Air").
    private static string ChoiceLabel(GameTables tables, string key)
    {
        var text = tables.Label(tables.Label(key));
        var comma = text.IndexOf(", ", StringComparison.Ordinal);
        var plain = comma > 0 && text.IndexOf('&', comma) > 0 ? text[..comma] : text.Replace("&", "", StringComparison.Ordinal);
        return plain.StartsWith(KeyPrefix, StringComparison.Ordinal) ? "" : plain;
    }

    private static KindData KindDataOf(
        GameTables tables,
        Kind kind,
        IReadOnlyList<Field> fields,
        IReadOnlyList<MoonwellObject> objects,
        Dictionary<string, Dictionary<string, string>> unitUi,
        IReadOnlyDictionary<string, IReadOnlyList<UpgradeEffectField>>? effects)
    {
        var meta = new Dictionary<string, MetaRow>(StringComparer.Ordinal);
        foreach (var row in tables.Meta(kind))
        {
            meta[row.Id] = row;
        }

        var infos = fields.Select(field => Info(field, meta[field.Id])).ToList();
        var levelField = fields.FirstOrDefault(field => field.Name == LevelCountName)?.Id;
        var infoOf = infos.ToDictionary(info => info.Id, StringComparer.Ordinal);
        var baseTable = tables.Objects(kind, null);
        var baseRows = Index(baseTable);
        var places = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var place = 0; place < baseTable.Count; place++)
        {
            places.TryAdd(baseTable[place].Id, place);
        }

        // Those that the table of the abilities has a number in for each level.
        var leveled = fields.Where(field => field.Column.EndsWith(LevelMark, StringComparison.Ordinal))
            .ToLookup(field => field.Column[..^LevelMark.Length], field => infoOf[field.Id], StringComparer.OrdinalIgnoreCase);
        var numbered = leveled.Where(column => column.Any(info => info.Type is FieldType.Int or FieldType.Float)).ToList();

        var texts = new SetTexts([.. fields.Where(field => Cell(meta[field.Id], "slk") == "Profile")]);
        var setRows = new Dictionary<string, Dictionary<string, ObjectRows>>(StringComparer.Ordinal);
        var result = new List<StandardObject>(objects.Count);
        for (var index = 0; index < objects.Count; index++)
        {
            var obj = objects[index];
            var rows = PrimaryRows(tables, kind, obj, baseRows, setRows);
            var standard = WithSetTexts(
                Object(tables, kind, obj, rows, infoOf, unitUi.GetValueOrDefault(obj.Id)), obj, kind, infoOf, texts, rows, levelField);
            result.Add(standard with
            {
                Row = places.TryGetValue(obj.Id, out var place) ? place : baseTable.Count + index,
                OtherNumbers = kind == Kind.Ability
                    ? OtherNumbers(standard, rows, numbered, tables.Sets.Select(set => (set, RowsIn(tables, kind, set, setRows).GetValueOrDefault(obj.Id))))
                    : null,
            });
        }

        return new KindData(kind, levelField, infos, result, effects);
    }

    private static FieldInfo Info(Field field, MetaRow meta)
    {
        // An ability's Effects (aeff) hold effect ids, which are buffs of the buff table (Xclf), as its Buffs (abuf)
        // hold buff ids; Moonwell's reader types only buffList as a list, so the editor types effectList the same.
        // A unit's Normal Skin and Hero Skin (abilitySkinList) hold ability ids too, which World Editor shows by name.
        var metaType = Cell(meta, "type");
        var effects = metaType == "effectList";
        var skins = metaType == "abilitySkinList";
        var ownList = field.Choice == null && OwnLists.Contains(metaType);
        var type = effects || skins ? FieldType.ObjectList
            : ownList ? FieldType.Choice
            : Enum.Parse<FieldType>(field.Type.ToString());
        var label = field.Rules.Label ?? field.Name;
        return new FieldInfo(
            Id: field.Id,
            Label: label,
            Category: Cell(meta, "category"),
            Sort: Cell(meta, "sort"),
            Type: type,
            Store: StoreOf(field.Store),
            ListOf: effects ? ListOf.Buff
                : skins ? ListOf.Ability
                : field.ListOf == null ? null
                : Enum.Parse<ListOf>(field.ListOf, true),
            PerLevel: field.PerLevel,
            Pointer: field.DataPointer,
            Skin: field.Skin,
            Specific: field.Specific,
            NotSpecific: field.NotSpecific,
            ForUnit: field.ForUnit,
            ForHero: field.ForHero,
            ForBuilding: field.ForBuilding,
            Min: field.Rules.Min,
            Max: field.Rules.Max,
            MaxLength: field.Rules.MaxLength ?? TextSize(meta),
            MaxEntries: field.Rules.MaxEntries,
            Required: field.Rules.Required,
            NoNegative: field.Rules.NoNegative,
            Choice: ownList || OfferedLists.Has(metaType) ? metaType : field.Choice?.Type,
            Asset: metaType switch
            {
                "icon" => AssetKind.Icon,
                "model" or "modelList" => AssetKind.Model,
                "texture" => AssetKind.Texture,
                _ => null,
            },
            Meta: metaType);
    }

    /// <summary>
    /// The rows Moonwell read the object's values from: the base tables', or for an object the base tables lack, the
    /// first balance set's it exists in.
    /// </summary>
    private static ObjectRows PrimaryRows(
        GameTables tables,
        Kind kind,
        MoonwellObject obj,
        Dictionary<string, ObjectRows> baseRows,
        Dictionary<string, Dictionary<string, ObjectRows>> setRows)
    {
        if (!obj.MissingFrom.Contains(BaseTables))
        {
            return baseRows[obj.Id];
        }

        return RowsIn(tables, kind, tables.Sets.First(name => !obj.MissingFrom.Contains(name)), setRows)[obj.Id];
    }

    // The rows of a balance set, which are read once.
    private static Dictionary<string, ObjectRows> RowsIn(
        GameTables tables, Kind kind, string set, Dictionary<string, Dictionary<string, ObjectRows>> setRows)
    {
        if (!setRows.TryGetValue(set, out var rows))
        {
            setRows[set] = rows = Index(tables.Objects(kind, set));
        }

        return rows;
    }

    /// <summary>The numbers of an ability's rows that it has no field for (<see cref="StandardObject.OtherNumbers"/>).</summary>
    /// <param name="standard">The ability.</param>
    /// <param name="rows">The rows its values are from.</param>
    /// <param name="columns">The columns with a number for each level, each with the fields that show it.</param>
    /// <param name="sets">Its rows in each balance set; null where it has none.</param>
    private static Dictionary<string, IReadOnlyDictionary<string, string>>? OtherNumbers(
        StandardObject standard,
        ObjectRows rows,
        IReadOnlyList<IGrouping<string, FieldInfo>> columns,
        IEnumerable<(string Name, ObjectRows? Rows)> sets)
    {
        var others = columns.Where(column => !column.Any(field => KindData.Applies(ObjectKind.Ability, field, standard)))
            .Select(column => column.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var ofBase = Of(rows);
        var numbers = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal) { [BaseTables] = ofBase };
        foreach (var (set, own) in sets)
        {
            if (own != null && Of(own) is var ofSet && !ofSet.SequenceEqual(ofBase))
            {
                numbers[set] = ofSet;
            }
        }

        return numbers.Values.Any(each => each.Count > 0) ? numbers : null;

        SortedDictionary<string, string> Of(ObjectRows rows)
        {
            var found = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (var (key, text) in rows.Values)
            {
                var level = key.AsSpan().TrimEnd("0123456789").Length;
                if (level < key.Length && others.TryGetValue(key[..level], out var column)
                    && float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                {
                    found[$"{column}:{key[level..]}"] = text;
                }
            }

            return found;
        }
    }

    private static StandardObject Object(
        GameTables tables,
        Kind kind,
        MoonwellObject obj,
        ObjectRows rows,
        Dictionary<string, FieldInfo> infos,
        Dictionary<string, string>? ui)
    {
        // World Editor files a unit by unitui.slk's own campaign and special, which the skin text may contradict (it
        // gives the High Elf Archmage, Haah, campaign 0 against the table's 1).
        var campaign = ui?.GetValueOrDefault("campaign") is { } inTable ? inTable == "1" : obj.Campaign;
        var standard = new StandardObject(
            Id: obj.Id,
            Name: NameOf(tables, obj, rows, campaign),
            // Moonwell's suffix is the one World Editor shows: the comma list's first entry, its bracket closed (nvr0's
            // "(ruined, two story)" is "(ruined)"; mdlsvensson, 2026-10-28), an upgrade's first level's, none for a doodad.
            Suffix: obj.EditorSuffix,
            Race: obj.Race,
            Campaign: campaign,
            Hero: obj.IsHero,
            Building: obj.Building,
            Special: (ui?.GetValueOrDefault("special") ?? Clean(Read(rows, "special"))) == "1",
            Category: CategoryOf(kind, rows, ui),
            Hidden: IsHidden(kind, rows, ui),
            Code: obj.Code,
            Values: obj.Values,
            Modes: new Dictionary<string, IReadOnlyDictionary<GraphicsMode, string>>(),
            Sets: obj.Sets,
            MissingFrom: obj.MissingFrom,
            // It files a unit of no playable race by its hostilePal, Neutral Hostile or Passive (its screens, 2026-10-27).
            Hostile: kind == Kind.Unit && ui?.GetValueOrDefault("hostilePal") == "1",
            Sort: SortOf(kind, rows),
            Version: Clean(Read(rows, "version")) ?? "",
            Own: obj.Own);
        return standard with { Modes = Modes(obj, standard, kind, infos) };
    }

    /// <summary>
    /// The object with what each set says otherwise than the base tables: the values of its own tables, the texts that the common
    /// files have for it (<see cref="SetTexts"/>), and which of its values differ between the graphics modes.
    /// </summary>
    private static StandardObject WithSetTexts(
        StandardObject standard,
        MoonwellObject obj,
        Kind kind,
        Dictionary<string, FieldInfo> infos,
        SetTexts texts,
        ObjectRows rows,
        string? levelField)
    {
        var sets = obj.Sets.ToDictionary(set => set.Key, set => new Dictionary<string, string>(set.Value, StringComparer.Ordinal));

        // A set can have more levels than the base tables. Where it has fewer, a map can add levels, which take the set's texts too.
        var levels = KindData.Levels(levelField, standard);
        var ofTexts = texts.Of(rows, set => Math.Max(levels, KindData.Levels(levelField, standard, sets.GetValueOrDefault(set))));
        if (ofTexts.ContainsKey(StandardObject.MeleeFrozenThrone))
        {
            sets[StandardObject.MeleeFrozenThrone] = [];
        }

        var setModes = new Dictionary<string, IReadOnlyDictionary<string, IReadOnlyDictionary<GraphicsMode, string>>>(StringComparer.Ordinal);
        foreach (var (set, values) in sets)
        {
            // Moonwell says which values of a set differ by mode, but not how: they are the base tables' then. One that the set has
            // for itself is the same in every mode.
            var listed = obj.SetModes.GetValueOrDefault(set);
            var modes = standard.Modes
                .Where(mode => listed?.Contains(mode.Key) != false && !values.ContainsKey(mode.Key))
                .ToDictionary(StringComparer.Ordinal);
            foreach (var (key, byMode) in ofTexts.GetValueOrDefault(set) ?? [])
            {
                if (!KindData.Applies(kind, infos[key.Split(':')[0]], standard))
                {
                    continue;
                }

                var value = byMode[GraphicsMode.De];
                if (value == standard.Values.GetValueOrDefault(key, ""))
                {
                    values.Remove(key);
                }
                else
                {
                    values[key] = value;
                }

                modes.Remove(key);
                if (byMode.Values.Distinct().Count() > 1)
                {
                    modes[key] = byMode;
                }
            }

            if (modes.Count != standard.Modes.Count || modes.Any(mode => standard.Modes.GetValueOrDefault(mode.Key) != mode.Value))
            {
                setModes[set] = modes;
            }
        }

        return standard with
        {
            Sets = sets.ToDictionary(set => set.Key, IReadOnlyDictionary<string, string> (set) => set.Value, StringComparer.Ordinal),
            SetModes = setModes,
        };
    }

    // World Editor shows a campaign hero by its proper name (Haah, the High Elf Archmage, as Kelen the Seeker).
    private static string NameOf(GameTables tables, MoonwellObject obj, ObjectRows rows, bool campaign)
    {
        var properName = Clean(Read(rows, "Propernames"))?.Split(',')[0].Trim();
        return campaign && obj.IsHero && !string.IsNullOrEmpty(properName) ? Resolved(tables, properName) : obj.Name;
    }

    // What the object is filed by in its kind's tree. A folder's units are listed by their unitClass (HUnit01, HUnit02...), the
    // classic order (mdlsvensson, 2026-10-27).
    private static string CategoryOf(Kind kind, ObjectRows rows, Dictionary<string, string>? ui)
    {
        var column = kind switch
        {
            Kind.Item => "class",
            Kind.Destructable or Kind.Doodad => "category",
            Kind.Ability => "sort",
            Kind.Buff => "isEffect",
            _ => null,
        };
        return kind == Kind.Unit ? ui?.GetValueOrDefault("unitClass") ?? ""
            : column == null ? ""
            : Clean(Read(rows, column)) ?? "";
    }

    // World Editor leaves out the abilities whose useInEditor is 0 and the units whose hiddenInEditor is 1 (the Shoveler and Sammy's
    // cube; its screens, 2026-10-27).
    private static bool IsHidden(Kind kind, ObjectRows rows, Dictionary<string, string>? ui) => kind switch
    {
        Kind.Ability => Clean(Read(rows, "useInEditor")) == "0",
        Kind.Unit => ui?.GetValueOrDefault("hiddenInEditor") == "1",
        _ => false,
    };

    // World Editor lists a buff folder by sort (hero, then unit) and a destructable or doodad folder by doodClass before the names
    // (its screens, 2026-10-27). Kept as written: a doodClass of _ (most of them) comes after A and B.
    private static string SortOf(Kind kind, ObjectRows rows)
    {
        var column = kind switch
        {
            Kind.Buff => "sort",
            Kind.Destructable or Kind.Doodad => "doodClass",
            _ => null,
        };
        return column == null ? "" : Read(rows, column)?.Trim() ?? "";
    }

    /// <summary>
    /// Moonwell's values per graphics mode (<see cref="MoonwellObject.Modes"/>), of the fields that apply to the object
    /// by <see cref="KindData.Applies(Kind, FieldInfo, StandardObject)"/>.
    /// </summary>
    private static Dictionary<string, IReadOnlyDictionary<GraphicsMode, string>> Modes(
        MoonwellObject obj,
        StandardObject standard,
        Kind kind,
        Dictionary<string, FieldInfo> infos)
    {
        var modes = new Dictionary<string, IReadOnlyDictionary<GraphicsMode, string>>(StringComparer.Ordinal);
        foreach (var (key, values) in obj.Modes)
        {
            // A key is the field's id, or id:level for a field of each level (aart:1).
            var colon = key.IndexOf(':');
            if (infos.TryGetValue(colon < 0 ? key : key.Substring(0, colon), out var info)
                && KindData.Applies(kind, info, standard))
            {
                modes[key] = Enum.GetValues<GraphicsMode>().ToDictionary(mode => mode, mode => values[mode.Key()]);
            }
        }

        return modes;
    }

    /// <summary>
    /// The <see cref="UnitUiColumns"/> of each unit in the base <c>unitui.slk</c>, as the table writes them (a cell it
    /// leaves empty is absent); empty when the tables have no such table.
    /// </summary>
    private static Dictionary<string, Dictionary<string, string>> UnitUiOf(IReadOnlyList<MetaRow>? table)
    {
        var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        foreach (var row in table ?? [])
        {
            var cells = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var name in UnitUiColumns)
            {
                // The class is kept as written: a class of one space (Garek's) comes before HHero01, as World Editor
                // lists them.
                var cell = row.Columns.GetValueOrDefault(name);
                if ((name == "unitClass" ? cell : Clean(cell)) is { Length: > 0 } value)
                {
                    cells[name] = value;
                }
            }

            result[row.Id] = cells;
        }

        return result;
    }

    private static FieldStore StoreOf(string store) => Enum.Parse<FieldStore>(store, true);

    private static ChoiceList ChoiceListOf(ChoiceType choice) => new(
        choice.Flags,
        StoreOf(choice.Store),
        [
            .. choice.Members.Select(member => new ChoiceEntry(
                member.Text,
                LabelOf(member),
                member.Alternates,
                Hidden: member.Name.StartsWith("Unlisted", StringComparison.Ordinal))),
        ]);

    /// <summary>A list the editor makes itself, its labels from the World Editor strings.</summary>
    private static ChoiceList OwnList(GameTables tables, bool flags, (string Value, string Key)[] entries) =>
        new(flags, FieldStore.String, entries.Select(entry => new ChoiceEntry(entry.Value, tables.Label(entry.Key), [])).ToList());

    /// <summary>
    /// The fields each upgrade effect uses, from <see cref="UpgradeEffects"/>: their data type, World Editor's label,
    /// and how they are typed (a whole number, a real, a choice of <paramref name="lists"/>, an ability or a unit).
    /// Empty when the tables have no such table.
    /// </summary>
    private static Dictionary<string, IReadOnlyList<UpgradeEffectField>> EffectsOf(
        GameTables tables,
        IReadOnlyList<MetaRow>? effects,
        IReadOnlyDictionary<string, ChoiceList> lists)
    {
        var found = new Dictionary<string, List<UpgradeEffectField>>(StringComparer.Ordinal);
        foreach (var row in effects ?? [])
        {
            if (Cell(row, "effectID") is not { Length: > 0 } effect || Cell(row, "dataType") is not { Length: > 0 } dataType)
            {
                continue;
            }

            var metaType = Cell(row, "type");
            var (type, choice, listOf) = metaType switch
            {
                "int" => (FieldType.Int, (string?)null, (ListOf?)null),
                "real" or "unreal" => (FieldType.Float, null, null),
                "abilCode" => (FieldType.ObjectRef, null, ListOf.Ability),
                "unitCode" => (FieldType.ObjectRef, null, ListOf.Unit),
                _ when lists.ContainsKey(metaType) => (FieldType.Choice, metaType, null),
                _ => (FieldType.Int, null, null),
            };
            var label = tables.Label(Cell(row, "displayName"));
            if (!found.TryGetValue(effect, out var fields))
            {
                found[effect] = fields = [];
            }

            fields.Add(new UpgradeEffectField(dataType, label, type, choice, listOf));
        }

        return found.ToDictionary(
            pair => pair.Key, IReadOnlyList<UpgradeEffectField> (pair) => pair.Value, StringComparer.Ordinal);
    }

    private static Dictionary<string, ObjectRows> Index(IReadOnlyList<ObjectRows> rows)
    {
        var index = new Dictionary<string, ObjectRows>(StringComparer.Ordinal);
        foreach (var row in rows)
        {
            index[row.Id] = row;
        }

        return index;
    }

    /// <summary>
    /// The label of a <c>WESTRING_</c> key, or the empty string when the tables have none; any other text as it is.
    /// </summary>
    private static string Resolved(GameTables tables, string text)
    {
        var label = tables.Label(text);
        return label == text && text.StartsWith(KeyPrefix, StringComparison.Ordinal) ? "" : label;
    }

    /// <summary>A choice value's label, or its text when the tables have no label for it.</summary>
    private static string LabelOf(ChoiceMember member) => member.Label.Length > 0 ? member.Label : member.Text;

    /// <summary>
    /// The most characters World Editor's box takes for a tooltip, whose metadata names a text size: 2048 for a tooltip
    /// (<c>TTDesc</c>: Basic, Revive, Awaken, Normal, Turn Off, Learn), 8191 for an extended one (<c>TTUber</c>)
    /// (measured there, 2026-10-29). Null for any other field: other texts of <c>TTDesc</c> (a model file, a description) and a
    /// name's <c>TTName</c> were not measured. A tooltip is told by its column (<c>Tip</c>, <c>Revivetip</c>), as its label is in the
    /// language of the game.
    /// </summary>
    private static int? TextSize(MetaRow meta) =>
        Cell(meta, "type") != "string" || !Cell(meta, "field").EndsWith("tip", StringComparison.OrdinalIgnoreCase) ? null
        : Cell(meta, "maxVal") switch
        {
            "TTDesc" => 2048,
            "TTUber" => 8191,
            _ => null,
        };

    private static string Cell(MetaRow meta, string column) =>
        meta.Columns.TryGetValue(column, out var value) ? value.Trim() : "";

    /// <summary>
    /// The value of a key in the object's rows as Moonwell reads its values (Definitive Edition's reading): the key's
    /// <c>:de</c> value, else its <c>:hd</c> value, else its own; a key is looked up as spelled and, failing that,
    /// without regard to case when one key matches. Null for none.
    /// </summary>
    private static string? Read(ObjectRows rows, string key)
    {
        foreach (var spelling in (string[])[key + ":de", key + ":hd", key])
        {
            if (rows.Values.TryGetValue(spelling, out var value))
            {
                return value;
            }

            var matches = rows.Values.Where(pair => string.Equals(pair.Key, spelling, StringComparison.OrdinalIgnoreCase))
                .Take(2)
                .ToList();
            if (matches.Count == 1)
            {
                return matches[0].Value;
            }
        }

        return null;
    }

    /// <summary>A cell's value, trimmed: null when empty or a table's placeholder <c>-</c> or <c>_</c>.</summary>
    private static string? Clean(string? cell)
    {
        var value = cell?.Trim();
        return string.IsNullOrEmpty(value) || value == "-" || value == "_" ? null : value;
    }
}
