using System.Text.Json;
using Moonwell.GameData;
using MoonwellEditor.Files.Game;

namespace MoonwellEditor.Files.Tests.Game;

/// <summary>The game data is the install's, and only an install's (mdlsvensson, 2026-10-28).</summary>
public sealed class InstallDataTests
{
    [InstallFact]
    public void The_install_names_its_folder_and_game_version()
    {
        var data = FreshGame.Data;
        Assert.Equal(FreshGame.Folder, data.Source);
        Assert.Equal(GameInstall.Build(FreshGame.Folder).Version, data.GameVersion);
        Assert.Contains(data.Kind(ObjectKind.Unit).Objects, unit => unit.Id == "hfoo" && unit.Name == "Footman");
    }

    [InstallFact]
    public void The_cache_is_kept_for_the_build()
    {
        var data = FreshGame.Data;
        var cacheFile = Assert.Single(Directory.GetFiles(FreshGame.Cache, "*.json"));
        using var cached = JsonDocument.Parse(File.ReadAllBytes(cacheFile));
        var build = GameInstall.Build(FreshGame.Folder);
        Assert.Equal($"build {build.Key} {build.Locale}", cached.RootElement.GetProperty("Stamp").GetString());
        Assert.Equal(data.GameVersion, cached.RootElement.GetProperty("GameVersion").GetString());
    }

    [Fact]
    public void An_export_is_not_an_install()
    {
        var folder = Path.Combine(Path.GetTempPath(), "MoonwellEditor.Tests", "gamedata-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(folder, "units"));
        File.WriteAllText(Path.Combine(folder, "units", "unitdata.slk"), "ID;PWXL;N;E\r\nE\r\n");
        try
        {
            var error = Assert.Throws<DirectoryNotFoundException>(() => GameData.Load(folder, Path.Combine(folder, "cache")));

            Assert.Contains(".build.info", error.Message);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [InstallFact]
    public void A_cache_that_cannot_be_written_still_gives_the_data()
    {
        // A folder where the cache's file goes makes the move onto it fail, as a held or read-only file does.
        var folder = Path.Combine(Path.GetTempPath(), "MoonwellEditor.Tests", "gamedata-tests", Guid.NewGuid().ToString("N"));
        var name = Path.GetFileName(Directory.GetFiles(FreshGame.Cache, "*.json").Single());
        Directory.CreateDirectory(Path.Combine(folder, name));
        try
        {
            var data = GameData.Load(FreshGame.Folder, folder);
            Assert.Equal("420", data.Kind(ObjectKind.Unit).Object("hfoo")!.Values["uhpm"]);
            Assert.Empty(Directory.GetFiles(folder));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
