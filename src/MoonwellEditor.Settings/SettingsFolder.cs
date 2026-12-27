using System.Text.Json;
using static MoonwellEditor.Settings.LenientJson;
using IOPath = System.IO.Path;

namespace MoonwellEditor.Settings;

/// <summary>
/// The editor's folder in the user's home, <c>C:\Users\name\.moonwell</c>: <c>settings.json</c>, <c>hotkeys.json</c>,
/// <c>state.json</c>, the user's own themes in <c>themes\</c> and the schemas in <c>schemas\</c> (mdlsvensson, 2026-11-02).
/// The page cannot touch the disk, so this reads the files for it (<see cref="Files"/>), writes what it sends
/// (<see cref="Write"/>, <see cref="SetState"/>) and says what changed on disk (<see cref="Watch"/>). A missing or damaged
/// file gives the defaults, so a bad file never stops the editor from starting. Any thread may use it.
/// </summary>
public sealed class SettingsFolder : IDisposable
{
    private const string SettingsFile = "settings.json";
    private const string HotkeysFile = "hotkeys.json";
    private const string StateFile = "state.json";
    private const string ThemesFolder = "themes";

    private const int RecentMapsKept = 10;

    private readonly Lock _lock = new();
    private readonly FolderWatch _watch;
    private volatile string? _gameFolder;

    /// <summary>
    /// Reads which game folder is chosen. No other file is read before it is asked for, so two editors on one folder always
    /// see each other's changes, and nothing is written until something changes.
    /// </summary>
    /// <param name="folder">The folder (see <see cref="Default"/>); it need not exist yet.</param>
    public SettingsFolder(string folder)
    {
        Path = folder;
        _gameFolder = GameFolderIn(Settings());
        _watch = new FolderWatch(Saved);
    }

    /// <summary>Raised when a file was saved or deleted, by the editor or anything else, on a thread of its own.</summary>
    public event Action<SettingsChange>? Changed;

    /// <summary>
    /// Raised, on a thread of its own, when a saved <c>settings.json</c> names another game folder than before; null for none.
    /// </summary>
    public event Action<string?>? GameFolderChanged;

    /// <summary>The folder's path.</summary>
    public string Path { get; }

    /// <summary>
    /// The Warcraft III folder the user chose; null for the install found. While <c>settings.json</c> has a mistake it is the
    /// one from before.
    /// </summary>
    public string? GameFolder => _gameFolder;

    /// <summary>Whether the last map opens at start.</summary>
    public bool ReopenLastMap =>
        Settings() is { } settings && Get(settings, SettingsRules.ReopenLastMap) is { ValueKind: JsonValueKind.True };

    /// <summary>The graphics mode maps are shown in, whatever is written there.</summary>
    public string GraphicsMode =>
        Settings() is { } settings && Text(Get(settings, SettingsRules.GraphicsMode)) is { } mode
            ? mode
            : SettingsRules.DefaultGraphicsMode;

    /// <summary>The page's size in percent.</summary>
    public int Scale =>
        Settings() is { } settings
        && Get(settings, SettingsRules.Scale) is { ValueKind: JsonValueKind.Number } value
        && value.TryGetInt32(out var scale)
        && SettingsRules.Scales.Contains(scale)
            ? scale
            : SettingsRules.DefaultScale;

    /// <summary>
    /// The colours of the theme the page showed last, so the window starts in them rather than flash dark before a light theme
    /// (mdlsvensson, 2026-11-03). Null when there is none yet, or a colour is missing or not <c>#rrggbb</c>.
    /// </summary>
    public WindowColors? LastColors
    {
        get
        {
            JsonElement? vars = State()?.Get(SettingsRules.LastTheme) is { } theme ? Get(theme, "vars") : null;
            string? Color(string name) =>
                vars is { } all && Text(Get(all, name)) is { } text && SettingsRules.IsColor(text) ? text : null;

            return Color(SettingsRules.GutterVariable) is { } gutter && Color(SettingsRules.BorderVariable) is { } border
                ? new WindowColors(gutter, border)
                : null;
        }
    }

