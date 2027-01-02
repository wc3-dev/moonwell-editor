using System.Diagnostics;
using MoonwellEditor.Files;
using MoonwellEditor.Play;
using MoonwellEditor.Terminal;

namespace MoonwellEditor.Core;

/// <summary>What the program the core runs in gives it: the window, or the development host.</summary>
public sealed record EditorHost
{
    /// <summary>
    /// The folder of the user's settings and themes. Every program must say which, so that a test or a tool never takes the
    /// user's own (<see cref="UsersSettings"/>) by mistake.
    /// </summary>
    public required string SettingsFolder { get; init; }

    /// <summary>
    /// The folder the core keeps what it read of the game in, so the next start is fast. The old editor's is another, as the
    /// two write different files.
    /// </summary>
    public string CacheFolder { get; init; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MoonwellEditor", "core", "gamedata");

    /// <summary>The window the page shows in; null where there is none.</summary>
    public IWindow? Window { get; init; }

    /// <summary>Asks the user for a folder or a file; null where there is no window.</summary>
    public IDialogs? Dialogs { get; init; }

    /// <summary>Starts a shell of the terminal in a console; null where there is none, and so no terminal.</summary>
    public StartConsole? Console { get; init; }

    /// <summary>The game that a map is played in.</summary>
    public IWarcraft Warcraft { get; init; } = new Warcraft();

    /// <summary>The folder for the copy of a map that is played. The game opens no map whose path is long.</summary>
    public string PlayFolder { get; init; } = Path.Combine(Path.GetTempPath(), "MoonwellEditor", "Play");

    /// <summary>Opens a folder or a file in the program the computer has for it.</summary>
    public Action<string> OpenPath { get; init; } =
        path => Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();

    /// <summary>The map the program was started with; null for none.</summary>
    public string? Map { get; init; }

    /// <summary>The Warcraft III folder, in place of the one in the settings; null for that one, or the install found.</summary>
    public string? GameFolder { get; init; }

    /// <summary>
    /// A folder with an export of the game's data (<c>war3.w3mod</c>) to use in place of an install: for the tests, the
    /// samples and the development host only, as an export may be incomplete.
    /// </summary>
    public string? GameExport { get; init; }

    /// <summary>Where faults are written down; null for nowhere, as for a test or a tool.</summary>
    public ErrorLog? Log { get; init; }

    /// <summary>The program's version; null for the core's own.</summary>
    public string? Version { get; init; }

    /// <summary>
    /// Where the latest release of the editor is asked for (<see cref="UpdatesSubject.OfGitHub"/>); null for nowhere, as for a test or a
    /// tool, which never goes online so.
    /// </summary>
    public Uri? LatestRelease { get; init; }

    /// <summary>The version of the WebView2 that shows the page; null when it is not known.</summary>
    public string? Browser { get; init; }

    /// <summary>
    /// The folder of the user's own settings: the one the variable <c>MOONWELL_EDITOR_HOME</c> names, else <c>.moonwell</c> in
    /// the user's home.
    /// </summary>
    public static string UsersSettings() => Settings.SettingsFolder.Default(Environment.GetEnvironmentVariable);
}
