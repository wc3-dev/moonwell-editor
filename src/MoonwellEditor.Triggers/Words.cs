using System.Globalization;
using System.Text.RegularExpressions;

namespace MoonwellEditor.Triggers;

/// <summary>A word of a line that the user types.</summary>
/// <param name="Text">The word in small letters; a number as it is typed.</param>
/// <param name="Start">Where it starts in the line.</param>
/// <param name="Quote">The text between quotes, which is one word; null for any other.</param>
/// <param name="Point">A point of the map: two numbers with a comma between them; null for any other.</param>
internal sealed record Word(string Text, int Start, string? Quote = null, (double X, double Y)? Point = null)
{
    private static readonly HashSet<string> SmallWords =
    [
        .. "a an the of for at to by in with on and from using is are then it be do this that into s".Split(' '),
    ];

    /// <summary>Whether it is one that only joins others.</summary>
    public bool Small => IsSmall(Text);

    /// <summary>The number it is; null when it is none.</summary>
    public double? Number => double.TryParse(
        Text.TrimEnd('%'), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number)
        ? number
        : null;

    /// <summary>Whether a word only joins others.</summary>
    public static bool IsSmall(string word) => SmallWords.Contains(word);
}

/// <summary>Takes texts apart into words, and finds one by its beginning.</summary>
internal static partial class Words
{
    /// <summary>The words of a line that the user types.</summary>
    public static IReadOnlyList<Word> Typed(string line) => [.. Piece().Matches(line).Select(match =>
        match.Groups["quote"] is { Success: true } quote ? new Word("\"", match.Index, Quote: quote.Value)
        : match.Groups["x"].Success ? new Word("(", match.Index, Point: (Number(match.Groups["x"]), Number(match.Groups["y"])))
        : new Word(match.Value.ToLowerInvariant(), match.Index))];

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

    private static double Number(Group group) => double.Parse(group.Value, CultureInfo.InvariantCulture);

    // A number with letters behind it, as 1.5s, is a word and no number: not the 1 of it either.
    [GeneratedRegex("""
        "(?<quote>[^"]*)"?|\(?(?<x>-?\d+(?:\.\d+)?)\s*,\s*(?<y>-?\d+(?:\.\d+)?)\)?|[+-]?\d+(?:\.\d+|(?!\.\d))%?(?![\p{L}\d])|(?:\d+\.)?[\p{L}\d]+
        """)]
    private static partial Regex Piece();

    [GeneratedRegex(@"[+-]?\d+(?:\.\d+|(?!\.\d))(?![\p{L}\d])|(?:\d+\.)?[\p{L}\d]+")]
    private static partial Regex Plain();
}
