using System.Globalization;
using MoonwellEditor.Bridge;
using War3Net.Build.Script;

namespace MoonwellEditor.Triggers;

/// <summary>What a line that the user types can mean: a new function, or other values for one that is there.</summary>
/// <param name="Kind">What the function is.</param>
/// <param name="Name">Its name.</param>
/// <param name="Title">Its title.</param>
/// <param name="Category">Its category's key; empty for none.</param>
/// <param name="Sentence">Its sentence with those values; that of the condition when it is an If that asks one.</param>
/// <param name="Values">What its parameters hold, in their order; null for one that the line says nothing of.</param>
/// <param name="Test">The first condition of an If; null for none.</param>
/// <param name="Unused">The words that mean nothing in it.</param>
/// <param name="Changes">Whether it changes the function that is there; else it is a new one.</param>
public sealed record Meaning(
    FunctionKind Kind,
    string Name,
    string Title,
    string Category,
    IReadOnlyList<MeaningPart> Sentence,
    IReadOnlyList<GivenValue?> Values,
    GivenFunction? Test,
    IReadOnlyList<string> Unused,
    bool Changes);

/// <summary>A piece of what a line means.</summary>
/// <param name="Text">The text shown.</param>
/// <param name="Said">Whether the line says it; false for a value that it says nothing of, and null for the function's own words.</param>
public sealed record MeaningPart(string Text, bool? Said);

/// <summary>
/// Reads a line as people say it, in any order and half finished: "add 50 gold killing owner". It names a function by the words of
/// its title or its sentence, and spreads the others over the function's parameters, each to where it fits best.
/// </summary>
/// <param name="catalog">The game's functions.</param>
/// <param name="state">The map's triggers.</param>
/// <param name="names">What is on the map.</param>
internal sealed class Shorthand(TriggerCatalog catalog, TriggerState state, IMapNames names)
{
    private const int Most = 8;
    private const int MostRead = 6;

    // How many ways to name a function are looked at. More only make it slower.
    private const int MostCandidates = 70;

    // The words of one value: "Playable map area" has three.
    private const int LongestValue = 5;

    // The condition that asks a yes or a no.
    private const string Asks = "OperatorCompareBoolean";

    // What a value loses that stands on the wrong side of another: more than one is likelier than another.
    private const double Crossed = 12;

    // What a line has more that is the whole title or the whole sentence of a function: more than any reading of its words.
    private const double Whole = 1000;

    // What each word of a title is worth that a line begins with, when it is there as a whole: a bit more than one of a value.
    private const double OfTitle = 20;

    // Its value has no words of its own but "=".
    private const string SetVariable = "SetVariable";

    // The type of a parameter that takes any variable. With one of theirs behind it, it takes only those of that.
    private const string AnyVariable = "AnyGlobal";

    // The type of a parameter that takes a condition.
    private const string Condition = "boolexpr";

    // What gives the trigger that runs.
    private const string ThisTrigger = "GetTriggeringTrigger";

    // A line of the map's own script.
    private const string Code = "scriptcode";

    // Words that say what comes behind them belongs to what is before them, and those that may stand between.
    private static readonly HashSet<string> Joins = ["to", "for", "of", "at", "by", "in", "with", "on", "and", "from", "a", "an", "the"];

    /// <summary>Words for a type. They are said beside a value and are none alone.</summary>
    public static readonly HashSet<string> OfTypes = ["unit", "units", "player", "point", "position", "region", "type", "group"];

    private readonly FunctionMaker _maker = new(catalog, state);
    private readonly ViewMaker _views = new(catalog, state, names);
    private readonly Dictionary<string, Options> _options = [];
    private Dictionary<(string Type, int At, int End), (GivenValue Value, double Score)?> _best = [];
    private IReadOnlyList<Word> _words = [];
    private IReadOnlyList<Hand> _hands = [];
    private IReadOnlySet<string> _empty = new HashSet<string>();
    private IReadOnlyList<Choice> _pointed = [];
    private bool _inEvent;

    /// <summary>Reads a line; gives what it can mean, the likeliest first.</summary>
    /// <param name="trigger">The trigger it is for.</param>
    /// <param name="place">Where a new function goes.</param>
    /// <param name="kind">What it is.</param>
    /// <param name="line">The line.</param>
    /// <param name="changes">The path of the function that is changed; null for a new one alone.</param>
    /// <param name="pointed">Things on the map that the user clicked, by their names in the script, as the line calls them.</param>
    public IReadOnlyList<Meaning> Read(
        TriggerDefinition trigger, FunctionPlace place, FunctionKind kind, string line, string? changes, IReadOnlyList<Choice> pointed)
    {
        Begin(trigger, place, kind, line, pointed);
        if (_words.Count == 0)
        {
            return [];
        }

        var made = New(kind, 0, line);
        if (changes == null)
        {
            return [.. Likeliest(made, kind).Select(Meaning).OfType<Meaning>()];
        }

        var found = Found.In(trigger, changes);
        var change = Change(found.Function, line);
        var others = line.Trim().Length > 2 ? made.Where(each => each.Score > 9).Take(3).ToList() : [];

        // The same words may say a whole new line. That comes first where they begin with its verb, or where the change leaves more of
        // them.
        var isNew = others is [var first, ..]
            && (change.Unused.Count > first.Unused.Count
                || (change.Unused.Count == first.Unused.Count && Words.In(first.Function.Title).FirstOrDefault() == _words[0].Text));
        var changed = Changed(found.Function, change);
        var all = others.Select(Meaning);
        return [.. (isNew ? all.Append(changed) : all.Prepend(changed)).OfType<Meaning>()];
    }

    /// <summary>Reads a line for a new event, condition or action, whichever fits it best. Each goes last in the list of its kind.</summary>
    /// <param name="catalog">The game's functions.</param>
    /// <param name="state">The map's triggers.</param>
    /// <param name="names">What is on the map.</param>
    /// <param name="trigger">The trigger it is for.</param>
    /// <param name="line">The line.</param>
    /// <param name="pointed">Things on the map that the user clicked, by their names in the script, as the line calls them.</param>
    public static IReadOnlyList<Meaning> ReadAny(
        TriggerCatalog catalog,
        TriggerState state,
        IMapNames names,
        TriggerDefinition trigger,
        string line,
        IReadOnlyList<Choice> pointed)
    {
        var all = new List<(double Score, Meaning? Meaning)>();
        foreach (var kind in (FunctionKind[])[FunctionKind.Event, FunctionKind.Condition, FunctionKind.Action])
        {
            // What is ready for a value is another for each kind.
            var one = new Shorthand(catalog, state, names);
            one.Begin(trigger, new FunctionPlace(), kind, line, pointed);
            if (one._words.Count > 0)
            {
                // "This trigger is on" is asked, and no order. "If boss is dead" is an action that asks.
                var asks = kind != FunctionKind.Condition ? 0
                    : one._words[0].Text == "if" ? -5
                    : one._words.Any(word => word.Text is "is" or Word.Not) ? 5
                    : 0;
                all.AddRange(one.Likeliest(one.New(kind, 0, line), kind).Select(each => (each.Score + asks, one.Meaning(each))));
            }
        }

        return [.. all.OrderByDescending(each => each.Score).Select(each => each.Meaning).OfType<Meaning>().Take(Most)];
    }

