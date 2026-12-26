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
    public MapPlace? AskNewMap(string text, MapPlace? like = null) => window.Invoke(() =>
    {
        using var dialog = new SaveFileDialog
        {
            Title = text,
            Filter = $"{(like == null ? $"{Texts.NewArchive}|*.w3x" : $"{Texts.Archives}|*.w3x;*.w3m")}|{Texts.NewFolder}|*.w3x",
            FilterIndex = like is { Folder: true } ? 2 : 1,
            DefaultExt = "w3x",
            InitialDirectory = Path.GetDirectoryName(like?.Path) ?? "",
            FileName = Path.GetFileName(like?.Path) ?? "",
            RestoreDirectory = true,
        };
        return dialog.ShowDialog(window) == DialogResult.OK
            ? new MapPlace(dialog.FileName, Folder: dialog.FilterIndex == 2)
            : null;
    });

    public string? AskFile(string text, IReadOnlyList<string> extensions) => window.Invoke(() =>
    {
        using var dialog = new OpenFileDialog { Title = text, Filter = KindsOf(extensions), RestoreDirectory = true };
        return dialog.ShowDialog(window) == DialogResult.OK ? dialog.FileName : null;
    });

    public IReadOnlyList<string>? AskFiles(string text, IReadOnlyList<string>? extensions) => window.Invoke(() =>
    {
        using var dialog = new OpenFileDialog
        {
            Title = text,
            Filter = extensions == null ? "*.*|*.*" : KindsOf(extensions),
            Multiselect = true,
            RestoreDirectory = true,
        };
        return dialog.ShowDialog(window) == DialogResult.OK ? dialog.FileNames : null;
    });

    public string? AskNewFile(string text, string name, IReadOnlyList<string> extensions) => window.Invoke(() =>
    {
        using var dialog = new SaveFileDialog
        {
            Title = text,
            FileName = name,
            Filter = string.Join('|', extensions.Select(extension => $"*{extension}|*{extension}")),
            DefaultExt = extensions[0].TrimStart('.'),
            RestoreDirectory = true,
        };
        return dialog.ShowDialog(window) == DialogResult.OK ? dialog.FileName : null;
    });

    // All the kinds at once: the user need not know which one it is.
    private static string KindsOf(IReadOnlyList<string> extensions)
    {
        var kinds = string.Join(';', extensions.Select(extension => $"*{extension}"));
        return $"{kinds}|{kinds}";
    }
}
