using System.Text.RegularExpressions;
using War3Net.Build.Audio;
using War3Net.CodeAnalysis.Jass;

namespace MoonwellEditor.MapScript;

/// <summary>
/// The rows of the game's sound tables that a script names for its sounds. World Editor before 1.31 looked a sound's row up by its file,
/// and <c>war3map.w3s</c> does not say which it is.
/// </summary>
internal sealed partial class SoundRows
{
    // By the variable and the file, and by the file alone: a sound can have got another name.
    private readonly Dictionary<(string Name, string Path), string> _bySound = [];
    private readonly Dictionary<string, string> _byPath = new(StringComparer.Ordinal);

    private SoundRows()
    {
    }

    /// <summary>Those of no script.</summary>
    public static SoundRows None { get; } = new();

    /// <summary>Those that a script names.</summary>
    public static SoundRows In(Script script)
    {
        var rows = new SoundRows();
        var made = ("", "");
        foreach (var line in script.Part(Section.Sounds))
        {
            if (SoundLengths.Made().Match(line) is { Success: true } sound)
            {
                made = (sound.Groups["name"].Value, sound.Groups["path"].Value);
            }
            else if (Row().Match(line) is { Success: true } row && row.Groups["name"].Value == made.Item1)
            {
                rows._bySound[made] = row.Groups["row"].Value;
                rows._byPath.TryAdd(made.Item2, row.Groups["row"].Value);
            }
        }

        return rows;
    }

    /// <summary>
    /// The row that the script names for a sound, as it is written there; null for none, and for a sound with values of its own. An older
    /// file leaves all of them to the row. Of those an edit never sets the pitch's variance.
    /// </summary>
    public string? Of(Sound sound)
    {
        if (!string.IsNullOrEmpty(sound.SoundName) || sound.PitchVariance != SoundNumbers.Unset)
        {
            return null;
        }

        var written = JassLiteral.String(sound.FilePath)[1..^1];
        return _bySound.GetValueOrDefault((sound.Name, written)) ?? _byPath.GetValueOrDefault(written);
    }

    [GeneratedRegex(@"^\s*(?:call )?SetSoundParamsFromLabel\(\s*(?<name>gg_snd_\w+),\s*""(?<row>[^""\\]+)""\s*\)")]
    private static partial Regex Row();
}