    private void Begin(
        TriggerDefinition trigger, FunctionPlace place, FunctionKind kind, string line, IReadOnlyList<Choice> pointed)
    {
        _words = WithArrays(WithNames(Words.Typed(line)), line);
        _pointed = pointed;
        _inEvent = kind == FunctionKind.Event;
        _hands = AtHand.For(catalog, trigger, place, kind);
        _empty = _inEvent ? new HashSet<string>() : EventValues.Empty(catalog, trigger);
    }

    // "A" is a variable's name in "set a 5" and in "kill a": there it can be no article.
    private IReadOnlyList<Word> WithNames(IReadOnlyList<Word> words) => [.. words.Select((word, at) =>
        word is { Text: "a" or "an" or "the", Small: true, Quote: null }
        && (at + 1 == words.Count || words[at + 1] is { IsSign: true } or { Digits: not null } or { Text: "to" })
        && state.Variables.Any(variable => variable.Name.Equals(word.Text, StringComparison.OrdinalIgnoreCase))
            ? word with { IsVariable = true }
            : word)];

    // An array is named as in its sentences: "hero[1]". Behind any other word, brackets mean nothing.
    private IReadOnlyList<Word> WithArrays(IReadOnlyList<Word> words, string line)
    {
        var made = new List<Word>();
        for (var at = 0; at < words.Count; at++)
        {
            var word = words[at];
            if (word.Quote != null || word.End >= line.Length || line[word.End] != '[' || !state.Variables.Any(variable =>
                variable.IsArray && Words.In(variable.Name).Any(own => Words.Begins(own, word.Text))))
            {
                made.Add(word);
                continue;
            }

            var close = Closed(word.End);
            var inside = words.Skip(at + 1).TakeWhile(each => each.Start < close).ToList();
            var end = Math.Min(close + 1, line.Length);
            made.Add(new Word(line[word.Start..end].ToLowerInvariant(), word.Start) { End = end, Array = (word.Text, WithArrays(inside, line)) });
            at += inside.Count;
        }

        return made;

        // Where the bracket ends, or the line, when it is not typed yet.
        int Closed(int open)
        {
            var depth = 0;
            for (var at = open; at < line.Length; at++)
            {
                depth += line[at] switch { '[' => 1, ']' => -1, _ => 0 };
                if (depth == 0)
                {
                    return at;
                }
            }

            return line.Length;
        }
    }

    // Those that the line says something for, and then those that only have its words in their names.
    private IEnumerable<Reading> Likeliest(IReadOnlyList<Reading> made, FunctionKind kind)
    {
        var read = made.Take(MostRead).Where(each => each.Score > -20).ToList();
        var named = Named(kind).Where(function => !read.Exists(each => each.Function == function));
        return read
            .Concat(named.Select(function => new Reading(function, new Dictionary<int, GivenValue>()) { Score = double.MinValue }))
            .Take(Most);
    }

    /// <summary>What a line means for a new function.</summary>
    private sealed record Reading(CatalogFunction Function, IReadOnlyDictionary<int, GivenValue> Values)
    {
        public double Score { get; init; }

        public IReadOnlyList<string> Unused { get; init; } = [];

        public Reading? Test { get; init; }
    }

    /// <summary>The way some words are spread over the parameters: this word, then those after it.</summary>
    /// <param name="Score">How well they fit.</param>
    /// <param name="Rest">Those after it.</param>
    /// <param name="Index">The parameter that has a value here.</param>
    /// <param name="Value">The value; null for a word that is none.</param>
    /// <param name="Words">The words of the value.</param>
    /// <param name="Unused">The place of a word that means nothing.</param>
    private sealed record Step(
        double Score, Step? Rest = null, int Index = -1, GivenValue? Value = null, Range Words = default, int Unused = -1)
    {
        public IEnumerable<Step> All()
        {
            for (var step = this; step != null; step = step.Rest)
            {
                yield return step;
            }
        }
    }

    /// <summary>What a parameter of a type can hold, by the words for it.</summary>
    private sealed class Options(IReadOnlyList<Option> all)
    {
        // For a word of the line: how well each fits it, 2 for the word itself, 1 for a beginning of one; and those that do.
        private readonly Dictionary<string, (byte[] Fit, List<int> That)> _fits = [];

        public (Option Option, double Score)? Best(IReadOnlyList<Word> span, bool isArray)
        {
            (Option, double)? top = null;
            var fits = span.Select(FitOf).ToList();

            // "Wave to wave" is not one variable, though "unit triggering unit" is one unit.
            var twice = span.Where(word => !OfTypes.Contains(word.Text)).GroupBy(word => word.Text)
                .Where(same => same.Count() > 1).ToList();
            foreach (var at in fits[0].That)
            {
                var option = all[at];
                if ((isArray && !option.IsArray)
                    || fits.Exists(each => each.Fit[at] == 0)
                    || twice.Exists(same => option.Words.Count(own => Words.Begins(own, same.Key)) < same.Count()))
                {
                    continue;
                }

                var exact = fits.Count(each => each.Fit[at] == 2);
                var said = option.Own.Count(own => span.Any(word => Words.Begins(own, word.Text)));
                var unsaid = option.Own.Length == 0 ? 0 : (option.IsPlain ? 3.0 : 9) * (option.Own.Length - said) / option.Own.Length;
                var score = (span.Count * 16) - 7 + (exact * 2) + (5.0 * span.Count / Math.Max(1, option.Size))
                    + Math.Clamp(option.Rank / 10, -4, 6) - unsaid;
                if (top is not { } best || score > best.Item2)
                {
                    top = (option, score);
                }
            }

            return top;
        }

        /// <summary>A variable by its whole name, or what it stands for without a word about it; null for none.</summary>
        public GivenValue? Named(string variable) => all.Select(option => option.Value).FirstOrDefault(value =>
            (value.Kind == ParameterKind.Variable ? value
                : ReadyValues.IsPlain(value.Value) && value.Inside is [{ Kind: ParameterKind.Variable } inside] ? inside
                : null)?.Value.Equals(variable, StringComparison.OrdinalIgnoreCase) == true);

        private (byte[] Fit, List<int> That) FitOf(Word word)
        {
            if (!_fits.TryGetValue(word.Text, out var fits))
            {
                fits = (new byte[all.Count], []);
                foreach (var (at, option) in all.Index())
                {
                    foreach (var own in option.Sign == null ? option.Words : option.Words.Append(option.Sign))
                    {
                        if (Words.Begins(own, word.Text))
                        {
                            fits.Fit[at] = Math.Max(fits.Fit[at], (byte)(own == word.Text ? 2 : 1));
                        }
                    }

                    if (fits.Fit[at] > 0)
                    {
                        fits.That.Add(at);
                    }
                }

                _fits[word.Text] = fits;
            }

            return fits;
        }
    }

