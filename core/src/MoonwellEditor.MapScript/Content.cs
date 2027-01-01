using System.Globalization;
using System.Text.RegularExpressions;

namespace MoonwellEditor.MapScript;

/// <summary>
/// What World Editor writes for one part, or what a script has of it: the lines under its banners (in Lua, its functions),
/// its variables' lines in the globals, <c>main</c>'s calls of its functions, and its own lines in <c>main</c> or
/// <c>config</c>. A piece without lines is not there.
/// </summary>
internal sealed partial class Content
{
    private readonly Dictionary<Section, IReadOnlyList<string>> _sections = [];

    public IReadOnlyDictionary<Section, IReadOnlyList<string>> Sections => _sections;

    public IReadOnlyList<string> Variables { get; set; } = [];

    public IReadOnlyList<string> Calls { get; init; } = [];

    public IReadOnlyList<string> Lines { get; init; } = [];

    /// <summary>Its local variables of <c>main</c>.</summary>
    public IReadOnlyList<string> Locals { get; init; } = [];

    /// <summary>Every line of it.</summary>
    public IEnumerable<string> All => _sections.Values.SelectMany(lines => lines).Concat(Variables).Concat(Calls).Concat(Lines).Concat(Locals);

    /// <summary>The lines that declare something: its variables, and its functions' first lines.</summary>
    public IEnumerable<string> Declarations => Variables.Concat(_sections.Values.SelectMany(lines => lines).Where(Script.IsFunction));

    /// <summary>Whether it has anything.</summary>
    public bool Any => All.Any();

    /// <summary>Adds a section's lines, when it has any.</summary>
    public Content With(Section section, IReadOnlyList<string> lines)
    {
        if (lines.Count > 0)
        {
            _sections[section] = lines;
        }

        return this;
    }

    /// <summary>Whether another content says the same, however its lines are spaced and set apart.</summary>
    public bool Same(Content other) => Difference(other) == null;

    /// <summary>Where another content first says something else, for a test to show; null when it says the same.</summary>
    public string? Difference(Content other)
    {
        foreach (var section in _sections.Keys.Union(other._sections.Keys))
        {
            if (Difference(section.ToString(), _sections.GetValueOrDefault(section) ?? [], other._sections.GetValueOrDefault(section) ?? []) is { } found)
            {
                return found;
            }
        }

        return Difference(nameof(Variables), Variables, other.Variables)
            ?? Difference(nameof(Calls), Calls, other.Calls)
            ?? Difference(nameof(Lines), Lines, other.Lines)
            ?? Difference(nameof(Locals), Locals, other.Locals);
    }

    /// <summary>
    /// A line without the spaces outside its strings, which change nothing in it: World Editor's versions, and the JassHelper it
    /// can send a script through, each have their own.
    /// </summary>
    public static string Plain(string line) => Space().Replace(
        line, found => found.Groups["end"].Success ? found.Value : string.Concat(found.Value.Where(each => !char.IsWhiteSpace(each))));

    /// <summary>Whether a line says the same as one of some others, however both are spaced.</summary>
    public static Predicate<string> Among(IEnumerable<string> lines)
    {
        var others = lines.Select(Plain).Distinct().ToLookup(line => Angle().Replace(line, "#"), StringComparer.Ordinal);
        return line => Plain(line) is var plain && others[Angle().Replace(plain, "#")].Any(other => plain == other || SameButForAngles(plain, other));
    }

    private static string? Difference(string piece, IReadOnlyList<string> one, IReadOnlyList<string> other)
    {
        var left = Normal(one);
        var right = Normal(other);
        for (var i = 0; i < Math.Max(left.Count, right.Count); i++)
        {
            var (a, b) = (i < left.Count ? left[i] : "<none>", i < right.Count ? right[i] : "<none>");
            if (a != b && !SameButForAngles(a, b))
            {
                return $"{piece} line {i}: [{a}] [{b}]";
            }
        }

        return null;
    }

    private static List<string> Normal(IReadOnlyList<string> lines) => [.. lines.Select(Plain).Where(line => line.Length > 0)];

    // World Editor before 1.31 has another last digit in one angle of a hundred.
    private static bool SameButForAngles(string one, string other) =>
        Angle().Replace(one, "#") == Angle().Replace(other, "#")
        && Angle().Matches(one).Zip(Angle().Matches(other)).All(pair => Math.Abs(Number(pair.First) - Number(pair.Second)) <= 0.001m);

    private static decimal Number(Match match) => decimal.Parse(match.ValueSpan, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"-?\d+\.\d{3}(?!\d)")]
    private static partial Regex Angle();

    // A string that the line does not end is looked through once: from no other quote in it does one end either.
    [GeneratedRegex("""
        "[^"\\]*(?:\\.[^"\\]*)*(?<end>")?|\s+
        """)]
    private static partial Regex Space();
}
