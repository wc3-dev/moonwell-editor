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

    // The game's aliases name models with their stored extension, object data with the other (seen in 3.0.1, in Classic).
    [InstallTheory]
    [InlineData(@"units\undead\HeroLichCIN\HeroLichCIN.mdl")]
    [InlineData(@"units\undead\HeroLichCIN\HeroLichCIN.mdx")]
    public void A_model_is_found_by_the_name_the_game_has_moved_it_from(string path) =>
        Assert.NotNull(TestGame.Files.File(path, GraphicsMode.Sd));
}