    /// <summary>One of the things a parameter can hold.</summary>
    /// <param name="Value">The value.</param>
    /// <param name="Words">The words for it.</param>
    /// <param name="Size">How many of them there are, but for the small ones.</param>
    /// <param name="Rank">How likely it is.</param>
    /// <param name="Own">The words that say what is made of another value (Hero level): who leaves them out hardly means it.</param>
    /// <param name="IsPlain">Whether people do leave it out, as for the owner of a unit.</param>
    private sealed record Option(GivenValue Value, string[] Words, int Size, double Rank, string[] Own, bool IsPlain)
    {
        /// <summary>The sign for it; null for one that has none.</summary>
        public string? Sign { get; init; }

        /// <summary>Whether it is an array, which has an index.</summary>
        public bool IsArray { get; init; }
    }

    // Null for a reading whose values do not go together: it is none, and the others stay.
    private Meaning? Meaning(Reading reading)
    {
        try
        {
            return MeaningOf(reading);
        }
        catch (RefusedException)
        {
            return null;
        }
    }

    private Meaning MeaningOf(Reading reading)
    {
        var (function, values) = (reading.Function, All(reading.Function.Arguments.Count, reading.Values));
        var test = reading.Test == null
            ? null
            : new GivenFunction(reading.Test.Function.Name, All(reading.Test.Function.Arguments.Count, reading.Test.Values));
        var shown = reading.Test ?? reading;
        var sentence = Parts(
            _maker.Function(shown.Function.Kind, shown.Function.Name, All(shown.Function.Arguments.Count, shown.Values)), shown.Values);
        return new Meaning(
            function.Kind, function.Name, function.Title, function.Category?.Key ?? "", sentence, values, test, shown.Unused, Changes: false);
    }

    private Meaning? Changed(TriggerFunction function, Reading change)
    {
        var known = change.Function;
        var copy = function.Copy();
        var values = All(function.Parameters.Count, change.Values);
        try
        {
            _maker.Fill(copy, values, _inEvent);
        }
        catch (RefusedException)
        {
            return null;
        }

        return new Meaning(
            known.Kind, known.Name, known.Title, known.Category?.Key ?? "", Parts(copy, change.Values), values, null, change.Unused, Changes: true);
    }

    private IReadOnlyList<MeaningPart> Parts(TriggerFunction function, IReadOnlyDictionary<int, GivenValue> said) =>
    [
        .. _views.Function(function, "").Sentence.Select(part => new MeaningPart(
            part.Parameter is { Kind: ParameterKind.Function } ? ViewMaker.Bare(part.Text) : part.Text,
            part.Parameter == null ? null : said.ContainsKey(int.Parse(part.Parameter.Path["/p".Length..], CultureInfo.InvariantCulture)))),
    ];

    private static IReadOnlyList<GivenValue?> All(int count, IReadOnlyDictionary<int, GivenValue> values) =>
        [.. Enumerable.Range(0, count).Select(index => values.GetValueOrDefault(index))];

    // The functions whose names have the words of the line, for one that knows the name and not the values.
    private IEnumerable<CatalogFunction> Named(FunctionKind kind)
    {
        var wanted = _words.Where(word => !word.IsSign).Select(word => word.Text).ToList();
        return
            from function in catalog.Functions
            where function.Kind == kind && function.Offered
            let score = Math.Max(
                Words.Match($"{function.Title} {function.Category?.Title}", wanted),
                Words.Match($"{function.Title} {OftenUsed.AlsoCalled.GetValueOrDefault(function.Name)}", wanted) * 0.95)
            where score > 0
            orderby score descending, function.Title.Length
            select function;
    }

    private Reading Change(TriggerFunction function, string line)
    {
        var known = catalog.Function(Kinds.Of(function.Type), function.Name) ?? throw Found.Missing();
        var types = function.Parameters.Select((_, index) => ParameterTypes.Of(catalog, state, function, index)).ToList();
        var change = Spread(known, types, 0, 0, line, isThere: true);
        if (known.Name == SetVariable)
        {
            // Another variable can take a value of another type.
            var others = _words.SelectMany(TypesNamed).Distinct(StringComparer.Ordinal).Where(type => type != types[1])
                .Select(type => Spread(known, SettingOf(type), 0, 0, line, isThere: true)).Where(IsSet);
            var same = state.TypeOf(function.Parameters[0].Value) is { } type
                ? Spread(known, SettingOf(type), 0, 0, line, isThere: true)
                : change;
            change = others.Prepend(same).MaxBy(each => each.Score)!;
        }

        if (IsComparison(known) && Kinds.Of(function.Parameters[0].Type) != ParameterKind.None
            && !change.Values.ContainsKey(2) && change.Values.TryGetValue(0, out var only) && IsCompared(known, only))
        {
            // One value alone is what the left side is compared with, unless it is typed in front of the comparison.
            var right = Spread(known, types, 0, 0, line, hasLeft: true, isThere: true);
            change = change.Score - right.Score < Crossed / 2 ? right : change;
        }

        return known.Name == Asks && Denied(0, line) is { } denied && denied.Score > change.Score ? denied : change;
    }

    // Whether a value can be what the left side of a comparison is compared with. "Boss is dead" is asked, and only a yes or a no is
    // compared with that.
    private static bool IsCompared(CatalogFunction comparison, GivenValue value) =>
        comparison.Name != Asks || value.Kind == ParameterKind.Preset;

    // Whether it is a condition that compares two values.
    private static bool IsComparison(CatalogFunction function) => function.Kind == FunctionKind.Condition && function.Arguments.Count == 3;

