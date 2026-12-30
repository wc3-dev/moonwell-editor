using System.Globalization;
using System.Text.RegularExpressions;
using MoonwellEditor.Files.Sounds;
using War3Net.Build.Audio;
using War3Net.CodeAnalysis.Jass;

namespace MoonwellEditor.MapScript;

/// <summary>How long the sounds of a script play, as it says, by their files.</summary>
internal sealed partial class SoundLengths
{
    /// <summary>What stands for a length that a script leaves out, as World Editor before 1.31 did for a file that it could not read.</summary>
    public const int NotSaid = -1;

    // By the variable and the file, and by the file alone: a sound can have got another name.
    private readonly Dictionary<(string Name, string Path), int> _bySound = [];
    private readonly Dictionary<string, int> _byPath = new(StringComparer.Ordinal);
    private readonly HashSet<string> _changed;

    private SoundLengths(IEnumerable<string> changed) =>
        _changed = changed.Select(GameSounds.PlainOf).ToHashSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>Those of no script.</summary>
    public static SoundLengths None { get; } = new([]);

    /// <summary>The lengths in a script, but for files that are other ones now.</summary>
    /// <param name="script">The script.</param>
    /// <param name="changed">The names of the files that a save has changed.</param>
    public static SoundLengths In(Script script, IEnumerable<string> changed)
    {
        var lengths = new SoundLengths(changed);
        var made = ("", "");
        foreach (var line in script.Part(Section.Sounds))
        {
            if (Made().Match(line) is { Success: true } sound)
            {
                made = (sound.Groups["name"].Value, sound.Groups["path"].Value);
                lengths._bySound[made] = NotSaid;
            }
            else if (Length().Match(line) is { Success: true } length
                && length.Groups["name"].Value == made.Item1
                && int.TryParse(length.Groups["length"].ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture, out var milliseconds))
            {
                lengths._bySound[made] = milliseconds;
                lengths._byPath.TryAdd(made.Item2, milliseconds);
            }
        }

        return lengths;
    }

    /// <summary>
    /// What the script says of a sound; <see cref="NotSaid"/> when it only makes it. Null when it does not make it, or the file is another
    /// one now.
    /// </summary>
    public int? Of(Sound sound)
    {
        var written = JassLiteral.String(sound.FilePath)[1..^1];
        return _changed.Contains(GameSounds.PlainOf(sound.FilePath)) ? null
            : _bySound.TryGetValue((sound.Name, written), out var own) ? own
            : _byPath.TryGetValue(written, out var other) ? other
            : null;
    }

    [GeneratedRegex(@"^\s*(?:set )?(?<name>gg_snd_\w+)\s*=\s*CreateSound\(\s*""(?<path>(?:[^""\\]|\\.)*)""")]
    internal static partial Regex Made();

    [GeneratedRegex(@"^\s*(?:call )?SetSoundDuration\(\s*(?<name>gg_snd_\w+),\s*(?<length>\d+)\s*\)")]
    private static partial Regex Length();
}
