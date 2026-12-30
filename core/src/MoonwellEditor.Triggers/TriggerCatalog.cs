using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.MapScript;
using War3Net.Build.Script;

namespace MoonwellEditor.Triggers;

/// <summary>
/// The functions a trigger can use and the values they take, from the game's <c>UI\TriggerData.txt</c>, with World Editor's
/// texts. A map's triggers can only be read with it, as only it says how many arguments a function has.
/// </summary>
public sealed partial class TriggerCatalog
{
    // The type of nearly every text a parameter holds. World Editor treats it as a string, which the game's file does not say.
    private const string AnyText = "StringExt";

    private readonly Dictionary<(FunctionKind, string), CatalogFunction> _functions;
    private readonly Dictionary<string, CatalogPreset> _presets;
    private readonly ILookup<string, Choice> _named;
    private readonly Dictionary<string, CatalogType> _types;
    private readonly Dictionary<string, string> _texts;
    private readonly Lazy<ScriptTypes> _scriptTypes;
    private readonly Lazy<Dictionary<CatalogFunction, FunctionWords>> _words;

    /// <summary>Reads it.</summary>
    /// <param name="read">Gives a file of the game by its path; null when the game has none.</param>
    /// <exception cref="RefusedException"><see cref="TriggersError.NoCatalog"/>: the game has no such list.</exception>
    public TriggerCatalog(Func<string, byte[]?> read)
        : this(read, ai: false)
    {
    }

    private TriggerCatalog(Func<string, byte[]?> read, bool ai)
    {
        var file = FileOf(@"UI\TriggerData.txt");
        List<CatalogEntry> ofAi = ai ? [.. FileOf(@"UI\AIEditorData.txt").Section("AIFunctions")] : [];

        // One that both files have is the AI's.
        file.PutFirst(CatalogFile.FunctionSections[FunctionKind.Call], ofAi);

        ForWar3Net = file.ForWar3Net();
        _texts = GameText.Strings(read(@"UI\WorldEditStrings.txt"));
        foreach (var (key, text) in GameText.Strings(read(@"UI\WorldEditGameStrings.txt")))
        {
            _texts.TryAdd(key, text);
        }

        Categories = [.. file.Section("TriggerCategories").Select(Category)];
        var defaults = file.Section("TriggerTypeDefaults").ToDictionary(entry => entry.Key, entry => entry.Value(0, 2));
        Types = [.. file.Section("TriggerTypes").Select(entry => new CatalogType(
            entry.Key,
            Label(entry.Value(3, 7)),
            entry.Value(1, 7) == "1",
            entry.Value(4, 7) is { Length: > 0 } made ? made : null,
            entry.Key == AnyText || entry.Value(6, 7) == "1",
            defaults.GetValueOrDefault(entry.Key),
            entry.Value(5, 7).Length > 0))];
        Presets = [.. file.Section("TriggerParams").Select(entry => new CatalogPreset(
            entry.Key, entry.Value(1, 4), Label(entry.Value(3, 4)), entry.Value(2, 4)))];

        var hints = GameText.Strings(read(@"UI\TriggerStrings.txt"));
        var categories = Categories.ToDictionary(category => category.Key);
        Functions = [.. CatalogFile.FunctionSections.SelectMany(each => file.Section(each.Value).Select(entry => new CatalogFunction(
            entry.Key,
            each.Key,
            categories.GetValueOrDefault(entry.Field("Category")),
            Label(entry.Field("DisplayName")),
            Sentence(entry.Field("Parameters"), Label(entry.Field("DisplayName"))),
            entry.Arguments(each.Key),
            [.. entry.Field("Defaults").Split(',').Select(value => value.Trim()).Select(value => value == "_" ? "" : value)],
            each.Key == FunctionKind.Call ? entry.Value(2, 4) : "",
            each.Key == FunctionKind.Call && entry.Value(1, 4) != "0",
            entry.Field("ScriptName") is { Length: > 0 } name ? name.Trim() : entry.Key,
            hints.GetValueOrDefault(entry.Key + "Hint", ""),
            !ai || entry.Field("UseWithAI") == "1" || ofAi.Contains(entry),
            Limits(entry.Field("Limits")))))];

        FunctionsByTitle = [.. Functions.OrderBy(function => function.FullTitle, StringComparer.InvariantCultureIgnoreCase)];
        _functions = Functions.ToDictionary(function => (function.Kind, function.Name));
        _presets = Presets.ToDictionary(preset => preset.Key);
        _named = Presets.ToLookup(preset => preset.Type, preset => new Choice(preset.Key, preset.Title));
        _types = Types.ToDictionary(type => type.Key);
        _scriptTypes = new Lazy<ScriptTypes>(() => ScriptTypes.Read(TextOf(@"scripts\common.j"), TextOf(@"scripts\Blizzard.j")));
        _words = new Lazy<Dictionary<CatalogFunction, FunctionWords>>(() =>
            Functions.ToDictionary<CatalogFunction, CatalogFunction, FunctionWords>(
                function => function, function => new FunctionWords(function), ReferenceEqualityComparer.Instance));
        View = ViewMaker.Catalog(this);

        CatalogFile FileOf(string path) => new(TextOf(path)
            ?? throw new RefusedException(TriggersError.NoCatalog, Texts.Get("trigger.noCatalog", ("name", path))));

        string? TextOf(string path) => read(path) is { } bytes ? Encoding.UTF8.GetString(bytes) : null;
    }

