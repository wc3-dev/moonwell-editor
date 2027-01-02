using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Moonwell.GameData;

namespace MoonwellEditor.Files.Game;

/// <summary>
/// Makes the settings World Editor has a table for (<see cref="SettingData"/>), and the lists it offers for a map's other settings. Which
/// file each standard value is from was found by comparing all of them with what World Editor shows (3.0.1, 2026-12-31).
/// </summary>
/// <param name="tables">The install's tables.</param>
/// <param name="read">
/// Reads a file of the game by its path: of a balance set when that is given, else the installed language's, else the common one. Null when
/// there is none.
/// </param>
internal sealed partial class SettingTables(GameTables tables, Func<string, string?, byte[]?> read)
{
    private const string Misc = "Misc";
    private const string Skin = "CustomSkin";
    private const string Texts = "FrameDef";
    private const string Messages = "Errors";

    // How many characters World Editor's boxes take: a name's, whose limit in the table is a word; and a file's path, which has none.
    private const int NameLength = 2048;
    private const int PathLength = 200;

    // A category of fewer is no category.
    private const int Few = 3;

    // How much of a text of the game is its label.
    private const int LabelLength = 100;

    private static readonly string[] Sets = ["base", "custom_v0", "custom_v1", "melee_v0"];

    // What World Editor shows for those that no file has.
    private static readonly Dictionary<string, string> Unwritten = new(StringComparer.Ordinal)
    {
        ["FoodCeiling"] = "100",
        ["UpkeepUsage"] = "50,80,10000,10000,10000,10000,10000,10000,10000,10000",
        ["UpkeepGoldTax"] = "0.00,0.30,0.60,0.60,0.60,0.60,0.60,0.60,0.60,0.60",
        ["UpkeepLumberTax"] = "0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00,0.00",
    };

    // The numbers of a table of damage are for the types of armor, in this order; those of the ethereal one for the types of attack.
    private static readonly string[] ArmorOrder = ["small", "medium", "large", "fort", "normal", "hero", "divine", "none"];
    private static readonly string[] AttackOrder = ["normal", "pierce", "siege", "spells", "chaos", "magic", "hero"];

    /// <summary>Makes the settings.</summary>
    public SettingData Settings() => new(
        // World Editor has the few texts of the constants in the file itself, whatever the table says, and shows an entry's name as it is.
        Categorized(Rows("units/miscmetadata.slk", Constants()).Select(field => field with { InStrings = false })),
        Categorized(Rows("ui/skinmetadata.slk", Interface())),
        Read("PostProcessingConfig.txt", null).ToDictionary(pair => $"{pair.Key.Section}.{pair.Key.Key}", pair => pair.Value, StringComparer.OrdinalIgnoreCase));

