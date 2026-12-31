using System.Security.Cryptography;
using System.Text;
using War3Net.Build.Info;

namespace MoonwellEditor.MapScript;

/// <summary>The file a map has its script in.</summary>
public static class ScriptFile
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>Every name the file may have.</summary>
    public static IReadOnlyList<string> Names { get; } =
        ["war3map.j", @"scripts\war3map.j", "war3map.lua", @"scripts\war3map.lua"];

    /// <summary>World Editor's name for it: <c>war3map.j</c>, or <c>war3map.lua</c> for a Lua map.</summary>
    public static string NameOf(ScriptLanguage language) => language == ScriptLanguage.Lua ? Names[2] : Names[0];

    /// <summary>Whether a file of one of the <see cref="Names"/> has a script in a language.</summary>
    public static bool IsIn(string name, ScriptLanguage language) => name.EndsWith(NameOf(language), StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Where a map has it: an archive may hold it in a folder, a folder map keeps its files at the top. Null when the map has
    /// none, as a Moonwell project's: its build makes one from the map's files.
    /// </summary>
    public static string? Find(ScriptLanguage language, bool archive, Func<string, byte[]?> read)
    {
        var name = NameOf(language);
        return read(name) != null ? name
            : archive && read($@"scripts\{name}") != null ? $@"scripts\{name}"
            : null;
    }

    /// <summary>The file's text; null when it is not UTF-8.</summary>
    public static string? TextOf(byte[] bytes)
    {
        try
        {
            return Utf8.GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
    }

    /// <summary>A hash of the file (SHA-256), which tells one script from another.</summary>
    public static string HashOf(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    /// <summary>The file for a text.</summary>
    public static byte[] BytesOf(string text) => Utf8.GetBytes(text);
}
