using Moonwell.GameData;
using MoonwellEditor.Files.Game;

namespace MoonwellEditor.Files.Tests.Game;

/// <summary>
/// The game data of the Warcraft III install on this computer, loaded once per run into a cache folder of its own, empty
/// before: so it is what a build with Moonwell's reader gives. For an <see cref="InstallFactAttribute"/>.
/// </summary>
internal static class FreshGame
{
    private static readonly Lazy<(string Folder, string Cache, GameData Data)> Loaded = new(() =>
    {
        var folder = GameInstall.Find()!;
        var cache = Path.Combine(
            Path.GetTempPath(), "MoonwellEditor.Tests", "gamedata-tests", Guid.NewGuid().ToString("N"));
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Directory.Delete(cache, true);
        return (folder, cache, GameData.Load(folder, cache));
    });

    /// <summary>The install's folder.</summary>
    public static string Folder => Loaded.Value.Folder;

    /// <summary>The cache's folder, which the first load has written to.</summary>
    public static string Cache => Loaded.Value.Cache;

    /// <summary>The data of the first load.</summary>
    public static GameData Data => Loaded.Value.Data;
}
