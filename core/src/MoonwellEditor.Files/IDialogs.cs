namespace MoonwellEditor.Files;

/// <summary>
/// The dialogs the core asks its user for a path with. The window shows its system's own; the development host has none.
/// Each is called on the thread of a command, returns when the user has answered, and gives null when they cancel.
/// </summary>
public interface IDialogs
{
    /// <summary>Asks for a folder, with a text that says which.</summary>
    string? AskFolder(string text);

    /// <summary>Asks for a map archive (<c>.w3x</c>, <c>.w3m</c>), with a text that says so.</summary>
    string? AskArchive(string text);

    /// <summary>
    /// Asks where a new map goes, with a text that says so, and before an archive that is there already is replaced.
    /// </summary>
    MapPlace? AskNewMap(string text);
}

/// <summary>Why a message that asks the user for a path is refused.</summary>
public enum DialogError
{
    /// <summary>The core has no window to show a dialog in: the page asks for the path itself.</summary>
    NoDialogs,
}