    /// <summary>The lists World Editor offers for the settings, by their keys.</summary>
    public IEnumerable<(string Key, ChoiceList List)> Lists()
    {
        var data = Read("ui/worldeditdata.txt", null);
        yield return (SettingLists.Weather, Listed((tables.Table("terrainart/weather.slk") ?? [])
            .Select(row => (row.Id, Label: Plain(row.Columns.GetValueOrDefault("name", ""))))
            .Where(each => each.Label.Length > 0)
            .OrderBy(each => each.Label, StringComparer.OrdinalIgnoreCase)));
        yield return (SettingLists.SoundEnvironment, Listed((tables.Table("ui/soundinfo/environmentsounds.slk") ?? [])
            .Select(row => (row.Id, Label: Plain(row.Columns.GetValueOrDefault("DisplayText", ""))))
            .Select(each => (each.Id, each.Label.Length > 0 ? each.Label : each.Id))));
        yield return (SettingLists.LoadingScreen, Numbered("LoadingScreens", 1));
        yield return (SettingLists.Sky, Numbered("SkyModels", 1));
        yield return (SettingLists.AmbientSound, Numbered("AmbientSounds", 1));
        yield return (SettingLists.CampaignImage, Listed(Entries("CampaignImages")
            .Where(entry => entry.Parts.Length > 1).Select(entry => (entry.Parts[1], Plain(entry.Parts[0])))));

        // World Editor counts on from one list to the other.
        yield return (SettingLists.CampaignScreen, Listed(new[] { "CampaignScreens", "LoadingScreens" }.SelectMany(Entries)
            .Select((entry, number) => (number.ToString(CultureInfo.InvariantCulture), Plain(entry.Parts.ElementAtOrDefault(1) ?? "")))));
        yield return ("musicFile", Listed(Entries("MusicFiles").Select(entry => entry.Parts[0]).Order(StringComparer.OrdinalIgnoreCase)
            .Select(path => (path, path[(path.LastIndexOf('\\') + 1)..]))));
        yield return ("defenseTable", Types("defenseType", ArmorOrder));
        yield return ("attackTable", Types("attackType", AttackOrder));

        ChoiceList Numbered(string section, int label) => Listed(Entries(section)
            .Select(entry => (entry.Number.ToString(CultureInfo.InvariantCulture), Plain(entry.Parts.ElementAtOrDefault(label) ?? ""))));

        IEnumerable<(int Number, string[] Parts)> Entries(string section) =>
            from pair in data
            where pair.Key.Section.Equals(section, StringComparison.OrdinalIgnoreCase)
            let number = int.TryParse(pair.Key.Key, NumberStyles.None, CultureInfo.InvariantCulture, out var place) ? place : -1
            where number >= 0
            orderby number
            select (number, pair.Value.Split(','));

        ChoiceList Types(string type, string[] order) =>
            Listed(order.Select(value => (value, Plain((tables.Choices(type) ?? []).FirstOrDefault(entry => entry.Text == value)?.Label ?? value))));
    }

    private static ChoiceList Listed(IEnumerable<(string Value, string Label)> entries) =>
        new(false, FieldStore.String, [.. entries.Select(entry => new ChoiceEntry(entry.Value, entry.Label, []))]);

    // The standard values of the constants, by set. A set's own file with the common ones takes the place of the common file.
    private Dictionary<string, Dictionary<(string Section, string Key), string>> Constants() => Sets.ToDictionary(
        set => set,
        set =>
        {
            var own = set == Sets[0] ? null : set;
            var game = own == null ? null : Read("units/miscgame.txt", own);
            return Joined(
                own == null ? null : Read("units/itemfunc.txt", own),
                own == null ? null : Read("units/neutralunitfunc.txt", own),
                game is { Count: > 0 } ? game : Read("units/miscgame.txt", null),
                Read("units/miscdata.txt", null),
                Read("ui/miscdata.txt", null),
                Read("units/itemfunc.txt", null),
                Read("units/itemstrings.txt", null),
                Read("units/neutralunitfunc.txt", null),
                Read("units/neutralunitstrings.txt", null));
        });

    // The standard values of the interface, of which the sets have none. What the skin common to the races does not have is one's own.
    private Dictionary<string, Dictionary<(string Section, string Key), string>> Interface()
    {
        var skins = Read("ui/war3skins.txt", null);
        Dictionary<(string, string), string> SkinOf(string race) => skins.Where(pair => pair.Key.Section.Equals(race, StringComparison.OrdinalIgnoreCase))
            .ToDictionary(pair => (Skin, pair.Key.Key), pair => pair.Value, Keys.Instance);
        return new()
        {
            [Sets[0]] = Joined(
                SkinOf("Default"),
                SkinOf("Human"),
                SkinOf("Orc"),
                SkinOf("NightElf"),
                SkinOf("Undead"),
                FrameTexts("ui/framedef/globalstrings.fdf"),
                FrameTexts("ui/framedef/infopanelstrings.fdf"),
                FrameTexts("ui/framedef/networkstrings.fdf"),
                Read("units/commandstrings.txt", null),
                Read("units/unitglobalstrings.txt", null)),
        };
    }

