namespace MoonwellEditor.App;

/// <summary>Where the window's page comes from.</summary>
internal sealed record PageSource
{
    /// <summary>The folder of the built page, whose <c>index.html</c> is shown.</summary>
    public required string Folder { get; init; }

    /// <summary>The folder WebView2 keeps its own files in.</summary>
    public required string BrowserData { get; init; }

    /// <summary>The folder of the WebView2 that shows it, for the tests; null for the computer's own.</summary>
    public string? Browser { get; init; }

    /// <summary>The address of Vite's server (<c>http://localhost:5173</c>), shown in place of the folder; null for none.</summary>
    public string? Server { get; init; }

    /// <summary>
    /// The page beside the program. A Debug build shows the one at <c>MOONWELL_EDITOR_DEV_URL</c> instead when that is set.
    /// WebView2's files are not in the old editor's folder, nor in that of 0.4.0 and before (<c>WebView2</c>), as each may be open while the
    /// other is: programs share a folder only when they start the browser with the same arguments. Other arguments need another folder.
    /// </summary>
    public static PageSource OfProgram() => new()
    {
        Folder = Path.Combine(AppContext.BaseDirectory, "wwwroot"),
        BrowserData = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MoonwellEditor", "app", "Browser"),
#if DEBUG
        Server = Environment.GetEnvironmentVariable("MOONWELL_EDITOR_DEV_URL") is { Length: > 0 } url ? url : null,
#endif
    };
}
