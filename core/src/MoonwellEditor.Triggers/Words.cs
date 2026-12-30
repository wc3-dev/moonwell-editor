using System.Globalization;
using System.Text.RegularExpressions;

namespace MoonwellEditor.Triggers;

/// <summary>A word of a line that the user types.</summary>
/// <param name="Text">The word in small letters; a number or a point as it is typed.</param>
/// <param name="Start">Where it starts in the line.</param>
/// <param name="Quote">The text between quotes, which is one word; null for any other.</param>
/// <param name="Point">A point of the map: two numbers with a comma between them, as they are typed; null for any other.</param>
internal sealed record Word(string Text, int Start, string? Quote = null, (string X, string Y)? Point = null)
{
    /// <summary>The word that turns a condition round.</summary>
    public const string Not = "not";

    private static readonly HashSet<string> SmallWords =
    [
        .. "a an the of for at to by in with on and from using is are then it be do this that into s".Split(' '),
    ];

    /// <summary>Where the line goes on behind it.</summary>
    public int End { get; init; }

    /// <summary>The name of an array with its index between brackets, as "hero[1]", which is one word; null for any other.</summary>
    public (string Name, IReadOnlyList<Word> Index)? Array { get; init; }

    /// <summary>Whether it is one that only joins others.</summary>
    public bool Small => IsSmall(Text) && !IsName && !IsVariable;

    /// <summary>Whether it is a part of a name, though such words mostly join others: "this trigger".</summary>
    public bool IsName { get; init; }

    /// <summary>Whether it is the whole name of a variable that is called as such a word: "a".</summary>
    public bool IsVariable { get; init; }

    /// <summary>The number it is, as the script writes one; null when it is none. That of 1,5 is 1.5, though it can be a point too.</summary>
    public string? Digits { get; init; }

    /// <summary>Whether it is a sign, as <c>&gt;</c> or <c>+</c>. No name has one as a word.</summary>
    public bool IsSign => IsSignText(Text);

    /// <summary>Whether it is the sign of a sum, which no line can have yet.</summary>
    public bool IsSum => Text is "+" or "-" or "*" or "/";

    /// <summary>Whether a word is a sign.</summary>
    public static bool IsSignText(string word) => word is "+" or "-" or "*" or "/" or ['<' or '>' or '=' or '!', ..];

    /// <summary>Whether a word only joins others.</summary>
    public static bool IsSmall(string word) => SmallWords.Contains(word);
}

/// <summary>Takes texts apart into words, and finds one by its beginning.</summary>
internal static partial class Words
{
    /// <summary>The words of a line that the user types.</summary>
    public static IReadOnlyList<Word> Typed(string line) => [.. Piece().Matches(line).Select(match =>
        match.Groups["quote"] is { Success: true } quote ? new Word("\"", match.Index, Quote: quote.Value) { End = match.Index + match.Length }
        : match.Groups["x"].Success ? new Word(match.Value, match.Index, Point: (match.Groups["x"].Value, match.Groups["y"].Value))
        {
            End = match.Index + match.Length,
            Digits = IsInList(line, match) ? null : DigitsOf(match.Value),
        }
        : new Word(match.Groups["not"].Success ? Word.Not : match.Value.ToLowerInvariant(), match.Index)
        {
            End = match.Index + match.Length,
            Digits = DigitsOf(match.Value),
            IsName = match.Groups["name"].Success,
        })];

    /// <summary>The words of a name or a sentence.</summary>
    public static string[] In(string text) => [.. Plain().Matches(text.ToLowerInvariant()).Select(match => match.Value)];

    /// <summary>Whether a word is the beginning of one, or its plural.</summary>
    public static bool Begins(string own, string word) =>
        own.StartsWith(word, StringComparison.Ordinal)
        || (word.Length > 3 && word[^1] == 's' && own.AsSpan().StartsWith(word.AsSpan(0, word.Length - 1)));

