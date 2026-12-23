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
}