    // The first of them that has a key counts.
    private static Dictionary<(string Section, string Key), string> Joined(params Dictionary<(string Section, string Key), string>?[] files)
    {
        var all = new Dictionary<(string Section, string Key), string>(Keys.Instance);
        foreach (var (key, value) in files.OfType<Dictionary<(string Section, string Key), string>>().SelectMany(file => file))
        {
            all.TryAdd(key, value);
        }

        return all;
    }

    private IEnumerable<SettingField> Rows(string table, Dictionary<string, Dictionary<(string Section, string Key), string>> values)
    {
        foreach (var row in tables.Table(table) ?? [])
        {
            string Cell(string column) => row.Columns.GetValueOrDefault(column, "").Trim();
            var (section, key, meta) = (Cell("section"), Cell("field"), Cell("type"));
            var common = Of(Sets[0]);
            string Of(string set) => values[set].GetValueOrDefault((section, key)) ?? Unwritten.GetValueOrDefault(key, "");
            var (type, listOf) = meta switch
            {
                "int" => (FieldType.Int, (ListOf?)null),
                "real" or "unreal" => (FieldType.Float, null),
                "bool" => (FieldType.Bool, null),
                "unitList" => (FieldType.ObjectList, Game.ListOf.Unit),
                _ => (FieldType.String, null),
            };
            var number = type is FieldType.Int or FieldType.Float || meta.EndsWith("List", StringComparison.Ordinal) || meta.EndsWith("Table", StringComparison.Ordinal);
            yield return new SettingField(
                section is Misc or Skin ? key : $"{section}.{key}",
                section,
                key,
                Cell("displayName") is var label && label.EndsWith("Default", StringComparison.Ordinal) ? "" : Plain(label),
                section is Texts or Messages ? section : "",
                type,
                meta,
                meta is "defenseTable" or "attackTable" or "musicFile" ? meta : null,
                listOf,
                meta switch
                {
                    "icon" when common.Contains(@"\CommandButtons", StringComparison.OrdinalIgnoreCase) => AssetKind.Icon,
                    "icon" => AssetKind.Texture,
                    "model" => AssetKind.Model,
                    _ => null,
                },
                number ? Number(Cell("minVal")) : null,
                number ? Number(Cell("maxVal")) : null,
                type != FieldType.String || number ? null
                    : Number(Cell("maxVal")) is { } most ? (int)most
                    : Cell("maxVal").Length > 0 ? NameLength
                    : PathLength,
                Cell("stringExt") == "1",
                common,
                values.Keys.Where(set => Of(set) != common).ToDictionary(set => set, Of, StringComparer.Ordinal));
        }

        static double? Number(string text) => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;
    }

    // World Editor has all of them in one list by their labels, many of which start with what they are about.
    private static IReadOnlyList<SettingField> Categorized(IEnumerable<SettingField> rows)
    {
        // Each is there once in the game's tables of today. Were one there twice, the game's data would not be read, and no map open.
        var fields = rows.DistinctBy(field => field.Id, StringComparer.OrdinalIgnoreCase).ToList();
        var starts = fields.Where(field => field.Label.Contains(Dash, StringComparison.Ordinal))
            .Select(field => field.Label[..field.Label.IndexOf(Dash, StringComparison.Ordinal)]).Distinct().ToList();
        var categories = fields.ToDictionary(field => field.Id, field =>
        {
            var start = field.Label.IndexOf(Dash, StringComparison.Ordinal) is > 0 and var at ? field.Label[..at] : field.Label;

            // "Hero XP Gained" and "Hero XP Required" go with "Hero XP".
            return field.Category == Texts ? Files.Texts.Get("settings.texts")
                : field.Category == Messages ? Files.Texts.Get("settings.messages")
                : field.Key.Contains("Revive", StringComparison.Ordinal) || field.Key.Contains("Awaken", StringComparison.Ordinal) ? Files.Texts.Get("settings.revival")
                : starts.Where(other => start.StartsWith(other + " ", StringComparison.Ordinal)).MinBy(other => other.Length)
                ?? (starts.Contains(start) ? start : "");
        });
        var counts = categories.Values.CountBy(category => category).ToDictionary();
        return [.. fields.Select(field =>
        {
            var category = categories[field.Id];
            category = category.Length == 0 || counts[category] < Few ? Files.Texts.Get("settings.general") : category;
            var label = field.Label.StartsWith(category + Dash, StringComparison.Ordinal) ? field.Label[(category.Length + Dash.Length)..] : field.Label;
            return field with { Category = category, Label = label.Length > 0 ? label : Shown(field) };
        })];
    }