    /// <summary>
    /// The functions that the condition of an AI can use: those in the game's <c>UI\AIEditorData.txt</c>, and the few of a trigger that
    /// the game's file marks for it. The others of a trigger are there for what else an AI's file can have.
    /// </summary>
    /// <param name="read">Gives a file of the game by its path; null when the game has none.</param>
    /// <exception cref="RefusedException"><see cref="TriggersError.NoCatalog"/>: the game has no such list.</exception>
    public static TriggerCatalog ForAi(Func<string, byte[]?> read) => new(read, ai: true);

    /// <summary>The categories of functions, in the game's order.</summary>
    public IReadOnlyList<FunctionCategory> Categories { get; }

    /// <summary>What the page shows of it.</summary>
    public CatalogView View { get; }

    /// <summary>The types, in the game's order, which is that of World Editor's Variables dialog.</summary>
    internal IReadOnlyList<CatalogType> Types { get; }

    /// <summary>The named values, in the game's order.</summary>
    internal IReadOnlyList<CatalogPreset> Presets { get; }

    /// <summary>The functions: events, conditions, actions, then calls, each in the game's order.</summary>
    internal IReadOnlyList<CatalogFunction> Functions { get; }

    /// <summary>The functions as a list shows them.</summary>
    internal IReadOnlyList<CatalogFunction> FunctionsByTitle { get; }

    /// <summary>What War3Net reads a map's triggers with.</summary>
    internal TriggerData ForWar3Net { get; }

    /// <summary>The types of the game's script functions and variables.</summary>
    internal ScriptTypes ScriptTypes => _scriptTypes.Value;

    /// <summary>A function; null when the game has none of that kind and name.</summary>
    internal CatalogFunction? Function(FunctionKind kind, string name) => _functions.GetValueOrDefault((kind, name));

    /// <summary>The words that a typed line names a function by.</summary>
    internal FunctionWords WordsOf(CatalogFunction function) => _words.Value[function];

    /// <summary>A named value; null when the game has none of that key.</summary>
    internal CatalogPreset? Preset(string key) => _presets.GetValueOrDefault(key);

    /// <summary>
    /// The values a type has names for. Those of yes and no are not in the game's list, and a map's file has them as typed
    /// values.
    /// </summary>
    internal IReadOnlyList<Choice> Named(string type) => type == "boolean"
        ? [new Choice("true", Label("WESTRING_TRUE")), new Choice("false", Label("WESTRING_FALSE"))]
        : [.. _named[type]];

    /// <summary>A type; null when the game has none of that key.</summary>
    internal CatalogType? Type(string key) => _types.GetValueOrDefault(key);

    /// <summary>A text of the game's file as World Editor shows it: the key of one of its strings as that string.</summary>
    internal string Label(string text) => _texts.GetValueOrDefault(text) ?? GameText.Unquoted(text);

    // The least and the most of each argument, one after the other: 1,_,0,100.
    private static List<(double?, double?)> Limits(string text)
    {
        return [.. text.Split(',').Select(Number).Chunk(2).Select(pair => (pair[0], pair.ElementAtOrDefault(1)))];

        static double? Number(string text) =>
            double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : null;
    }

    private FunctionCategory Category(CatalogEntry entry)
    {
        var icon = entry.Value(1, 3);
        return new FunctionCategory(
            entry.Key,
            Label(entry.Value(0, 3)),
            Path.HasExtension(icon) ? icon : icon + ".blp",
            entry.Value(2, 3) != "1");
    }

    // An argument starts with ~, and what is between two is text in quotes: "Every ",~Time," seconds of game time". The game's
    // file leaves out quotes and commas here and there, so the arguments are found first, and the rest is text. Some sentences
    // start with the function's title, which is not part of what World Editor shows.
    private static List<SentencePart> Sentence(string text, string title)
    {
        var parts = new List<SentencePart>();
        var (at, argument) = (0, 0);
        foreach (Match match in Argument().Matches(text))
        {
            AddText(text[at..match.Index], more: true);
            parts.Add(new SentencePart(match.Value[1..], argument++));
            at = match.Index + match.Length;
        }

        AddText(text[at..], more: false);
        return parts;

        void AddText(string between, bool more)
        {
            // A comma alone between two arguments looks like the end of one text and the start of the next.
            var trimmed = between.Trim(',', '`');
            var pieces = trimmed == "\",\"" ? [","] : trimmed.Split("\",\"");
            for (var i = 0; i < pieces.Length; i++)
            {
                var piece = GameText.Unquoted(pieces[i].TrimStart('"')).TrimEnd('"');
                var isTitle = at == 0 && i == 0 && (more || pieces.Length > 1) && piece == title;
                if (piece.Length > 0 && !isTitle)
                {
                    parts.Add(new SentencePart(piece));
                }
            }
        }
    }

    [GeneratedRegex("""~[^,"`]+""")]
    private static partial Regex Argument();
}
