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
    /// <param name="text">The text.</param>
    /// <param name="like">The map it is a copy of, whose folder, name and kind it offers; null for one of its own.</param>
    /// <param name="extension">What an archive gets whose name the user types without one (<see cref="MapOptions.ExtensionOf"/>).</param>
    MapPlace? AskNewMap(string text, MapPlace? like = null, string extension = ".w3x");

    /// <summary>Asks for a file, with a text that says which, among those of some kinds.</summary>
    /// <param name="text">The text.</param>
    /// <param name="extensions">The kinds' extensions, such as <c>.mdl</c>.</param>
    string? AskFile(string text, IReadOnlyList<string> extensions);

    /// <summary>Asks for one or more files, with a text that says which.</summary>
    /// <param name="text">The text.</param>
    /// <param name="extensions">What they can be, by the extensions; null for files of any kind.</param>
    IReadOnlyList<string>? AskFiles(string text, IReadOnlyList<string>? extensions);

    /// <summary>Asks where a file goes, with a text that says so, and before one that is there already is replaced.</summary>
    /// <param name="text">The text.</param>
    /// <param name="name">The name it offers, without an extension.</param>
    /// <param name="extensions">What it can be, by the extensions; the first is what it is unless the user picks another.</param>
    string? AskNewFile(string text, string name, IReadOnlyList<string> extensions);
}

/// <summary>Why a message that asks the user for a path is refused.</summary>
public enum DialogError
{
    /// <summary>The core has no window to show a dialog in: the page asks for the path itself.</summary>
    NoDialogs,
}
