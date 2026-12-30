using System.Text.RegularExpressions;
using MoonwellEditor.Files;
using MoonwellEditor.MapScript;
using War3Net.Build.Script;

namespace MoonwellEditor.Triggers;

/// <summary>
/// The map's variables in the user's own Lua. The script has a variable that an event waits for in the game's table
/// <c>globals</c>, and any other outside it, but the user's code stays as it is typed. So it stops working when such an event is
/// added or goes, and World Editor does not say so.
/// </summary>
internal static partial class OwnNames
{
    // How many places a note names.
    private const int Most = 3;

    /// <summary>For the user: each variable that their code has where it is not, and where that code is.</summary>
    /// <param name="state">The triggers.</param>
    /// <param name="watched">The variables that an event waits for, as the script has them (<c>udg_Life</c>).</param>
    public static IReadOnlyList<string> Notes(TriggerState state, IReadOnlySet<string> watched)
    {
        var code = Own(state).Select(own => (own.Place, Code: ScriptCode.Of(own.Lines, lua: true))).ToList();
        var variables = state.Variables.Select(variable => "udg_" + variable.Name).ToHashSet(StringComparer.Ordinal);

        // Code that puts something of its own in the table may put any name there.
        var fields = !code.Exists(own => AddsFields().IsMatch(own.Code));
        return
        [
            .. code
                .SelectMany(own => Variable().Matches(own.Code)
                    .Select(match => (own.Place, Name: match.Groups["name"].Value, Field: match.Groups["field"].Success)))
                .Where(use => variables.Contains(use.Name) && use.Field != watched.Contains(use.Name) && (fields || !use.Field))
                .GroupBy(use => (use.Name, use.Field), use => use.Place)
                .Select(uses => Note(uses.Key.Name, uses.Key.Field, [.. uses.Distinct(StringComparer.Ordinal)])),
        ];
    }

    private static string Note(string name, bool field, IReadOnlyList<string> places)
    {
        var shown = string.Join(", ", places.Take(Most)) + (places.Count > Most ? ", …" : "");
        return field
            ? Texts.Get("trigger.nameNotInGlobals", ("name", name), ("places", shown))
            : Texts.Get("trigger.nameInGlobals", ("name", name), ("places", shown));
    }

    // The user's code that is in the script, and what it is in.
    private static IEnumerable<(string Place, IEnumerable<string> Lines)> Own(TriggerState state)
    {
        yield return (Texts.Get("trigger.mapScript"), [ScriptText.Shown(state.HeaderCode)]);
        foreach (var item in state.Live.OfType<TriggerDefinition>().Where(item => item is { IsEnabled: true, IsComment: false }))
        {
            yield return (
                $"\"{item.Name}\"",
                item.Type == TriggerItemType.Script || item.IsCustomTextTrigger ? [state.CodeOf(item.Id)] : Functions.OwnCode(item.Functions));
        }
    }

    // One dot before it makes it a field of something else, two join it to a text.
    [GeneratedRegex(@"(?<!\w)(?<!(?<!\.)\.)(?<field>globals\s*\.\s*)?(?<name>udg_\w+)")]
    private static partial Regex Variable();

    [GeneratedRegex(@"(?<![\w.])globals\s*\(")]
    private static partial Regex AddsFields();
}
