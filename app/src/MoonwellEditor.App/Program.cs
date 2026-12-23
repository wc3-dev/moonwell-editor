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
        ApplicationConfiguration.Initialize();
        // The frame and the system's dialogs are dark, as the page is.
        Application.SetColorMode(SystemColorMode.Dark);
        var map = args.Length > 0 && args[0] != "" ? Path.GetFullPath(args[0]) : null;
        Application.Run(new MainForm(new EditorHost { Map = map }, PageSource.OfProgram()));
    }
}
