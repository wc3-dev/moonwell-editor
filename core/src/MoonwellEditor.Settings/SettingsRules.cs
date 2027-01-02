using System.Text.RegularExpressions;

namespace MoonwellEditor.Settings;

/// <summary>What the page and the core both know of the files in the <c>.moonwell</c> folder.</summary>
public static partial class SettingsRules
{
    /// <summary>
    /// The files the page may write, by their place in the folder: a name is letters, digits, spaces, dots, dashes and
    /// underscores, so it cannot leave its folder. It is a regular expression that means the same in C# and JavaScript.
    /// </summary>
    public static string Writable =>
        "^(?:settings\\.json|hotkeys\\.json|themes/[A-Za-z0-9][A-Za-z0-9 ._-]*\\.json|schemas/[A-Za-z0-9][A-Za-z0-9 ._-]*\\.schema\\.json)(?![\\s\\S])";

    /// <summary>In <c>settings.json</c>, the Warcraft III folder; missing or null for the install found.</summary>
    public static string GameFolder => "game.folder";

    /// <summary>In <c>settings.json</c>, whether the last map opens at start.</summary>
    public static string ReopenLastMap => "editor.reopenLastMap";

    /// <summary>In <c>settings.json</c>, whether the editor asks GitHub for a newer version of itself.</summary>
    public static string CheckForUpdates => "editor.checkForUpdates";

    /// <summary>In <c>settings.json</c>, the graphics mode maps are shown in: <c>sd</c>, <c>hd</c> or <c>de</c>.</summary>
    public static string GraphicsMode => "game.graphicsMode";

    /// <summary>The graphics mode when none is chosen.</summary>
    public static string DefaultGraphicsMode => "de";

    /// <summary>In <c>settings.json</c>, the size of the whole page in percent, one of <see cref="Scales"/>.</summary>
    public static string Scale => "appearance.uiScale";

    /// <summary>The sizes the page can have, in percent.</summary>
    public static IReadOnlyList<int> Scales { get; } = [80, 100, 120];

    /// <summary>The size it has when none is chosen.</summary>
    public static int DefaultScale => 100;

    /// <summary>
    /// In <c>state.json</c>, the theme the page showed last, <c>{ id, scheme, vars }</c>. Its <c>vars</c> are the page's CSS
    /// variables, two of which the window takes at the next start.
    /// </summary>
    public static string LastTheme => "lastTheme";

    /// <summary>The variable of <see cref="WindowColors.Gutter"/>.</summary>
    public static string GutterVariable => "--background-gutter";

    /// <summary>The variable of <see cref="WindowColors.Border"/>.</summary>
    public static string BorderVariable => "--border-normal";

    /// <summary>The colours of the default theme, for the first start.</summary>
    public static WindowColors DefaultColors { get; } = new("#0a0909", "#373636");

    internal static bool MayWrite(string file) => Regex.IsMatch(file, Writable, RegexOptions.CultureInvariant);

    /// <summary>Whether a text is a colour the window can take, <c>#rrggbb</c>.</summary>
    public static bool IsColor(string text) => HexColor().IsMatch(text);

    [GeneratedRegex(@"^#[0-9A-Fa-f]{6}\z")]
    private static partial Regex HexColor();
}

/// <summary>The colours the window has from the page's theme, each <c>#rrggbb</c>.</summary>
/// <param name="Gutter">What is between the page's panels: the window's background until the page has painted.</param>
/// <param name="Border">The panels' border, for the window's frame.</param>
public sealed record WindowColors(string Gutter, string Border);
