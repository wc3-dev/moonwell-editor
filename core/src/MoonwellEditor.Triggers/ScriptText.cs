using System.Text;
using System.Text.RegularExpressions;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;

namespace MoonwellEditor.Triggers;

/// <summary>The texts the user writes in a map's triggers, and how the files hold them.</summary>
internal static partial class ScriptText
{
    // World Editor ends a script with this, and counts it in the script's length.
    private const char End = '\0';

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>A stored script as the user sees it.</summary>
    public static string Shown(string stored) => stored.TrimEnd(End);

    /// <summary>
    /// The map's own script as it goes into the map's. World Editor writes it as a format, and of nothing else the user writes: two
    /// <c>%</c> give one there. What it makes of a single one is garbage, so that stays as it is.
    /// </summary>
    public static string Written(string header) => header.Replace("%%", "%", StringComparison.Ordinal);

    /// <summary>A text's lines. Some maps have a carriage return too many at a line's end: it stays there, as in their script.</summary>
    public static string[] Lines(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');

    /// <summary>A script as World Editor stores it; the one it had when only line ends differ, as a page has its own.</summary>
    /// <exception cref="RefusedException"><see cref="TriggersError.BadTriggerText"/>.</exception>
    public static string Stored(string script, string before)
    {
        var text = Text(script, Shown(before));
        return text == Shown(before) ? before : text.Length == 0 ? "" : text + End;
    }

    /// <summary>
    /// A text with several lines as World Editor writes it, each line ending with a carriage return too; the one it had when
    /// only line ends differ.
    /// </summary>
    /// <exception cref="RefusedException"><see cref="TriggersError.BadTriggerText"/>.</exception>
    public static string Text(string text, string before)
    {
        Check(text);
        var written = LineEnd().Replace(text, "\r\n");
        return written == LineEnd().Replace(before, "\r\n") ? before : written;
    }

    /// <summary>Refuses a text that a map file cannot hold.</summary>
    /// <exception cref="RefusedException"><see cref="TriggersError.BadTriggerText"/>.</exception>
    public static void Check(string text)
    {
        try
        {
            Utf8.GetByteCount(text);
            if (!text.Contains(End))
            {
                return;
            }
        }
        catch (EncoderFallbackException)
        {
        }

        throw new RefusedException(TriggersError.BadTriggerText, Texts.Get("error.badText"));
    }

    [GeneratedRegex(@"\r\n|\r|\n")]
    private static partial Regex LineEnd();
}