    /// <summary>What the words from one on mean for a new function.</summary>
    private IReadOnlyList<Reading> New(FunctionKind kind, int from, string line)
    {
        var spelled = Spelled(kind, from, line);
        if (from == 0 && kind == FunctionKind.Action && _words is [{ Text: "if" }, _, ..] && spelled.Count == 0
            && New(FunctionKind.Condition, 1, line).FirstOrDefault() is { } test
            && catalog.Function(FunctionKind.Action, "IfThenElseMultiple") is { } branches)
        {
            return [new Reading(branches, new Dictionary<int, GivenValue>()) { Score = test.Score + 10, Test = test }];
        }

        if (kind == FunctionKind.Action && Words.IsCall(line) && catalog.Function(kind, "CustomScriptCode") is { } script)
        {
            return [new Reading(script, new Dictionary<int, GivenValue> { [0] = new(ParameterKind.Value, line.Trim(), null) }) { Score = Whole }];
        }

        var best = new Dictionary<CatalogFunction, Reading>();
        foreach (var (function, taken, score) in Candidates(kind, from))
        {
            if (function.Name != SetVariable || taken == _words.Count)
            {
                Try(function, function.Arguments, taken, score);
                continue;
            }

            // Who does not say "set" has to name the variable: "kill boss" sets no Kills.
            foreach (var type in taken > from ? TypesNamed(_words[taken]) : TypesSaid(from))
            {
                Try(function, SettingOf(type), taken, score);
            }
        }

        if (kind == FunctionKind.Condition && Denied(from, line) is { } denied
            && (!best.TryGetValue(denied.Function, out var asked) || denied.Score > asked.Score))
        {
            best[denied.Function] = denied;
        }

        foreach (var function in spelled)
        {
            // It says no value otherwise than a new one has it.
            var bare = Bare(function);
            var got = best.GetValueOrDefault(function, bare);
            best[function] = (got.Unused.Count == 0 && TextOf(got) == TextOf(bare) ? got : bare) with { Score = got.Score + Whole };
        }

        return [.. best.Values.OrderByDescending(reading => reading.Score)];

        void Try(CatalogFunction function, IReadOnlyList<string> types, int taken, double score)
        {
            var got = Spread(function, types, from, taken, line);
            if (function.Name == SetVariable && !IsSet(got))
            {
                return;
            }

            // One that does a single function is the old form of the one with a list of them.
            var total = score + got.Score + (function.Name == SetVariable ? 8 : 0) - (types.Contains("code") ? 12 : 0);
            if (taken > from)
            {
                total -= UnsaidOf(function, got);
            }

            // "Player 1 changes alliance settings" says a whole sentence, and "alliance" is no value then.
            var telling = catalog.WordsOf(function).Telling;
            if (telling.Count > 2 && telling.All(own => _words.Any(word => word.Text == own)))
            {
                total += telling.Count * 2;
            }

            if (!best.TryGetValue(function, out var other) || total > other.Score)
            {
                best[function] = got with { Score = total };
            }
        }
    }

    // The functions whose whole name, or whole sentence as a new one has it, is all of the line from a word on. The six whose title is only
    // "Create" are none: that word says no more of them than of any other that creates something.
    private List<CatalogFunction> Spelled(FunctionKind kind, int from, string line)
    {
        var said = SaidIn(_words.Skip(from));
        if (said.Count == 0)
        {
            return [];
        }

        var all = catalog.Functions.Where(function => function.Kind == kind && function.Offered).ToList();
        var titled = all.Where(function => Taken(catalog.WordsOf(function).Names, from) == _words.Count - from).ToList();
        if (titled.Count > 1 && said.Count == 1)
        {
            titled.Clear();
        }

        var typed = line[_words[from].Start..];
        return
        [
            .. titled.Union(
                from function in all

                // "Unit dies" is said of any unit, and not of the one that is still to be chosen.
                where !_inEvent || catalog.WordsOf(function).Telling.Count > 0
                where function.Sentence.All(part => part.Argument != null || typed.Contains(part.Text.Trim(), StringComparison.OrdinalIgnoreCase))
                let own = SaidIn(Words.Typed(TextOf(Bare(function))))
                where own.Count > 0 && (own.SequenceEqual(said) || catalog.WordsOf(function).Category.Concat(own).SequenceEqual(said))
                select function),
        ];

        static List<string> SaidIn(IEnumerable<Word> words) => [.. words.Where(word => !word.IsSign).Select(word => word.Quote ?? word.Text)];
    }

    // How many words from one on are a whole name; 0 when they are none.
    private int Taken(IReadOnlyList<string[]> names, int from)
    {
        return names.Select(Of).DefaultIfEmpty().Max();

        int Of(string[] name)
        {
            var at = from;
            foreach (var own in name)
            {
                while (at < _words.Count && _words[at].IsSign)
                {
                    at++;
                }

                if (at == _words.Count || _words[at].Text != own)
                {
                    return 0;
                }

                at++;
            }

            return at - from;
        }
    }

    // A new function of which nothing is said.
    private static Reading Bare(CatalogFunction function) => new(function, new Dictionary<int, GivenValue>());

    private string TextOf(Reading reading) => string.Concat(Meaning(reading)?.Sentence.Select(part => part.Text) ?? []);

    // What the parameters of Set Variable take for a variable of a type.
    private static string[] SettingOf(string type) => [$"{AnyVariable} {type}", type];

    // Whether a reading of Set Variable has the variable that its value is for.
    private static bool IsSet(Reading reading) => reading.Values.ContainsKey(0) || !reading.Values.ContainsKey(1);

    // A little for what a function has and the line says nothing of: "hide boss" does not hide the hero glow of it.
    private double UnsaidOf(CatalogFunction function, Reading reading)
    {
        var words = catalog.WordsOf(function);

        // Who says its whole title means it, and leaves the rest of its sentence out. A title of one word is only the verb.
        var title = words.Title.Where(own => !OfTypes.Contains(own)).ToList();
        if (title.Count > 1 && title.TrueForAll(IsSaid))
        {
            return title.Count * -2;
        }

        // "Disable" stands for a word of "turn off".
        var unsaid = words.Telling.Count(own => !IsSaid(own)) - words.AlsoCalled.Count(IsSaid);
        return (Math.Max(0, unsaid) * 2) + ((function.Arguments.Count - reading.Values.Count) * 0.5);
    }

    // "Boss is not dead" is one value that is False, and not two that differ, and "this trigger is off" is one that is not on. Null for a
    // line that does not say so.
    private Reading? Denied(int from, string line)
    {
        var at = _words.Index().Where(each => each.Index >= from && (each.Item is { Text: Word.Not, Quote: null }
                || (each.Item is { Text: "off", Quote: null } && each.Index > from && _words[each.Index - 1].Text == "is")))
            .Select(each => each.Index).FirstOrDefault(-1);
        if (at < 0 || catalog.Function(FunctionKind.Condition, Asks) is not { Arguments: [var asked, var compares, ..] } function)
        {
            return null;
        }

        var (words, best) = (_words, _best);
        var isOff = words[at].Text != Word.Not;
        (_words, _best) = ([.. words.Take(at), .. isOff ? [words[at] with { Text = "on" }] : Array.Empty<Word>(), .. words.Skip(at + 1)], []);
        var options = isOff ? _options.GetValueOrDefault(asked) : null;
        if (isOff)
        {
            // What can be asked goes by the words.
            _options.Remove(asked);
        }

        var got = Spread(function, [asked, "Null", "Null"], from, from, line);
        (_words, _best) = (words, best);
        if (options != null)
        {
            _options[asked] = options;
        }

        return !got.Values.TryGetValue(0, out var value)
            || (isOff && value.Kind != ParameterKind.Variable && !Words.In(OwnOf(value)).Contains("on")) ? null : got with
        {
            Values = new Dictionary<int, GivenValue>
            {
                [0] = value,
                [1] = new(ParameterKind.Preset, catalog.Named(compares)[0].Value, null),
                [2] = new(ParameterKind.Preset, "false", null),
            },
            Score = got.Score + 20,
        };
    }

