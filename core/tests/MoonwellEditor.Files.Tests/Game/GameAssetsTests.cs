using MoonwellEditor.Files.Game;
using MoonwellEditor.TestSupport;
using Xunit;

namespace MoonwellEditor.Files.Tests.Game;

public class GameAssetsTests
{
    // A tileset has some files of its own (seen in 3.0.1: a stone ramp on an Icecrown map is of dungeon stone).
    [InstallTheory]
    [InlineData(@"ReplaceableTextures\Cliff\Cliff0_Diffuse.blp", GraphicsMode.De, "I")] // the game's name for Cliff0Legacy_Diffuse
    [InlineData(@"ReplaceableTextures\Bridges\StoneBridge_Diffuse.dds", GraphicsMode.De, "I")]
    [InlineData(@"ReplaceableTextures\Splats\HumanTownHallUberSplat.blp", GraphicsMode.Sd, "N")]
    [InlineData(@"Units\Creeps\WarEagle\WarEagle.blp", GraphicsMode.Sd, "W")]
    public void A_tilesets_own_file_comes_before_the_plain_one(string path, GraphicsMode mode, string tileset)
    {
        var plain = TestGame.Files.File(path, mode);
        var own = TestGame.Files.File(path, mode, tileset);

        Assert.NotNull(plain);
        Assert.NotNull(own);
        Assert.NotEqual(plain, own);
    }

    [InstallTheory]
    [InlineData(@"units\human\Footman\Footman.mdl", "I")]
    [InlineData(@"Units\Creeps\WarEagle\WarEagle.blp", "Z")] // the sunken ruins have no eagle of their own
    [InlineData(@"ReplaceableTextures\Splats\HumanTownHallUberSplat.blp", "")]
    public void A_file_the_tileset_does_not_have_is_the_plain_one(string path, string tileset)
    {
        Assert.NotNull(TestGame.Files.File(path, GraphicsMode.Sd));
        Assert.Equal(TestGame.Files.File(path, GraphicsMode.Sd), TestGame.Files.File(path, GraphicsMode.Sd, tileset));
    }

    // Reforged's ground under a building is in the tilesets' own files alone.
    [InstallFact]
    public void A_file_only_the_tileset_has_is_found()
    {
        const string Path = @"ReplaceableTextures\Splats\OrcUberSplat_Diffuse.blp";

        Assert.Null(TestGame.Files.File(Path, GraphicsMode.De));
        Assert.NotNull(TestGame.Files.File(Path, GraphicsMode.De, "L"));
    }

    // Seen in 3.0.1: the game shows nothing for a doodad whose model is only in the other modes' files, some 290 in Classic.
    [InstallTheory]
    [InlineData(@"Doodads\LordaeronCapital\Props\LordaeronCarpet\LordaeronCarpet0.mdl", false, false)]
    [InlineData(@"Doodads\Cityscape\Props\IronGateB\IronGateB.mdl", false, true)]
    [InlineData(@"Doodads\Northrend\Water\FloatingBarrel\FloatingBarrel.mdl", true, true)]
    public void A_file_of_another_mode_is_none(string path, bool classic, bool reforged)
    {
        Assert.Equal(classic, TestGame.Files.File(path, GraphicsMode.Sd) != null);
        Assert.Equal(reforged, TestGame.Files.File(path, GraphicsMode.Hd) != null);
        Assert.NotNull(TestGame.Files.File(path, GraphicsMode.De));
    }

    // Unit data names its models without an extension, and other data with .mdl.
    [Theory]
    [InlineData(@"units\human\Footman\Footman")]
    [InlineData(@"units\human\Footman\Footman.mdl")]
    [InlineData(@"units\human\Footman\Footman.mdx")]
    public void A_model_of_the_maps_own_is_found_by_every_name_object_data_has_for_it(string path)
    {
        var map = Directory.CreateTempSubdirectory("moonwell-editor-assets");
        try
        {
            var folder = Directory.CreateDirectory(Path.Combine(map.FullName, "units", "human", "Footman")).FullName;
            File.WriteAllBytes(Path.Combine(folder, "Footman.mdx"), [1, 2, 3]);
            using var assets = new GameAssets(() => MapFolder.Open(map.FullName));

            Assert.Equal([1, 2, 3], assets.File(path));
            Assert.True(assets.IsMaps(path));
            Assert.Null(assets.File(path.Replace("Footman", "Knight", StringComparison.Ordinal)));
        }
        finally
        {
            map.Delete(true);
        }
    }

    // The page of the map's files shows each of them, also one that a graphics mode has another in the place of.
    [Fact]
    public void A_file_of_the_map_is_found_by_its_own_path_whatever_the_mode_has_in_its_place()
    {
        var map = Directory.CreateTempSubdirectory("moonwell-editor-assets");
        try
        {
            Directory.CreateDirectory(Path.Combine(map.FullName, "_HD.w3mod"));
            byte[] own = Pixel(255), high = Pixel(0);
            File.WriteAllBytes(Path.Combine(map.FullName, "a.tga"), own);
            File.WriteAllBytes(Path.Combine(map.FullName, "_HD.w3mod", "a.tga"), high);
            using var assets = new GameAssets(() => MapFolder.Open(map.FullName));

            Assert.Equal(high, assets.File("a.tga", GraphicsMode.Hd));
            Assert.Equal(own, assets.OfMap("a.tga"));
            Assert.Equal(high, assets.OfMap(@"_HD.w3mod\a.tga"));
            Assert.Null(assets.OfMap("b.tga"));

            Assert.NotNull(assets.IconOfMap("a.tga"));
            Assert.NotEqual(assets.Icon("a.tga", GraphicsMode.Hd), assets.IconOfMap("a.tga"));
            Assert.Equal(assets.Icon("a.tga", GraphicsMode.Sd), assets.IconOfMap("a.tga"));
        }
        finally
        {
            map.Delete(true);
        }

        // A TGA of one pixel, as blue as is said.
        static byte[] Pixel(byte blue) => [0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 1, 0, 32, 8, blue, 0, 0, 255];
    }

    // The game can be loaded by the time the editor has closed.
    [InstallFact]
    public void An_install_that_comes_after_the_end_is_closed()
    {
        var folder = Moonwell.GameData.GameInstall.Find()!;
        var assets = new GameAssets(() => null);
        assets.Use(Moonwell.GameData.GameFiles.Open(folder));
        Assert.True(assets.Has(@"units\human\Footman\Footman.mdx", GraphicsMode.Sd));

        assets.Dispose();
        assets.Dispose();
        assets.Use(Moonwell.GameData.GameFiles.Open(folder));

        Assert.False(assets.Has(@"units\human\Footman\Footman.mdx", GraphicsMode.Sd));
        Assert.Null(assets.Table("units/unitdata.slk"));
    }

    // The game's aliases name models with their stored extension, object data with the other (seen in 3.0.1, in Classic).
    [InstallTheory]
    [InlineData(@"units\undead\HeroLichCIN\HeroLichCIN.mdl")]
    [InlineData(@"units\undead\HeroLichCIN\HeroLichCIN.mdx")]
    public void A_model_is_found_by_the_name_the_game_has_moved_it_from(string path) =>
        Assert.NotNull(TestGame.Files.File(path, GraphicsMode.Sd));
}
