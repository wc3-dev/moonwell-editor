using MoonwellEditor.Files;

namespace MoonwellEditor.App;

/// <summary>
/// The system's dialogs, in front of the window. The core asks on a thread of its own, and a dialog needs the window's.
/// </summary>
internal sealed class Dialogs(Form window) : IDialogs
{
    public string? AskFolder(string text) => window.Invoke(() =>
    {
        using var dialog = new FolderBrowserDialog { Description = text, UseDescriptionForTitle = true };
        return dialog.ShowDialog(window) == DialogResult.OK ? dialog.SelectedPath : null;
    });

    public string? AskArchive(string text) => window.Invoke(() =>
    {
        using var dialog = new OpenFileDialog
        {
            Title = text,
            Filter = $"{Texts.Archives}|*.w3x;*.w3m",
            RestoreDirectory = true,
        };
        return dialog.ShowDialog(window) == DialogResult.OK ? dialog.FileName : null;
    });

    // A folder map is called as an archive is, as World Editor calls those it saves.
    public MapPlace? AskNewMap(string text) => window.Invoke(() =>
    {
        using var dialog = new SaveFileDialog
        {
            Title = text,
            Filter = $"{Texts.NewArchive}|*.w3x|{Texts.NewFolder}|*.w3x",
            DefaultExt = "w3x",
            RestoreDirectory = true,
        };
        return dialog.ShowDialog(window) == DialogResult.OK
            ? new MapPlace(dialog.FileName, Folder: dialog.FilterIndex == 2)
            : null;
    });
}