    // The functions that the first words can name, with how many words that takes.
    private IEnumerable<(CatalogFunction Function, int Taken, double Score)> Candidates(FunctionKind kind, int from)
    {
        var often = OftenUsed.Functions[kind];
        var isVerb = kind == FunctionKind.Action && from < _words.Count && catalog.Functions
            .Where(each => each.Kind == kind && each.Offered).SelectMany(StartsOf)
            .Any(start => start.StartsWith(_words[from].Text, StringComparison.Ordinal));
        var all = new List<(CatalogFunction Function, int Taken, double Score)>();
        var late = new List<(CatalogFunction Function, int Taken, double Score)>();
        foreach (var function in catalog.Functions.Where(each => each.Kind == kind && each.Offered))
        {
            var words = catalog.WordsOf(function);
            var (own, also, verb) = (words.Named, words.AlsoCalled, words.Verb);
            var isOften = often.Contains(function.Name);
            var score = isOften ? 5.0 : 0;
            for (var at = from; at < _words.Count && _words[at] is { Quote: null, Point: null, IsVariable: false } word; at++)
            {
                if (word.IsSign)
                {
                    continue;
                }

                var place = Array.FindIndex(own, each => each.StartsWith(word.Text, StringComparison.Ordinal));
                if (place >= 0)
                {
                    score += (own[place] == word.Text ? 13 : 9) - Math.Min(place, 3) + (at == from && word.Text == verb ? 4 : 0);
                }
                else if (Array.Exists(also, each => each.StartsWith(word.Text, StringComparison.Ordinal)))
                {
                    score += 8;
                }
                else
                {
                    break;
                }

                all.Add((function, at + 1, score));
            }

            if (Taken(words.Beginnings, from) is > 0 and var titled && from + titled < _words.Count)
            {
                var whole = (isOften ? 5 : 0) + (titled * OfTitle);
                all.Add((function, from + titled, whole));
                if (_words[from + titled].Text == "to" && words.Own.Contains("to"))
                {
                    // The "to" of "set name to bob" is none of the text.
                    all.Add((function, from + titled + 1, whole + 10));
                }
            }

            // Nobody names a comparison, and a line can begin with a value: a unit that something is to happen to, or the player in
            // "player 1 leaves the game", whose other words say what it is.
            var compares = IsComparison(function);
            var later = isVerb || compares ? null : Later(function, from);
            if (isOften || compares || later != null)
            {
                // One that no word names is likelier the less it says beside its values.
                var isNamed = compares || later != null || words.Telling.Concat(also)
                    .Any(each => _words.Skip(from).Any(word => !word.Small && Words.Begins(each, word.Text)));
                late.Add((function, from, (later ?? 0) + (compares && isOften ? 4 : -4) - (isNamed ? 0 : words.Telling.Count * 2)));
            }
        }

        // Of the many that "set" names, those come first that have more words of the line: "set boss mana".
        return all.OrderByDescending(each => each.Score + (catalog.WordsOf(each.Function).Telling.Count(IsSaid) * 10)).Take(MostCandidates)
            .Concat(late.OrderByDescending(each => each.Score).Take(MostCandidates));
    }

    // The words that a line begins with that names a function first.
    private static string[] StartsOf(CatalogFunction function) =>
    [
        .. Words.In(function.Title).Take(1),
        .. function.Sentence is [{ Argument: null } start, ..] ? Words.In(start.Text).Take(1) : [],
    ];

    // How well the words behind the first one name a function: those of its sentence that they have, less those that they lack. Null
    // when they have none, nor one of its title. That one can be a value too: "boss unpause".
    private double? Later(CatalogFunction function, int from)
    {
        var words = catalog.WordsOf(function);
        var said = words.Telling.Select(Said).ToList();
        return said.Exists(each => each > 0) || words.Title.Any(word => Said(word) > 0)
            ? said.Sum(each => each > 0 ? each : -3)
            : null;

        double Said(string word) => _words.Skip(from + 1).Max(each =>
            each.Text != word && (each.Text.Length < 3 || !Words.Begins(word, each.Text)) ? 0
                : OfTypes.Contains(word) ? 2 : each.Text == word ? 16 : (double?)9) ?? 0;
    }

    // The types of the variables whose names begin with a word.
    private IEnumerable<string> TypesNamed(Word word) => state.Variables
        .Where(variable => Words.In(variable.Name) is [var first, ..] && Words.Begins(first, word.Array?.Name ?? word.Text))
        .Select(variable => variable.Type).Distinct(StringComparer.Ordinal);

    // The types of the variables whose whole names stand from a word on.
    private IEnumerable<string> TypesSaid(int from) => state.Variables
        .Where(variable => Words.In(variable.Name) is { Length: > 0 } name
            && _words.Skip(from).Take(name.Length).Select(word => word.Array?.Name ?? word.Text).SequenceEqual(name))
        .Select(variable => variable.Type).Distinct(StringComparer.Ordinal);

