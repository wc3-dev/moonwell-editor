namespace MoonwellEditor.TerrainRules.Tests;

public sealed class TilesetsTests
{
    [Fact]
    public void Every_tileset_has_a_name_tiles_and_cliffs()
    {
        var all = Tilesets.All(_ => []);

        Assert.Equal(23, all.Count);
        Assert.All(all, tileset => Assert.True(tileset.Name.Length > 1 && tileset.Tiles.Count > 1 && tileset.Cliffs.Count > 0));
        var summer = all.Single(tileset => tileset.Letter == "L");
        Assert.Equal(("Lordaeron Summer", "Ldrt", "CLdi"), (summer.Name, summer.Tiles[0], summer.Cliffs[0]));
    }
}
