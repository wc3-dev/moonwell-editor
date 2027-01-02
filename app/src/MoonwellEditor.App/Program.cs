using MoonwellEditor.Core;

namespace MoonwellEditor.App;

/// <summary>The program people start.</summary>
internal static class Program
{
    /// <summary>Opens the window.</summary>
    /// <param name="args">
    /// A map to open once the game's data is there, a folder or an archive (<c>MoonwellEditor.exe C:\Maps\Arena.w3x</c>), or
    /// nothing.
    /// </param>
    [STAThread]
    private static void Main(string[] args)
    {
        var version = typeof(Program).Assembly.GetName().Version!.ToString(3);
        var browser = PageView.BrowserVersion;
        var log = new ErrorLog(ErrorLog.UsersFolder(), $"{Texts.Name} {version}, WebView2 {browser ?? "missing"}");
        Follow(log);

        ApplicationConfiguration.Initialize();
        // The system's dialogs are dark, as the page mostly is.
        Application.SetColorMode(SystemColorMode.Dark);
        var host = new EditorHost
        {
            SettingsFolder = EditorHost.UsersSettings(),
            Map = args.Length > 0 && args[0] != "" ? Path.GetFullPath(args[0]) : null,
            Version = version,
            Browser = browser,
            LatestRelease = UpdatesSubject.OfGitHub,
            Log = log,
        };
        Application.Run(new MainForm(host, PageSource.OfProgram()));
    }

    // Writes down what nothing in the program caught. What the core and the page have of that, they write themselves.
    private static void Follow(ErrorLog log)
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) => log.Write("the program ended", $"{e.ExceptionObject}");
        TaskScheduler.UnobservedTaskException += (_, e) => log.Write("in the background", e.Exception);
        Application.ThreadException += (_, e) =>
        {
            log.Write("the window", e.Exception);
            Ask(e.Exception);
        };
    }

    // As WinForms asks when nobody listens to it: whether to go on.
    private static void Ask(Exception exception)
    {
        using var dialog = new ThreadExceptionDialog(exception);
        if (dialog.ShowDialog() == DialogResult.Abort)
        {
            Application.Exit();
            Environment.Exit(0);
        }
    }
}