    /// <summary>How well a text has all of some words; 0 when it lacks one, 1 for no words.</summary>
    public static double Match(string text, IReadOnlyList<string> wanted)
    {
        if (wanted.Count == 0)
        {
            return 1;
        }

        var has = In(text);
        var score = 1.0;
        foreach (var (index, word) in wanted.Index())
        {
            var at = Array.FindIndex(has, own => own.StartsWith(word, StringComparison.Ordinal));
            if (at < 0)
            {
                if (word.Length < 3 || !text.Contains(word, StringComparison.OrdinalIgnoreCase))
                {
                    return 0;
                }

                score += 0.5;
            }
            else
            {
                score += 3 + (has[at] == word ? 1 : 0) + (at == index ? 1 : 0);
            }
        }

        return score / (1 + (has.Length * 0.06));
    }

    /// <summary>Whether a line is one of the script that calls a function, in JASS: <c>call DoIt(1)</c>.</summary>
    public static bool IsCall(string line) => Call().IsMatch(line);

    // The 1,2 of "1,2,3" is no number of its own.
    private static bool IsInList(string line, Match match) =>
        line.AsSpan(match.Index + match.Length) is [',', >= '0' and <= '9', ..]
        || line.AsSpan(0, match.Index) is [.., >= '0' and <= '9', ','];

    // A comma stands before the thousands, as in 10,000, or for the point of 0,5.
    private static string? DigitsOf(string text)
    {
        var number = text.TrimEnd('%').TrimStart('+');
        number = Thousands().IsMatch(number)
            ? number.Replace(",", "", StringComparison.Ordinal)
            : number.Replace(',', '.');
        return double.TryParse(
            number, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out _) ? number : null;
    }

    // "Isn't" is a word for "not".
    private const string Quote = """
        "(?<quote>[^"]*)"?
        """;
    private const string Not = @"(?<not>(?:is|are|has|does)n['\u2019]?t(?!\p{L}))";

    // A sign right behind a word or a number is none of the number's own: "wave-1".
    // Nobody has to type the 0 of .5.
    private const string Unsigned = @"(?:\d+(?:\.\d+)?|(?<![\p{L}\d.)\]])\.\d+)";
    private const string Number = $@"(?:(?<![\p{{L}}\d)\]])[+-])?{Unsigned}";
    private const string Large = @"(?:(?<![\p{L}\d)\]])[+-])?[1-9]\d{0,2}(?:,\d{3}){2,}(?:\.\d+)?";
    private const string Point = $@"\(?(?<x>-?{Unsigned})\s*,\s*(?<y>-?{Unsigned})(?![\p{{L}}\d]|\.\d)\)?";

    // A number with letters behind it, as 1.5s or 1,2s, is a word and no number: not the 1 of it either.
    private const string NoLetters = @"(?![\p{L}\d]|[.,]\d)";
    private const string Letters = @"(?:\d+[.,])*[\p{L}\d]+";

    // A - or a / between two letters is a part of a name: "unit-type", "on/off".
    private const string Sign = @"[<>=]=?|!=|[+*]|(?<!\p{L})[-/]|[-/](?!\p{L})";

    private const string Name = @"(?<name>this(?=\s+trigger(?!\p{L})))";

    [GeneratedRegex($"{Quote}|{Large}%?{NoLetters}|{Point}|{Number}%?{NoLetters}|{Not}|{Name}|{Letters}|{Sign}", RegexOptions.IgnoreCase)]
    private static partial Regex Piece();

    [GeneratedRegex(@"^-?[1-9]\d{0,2}(?:,\d{3})+(?:\.\d+)?$")]
    private static partial Regex Thousands();

    [GeneratedRegex(@"^\s*call\s+[A-Za-z]\w*\s*\(.*\)\s*$")]
    private static partial Regex Call();

    [GeneratedRegex($"{Number}{NoLetters}|{Letters}")]
    private static partial Regex Plain();
}
