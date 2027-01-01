using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Moonwell.GameData;

namespace MoonwellEditor.Files.Game;

/// <summary>
/// The game data of an install saved as JSON in a cache folder, with a stamp of the build it was read from (its build key, which
/// every update of the game changes, and the language of its text) and the version of the code that made it: a cache whose game or
/// code has changed since is not used. Each version of the code has a file of its own,
/// <c>&lt;hash of the folder's path&gt;-&lt;hash of the version&gt;.json</c>: two programs that took turns with one would each make
/// it again, which takes seconds.
/// </summary>
internal static class Cache
{
    // Raised whenever what is cached changes (these records, or what Moonwell's reader makes), so an older cache is
    // built again.
    private const int Format = 4;

    // How many files stay of an install, those used last: of 8 MB each, and every build of the code leaves another.
    private const int Kept = 8;

    /// <summary>
    /// The version of the code that builds the data: the module ids of this assembly and of Moonwell's reader
    /// (<c>Moonwell.GameData</c>, with its embedded field names), which a deterministic build changes whenever its
    /// code does. A cache another build of either wrote is built again, so a new reader never serves stale values.
    /// </summary>
    public static string CodeVersion { get; } =
        typeof(Cache).Assembly.ManifestModule.ModuleVersionId.ToString("N")
        + typeof(GameTables).Assembly.ManifestModule.ModuleVersionId.ToString("N");

    /// <summary>The cache's file for a game data folder.</summary>
    public static string PathOf(string folder, string cacheFolder) =>
        Path.Combine(cacheFolder, $"{HashOf(folder)}-{Hash(CodeVersion)}.json");

    /// <summary>An install's stamp: its build key and its language, which the user can change without an update.</summary>
    public static string Stamp(GameBuild build) => $"build {build.Key} {build.Locale}";

    /// <summary>
    /// The cached data of the folder, or null when there is no cache, it is of another stamp, format or code version,
    /// or it cannot be read.
    /// </summary>
    public static GameData? Read(string path, string folder, string stamp)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        CacheFile? file;
        try
        {
            using var stream = File.OpenRead(path);
            file = JsonSerializer.Deserialize<CacheFile>(stream);
        }
        catch (Exception failure)
            when (failure is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return null;
        }

        if (file?.Kinds == null || file.Choices == null || file.Settings == null || file.Format != Format || file.Code != CodeVersion
            || file.Stamp != stamp
            || !string.Equals(file.Folder, Normalized(folder), StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var kinds = new Dictionary<ObjectKind, KindData>();
        foreach (var kind in Enum.GetValues<ObjectKind>())
        {
            if (file.Kinds.GetValueOrDefault(Kinds.Key(kind)) is not { Fields: not null, Objects: not null, Effects: not null } cached)
            {
                return null;
            }

            kinds[kind] = new KindData(kind, cached.LevelField, cached.Fields, cached.Objects, cached.Effects);
        }

        Try(() => File.SetLastAccessTimeUtc(path, DateTime.UtcNow));
        return new GameData(folder, file.GameVersion, kinds, file.Choices, file.Settings);
    }

    /// <summary>
    /// Saves the data, through a temporary file so a reader never sees half a cache. A cache that cannot be written is
    /// left out, and the data is built again on the next load.
    /// </summary>
    public static void Write(string path, GameData data, string stamp)
    {
        var kinds = new Dictionary<string, CachedKind>(StringComparer.Ordinal);
        foreach (var kind in Enum.GetValues<ObjectKind>())
        {
            var kindData = data.Kind(kind);
            kinds[Kinds.Key(kind)] = new CachedKind(
                kindData.LevelField, kindData.Fields, kindData.Objects, kindData.Effects);
        }

        var file = new CacheFile(
            Format, CodeVersion, Normalized(data.Source), stamp, data.GameVersion, data.Choices, data.Settings, kinds);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using (var stream = File.Create(temporary))
            {
                JsonSerializer.Serialize(stream, file);
            }

            File.Move(temporary, path, true);
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
            Try(() => File.Delete(temporary));
            return;
        }

        Try(() =>
        {
            var others = new DirectoryInfo(Path.GetDirectoryName(path)!).GetFiles(HashOf(data.Source) + "*.json")
                .Where(other => other.FullName != Path.GetFullPath(path));
            foreach (var old in others.OrderByDescending(other => other.LastAccessTimeUtc).Skip(Kept - 1))
            {
                Try(old.Delete);
            }
        });
    }

    // What the cache does without when it fails.
    private static void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception failure) when (failure is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static string HashOf(string folder) => Hash(Normalized(folder).ToUpperInvariant());

    private static string Hash(string text) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..16];

    private static string Normalized(string folder) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));

    /// <summary>The cache file.</summary>
    internal sealed record CacheFile(
        int Format,
        string Code,
        string Folder,
        string Stamp,
        string? GameVersion,
        IReadOnlyDictionary<string, ChoiceList> Choices,
        SettingData Settings,
        IReadOnlyDictionary<string, CachedKind> Kinds);

    /// <summary>One kind of the cache file, by its <see cref="Kinds.Key"/>.</summary>
    internal sealed record CachedKind(
        string? LevelField,
        IReadOnlyList<FieldInfo> Fields,
        IReadOnlyList<StandardObject> Objects,
        IReadOnlyDictionary<string, IReadOnlyList<UpgradeEffectField>>? Effects);
}
