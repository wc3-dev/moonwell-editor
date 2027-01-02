namespace MoonwellEditor.App;

/// <summary>The window's own texts. What the page and the core say is in their repositories.</summary>
internal static class Texts
{
    public const string Name = "Moonwell Editor";
    public const string Archives = "Map archives (*.w3x, *.w3m)";
    public const string MapsAndCampaigns = "Maps and campaigns (*.w3x, *.w3m, *.w3n)";
    public const string Campaign = "Campaign (*.w3n)";
    public const string NewArchive = "Map archive (*.w3x)";
    public const string NewFolder = "Map folder (*.w3x)";
    public const string CloseUnsaved = "The map has unsaved changes. Save them before closing the window?";
    public const string Save = "Save";
    public const string Discard = "Discard";
    public const string Wait = "Wait";
    public const string LoadAgain = "Load the page again";
    public const string CloseEditor = "Close the editor";
    public const string EditsAreKept = "Your changes to the map are still there.";
    public const string StopsOften = "The page stopped three times within a minute, so it was not loaded again.";

    public const string Hangs = """
        The page does not answer. It may only be busy: then this message goes by itself.

        Loading the page again keeps the open map and your changes to it. What you are typing is lost, and what runs in the terminal ends.
        """;

    public const string NoBrowser = $"The editor needs WebView2, which this computer does not have. Get it at {GetBrowser}";

    private const string GetBrowser = "https://developer.microsoft.com/microsoft-edge/webview2";

    public static string OldBrowser(string version, string least) =>
        $"WebView2 {version} is too old. The editor needs version {least} or newer. Get it at {GetBrowser}";

    public static string NoPage(string folder) =>
        $"There is no page in {folder}. Run npm run build in web, then build the program again.";

    public static string NotLoaded(string error) => $"The page could not be loaded: {error}";

    public static string Stopped(string error) => $"The page stopped and could not be loaded again: {error}";

    public static string NotSaved(string error) => $"The map was not saved: {error}";
}