    /// <summary>The best way to spread the words from one on over the parameters of a function.</summary>
    /// <param name="function">The function.</param>
    /// <param name="types">The types of its parameters.</param>
    /// <param name="first">The first word that is about it.</param>
    /// <param name="from">The first word behind those that name it.</param>
    /// <param name="line">The line.</param>
    /// <param name="hasLeft">Whether the first parameter keeps what it has.</param>
    /// <param name="isThere">Whether the function is there already, so that the line need not name it.</param>
    private Reading Spread(
        CatalogFunction function, IReadOnlyList<string> types, int first, int from, string line, bool hasLeft = false, bool isThere = false)
    {
        var words = catalog.WordsOf(function);
        var own = words.Own;
        var asks = types.Contains("code") ? -1 : types.Index().Where(each => each.Item == Condition).Select(each => each.Index).FirstOrDefault(-1);
        if (asks >= 0 && ConditionIn(function, asks, first, from, line) is { } test)
        {
            // It is read as one of its own, and the rest without it.
            var (all, best) = (_words, _best);
            (_words, _best) = ([.. all.Take(test.Start), .. all.Skip(test.End)], []);
            var rest = Spread(function, [.. types.Select(type => type == Condition ? "Null" : type)], first, from, line, hasLeft, isThere);
            (_words, _best) = (all, best);
            return rest with
            {
                Values = new Dictionary<int, GivenValue>(rest.Values)
                {
                    [asks] = new(ParameterKind.Function, test.Asked.Function.Name, All(test.Asked.Function.Arguments.Count, test.Asked.Values)),
                },
                Score = rest.Score + test.Asked.Score,
                Unused = [.. test.Asked.Unused, .. rest.Unused],
            };
        }

        var compares = IsComparison(function);
        var known = new Dictionary<(int, int), Step>();
        var steps = Walk(from, hasLeft ? 1 : 0).All().ToList();
        var used = steps.SelectMany(step => _words.Take(step.Words)).ToHashSet();
        var values = steps.Where(step => step.Value != null).ToDictionary(step => step.Index, step => step.Value!);
        var unused = steps.Where(step => step.Unused >= 0).Select(step => _words[step.Unused]).ToList();
        var score = steps.Count == 0 ? 0 : steps[0].Score;

        Uncut();

        // "Unpause boss": a word that names the function can say one of its values too.
        var free = _words.Skip(first).Except(used).Except(unused).ToList();
        foreach (var (index, type) in types.Index())
        {
            if (IsFree(index) && Named(type, free) is { } named)
            {
                values[index] = named.Value;
                free.RemoveAll(named.Words.Contains);
            }
        }

        // An index that is none is told, and the array has its first one.
        unused.AddRange(used.Where(word => word.Array is { Index.Count: > 0 } array && IndexOf(array.Index) == null)
            .SelectMany(word => word.Array!.Value.Index));

        // What is left is the text, where the function still wants one.
        var text = types.Index().Where(each => IsFree(each.Index) && TakesText(each.Item))
            .Select(each => each.Index).FirstOrDefault(-1);
        if (text >= 0 && (types[text] == Code || !_words.Any(word => word.Quote != null)))
        {
            var (start, end) = types[text] == Code ? (AfterTitle(), _words.Count) : TextIn();
            var said = steps.Where(step => step.Unused >= start && step.Unused < end).ToList();

            // Small words alone are one too, behind what belongs to the function: "comment to do".
            if (start < end && (said.Count > 0 || start > first || isThere))
            {
                // With the signs around its words: "-kill" in the chat.
                var at = start == 0 ? 0 : _words[start - 1].End;
                while (at > 0 && at < line.Length && (line[at] == ':' || (line[at] is ',' or ')' && types[text] != Code)))
                {
                    at++;
                }

                var typed = line[at..(end == _words.Count ? line.Length : _words[end].Start)].Trim();
                values[text] = new GivenValue(ParameterKind.Value, end == _words.Count ? typed : typed.TrimEnd(',', ' '), null);
                // Who names the script means it, whatever its code looks like.
                score += (said.Count(step => !IsAdded(step.Unused)) * 9) + 4 + (types[text] == Code && start == first + 2 ? 40 : 0);
                unused.RemoveAll(word => said.Exists(step => _words[step.Unused] == word));
            }
        }

        return new Reading(function, values) { Score = score, Unused = [.. unused.Select(word => word.Quote ?? word.Text)] };

        // A text is not cut: "a < b" is one, though "b" could be a value. In a sum the value stays, and the rest is told.
        void Uncut()
        {
            var part = steps.Find(step => step.Value != null && types[step.Index] != Code && TakesText(types[step.Index]));
            var left = steps.Where(step => step.Unused >= 0).Select(step => step.Unused).ToHashSet();
            if (part == null || _words.Any(word => word.Quote != null) || left.Any(at => _words[at].IsSum))
            {
                return;
            }

            var (start, end) = (part.Words.Start.Value, part.Words.End.Value);
            for (var at = start - 1; at >= from && IsOfText(at); at--)
            {
                start = left.Contains(at) || start < part.Words.Start.Value ? at : start;
            }

            for (var at = end; at < _words.Count && IsOfText(at); at++)
            {
                end = left.Contains(at) ? at + 1 : end;
            }

            if (end - start > part.Words.End.Value - part.Words.Start.Value)
            {
                var typed = line[_words[start].Start..(end == _words.Count ? line.Length : _words[end - 1].End)].Trim();
                values[part.Index] = new GivenValue(ParameterKind.Value, typed, null);
                unused.RemoveAll(_words.Take(start..end).Contains);
            }

            bool IsOfText(int at) => left.Contains(at) || (_words[at].Small && !own.Contains(_words[at].Text));
        }

        // Code is all that stands behind "custom script", also another "script".
        int AfterTitle() =>
            _words.Skip(first).Take(2).Select(word => word.Text).ToList() is [var one, var two]
                && "custom".StartsWith(one, StringComparison.Ordinal) && "script".StartsWith(two, StringComparison.Ordinal)
                ? first + 2
                : from;

        // The words of the text: from the first that says nothing else to the next value, less those that only lead to that.
        (int Start, int End) TextIn()
        {
            var isValue = new int[_words.Count];
            Array.Fill(isValue, -1);
            foreach (var step in steps.Where(step => step.Value != null))
            {
                Array.Fill(isValue, step.Index, step.Words.Start.Value, step.Words.End.Value - step.Words.Start.Value);
            }

            // "The text:" of the sentence is none of it, but "the" is, when it stands alone. Nor is the "to" of "equal to".
            var (start, end) = (from, from);
            for (; end < _words.Count; end++)
            {
                var word = _words[end];
                if (isValue[end] >= 0 || word.Text == "=" || IsOfValue(end) || (own.Contains(word.Text) && !word.IsSign && !word.Small)
                    || (function.Name == SetVariable && word.Text == "to"))
                {
                    start = end + 1;
                }
                else if (!own.Contains(word.Text) || word.IsSign)
                {
                    break;
                }
            }

            end = start;
            while (end < _words.Count && isValue[end] < 0)
            {
                end++;
            }

            if (end < _words.Count)
            {
                var lead = words.Leads[isValue[end]];
                while (end > start && (Joins.Contains(_words[end - 1].Text) || _words[end - 1].Text == lead))
                {
                    end--;
                }
            }

            return (start, end);

            bool IsOfValue(int at) => at == start && at > from && _words[at].Small && isValue[at - 1] is >= 0 and var before
                && values[before] is { Kind: ParameterKind.Preset } preset
                && Words.In(catalog.Preset(preset.Value)?.Title ?? "").Contains(_words[at].Text);
        }

        bool IsFree(int index) => !values.ContainsKey(index) && (index > 0 || !hasLeft);

        // In "wave + 1" the 1 is no value of its own.
        bool IsAdded(int at) => at > from && _words[at - 1].IsSum;

        // "Facing 90": the word before a value says which it is. A variable is set "to" its value too.
        bool IsLed(int at, int index) => Before(at) is { } before && words.Leads[index] is { } lead
            && (before == lead || (function.Name == SetVariable && index == 1 && before == "to"));

        // "Damage boss by triggering unit": who does it, wherever that is said. The line has to name what is done.
        bool IsDoer(int at, int index) => index == words.Doer && from > first && Before(at) is "by" or "from";

        // The word that leads to a value; "the" and the like between them say nothing.
        string? Before(int at)
        {
            at--;
            while (at > from && _words[at] is { Text: "a" or "an" or "the", Small: true })
            {
                at--;
            }

            return at < from ? null : _words[at].Text;
        }

        // "Order triggering unit to attack boss": of two values that could each be the other, the first is what the sentence has first.
        // "Greater than 10": what is typed behind a comparison is its right side, though it could be the left one.
        bool IsCrossed(int at, int end, int index, GivenValue value, int filled, Step rest) =>
            (compares && IsCompared(function, value)
                && ((index == 0 && (filled & 2) != 0) || (index == 2 && rest.All().Any(step => step.Index == 1))))
            || rest.All().Any(step => step.Value != null && !IsDoer(step.Words.Start.Value, step.Index)
                && words.Places[step.Index] < words.Places[index]
                && Best(types[step.Index], at, end) != null
                && Best(types[index], step.Words.Start.Value, step.Words.End.Value - 1) != null);

        Step Walk(int at, int filled)
        {
            if (at >= _words.Count)
            {
                return new Step(0);
            }

            if (known.TryGetValue((at, filled), out var top))
            {
                return top;
            }

            var word = _words[at];
            var skipped = Walk(at + 1, filled);
            var isAdded = IsAdded(at);

            // "Boss damages" says "damage".
            var plain = word.Text.Length > 3 && word.Text[^1] == 's' && !own.Contains(word.Text) ? word.Text[..^1] : word.Text;
            top = word.Small || own.Contains(plain)
                ? new Step(skipped.Score + (at > from && words.Telling.Contains(plain) ? 10 : 0), skipped)
                : new Step(skipped.Score - (isAdded ? 0 : 9), skipped, Unused: at);
            for (var index = 0; index < types.Count && !word.Small && !isAdded; index++)
            {
                if ((filled & (1 << index)) != 0)
                {
                    continue;
                }

                var isVague = true;
                for (var end = at; end < Math.Min(_words.Count, at + LongestValue); end++)
                {
                    if (_words[end].Small)
                    {
                        continue;
                    }

                    if (Best(types[index], at, end) is not { } best)
                    {
                        break;
                    }

                    var led = IsLed(at, index) || IsDoer(at, index) ? 14 : 0;
                    isVague = isVague && (own.Contains(_words[end].Text) || OfTypes.Contains(_words[end].Text));
                    var vague = isVague ? 10 : 0;

                    // "Owner of killing unit" is one value, and not an owner and a unit.
                    var torn = Before(at) == "of" ? 15 : 0;
                    var rest = Walk(end + 1, filled | (1 << index));
                    var score = best.Score - vague - torn + led - (index * 0.03 * (_words.Count - at)) + (index == words.Main ? 1 : 0) + rest.Score;
                    if (score > top.Score && IsCrossed(at, end, index, best.Value, filled, rest))
                    {
                        score -= Crossed;
                    }

                    if (score > top.Score)
                    {
                        top = new Step(score, rest, index, best.Value, at..(end + 1));
                    }
                }
            }

            return known[(at, filled)] = top;
        }
    }

