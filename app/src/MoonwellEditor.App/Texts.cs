namespace MoonwellEditor.App;

/// <summary>The window's own texts. What the page and the core say is in their repositories.</summary>
internal static class Texts
{
    public const string Name = "Moonwell Editor";
    public const string Archives = "Map archives (*.w3x, *.w3m)";
    public const string CloseUnsaved = "The map has unsaved changes. Close the editor and lose them?";

    public static string NoPage(string folder) =>
        $"There is no page in {folder}. Run npm run build in moonwell-editor-web, then build the program again.";

    public static string NotLoaded(string error) => $"The page could not be loaded: {error}";

    public static string Stopped(string error) => $"The page stopped and could not be loaded again: {error}";
}
