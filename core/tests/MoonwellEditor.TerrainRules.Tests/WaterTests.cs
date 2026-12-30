using System.Text;
using Moonwell.GameData;
using MoonwellEditor.Files;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Build.Info;

namespace MoonwellEditor.TerrainRules.Tests;

public sealed class WaterTests
{
    [InstallTheory]
    [InlineData(Tileset.IcecrownGlacier, false, @"_Tilesets/I.w3mod:ReplaceableTextures\Water\Water")]
    [InlineData(Tileset.SunkenRuins, false, @"_Tilesets/Z.w3mod:ReplaceableTextures\Water\Water")]
    [InlineData(Tileset.LordaeronSummer, false, @"ReplaceableTextures\Water\Water")] // has none of its own
    [InlineData(Tileset.IcecrownGlacier, true, @"ReplaceableTextures\Water\Water")] // the map's own goes before
    public void Water_takes_the_tilesets_own_pictures(Tileset tileset, bool imported, string expected)
    {
        var files = new Imports(TestGame.Files, imported ? @"ReplaceableTextures\Water\Water00.blp" : null);

        var water = Water.Of(Of(tileset), null, files, GraphicsMode.Sd);

        Assert.Equal(expected, water.Texture);
        Assert.Equal(45, water.Frames);
        Assert.NotNull(files.File(water.Texture + "44.blp", GraphicsMode.Sd));
    }

    [InstallTheory]
    [InlineData(Tileset.LordaeronSummer, @"Doodads\LordaeronSummer\Water\ShorelineInsideCorner\ShorelineInsideCorner0.mdx")]
    [InlineData(Tileset.Outland, @"Doodads\Outland\Water\OutlandShoreline\OutlandShoreline0.mdx")]
    public void The_shore_has_the_tilesets_models(Tileset tileset, string inside)
    {
        var files = TestGame.Files;

        var shore = Water.Of(Of(tileset), null, files, GraphicsMode.Sd).Shore;

        Assert.NotNull(shore);
        Assert.Equal(inside, shore.Inside);
        Assert.All([shore.Straight, shore.Inside, shore.Outside], model => Assert.NotNull(files.File(model, GraphicsMode.Sd)));
    }

    // Four tilesets have a picture of their own for the foam, which their maps' files come from first.
    [InstallFact]
    public void The_foam_has_the_tilesets_own_picture()
    {
        byte[]? On(string? tileset) => TestGame.Files.File(@"Textures\ShorelineParticleXY.blp", GraphicsMode.Sd, tileset);

        Assert.NotNull(On(null));
        Assert.Equal(On(null), On("L"));
        Assert.NotEqual(On(null), On("B"));
    }

    [InstallFact]
    public void Three_tilesets_have_water_no_light_falls_on()
    {
        Tileset[] tilesets =
        [
            Tileset.Felwood, Tileset.Dungeon, Tileset.Underground, Tileset.LordaeronSummer, Tileset.IcecrownGlacier,
        ];

        var lit = tilesets.Select(tileset => Water.Of(Of(tileset), null, TestGame.Files, GraphicsMode.Sd).Lit);

        Assert.Equal([false, false, false, true, true], lit);
    }

    [InstallFact]
    public void Each_graphics_mode_has_colours_of_its_own()
    {
        var classic = Water.Of(Of(Tileset.LordaeronSummer), null, TestGame.Files, GraphicsMode.Sd);
        var reforged = Water.Of(Of(Tileset.LordaeronSummer), null, TestGame.Files, GraphicsMode.Hd);

        Assert.NotEqual(classic.DeepMax, reforged.DeepMax);
        Assert.Equal(classic.Frames, reforged.Frames);
    }

    [Theory]
    [InlineData(GraphicsMode.Sd)]
    [InlineData(GraphicsMode.Hd)]
    [InlineData(GraphicsMode.De)]
    public void A_table_that_the_map_has_does_not_count(GraphicsMode mode)
    {
        const string table = "ID;PWXL;N;E\nB;X3;Y2\nC;X1;Y1;K\"waterID\"\nC;X2;Y1;K\"Dmax_R\"\nC;X3;Y1;K\"end\"\n"
            + "C;X1;Y2;K\"LSha\"\nC;X2;Y2;K7\nC;X3;Y2;K0\nE\n";
        var terrain = Of(Tileset.LordaeronSummer);
        var files = new GameAssets(() => new OwnTable(Encoding.ASCII.GetBytes(table)));

        Assert.Equal(Water.Of(terrain, null, new GameAssets(() => null), mode).DeepMax, Water.Of(terrain, null, files, mode).DeepMax);
    }

    [Fact]
    public void The_maps_info_has_its_tint_and_its_settings_for_HD()
    {
        var info = new MapInfo(MapInfoFormatVersion.v31) { WaterTintingColor = System.Drawing.Color.FromArgb(255, 1, 2, 3) };
        Assert.Equal(-1, Look(info).Tint);
        Assert.Null(Look(info).Hd);

        info.MapFlags = MapFlags.HasWaterTintingColor;
        info.FormatVersion = (MapInfoFormatVersion)39;
        (info.HDWaterMinOpacity, info.HDWaterMaxOpacity, info.HDWaterWavesVertexDisplacement) = (10, 90, 7);

        var look = Look(info);

        Assert.Equal(unchecked((int)0xFF010203), look.Tint);
        Assert.Equal((0.1f, 0.9f, 7f), (look.Hd!.MinOpacity, look.Hd.MaxOpacity, look.Hd.Rise));
        Assert.Null(look.Hd.Color);

        static WaterLook Look(MapInfo info) => Water.Of(Of(Tileset.LordaeronSummer), info, new NoGameFiles(), GraphicsMode.De);
    }

    [Fact]
    public void Without_the_games_tables_it_stands_where_every_tilesets_does()
    {
        Assert.Equal(-89.6f, Water.On(Of(Tileset.LordaeronSummer), new NoGameFiles()).Height, 3);
        Assert.Null(Water.Of(Of(Tileset.LordaeronSummer), null, new NoGameFiles(), GraphicsMode.Sd).Shore);
    }

    private static MapEnvironment Of(Tileset tileset)
    {
        var terrain = Grids.Flat(3, 3);
        terrain.Tileset = tileset;
        return terrain;
    }

    // The game's files with a map that has one of its own.
    private sealed class Imports(IGameFiles game, string? own) : IGameFiles
    {
        public byte[]? File(string path, GraphicsMode mode, string? tileset = null) =>
            IsMaps(path) ? [1] : game.File(path, mode, tileset);

        public bool Has(string path, GraphicsMode mode, string? tileset = null) => IsMaps(path) || game.Has(path, mode, tileset);

        public bool IsMaps(string path) => path == own;

        public IReadOnlyList<string> List(string folder, string extension, GraphicsMode mode) => game.List(folder, extension, mode);

        public IReadOnlyList<MetaRow>? Table(string path) => game.Table(path);
    }

    // A map with a table of water among its imports.
    private sealed class OwnTable(byte[] table) : IMapImports
    {
        public byte[]? ReadImport(string path) => path.Replace('/', '\\') == @"TerrainArt\Water.slk" ? table : null;
    }
}
