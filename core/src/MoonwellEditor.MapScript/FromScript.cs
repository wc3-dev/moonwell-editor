namespace MoonwellEditor.MapScript;

/// <summary>
/// What a map's script tells of its things and the map's files do not, and what World Editor's versions write each in their own way. That
/// goes on counting for what a save writes again.
/// </summary>
/// <param name="Lengths">How long its sounds play.</param>
/// <param name="Rows">The rows of the game's sound tables that its sounds have their values from.</param>
/// <param name="Units">How it makes its units.</param>
internal sealed record FromScript(SoundLengths Lengths, SoundRows Rows, UnitWays Units)
{
    /// <summary>That of no script.</summary>
    public static FromScript None { get; } = new(SoundLengths.None, SoundRows.None, UnitWays.Now);

    /// <summary>That of a script.</summary>
    /// <param name="script">The script.</param>
    /// <param name="files">The map's files.</param>
    /// <param name="changed">The names of the files that a save has changed.</param>
    public static FromScript In(Script script, PlacedFiles files, IEnumerable<string> changed) =>
        new(SoundLengths.In(script, changed), SoundRows.In(script), UnitWays.In(script, files.Info));
}