    private const string Dash = " - ";

    // World Editor calls a text of the game by what it says.
    private static string Shown(SettingField field)
    {
        var text = Codes().Replace(field.Value, match => match.Value.Equals("|n", StringComparison.OrdinalIgnoreCase) ? " " : "").Trim();
        return text.Length == 0 ? field.Key : text.Length > LabelLength ? text[..LabelLength].TrimEnd() + "..." : text;
    }

    private string Plain(string key)
    {
        var text = tables.Label(key).Trim().Trim('"').Trim();
        return text.StartsWith("WESTRING_", StringComparison.Ordinal) ? "" : text.Replace("&", "", StringComparison.Ordinal);
    }

    private Dictionary<(string Section, string Key), string> Read(string path, string? set)
    {
        var values = new Dictionary<(string Section, string Key), string>(Keys.Instance);
        var section = "";
        foreach (var line in (Text(path, set) ?? "").Split('\n').Select(line => line.TrimEnd('\r')))
        {
            if (line.StartsWith('[') && line.IndexOf(']') is > 0 and var end)
            {
                section = line[1..end];
            }
            else if (!line.StartsWith("//", StringComparison.Ordinal) && line.IndexOf('=') is > 0 and var at)
            {
                var value = line[(at + 1)..];
                var comment = value.IndexOf("\t//", StringComparison.Ordinal);
                values.TryAdd((section, line[..at].Trim()), (comment < 0 ? value : value[..comment]).Trim());
            }
        }

        return values;
    }

    // The texts of a file of frames: NAME "text",
    private Dictionary<(string Section, string Key), string> FrameTexts(string path)
    {
        var values = new Dictionary<(string Section, string Key), string>(Keys.Instance);
        foreach (Match match in FrameText().Matches(Text(path, null) ?? ""))
        {
            values.TryAdd((Texts, match.Groups[1].Value), match.Groups[2].Value);
        }

        return values;
    }

    private string? Text(string path, string? set) => read(path, set) is { } bytes ? Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF') : null;

    [GeneratedRegex("""^\s*(\w+)\s+"((?:[^"\\]|\\.)*)"\s*,""", RegexOptions.Multiline)]
    private static partial Regex FrameText();

    [GeneratedRegex(@"\|c[0-9a-f]{8}|\|r|\|n", RegexOptions.IgnoreCase)]
    private static partial Regex Codes();

    // The game reads sections and keys whatever their case.
    private sealed class Keys : IEqualityComparer<(string Section, string Key)>
    {
        public static readonly Keys Instance = new();

        public bool Equals((string Section, string Key) one, (string Section, string Key) other) =>
            string.Equals(one.Section, other.Section, StringComparison.OrdinalIgnoreCase) && string.Equals(one.Key, other.Key, StringComparison.OrdinalIgnoreCase);

        public int GetHashCode((string Section, string Key) key) => HashCode.Combine(
            StringComparer.OrdinalIgnoreCase.GetHashCode(key.Section), StringComparer.OrdinalIgnoreCase.GetHashCode(key.Key));
    }
}
