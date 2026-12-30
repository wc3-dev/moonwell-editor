using System.Text;
using System.Text.RegularExpressions;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;

namespace MoonwellEditor.Ai;

/// <summary>The text of an AI script that somebody wrote, and how its file holds it.</summary>
internal static partial class AiScriptText
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>
    /// The text in a file, without a mark of its encoding. One from before the game read UTF-8 has a letter for each byte, so that
    /// nothing in it is lost.
    /// </summary>
    public static string Shown(byte[] file)
    {
        var bytes = file.AsSpan(MarkOf(file).Length);
        try
        {
            return Utf8.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1.GetString(bytes);
        }
    }

    /// <summary>
    /// A text as a file has it that takes the place of another one: with the mark, the line ends and the encoding of that. It is that
    /// one when only line ends differ, as a page has its own. What the old encoding has no letter for makes all of it UTF-8.
    /// </summary>
    /// <exception cref="RefusedException"><see cref="AiError.BadAiValue"/>: no script can have such a text.</exception>
    public static byte[] Stored(string text, byte[] before)
    {
        var shown = Shown(before);
        if (LineEnd().Replace(text, "\n") == LineEnd().Replace(shown, "\n"))
        {
            return before;
        }

        var written = LineEnd().Replace(text, shown.Contains('\n') && !shown.Contains("\r\n", StringComparison.Ordinal) ? "\n" : "\r\n");
        var isOld = !IsUtf8(before) && written.All(letter => letter <= byte.MaxValue);
        try
        {
            return written.Contains('\0')
                ? throw new RefusedException(AiError.BadAiValue, Texts.Get("error.badText"))
                : [.. MarkOf(before), .. isOld ? Encoding.Latin1.GetBytes(written) : Utf8.GetBytes(written)];
        }
        catch (EncoderFallbackException exception)
        {
            throw new RefusedException(AiError.BadAiValue, Texts.Get("error.badText"), exception);
        }
    }

    private static ReadOnlySpan<byte> MarkOf(byte[] file) =>
        file.AsSpan().StartsWith(Encoding.UTF8.Preamble) ? Encoding.UTF8.Preamble : [];

    private static bool IsUtf8(byte[] file) => System.Text.Unicode.Utf8.IsValid(file);

    [GeneratedRegex(@"\r\n|\r|\n")]
    private static partial Regex LineEnd();
}