    /// <summary>The maps opened lately, newest first.</summary>
    public IReadOnlyList<string> RecentMaps => State()?.RecentMaps ?? [];

    /// <summary>
    /// The folder to use: the one the variable <c>MOONWELL_EDITOR_HOME</c> names, else <c>.moonwell</c> in the user's home.
    /// </summary>
    /// <param name="environment">Reads an environment variable; null when it is not set.</param>
    public static string Default(Func<string, string?> environment)
    {
        var named = environment("MOONWELL_EDITOR_HOME");
        return string.IsNullOrWhiteSpace(named)
            ? IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".moonwell")
            : named;
    }

    /// <summary>
    /// Every file, as the page starts from it. One that another program holds is tried again for a moment; if it stays held it
    /// is named as unreadable, so it is not taken for one that is not there and written over.
    /// </summary>
    public SettingsFiles Files()
    {
        var unreadable = new List<string>();
        string? Read(string file)
        {
            if (!DiskText.TryRead(At(file), out var text))
            {
                unreadable.Add(file);
            }

            return text;
        }

        var (settings, hotkeys, state) = (Read(SettingsFile), Read(HotkeysFile), Read(StateFile));
        var themes = new List<ThemeText>();
        foreach (var file in ThemeFiles())
        {
            if (Read(file) is { } text)
            {
                themes.Add(new ThemeText(file, text));
            }
        }

        return new SettingsFiles(Path, settings, hotkeys, state, themes, unreadable);
    }

    /// <summary>
    /// Writes a file of the page's (<see cref="SettingsRules.Writable"/>). The folders are made if they are not there. The text
    /// goes to a side file first, so a crash half way never leaves a broken file, and a file that already holds the text is not
    /// touched.
    /// </summary>
    /// <exception cref="ArgumentException">The page may not write such a file.</exception>
    /// <exception cref="IOException">It cannot be written; it is as it was.</exception>
    /// <exception cref="UnauthorizedAccessException">The same.</exception>
    public void Write(string file, string text)
    {
        if (!SettingsRules.MayWrite(file))
        {
            throw new ArgumentException($"The page may not write \"{file}\".");
        }

        lock (_lock)
        {
            if (!DiskText.TryRead(At(file), out var current, patient: false) || current != text)
            {
                DiskText.Write(At(file), text);
            }
        }
    }

    /// <summary>
    /// Keeps one value of <c>state.json</c>. The file is read again first, so what another editor on the folder kept lately
    /// stays.
    /// </summary>
    /// <exception cref="IOException"><c>state.json</c> cannot be written, or not even read; it is as it was.</exception>
    /// <exception cref="UnauthorizedAccessException">The same.</exception>
    public void SetState(string key, JsonElement value) => ChangeState(state => state.Set(key, value));

    /// <summary>
    /// Puts a map first in <see cref="RecentMaps"/>, in place of the same one in another letter case. The newest ten are kept.
    /// </summary>
    /// <inheritdoc cref="SetState" path="/exception"/>
    public void RememberMap(string map)
    {
        if (RecentMaps.FirstOrDefault() != map)
        {
            ChangeMaps(maps => [map, .. maps.Where(known => !IsSame(known, map)).Take(RecentMapsKept - 1)]);
        }
    }

    /// <summary>Takes a map out of <see cref="RecentMaps"/>, in any letter case.</summary>
    /// <inheritdoc cref="SetState" path="/exception"/>
    public void ForgetMap(string map) => ChangeMaps(maps => [.. maps.Where(known => !IsSame(known, map))]);

    /// <summary>
    /// The full path of a place in the folder: the folder itself (null), <c>themes</c>, or a file the page may write.
    /// </summary>
    /// <exception cref="ArgumentException">There is no such place.</exception>
    public string PathOf(string? place) =>
        place == null ? Path
        : place == ThemesFolder || SettingsRules.MayWrite(place) ? At(place)
        : throw new ArgumentException($"There is no place \"{place}\" in the folder.");

    /// <summary>
    /// Starts to raise <see cref="Changed"/> for <c>settings.json</c>, <c>hotkeys.json</c> and the themes, the editor's own
    /// writes included, once each has been quiet for a moment. The folders are made if they are not there. A folder that cannot
    /// be made or watched only means that changes are not heard.
    /// </summary>
    public void Watch() => _watch.Start(
    [
        new WatchedFolder(Path, name => new[] { SettingsFile, HotkeysFile }.FirstOrDefault(file => IsSame(file, name))),
        new WatchedFolder(
            At(ThemesFolder),
            name => name.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? $"{ThemesFolder}/{name}" : null),
    ]);

    /// <summary>Stops watching. Neither event is raised once it returns.</summary>
    public void Dispose() => _watch.Dispose();

    private static bool IsSame(string one, string other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);

    private string At(string file) => IOPath.Combine(Path, file.Replace('/', IOPath.DirectorySeparatorChar));

    private IReadOnlyList<string> ThemeFiles()
    {
        try
        {
            return
            [
                .. Directory.EnumerateFiles(At(ThemesFolder), "*.json")
                    .Select(path => $"{ThemesFolder}/{IOPath.GetFileName(path)}")
                    .Order(StringComparer.OrdinalIgnoreCase),
            ];
        }
        catch (Exception exception) when (DiskText.IsOfTheDisk(exception) || DiskText.IsOfThePath(exception))
        {
            // No themes folder yet, or one that cannot be read.
            return [];
        }
    }

    private void Saved(string file)
    {
        // One that stays held is left for its next save.
        if (!DiskText.TryRead(At(file), out var text))
        {
            return;
        }

        Changed?.Invoke(new SettingsChange(file, text));
        if (file == SettingsFile)
        {
            CheckGameFolder(text);
        }
    }

    private void CheckGameFolder(string? text)
    {
        var settings = ObjectIn(text);
        if (text != null && settings == null)
        {
            // A mistake in the file: the folder stays as it was until it is mended.
            return;
        }

        var folder = GameFolderIn(settings);
        lock (_lock)
        {
            if (folder == _gameFolder)
            {
                return;
            }

            _gameFolder = folder;
        }

        GameFolderChanged?.Invoke(folder);
    }

    private static string? GameFolderIn(JsonElement? settings) =>
        settings is { } known && Text(Get(known, SettingsRules.GameFolder)) is { } folder && !string.IsNullOrWhiteSpace(folder)
            ? folder
            : null;

    // settings.json as it is now; null when it is not there, cannot be read or has a mistake.
    private JsonElement? Settings() => DiskText.TryRead(At(SettingsFile), out var text) ? ObjectIn(text) : null;

    // state.json as it is now, empty when it is not there or has a mistake; null when it cannot be read.
    private EditorState? State() => DiskText.TryRead(At(StateFile), out var text) ? new EditorState(ObjectIn(text)) : null;

    private void ChangeState(Action<EditorState> change)
    {
        var path = At(StateFile);
        lock (_lock)
        {
            if (!DiskText.TryRead(path, out var text))
            {
                throw new IOException($"{StateFile} is there but cannot be read, so it is left as it is.");
            }

            var known = ObjectIn(text);
            if (text != null && known == null)
            {
                // It has a mistake and starts over, but what it held is not lost.
                File.Copy(path, path + ".bak", true);
            }

            var state = new EditorState(known);
            change(state);
            DiskText.Write(path, state.ToString());
        }
    }

    private void ChangeMaps(Func<IReadOnlyList<string>, IReadOnlyList<string>> change) =>
        ChangeState(state => state.RecentMaps = change(state.RecentMaps));
}
