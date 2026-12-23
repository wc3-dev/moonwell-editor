using MoonwellEditor.Files;

namespace MoonwellEditor.Core;

/// <summary>What the program the core runs in gives it: the window, or the development host.</summary>
public sealed record EditorHost
{
    /// <summary>
    /// The folder the core keeps what it read of the game in, so the next start is fast. The old editor's is another, as the
    /// two write different files.
    /// </summary>
    public string CacheFolder { get; init; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MoonwellEditor", "core", "gamedata");

    /// <summary>Asks the user for a folder or a file; null where there is no window.</summary>
    public IDialogs? Dialogs { get; init; }

    /// <summary>The map the program was started with; null for none.</summary>
    public string? Map { get; init; }

    /// <summary>The Warcraft III folder; null to look for the install.</summary>
    public string? GameFolder { get; init; }

    /// <summary>
    /// A folder with an export of the game's data (<c>war3.w3mod</c>) to use in place of an install: for the tests, the
    /// samples and the development host only, as an export may be incomplete.
    /// </summary>
    public string? GameExport { get; init; }
}
