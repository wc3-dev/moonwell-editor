namespace MoonwellEditor.Settings;

/// <summary>The files of the <c>.moonwell</c> folder, as the page starts from them.</summary>
/// <param name="Folder">The folder's path.</param>
/// <param name="Settings">The text of <c>settings.json</c>; null when it is not there or unreadable.</param>
/// <param name="Hotkeys">The text of <c>hotkeys.json</c>; null when it is not there or unreadable.</param>
/// <param name="State">The text of <c>state.json</c>; null when it is not there or unreadable.</param>
/// <param name="Themes">The user's own themes.</param>
/// <param name="Unreadable">The files that are there but could not be read, by their place in the folder.</param>
public sealed record SettingsFiles(
    string Folder,
    string? Settings,
    string? Hotkeys,
    string? State,
    IReadOnlyList<ThemeText> Themes,
    IReadOnlyList<string> Unreadable);

/// <summary>One of the user's own themes.</summary>
/// <param name="File">Its place in the folder (<c>themes/name.json</c>).</param>
/// <param name="Text">The file's text.</param>
public sealed record ThemeText(string File, string Text);

/// <summary>A file that was saved or deleted, by the editor or another program.</summary>
/// <param name="File">
/// Its place in the folder: <c>settings.json</c>, <c>hotkeys.json</c> or <c>themes/name.json</c>. <c>state.json</c> is told of only when
/// it could not be read at the start, once it can be.
/// </param>
/// <param name="Text">Its text now; null when it was deleted or is unreadable.</param>
/// <param name="Unreadable">
/// Whether it is there but another program holds it, so that it cannot be read. It is told of again once it can be.
/// </param>
public sealed record SettingsChange(string File, string? Text, bool Unreadable = false);
