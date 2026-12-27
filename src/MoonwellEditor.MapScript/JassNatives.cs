using System.Text.RegularExpressions;

namespace MoonwellEditor.MapScript;

/// <summary>
/// The game's functions that the user's own JASS declares for itself, such as <c>native UnitAlive takes unit id returns boolean</c>. JASS
/// has such lines before every function, and each once. World Editor's JassHelper moves them there from wherever they are typed: right
/// behind the globals, only the first of a name.
/// </summary>
public static partial class JassNatives
{
    /// <summary>The name that a line declares; null for any other line.</summary>
    public static string? NameIn(string line) => Native().Match(line) is { Success: true } match ? match.Groups[1].Value : null;

    /// <summary>Lines without those that declare one.</summary>
    public static IReadOnlyList<string> Without(IEnumerable<string> lines) => [.. lines.Where(line => NameIn(line) == null)];

    /// <summary>The lines that declare one, the first of each name.</summary>
    public static IReadOnlyList<string> In(IEnumerable<string> lines) =>
        [.. lines.Where(line => NameIn(line) != null).DistinctBy(NameIn, StringComparer.Ordinal).Select(line => line.Trim())];

    [GeneratedRegex(@"^\s*(?:constant\s+)?native\s+(\w+)")]
    private static partial Regex Native();
}
