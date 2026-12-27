using System.Globalization;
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

    // Words for a type. They are said beside a value and are none alone.
    private static readonly HashSet<string> OfTypes = ["unit", "units", "player", "point", "position", "region", "type", "group"];

    private readonly FunctionMaker _maker = new(catalog, state);
    private readonly ViewMaker _views = new(catalog, state, names);
    private readonly Dictionary<string, Options> _options = [];
    private readonly Dictionary<(string Type, int At, int End), (GivenValue Value, double Score)?> _best = [];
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
            return [.. Likeliest(made, kind).Select(Meaning)];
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
        return isNew ? [.. others.Select(Meaning), changed] : [changed, .. others.Select(Meaning)];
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
        var all = new List<(double Score, Meaning Meaning)>();
        foreach (var kind in (FunctionKind[])[FunctionKind.Event, FunctionKind.Condition, FunctionKind.Action])
        {
            // What is ready for a value is another for each kind.
            var one = new Shorthand(catalog, state, names);
            one.Begin(trigger, new FunctionPlace(), kind, line, pointed);
            if (one._words.Count > 0)
            {
                all.AddRange(one.Likeliest(one.New(kind, 0, line), kind).Select(each => (each.Score, one.Meaning(each))));
            }
        }

        return [.. all.OrderByDescending(each => each.Score).Select(each => each.Meaning).Take(Most)];
    }

    private void Begin(
        TriggerDefinition trigger, FunctionPlace place, FunctionKind kind, string line, IReadOnlyList<Choice> pointed)
    {
        _words = Words.Typed(line);
        _pointed = pointed;
        _inEvent = kind == FunctionKind.Event;
        _hands = AtHand.For(catalog, trigger, place, kind);
        _empty = _inEvent ? new HashSet<string>() : EventValues.Empty(catalog, trigger);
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
    private sealed record Step(double Score, Step? Rest = null, int Index = -1, GivenValue? Value = null, int Unused = -1)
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

        public (Option Option, double Score)? Best(IReadOnlyList<Word> span)
        {
            (Option, double)? top = null;
            var fits = span.Select(FitOf).ToList();
            foreach (var at in fits[0].That)
            {
                if (fits.Exists(each => each.Fit[at] == 0))
                {
                    continue;
                }

                var option = all[at];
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

        private (byte[] Fit, List<int> That) FitOf(Word word)
        {
            if (!_fits.TryGetValue(word.Text, out var fits))
            {
                fits = (new byte[all.Count], []);
                foreach (var (at, option) in all.Index())
                {
                    foreach (var own in option.Words)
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
    private sealed record Option(GivenValue Value, string[] Words, int Size, double Rank, string[] Own, bool IsPlain);

    private Meaning Meaning(Reading reading)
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

    private Meaning Changed(TriggerFunction function, Reading change)
    {
        var known = change.Function;
        var copy = function.Copy();
        var values = All(function.Parameters.Count, change.Values);
        _maker.Fill(copy, values, _inEvent);
        return new Meaning(
            known.Kind, known.Name, known.Title, known.Category?.Key ?? "", Parts(copy, change.Values), values, null, change.Unused, Changes: true);
    }

    private IReadOnlyList<MeaningPart> Parts(TriggerFunction function, IReadOnlyDictionary<int, GivenValue> said) =>
    [
        .. _views.Function(function, "").Sentence.Select(part => new MeaningPart(
            part.Parameter == null ? part.Text : ViewMaker.Bare(part.Text),
            part.Parameter == null ? null : said.ContainsKey(int.Parse(part.Parameter.Path["/p".Length..], CultureInfo.InvariantCulture)))),
    ];

    private static IReadOnlyList<GivenValue?> All(int count, IReadOnlyDictionary<int, GivenValue> values) =>
        [.. Enumerable.Range(0, count).Select(index => values.GetValueOrDefault(index))];

    // The functions whose names have the words of the line, for one that knows the name and not the values.
    private IEnumerable<CatalogFunction> Named(FunctionKind kind)
    {
        var wanted = _words.Select(word => word.Text).ToList();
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
        return Spread(known, types, 0, line);
    }

    /// <summary>What the words from one on mean for a new function.</summary>
    private IReadOnlyList<Reading> New(FunctionKind kind, int from, string line)
    {
        if (from == 0 && kind == FunctionKind.Action && _words is [{ Text: "if" }, _, ..]
            && New(FunctionKind.Condition, 1, line).FirstOrDefault() is { } test
            && catalog.Function(FunctionKind.Action, "IfThenElseMultiple") is { } branches)
        {
            return [new Reading(branches, new Dictionary<int, GivenValue>()) { Score = test.Score + 10, Test = test }];
        }

        var best = new Dictionary<CatalogFunction, Reading>();
        foreach (var (function, taken, score) in Candidates(kind, from))
        {
            var types = function.Arguments;
            if (function.Name == "SetVariable" && taken < _words.Count)
            {
                if (VariableOf(_words[taken]) is not { } variable)
                {
                    continue;
                }

                types = [types[0], variable];
            }

            var got = Spread(function, types, taken, line);

            // One that does a single function is the old form of the one with a list of them.
            var total = score + got.Score + (function.Name == "SetVariable" ? 8 : 0) - (types.Contains("code") ? 12 : 0);
            if (!best.TryGetValue(function, out var other) || total > other.Score)
            {
                best[function] = got with { Score = total };
            }
        }

        return [.. best.Values.OrderByDescending(reading => reading.Score)];
    }

    // The functions that the first words can name, with how many words that takes.
    private IEnumerable<(CatalogFunction Function, int Taken, double Score)> Candidates(FunctionKind kind, int from)
    {
        var often = OftenUsed.Functions[kind];
        var all = new List<(CatalogFunction Function, int Taken, double Score)>();
        foreach (var function in catalog.Functions.Where(each => each.Kind == kind && each.Offered))
        {
            var own = Words.In(string.Join(' ', function.Sentence.Where(part => part.Argument == null)
                .Select(part => part.Text).Prepend(function.Title)));
            var also = Words.In(OftenUsed.AlsoCalled.GetValueOrDefault(function.Name, ""));
            var verb = function.Sentence is [{ Argument: null } start, ..] ? Words.In(start.Text).FirstOrDefault() : null;
            var isOften = often.Contains(function.Name);
            var score = isOften ? 5.0 : 0;
            for (var at = from; at < _words.Count && _words[at] is { Quote: null, Point: null } word; at++)
            {
                var place = Array.FindIndex(own, each => each.StartsWith(word.Text, StringComparison.Ordinal));
                if (place >= 0)
                {
                    score += (own[place] == word.Text ? 13 : 9) - Math.Min(place, 4) + (at == from && word.Text == verb ? 4 : 0);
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

            // Nobody names a comparison, and a line can begin with a unit that something is to happen to.
            if (isOften)
            {
                var compares = kind == FunctionKind.Condition && often.Take(OftenUsed.Comparisons).Contains(function.Name);
                all.Add((function, from, compares ? 4 : -4));
            }
        }

        return all.OrderByDescending(each => each.Score).Take(MostCandidates);
    }

    // The type of the variable that a word names: the one of that name before one that only begins so.
    private string? VariableOf(Word word) => state.Variables
        .Where(variable => Words.In(variable.Name) is [var first, ..] && Words.Begins(first, word.Text))
        .OrderByDescending(variable => variable.Name.Equals(word.Text, StringComparison.OrdinalIgnoreCase))
        .FirstOrDefault()?.Type;

    /// <summary>The best way to spread the words from one on over the parameters of a function.</summary>
    private Reading Spread(CatalogFunction function, IReadOnlyList<string> types, int from, string line)
    {
        var own = function.Sentence.Where(part => part.Argument == null).SelectMany(part => Words.In(part.Text)).ToHashSet();
        var leads = types.Select((_, index) =>
        {
            var at = function.Sentence.Index().FirstOrDefault(part => part.Item.Argument == index).Index;
            return at > 0 && function.Sentence[at - 1] is { Argument: null } before ? Words.In(before.Text).LastOrDefault() : null;
        }).ToList();
        var known = new Dictionary<(int, int), Step>();
        var steps = Walk(from, 0).All().ToList();
        var values = steps.Where(step => step.Value != null).ToDictionary(step => step.Index, step => step.Value!);
        var unused = steps.Where(step => step.Unused >= 0).Select(step => _words[step.Unused]).ToList();
        var score = steps.Count == 0 ? 0 : steps[0].Score;

        // What is left is the text, where the function still wants one.
        var text = types.Index().Where(each => !values.ContainsKey(each.Index) && TakesText(each.Item))
            .Select(each => each.Index).FirstOrDefault(-1);
        if (text >= 0 && unused.Count > 0 && !_words.Any(word => word.Quote != null))
        {
            // With the sign before its first word: "-kill" in the chat.
            var start = line.LastIndexOf(' ', unused[0].Start) + 1;
            values[text] = new GivenValue(ParameterKind.Value, line[start..].Trim(), null);
            score += (unused.Count * 9) + 4;
            unused = [];
        }

        return new Reading(function, values) { Score = score, Unused = [.. unused.Select(word => word.Quote ?? word.Text)] };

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
            top = word.Small || own.Contains(word.Text)
                ? new Step(skipped.Score, skipped)
                : new Step(skipped.Score - 9, skipped, Unused: at);
            for (var index = 0; index < types.Count && !word.Small; index++)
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

                    // "Facing 90": the word before a value says which it is.
                    var led = leads[index] != null && at > from && _words[at - 1].Text == leads[index] ? 14 : 0;
                    isVague = isVague && (own.Contains(_words[end].Text) || OfTypes.Contains(_words[end].Text));
                    var vague = isVague ? 10 : 0;

                    // "Owner of killing unit" is one value, and not an owner and a unit.
                    var torn = at > from && _words[at - 1].Text == "of" ? 15 : 0;
                    var rest = Walk(end + 1, filled | (1 << index));
                    var score = best.Score - vague - torn + led - (index * 0.03 * (_words.Count - at)) + rest.Score;
                    if (score > top.Score)
                    {
                        top = new Step(score, rest, index, best.Value);
                    }
                }
            }

            return known[(at, filled)] = top;
        }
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
        var first = span[0];
        if (first.Quote != null || first.Point != null)
        {
            return span.Count > 1 ? null
                : first.Quote is { } quote && TakesText(type) ? (new GivenValue(ParameterKind.Value, quote, null), 25)
                : first.Point is { } point && type == "location" && !_inEvent ? (Point(point.X, point.Y), 25)
                : null;
        }

        if (first.Number is { } number)
        {
            // The number of a thing comes after its name.
            return span.Count > 1 || type is not ("integer" or "real") ? null
                : (new GivenValue(ParameterKind.Value, type == "integer" ? Whole(number) : first.Text.TrimEnd('%').TrimStart('+'), null), 13);
        }

        return type is "Null" or "code" || span.Any(word => word.Quote != null || word.Point != null) ? null
            : OptionsOf(type).Best(span) is { } best ? (best.Option.Value, best.Score)
            : null;

        static string Whole(double number) => Math.Round(number).ToString("0", CultureInfo.InvariantCulture);
    }

    private static GivenValue Point(double x, double y) => new(ParameterKind.Function, "Location",
    [
        new GivenValue(ParameterKind.Value, x.ToString("0.0", CultureInfo.InvariantCulture), null),
        new GivenValue(ParameterKind.Value, y.ToString("0.0", CultureInfo.InvariantCulture), null),
    ]);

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
            yield return Of(new GivenValue(ParameterKind.Preset, preset.Value, null), preset.Text, type is "integer" or "real" ? 2 : 30);
        }

        foreach (var thing in ParameterTypes.ObjectOf(type) is { } kind ? names.Objects(kind) : [])
        {
            yield return Of(new GivenValue(ParameterKind.Value, thing.Value, null), $"{thing.Text} {thing.Value}", 30);
        }

        foreach (var variable in _views.VariablesFor(type))
        {
            yield return Of(new GivenValue(ParameterKind.Variable, variable.Value, null), variable.Text.Replace("<gen>", "", StringComparison.Ordinal), 24);
        }

        var often = OftenUsed.Values.GetValueOrDefault(type, []);
        var here = _hands.Select(hand => hand.Name).ToHashSet();
        foreach (var function in _views.FunctionsFor(type, _inEvent))
        {
            if (!_empty.Contains(function.Name) && !here.Contains(function.Name))
            {
                var place = often.Index().Where(each => each.Item == function.Name).Select(each => each.Index).FirstOrDefault(-1);
                yield return Of(
                    new GivenValue(ParameterKind.Function, function.Name, null), $"{function.Reads} {function.Title}", place < 0 ? 0 : 16 - place);
            }
        }
    }

    private Option Of(GivenValue value, string text, double rank)
    {
        var words = Words.In(text);
        var own = value is { Kind: ParameterKind.Function, Inside.Count: > 0 } ? Words.In(OwnOf(value)).Where(IsLarge).ToArray() : [];
        return new Option(value, words, words.Count(IsLarge), rank, own, ReadyValues.IsPlain(value.Value));

        static bool IsLarge(string word) => !Word.IsSmall(word);
    }

    // What a function says before its first value: "Owner of".
    private string OwnOf(GivenValue value) => value.Kind == ParameterKind.Function
        ? catalog.Function(FunctionKind.Call, value.Value)?.Sentence.FirstOrDefault(part => part.Argument == null)?.Text ?? ""
        : "";
}