    // The condition that a function waits for, and the words that say it: those behind "until", up to the next word of the sentence.
    private (Reading Asked, int Start, int End)? ConditionIn(CatalogFunction function, int index, int first, int from, string line)
    {
        var words = catalog.WordsOf(function);
        var start = from;
        while (start < _words.Count && words.Own.Contains(_words[start].Text))
        {
            start++;
        }

        if (start == first || start == _words.Count
            || (_words[start - 1].Text != words.Leads[index] && _words[start - 1].Text != words.Names[0][^1]))
        {
            return null;
        }

        var end = start;
        while (end < _words.Count && !words.Telling.Contains(_words[end].Text))
        {
            end++;
        }

        var (all, best) = (_words, _best);
        (_words, _best) = ([.. all.Take(end).Skip(start)], []);
        var asked = New(FunctionKind.Condition, 0, end < all.Count ? line[..all[end].Start].TrimEnd(' ', ',') : line)
            .FirstOrDefault(reading => ParameterTypes.Takes(catalog, Condition, reading.Function, inEvent: false));
        (_words, _best) = (all, best);
        return asked is { Values.Count: > 0 } ? (asked, start, end) : null;
    }

    // The value of a type whose whole name is among some words, with those that say it.
    private (GivenValue Value, IReadOnlyList<Word> Words)? Named(string type, IReadOnlyList<Word> words)
    {
        foreach (var named in catalog.Named(type).OrderByDescending(named => named.Text.Length))
        {
            var said = Words.In(named.Text)
                .Select(own => words.FirstOrDefault(word => word.Text == own || (word.Text.Length > 2 && !word.Small && Words.Begins(own, word.Text))))
                .ToList();
            if (said.Count > 0 && !said.Contains(null))
            {
                return (new GivenValue(ParameterKind.Preset, named.Value, null), said!);
            }
        }

        return null;
    }

    // The best value of a type for the words from one to another.
    private (GivenValue Value, double Score)? Best(string type, int at, int end)
    {
        if (!_best.TryGetValue((type, at, end), out var best))
        {
            _best[(type, at, end)] = best = Best(type, [.. _words.Skip(at).Take(end + 1 - at).Where(word => !word.Small)]);
        }

        return best;
    }

    private (GivenValue Value, double Score)? Best(string type, IReadOnlyList<Word> span)
    {
        if (span[^1].Array is { } array)
        {
            // What is made of one of it has its words with the index: "hero[1] is dead".
            var known = type is "Null" or "code" ? null : OptionsOf(type).Best([.. span.SkipLast(1), new Word(array.Name, 0)], isArray: true);
            return known is not { } indexed
                ? type == "boolean" && OptionsOf(type).Best(span, isArray: false) is { } asked ? (asked.Option.Value, asked.Score) : null
                : (IndexOf(array.Index) is { } index ? indexed.Option.Value with { Inside = [index] } : indexed.Option.Value, indexed.Score);
        }

        var first = span[0];
        if (first.Quote is { } quote)
        {
            return span.Count == 1 && type != Code && TakesText(type) ? (new GivenValue(ParameterKind.Value, quote, null), 25) : null;
        }

        if (first.Point is { } point && (type == "location" || first.Digits == null))
        {
            return span.Count == 1 && type == "location" && !_inEvent && IsNumber("real", point.X) && IsNumber("real", point.Y)
                ? (Point(point.X, point.Y), first.Digits == null ? 25 : 20)
                : null;
        }

        if (first.IsVariable)
        {
            return span.Count == 1 && type is not ("Null" or "code") && OptionsOf(type).Named(first.Text) is { } named ? (named, 25) : null;
        }

        if (first.Digits is { } digits)
        {
            // The number of a thing comes after its name.
            var number = type == "integer" ? Whole(digits) : digits;
            return span.Count > 1 || type is not ("integer" or "real") || !IsNumber(type, number) ? null
                : (new GivenValue(ParameterKind.Value, number, null), 13);
        }

        return type is "Null" or "code" || span.Any(word => word.Quote != null || word.Point != null) ? null
            : OptionsOf(type).Best(span, isArray: false) is { } best ? (best.Option.Value, best.Score)
            : null;

        // 5.0 is one, and half a footman is none.
        static string Whole(string digits) => digits.Split('.') is [var whole, var rest] && rest.All(digit => digit == '0') ? whole : digits;
    }

    // The index of an array that words say; null when they say none.
    private GivenValue? IndexOf(IReadOnlyList<Word> words)
    {
        var said = words.Where(word => !word.Small).ToList();
        return said.Count == 0 ? null : Best(ParameterTypes.Index, said)?.Value;
    }

