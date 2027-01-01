using System.Runtime.InteropServices;
using MoonwellEditor.Files;

namespace MoonwellEditor.App;

/// <summary>
/// The system's dialogs, in front of the window. The core asks on a thread of its own, and a dialog needs the window's.
/// </summary>
internal sealed class Dialogs(Form window) : IDialogs
{
    private int _open;

    // How many were opened so far.
    private int _shown;

    /// <summary>
    /// Closes the dialog that is open, as if the user had cancelled it. The core waits for its answer, and does nothing else that
    /// touches the map before that. For the window's thread.
    /// </summary>
    public async void Cancel()
    {
        // One that asks whether to replace a file takes nothing before that question is closed.
        const int maxTries = 50;
        for (var (shown, tries) = (_shown, 0);
            _open != 0 && shown == _shown && tries < maxTries && !window.IsDisposed && !window.Disposing;
            tries++)
        {
            Close();
            await Task.Delay(100);
        }
    }

    public string? AskFolder(string text) => Ask(() =>
    {
        using var dialog = new FolderBrowserDialog { Description = text, UseDescriptionForTitle = true };
        return Show(dialog) ? dialog.SelectedPath : null;
    });

    public string? AskArchive(string text) => Ask(() =>
    {
        using var dialog = new OpenFileDialog
        {
            Title = text,
            Filter = $"{Texts.MapsAndCampaigns}|*.w3x;*.w3m;*.w3n",
            RestoreDirectory = true,
        };
        return Show(dialog) ? dialog.FileName : null;
    });

    // A folder map is called as an archive is, as World Editor calls those it saves.
    public MapPlace? AskNewMap(string text, MapPlace? like = null, string extension = ".w3x") => Ask(() =>
    {
        // What Windows puts behind a name without an extension is the first of the kind that the user picks.
        var archives = like == null ? $"{Texts.NewArchive}|*.w3x"
            : $"{Texts.Archives}|{(extension == ".w3m" ? "*.w3m;*.w3x" : "*.w3x;*.w3m")}";
        // A campaign is an archive always.
        var kinds = extension == ".w3n" ? $"{Texts.Campaign}|*.w3n" : $"{archives}|{Texts.NewFolder}|*.w3x";
        var (folder, name) = PartsOf(like?.Path);
        using var dialog = new SaveFileDialog
        {
            Title = text,
            Filter = kinds,
            FilterIndex = like is { Folder: true } ? 2 : 1,
            DefaultExt = extension.TrimStart('.'),
            InitialDirectory = folder,
            FileName = name,
            RestoreDirectory = true,
        };
        return Show(dialog)
            ? new MapPlace(dialog.FileName, Folder: dialog.FilterIndex == 2)
            : null;
    });

    public string? AskFile(string text, IReadOnlyList<string> extensions) => Ask(() =>
    {
        using var dialog = new OpenFileDialog { Title = text, Filter = KindsOf(extensions), RestoreDirectory = true };
        return Show(dialog) ? dialog.FileName : null;
    });

    public IReadOnlyList<string>? AskFiles(string text, IReadOnlyList<string>? extensions) => Ask(() =>
    {
        using var dialog = new OpenFileDialog
        {
            Title = text,
            Filter = extensions == null ? "*.*|*.*" : KindsOf(extensions),
            Multiselect = true,
            RestoreDirectory = true,
        };
        return Show(dialog) ? dialog.FileNames : null;
    });

    public string? AskNewFile(string text, string name, IReadOnlyList<string> extensions) => Ask(() =>
    {
        using var dialog = new SaveFileDialog
        {
            Title = text,
            FileName = name,
            Filter = string.Join('|', extensions.Select(extension => $"*{extension}|*{extension}")),
            DefaultExt = extensions.Count > 0 ? extensions[0].TrimStart('.') : "",
            RestoreDirectory = true,
        };
        return Show(dialog) ? dialog.FileName : null;
    });

    private T? Ask<T>(Func<T?> action) where T : class
    {
        if (window.IsDisposed || window.Disposing || !window.IsHandleCreated)
        {
            return null;
        }

        try
        {
            return window.Invoke(action);
        }
        catch (Exception exception) when (
            exception is InvalidOperationException or ObjectDisposedException
            && (window.IsDisposed || window.Disposing || !window.IsHandleCreated))
        {
            return null;
        }
    }

    /// <summary>The folder a map is in and what it is called, also of a folder map whose path ends with a slash; empty for no map.</summary>
    internal static (string Folder, string Name) PartsOf(string? map)
    {
        var path = Path.TrimEndingDirectorySeparator(map ?? "");
        return (Path.GetDirectoryName(path) ?? "", Path.GetFileName(path));
    }

    private bool Show(CommonDialog dialog)
    {
        _open++;
        _shown++;
        try
        {
            return dialog.ShowDialog(window) == DialogResult.OK;
        }
        finally
        {
            _open--;
        }
    }

    // Closes the dialog that is in front of the others.
    private static void Close()
    {
        const uint close = 0x0010; // WM_CLOSE
        const uint press = 0x0466; // TDM_CLICK_BUTTON
        const int no = 7; // IDNO
        const uint owner = 4; // GW_OWNER
        EnumThreadWindows(GetCurrentThreadId(), (found, _) =>
        {
            if (IsWindowVisible(found) && IsWindowEnabled(found) && IsDialog(found))
            {
                if (IsDialog(GetWindow(found, owner)))
                {
                    // A question of a dialog's, whose Yes and No cannot be closed.
                    PostMessage(found, press, no, 0);
                }

                PostMessage(found, close, 0, 0);
            }

            return true;
        }, 0);
    }

    // A dialog's own handle is not to be had. It has the class of all of Windows' dialogs.
    private static bool IsDialog(nint window)
    {
        var name = new char[16];
        return new string(name, 0, GetClassName(window, name, name.Length)) == "#32770";
    }

    // All the kinds at once: the user need not know which one it is.
    private static string KindsOf(IReadOnlyList<string> extensions)
    {
        var kinds = string.Join(';', extensions.Select(extension => $"*{extension}"));
        return $"{kinds}|{kinds}";
    }

    private delegate bool Found(nint window, nint given);

    [DllImport("user32.dll")]
    private static extern bool EnumThreadWindows(uint thread, Found found, nint given);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    private static extern nint GetWindow(nint window, uint which);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(nint window, char[] name, int most);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint window);

    [DllImport("user32.dll")]
    private static extern bool IsWindowEnabled(nint window);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(nint window, uint message, nint w, nint l);
}
