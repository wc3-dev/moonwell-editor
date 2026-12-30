using Moonwell.GameData;
using MoonwellEditor.Files.Game;

namespace MoonwellEditor.TestSupport;

/// <summary>The game's standard data for tests, each loaded once per test run and never changed.</summary>
public static class TestGame
{
    private static readonly Lazy<GameData> InstallData = new(() => GameData.Load(
        Folder,
        Path.Combine(Path.GetTempPath(), "MoonwellEditor.Tests", "gamedata")));

    private static readonly Lazy<IGameFiles> InstallFiles = new(() =>
    {
        var assets = new GameAssets(() => null);
        assets.Use(GameFiles.Open(Folder));
        return assets;
    });

    private static readonly Lazy<GameData> ExportData = new(() => GameData.FromExport(Fixtures.PathOf("mini-export/war3.w3mod")));

    /// <summary>
    /// The data of the install on this computer, for an <see cref="InstallFactAttribute"/>. Its cache is kept between runs,
    /// so only the first run after an update of the game or of the reader builds it.
    /// </summary>
    public static GameData Install => InstallData.Value;

    /// <summary>The files and tables of the install on this computer, for an <see cref="InstallFactAttribute"/>, with no map.</summary>
    public static IGameFiles Files => InstallFiles.Value;

    /// <summary>
    /// The data of the small export in the fixtures, for any fact: a few objects of each kind, among them the Footman
    /// (<c>hfoo</c>) and the Paladin (<c>Hpal</c>).
    /// </summary>
    public static GameData Export => ExportData.Value;

    private static string Folder => GameInstall.Find()
        ?? throw new InvalidOperationException("Mark the test [InstallFact]: it reads the install.");
}