    // Whether the game can have a number that is typed.
    private bool IsNumber(string type, string digits) => ParameterTypes.IsValue(catalog, type, digits);

    private static GivenValue Point(string x, string y) => new(
        ParameterKind.Function, "Location", [new GivenValue(ParameterKind.Value, x, null), new GivenValue(ParameterKind.Value, y, null)]);

    // Whether a typed text of any kind is a value of a type.
    private bool TakesText(string type) => type != "Null" && ParameterTypes.InScript(catalog, type) == "string"
        && ParameterTypes.TakesValue(catalog, type) && catalog.Named(type).Count == 0;

    private Options OptionsOf(string type)
    {
        if (!_options.TryGetValue(type, out var options))
        {
            _options[type] = options = new Options([.. AllOf(type)]);
        }

        return options;
    }

    private IEnumerable<Option> AllOf(string type)
    {
        if (type.StartsWith(AnyVariable + " ", StringComparison.Ordinal))
        {
            foreach (var variable in _views.VariablesFor(AnyVariable).Where(each => state.TypeOf(each.Value) == type[(AnyVariable.Length + 1)..]))
            {
                yield return OfVariable(variable);
            }

            yield break;
        }

        foreach (var thing in _pointed.Where(thing => MapNames.TypeOf(thing.Value) != null))
        {
            var pointed = new GivenValue(ParameterKind.Variable, thing.Value, null);
            foreach (var (at, value) in new ReadyValues(catalog).From(pointed, MapNames.TypeOf(thing.Value)!, type).Index())
            {
                if (!_inEvent || value.Kind == ParameterKind.Variable)
                {
                    yield return Of(value, $"{OwnOf(value)} {thing.Text}", 70 - (at * 10));
                }
            }
        }

        foreach (var (at, ready) in _views.Ready(type, _hands, _inEvent).Index())
        {
            yield return Of(ready.Value, ready.Text, ready.From switch
            {
                ReadyFrom.Region => 18,
                ReadyFrom.Variable => 8,
                _ when ready.Rare => 15,
                _ => 60 - Math.Min(at * 2, 40),
            });
        }

        foreach (var preset in catalog.Named(type))
        {
            yield return Of(new GivenValue(ParameterKind.Preset, preset.Value, null), preset.Text, type is "integer" or "real" ? 2 : 30)
                with { Sign = OftenUsed.Signs.GetValueOrDefault(preset.Value) };
        }

        foreach (var (question, said) in type == "boolean" && !_inEvent ? Questions().Select(each => (each, "")).Concat(ArrayQuestions()) : [])
        {
            // "Experience boss" does not ask whether that is disabled.
            var option = Of(question, _views.TextOf(_maker.Parameter(type, question, _inEvent), type, ""), 8);
            var asks = option.Own.Length > 0 ? option.Own : Words.In(OwnOf(question));
            if (asks.All(own => OfTypes.Contains(own) || IsSaid(own)))
            {
                yield return said.Length == 0 ? option : option with { Words = [.. option.Words, said] };
            }
        }

        foreach (var thing in ParameterTypes.ObjectOf(type) is { } kind ? names.Objects(kind) : [])
        {
            yield return Of(new GivenValue(ParameterKind.Value, thing.Value, null), $"{thing.Text} {thing.Value}", 30);
        }

        foreach (var variable in _views.VariablesFor(type))
        {
            yield return OfVariable(variable);
        }

        var often = OftenUsed.Values.GetValueOrDefault(type, []);
        var here = _hands.Select(hand => hand.Name).ToHashSet();
        foreach (var function in _views.FunctionsFor(type, _inEvent))
        {
            if (!_empty.Contains(function.Name) && !here.Contains(function.Name))
            {
                var place = often.Index().Where(each => each.Item == function.Name).Select(each => each.Index).FirstOrDefault(-1);

                // Nobody says "trigger" of another one.
                var rank = function.Name == ThisTrigger ? 60 : place < 0 ? 0 : 16 - place;
                var words = catalog.WordsOf(function);
                yield return new Option(
                    new GivenValue(ParameterKind.Function, function.Name, null), words.AsValue, words.Size, rank, [], ReadyValues.IsPlain(function.Name));
            }
        }
    }

    // What can be asked of the things that the line names. Of what is at hand it is ready.
    private IEnumerable<GivenValue> Questions()
    {
        var ready = new ReadyValues(catalog);
        return state.Variables.Where(variable => !variable.IsArray && Words.In(variable.Name).Any(IsSaid))
            .Select(variable => (variable.Name, variable.Type))
            .Concat(
                from thing in _pointed
                let type = MapNames.TypeOf(thing.Value)
                where type != null
                select (thing.Value, type))
            .Select(thing => (new GivenValue(ParameterKind.Variable, thing.Item1, null), thing.Item2))
            .Append((new GivenValue(ParameterKind.Function, ThisTrigger, null), "trigger"))
            .SelectMany(thing => ready.Questions(thing.Item1, thing.Item2));
    }

    // What can be asked of the arrays that the line names, with the words of the line that do.
    private IEnumerable<(GivenValue Value, string Said)> ArrayQuestions()
    {
        var ready = new ReadyValues(catalog);
        return
            from word in _words
            where word.Array != null
            from variable in state.Variables
            where variable.IsArray && Words.In(variable.Name).SequenceEqual(Words.In(word.Array!.Value.Name))
            let index = IndexOf(word.Array!.Value.Index)
            from value in ready.Questions(new GivenValue(ParameterKind.Variable, variable.Name, index == null ? null : [index]), variable.Type)
            select (value, word.Text);
    }

    // Whether a word of the line is a word, or the beginning of it.
    private bool IsSaid(string own) => _words.Any(word => Words.Begins(own, word.Text));

    private Option OfVariable(Choice variable) => Of(new GivenValue(ParameterKind.Variable, variable.Value, null), variable.Text, 24) with
    {
        IsArray = state.VariableOf(variable.Value) is { IsArray: true },
    };

    private Option Of(GivenValue value, string text, double rank)
    {
        var words = Words.In(text.Replace("<gen>", "", StringComparison.Ordinal));
        var own = value is { Kind: ParameterKind.Function, Inside.Count: > 0 } ? Words.In(OwnOf(value)).Where(IsLarge).ToArray() : [];
        return new Option(value, words, words.Count(IsLarge), rank, own, ReadyValues.IsPlain(value.Value));

        static bool IsLarge(string word) => !Word.IsSmall(word);
    }

    // What a function says beside its first value: "Owner of", or "is A Hero".
    private string OwnOf(GivenValue value) => value.Kind == ParameterKind.Function
        ? string.Join(' ', (value.Inside ?? []).Where(inside => inside?.Kind == ParameterKind.Preset)
            .Select(inside => catalog.Preset(inside!.Value)?.Title)
            .Prepend(catalog.Function(FunctionKind.Call, value.Value)?.Sentence.FirstOrDefault(part => part.Argument == null)?.Text))
        : "";
}
