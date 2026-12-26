using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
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
    private const string RecentMapsKey = "recentMaps";

    // A file that is held is read up to this many times, this far apart (150 ms in all) before it is given up on.
    private const int ReadAttempts = 4;
    private const int ReadPause = 50;

    // A saved file is raised once it has been quiet this long, as an editor saves in several steps.
    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(150);

    // Comments and trailing commas are allowed in what a person edits, as VS Code reads its own files. Of a key written
    // twice the last one counts, as it does for the page.
    private static readonly JsonDocumentOptions Lenient = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private static readonly JsonWriterOptions Indented = new()
    {
        Indented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly Lock _lock = new();
    private readonly List<FileSystemWatcher> _watchers = [];

    // The latest event each file was heard with, so only the last one of a burst is acted on.
    private readonly Dictionary<string, long> _pending = [];
    private long _heard;
    private volatile string? _gameFolder;
    private bool _disposed;

    /// <summary>
    /// Reads which game folder is chosen. No other file is read before it is asked for, so two editors on one folder always
    /// see each other's changes, and nothing is written until something changes.
    /// </summary>
    /// <param name="folder">The folder (see <see cref="Default"/>); it need not exist yet.</param>
    public SettingsFolder(string folder)
    {
        Path = folder;
        _gameFolder = GameFolderIn(Settings());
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
            JsonElement? vars = Get(State() ?? [], SettingsRules.LastTheme) is { } theme ? Get(theme, "vars") : null;
            string? Color(string name) =>
                vars is { } all && Text(Get(all, name)) is { } text && SettingsRules.IsColor(text) ? text : null;

            return Color(SettingsRules.GutterVariable) is { } gutter && Color(SettingsRules.BorderVariable) is { } border
                ? new WindowColors(gutter, border)
                : null;
        }
    }

    /// <summary>The maps opened lately, newest first.</summary>
    public IReadOnlyList<string> RecentMaps => MapsIn(State() ?? []);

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
            if (!TryRead(At(file), out var text))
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
            if (!TryRead(At(file), out var current, patient: false) || current != text)
            {
                WriteThroughSideFile(At(file), text);
            }
        }
    }

    /// <summary>
    /// Keeps one value of <c>state.json</c>. The file is read again first, so what another editor on the folder kept lately
    /// stays.
    /// </summary>
    /// <exception cref="IOException"><c>state.json</c> cannot be written, or not even read; it is as it was.</exception>
    /// <exception cref="UnauthorizedAccessException">The same.</exception>
    public void SetState(string key, JsonElement value) => ChangeState(state => state[key] = value);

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
    public void Watch()
    {
        FileSystemWatcher[] failed = [];
        lock (_lock)
        {
            if (_disposed || _watchers.Count > 0)
            {
                return;
            }

            try
            {
                Directory.CreateDirectory(At(ThemesFolder));
                _watchers.Add(WatchFolder(
                    Path,
                    name => new[] { SettingsFile, HotkeysFile }.FirstOrDefault(file => IsSame(file, name))));
                _watchers.Add(WatchFolder(
                    At(ThemesFolder),
                    name => name.EndsWith(".json", StringComparison.OrdinalIgnoreCase) ? $"{ThemesFolder}/{name}" : null));
            }
            catch (Exception exception) when (IsOfTheDisk(exception) || IsOfThePath(exception))
            {
                // The first watcher goes too, so nothing is half watched.
                failed = [.. _watchers];
                _watchers.Clear();
            }
        }

        foreach (var watcher in failed)
        {
            watcher.Dispose();
        }
    }

    /// <summary>Stops watching.</summary>
    public void Dispose()
    {
        FileSystemWatcher[] watchers;
        lock (_lock)
        {
            _disposed = true;
            _pending.Clear();
            watchers = [.. _watchers];
            _watchers.Clear();
        }

        // Outside the lock: it waits for an event that is being heard.
        foreach (var watcher in watchers)
        {
            watcher.Dispose();
        }
    }

    private static bool IsSame(string one, string other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);

    private static bool IsOfTheDisk(Exception exception) => exception is IOException or UnauthorizedAccessException;

    // The path cannot name a file.
    private static bool IsOfThePath(Exception exception) => exception is ArgumentException or NotSupportedException;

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
        catch (Exception exception) when (IsOfTheDisk(exception) || IsOfThePath(exception))
        {
            // No themes folder yet, or one that cannot be read.
            return [];
        }
    }

    // A temporary file (a name ending in .tmp, or an editor's own) is not heard.
    private FileSystemWatcher WatchFolder(string folder, Func<string, string?> fileOf)
    {
        var watcher = new FileSystemWatcher(folder, "*.json")
        {
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
        };
        void Hear(string? name)
        {
            if (name != null && fileOf(name) is { } file)
            {
                Heard(file);
            }
        }

        watcher.Created += (_, e) => Hear(e.Name);
        watcher.Changed += (_, e) => Hear(e.Name);
        watcher.Deleted += (_, e) => Hear(e.Name);
        watcher.Renamed += (_, e) =>
        {
            Hear(e.OldName);
            Hear(e.Name);
        };
        try
        {
            watcher.EnableRaisingEvents = true;
        }
        catch
        {
            watcher.Dispose();
            throw;
        }

        return watcher;
    }

    private void Heard(string file)
    {
        long mine;
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            mine = _pending[file] = ++_heard;
        }

        _ = Task.Delay(Quiet).ContinueWith(_ => Settled(file, mine), TaskScheduler.Default);
    }

    // Runs once the quiet is over, but only for the last event of a burst.
    private void Settled(string file, long heard)
    {
        lock (_lock)
        {
            if (_disposed || !_pending.TryGetValue(file, out var latest) || latest != heard)
            {
                return;
            }

            _pending.Remove(file);
        }

        // One that stays held is left for its next save.
        if (!TryRead(At(file), out var text))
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
    private JsonElement? Settings() => TryRead(At(SettingsFile), out var text) ? ObjectIn(text) : null;

    // state.json as it is now, empty when it is not there or has a mistake; null when it cannot be read.
    private OrderedDictionary<string, JsonElement>? State() =>
        TryRead(At(StateFile), out var text) ? ValuesOf(ObjectIn(text)) : null;

    private void ChangeState(Action<OrderedDictionary<string, JsonElement>> change)
    {
        var path = At(StateFile);
        lock (_lock)
        {
            if (!TryRead(path, out var text))
            {
                throw new IOException($"{StateFile} is there but cannot be read, so it is left as it is.");
            }

            var known = ObjectIn(text);
            if (text != null && known == null)
            {
                // It has a mistake and starts over, but what it held is not lost.
                File.Copy(path, path + ".bak", true);
            }

            var state = ValuesOf(known);
            change(state);
            WriteThroughSideFile(path, TextOf(state));
        }
    }

    private void ChangeMaps(Func<IReadOnlyList<string>, IReadOnlyList<string>> change) =>
        ChangeState(state => state[RecentMapsKey] = JsonSerializer.SerializeToElement(change(MapsIn(state))));

    private static List<string> MapsIn(OrderedDictionary<string, JsonElement> state) =>
        Get(state, RecentMapsKey) is { ValueKind: JsonValueKind.Array } maps
            ? [.. maps.EnumerateArray().Select(map => Text(map)).OfType<string>()]
            : [];

    private static OrderedDictionary<string, JsonElement> ValuesOf(JsonElement? known)
    {
        var values = new OrderedDictionary<string, JsonElement>();
        if (known is { } all)
        {
            foreach (var each in all.EnumerateObject())
            {
                values[each.Name] = each.Value;
            }
        }

        return values;
    }

    private static string TextOf(OrderedDictionary<string, JsonElement> values)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, Indented))
        {
            writer.WriteStartObject();
            foreach (var (key, value) in values)
            {
                writer.WritePropertyName(key);
                value.WriteTo(writer);
            }

            writer.WriteEndObject();
        }

        return Encoding.UTF8.GetString(stream.GetBuffer(), 0, (int)stream.Length);
    }

    private static void WriteThroughSideFile(string path, string text)
    {
        Directory.CreateDirectory(IOPath.GetDirectoryName(path)!);

        // A name of its own, so a second editor saving the same file never meets this one's half-written side file.
        var side = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(side, text);
            File.Move(side, path, true);
        }
        catch (Exception exception) when (IsOfTheDisk(exception))
        {
            try
            {
                File.Delete(side);
            }
            catch (Exception inner) when (IsOfTheDisk(inner))
            {
                // Left behind; it has a name of its own and nothing reads it.
            }

            throw;
        }
    }

    // False when the file is there but cannot be read; its text is null when it is not there. A file another program holds is
    // tried again for a moment, as an editor or a scanner lets go quickly.
    private static bool TryRead(string path, out string? text, bool patient = true)
    {
        text = null;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                text = File.ReadAllText(path);
                return true;
            }
            catch (Exception exception) when (
                exception is FileNotFoundException or DirectoryNotFoundException || IsOfThePath(exception))
            {
                return true;
            }
            catch (Exception exception) when (IsOfTheDisk(exception))
            {
                if (!patient || attempt == ReadAttempts)
                {
                    return false;
                }

                Thread.Sleep(ReadPause);
            }
        }
    }

    // The JSON object in a text, empty for one with nothing in it but white space and comments; null for no text, or one with
    // a mistake.
    private static JsonElement? ObjectIn(string? text)
    {
        if (text == null || (Parsed(text) ?? Parsed(text + "\n{}")) is not { ValueKind: JsonValueKind.Object } found)
        {
            return null;
        }

        return found;

        static JsonElement? Parsed(string json)
        {
            try
            {
                using var document = JsonDocument.Parse(json, Lenient);
                return document.RootElement.Clone();
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }

    private static JsonElement? Get(JsonElement from, string key) =>
        from.ValueKind == JsonValueKind.Object && from.TryGetProperty(key, out var value) ? value : null;

    private static JsonElement? Get(OrderedDictionary<string, JsonElement> from, string key) =>
        from.TryGetValue(key, out var value) ? value : null;

    private static string? Text(JsonElement? value) => value is { ValueKind: JsonValueKind.String } text ? text.GetString() : null;
}

/// <summary>The files of the <c>.moonwell</c> folder, as the page starts from them.</summary>
/// <param name="Folder">The folder's path.</param>
/// <param name="Settings">The text of <c>settings.json</c>; null when it is not there or unreadable.</param>
/// <param name="Hotkeys">The text of <c>hotkeys.json</c>; null when it is not there or unreadable.</param>
/// <param name="State">The text of <c>state.json</c>; null when it is not there or unreadable.</param>
/// <param name="Themes">The user's own themes.</param>
/// <param name="Unreadable">The files that are there but could not be read, by their place in the folder.</param>
public sealed record SettingsFiles(
    string Folder,
    string? Settings,
    string? Hotkeys,
    string? State,
    IReadOnlyList<ThemeText> Themes,
    IReadOnlyList<string> Unreadable);

/// <summary>One of the user's own themes.</summary>
/// <param name="File">Its place in the folder (<c>themes/name.json</c>).</param>
/// <param name="Text">The file's text.</param>
public sealed record ThemeText(string File, string Text);

/// <summary>A file that was saved or deleted, by the editor or another program.</summary>
/// <param name="File">Its place in the folder: <c>settings.json</c>, <c>hotkeys.json</c> or <c>themes/name.json</c>.</param>
/// <param name="Text">Its text now; null when it was deleted.</param>
public sealed record SettingsChange(string File, string? Text);
