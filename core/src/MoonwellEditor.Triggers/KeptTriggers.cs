using MoonwellEditor.MapScript;
using War3Net.Build.Info;

namespace MoonwellEditor.Triggers;

/// <summary>
/// The triggers a map's script goes on having while those of its files cannot go into it. The file with the cards' places says so
/// (<see cref="TriggerDocument.LayoutFor"/>), for when the map is opened again: the script alone does not tell that they are the
/// map's own, and not those of a protected map.
/// </summary>
/// <param name="Names">The variables of the triggers that the map's files had when the script was made.</param>
/// <param name="Code">
/// What those put in the script (<see cref="TriggerCode.Hash"/>). Null when they could not go in either: the script is from before
/// them then, and can have its triggers by other names.
/// </param>
/// <param name="Script">The script it is about (<see cref="ScriptFile.HashOf"/>); empty while that is not made yet.</param>
public sealed record KeptTriggers(IReadOnlySet<string> Names, string? Code, string Script = "")
{
    /// <summary>The names of the user's own functions that those put in the script; none for a file from before it had them.</summary>
    public IReadOnlySet<string> Functions { get; init; } = new HashSet<string>();

    /// <summary>
    /// The user's own code in them. The file does not have it, so it is not known any more once the map was opened again: null then.
    /// </summary>
    public KnownCode? Own { get; init; }

    /// <summary>
    /// What a map's files say of its script. Null for nothing, and when they speak of another one: World Editor has made the
    /// script since then.
    /// </summary>
    /// <param name="read">Gives a file of the map; null when it has none.</param>
    /// <param name="archive">Whether the map is an archive (<see cref="ScriptFile.Find"/>).</param>
    public static KeptTriggers? In(Func<string, byte[]?> read, bool archive) =>
        CardLayout.Kept(read(CardLayout.FileName)) is { } kept
        && Enum.GetValues<ScriptLanguage>().Any(language =>
            ScriptFile.Find(language, archive, read) is { } name && ScriptFile.HashOf(read(name)!) == kept.Script)
            ? kept
            : null;
}
