using Moonwell.GameData;
using MoonwellEditor.Files;
using War3Net.Build.Environment;
using War3Net.Common.Extensions;
using Xunit.Abstractions;

namespace MoonwellEditor.TerrainRules.Tests;

public sealed class CliffsTests(ITestOutputHelper output)
{
    [InstallFact]
    public void A_tile_one_level_higher_at_its_top_left_is_CliffsBAAA()
    {
        var files = TestGame.Files;

        var terrain = Grids.Flat(2, 2);
        terrain.CliffTypes.Add(CliffType.L_Dirt);
        terrain.At(0, 1).CliffLevel = 3;

        var (pieces, tiles) = Cliffs.Of(terrain, files, GraphicsMode.Sd);

        var piece = Assert.Single(pieces);
        Assert.Equal(@"Doodads\Terrain\Cliffs\CliffsBAAA0.mdx", piece.Model);
        Assert.Equal((0, 0), (piece.Column, piece.Row));
        Assert.Equal(0f, piece.BaseZ);
        Assert.True(tiles.Covered(0, 0));
        Assert.Equal(0, tiles.GroundType(0, 0));
        Assert.Equal(0, tiles.GroundType(1, 1));
    }

    [InstallFact]
    public void A_ramp_takes_CliffTrans_models_at_its_sides()
    {
        var files = TestGame.Files;

        // A ramp up along y, from level 2 (rows 0 and 1) to 3 (row 2); its middle columns, 1 and 2, are ramp-flagged.
        var terrain = Grids.Flat(4, 3);
        terrain.CliffTypes.Add(CliffType.L_Dirt);
        for (var column = 0; column < 4; column++)
        {
            terrain.At(column, 2).CliffLevel = 3;
            terrain.At(column, 0).IsRamp = column is 1 or 2;
            terrain.At(column, 1).IsRamp = column is 1 or 2;
            terrain.At(column, 2).IsRamp = column is 1 or 2;
        }

        var (pieces, tiles) = Cliffs.Of(terrain, files, GraphicsMode.Sd);

        Assert.Equal(
            [(0, 0, @"Doodads\Terrain\CliffTrans\CliffTransBHLA0.mdx"), (2, 0, @"Doodads\Terrain\CliffTrans\CliffTransHBAL0.mdx")],
            pieces.Select(piece => (piece.Column, piece.Row, piece.Model)).ToArray());
        Assert.True(tiles.Covered(0, 0)); // under the side's model
        Assert.True(tiles.Covered(0, 1));
        Assert.False(tiles.Covered(1, 1)); // the ramp's middle is ground
        Assert.False(tiles.Covered(1, 0));
    }

    [InstallFact]
    public void BaseZ_is_the_lowest_cliff_level()
    {
        var files = TestGame.Files;

        var terrain = Grids.Flat(2, 2);
        terrain.CliffTypes.Add(CliffType.L_Dirt);
        foreach (var tile in terrain.TerrainTiles)
        {
            tile.CliffLevel = 4;
        }

        terrain.At(1, 1).CliffLevel = 5;

        var piece = Assert.Single(Cliffs.Of(terrain, files, GraphicsMode.Sd).Pieces);

        Assert.Equal(256f, piece.BaseZ);
        Assert.Equal(@"Doodads\Terrain\Cliffs\CliffsABAA0.mdx", piece.Model);
    }

    [InstallTheory]
    [InlineData(InstallMaps.LostTemple)]
    [InlineData(InstallMaps.Stromguarde)]
    [InlineData(InstallMaps.WarChasers)]
    [InlineData(InstallMaps.EkrezemsMaze)]
    public void Every_cliff_and_ramp_finds_its_model(string map)
    {
        var files = TestGame.Files;

        var terrain = InstallMaps.Terrain(map);
        foreach (var mode in new[] { GraphicsMode.Sd, GraphicsMode.Hd })
        {
            var (pieces, _) = Cliffs.Of(terrain, files, mode);
            var models = pieces.Select(piece => piece.Model).Distinct().ToList();
            var missing = models.Where(model => files.File(model, mode) == null).ToList();
            var sides = pieces.Count(piece => piece.Model.Contains("Trans"));
            output.WriteLine($"{mode}: {pieces.Count} pieces ({sides} ramp sides), {models.Count} models");
            Assert.Empty(missing);
            Assert.NotEmpty(pieces);
        }
    }

    // A corner's bump in the middle of 9 by 9 corners that name no cliff type but the ones given, among six types: the
    // types the four cliffs around it take, bottom left, bottom right, top left, top right. All as the game draws them.
    [Theory]
    [InlineData("", 0, 0, 0, 0)]
    [InlineData("3,3=1 4,3=2 3,4=3 4,4=4", 1, 2, 3, 4)] // each its bottom left corner's
    [InlineData("4,4=5 4,3=1", 1, 1, 5, 5)] // then the bottom right's; the first corner left names none
    [InlineData("3,5=2 5,5=3", 2, 2, 2, 3)] // then the top left's, then the top right's, before one further off
    [InlineData("6,4=2", 0, 2, 0, 2)] // then two corners off, not three
    [InlineData("6,4=2 2,4=3 4,6=4 4,2=5", 3, 3, 3, 3)] // the leftmost column first
    [InlineData("4,1=3 7,4=2", 3, 3, 0, 0)]
    public void A_cliff_takes_the_type_the_game_gives_it(string named, params int[] expected)
    {
        var terrain = Typed(9, 9, named);
        terrain.At(4, 4).CliffLevel = 3;

        var pieces = Cliffs.Of(terrain, new NoGameFiles(), GraphicsMode.Sd).Pieces;

        Assert.Equal(expected, pieces.OrderBy(piece => piece.Row).ThenBy(piece => piece.Column).Select(piece => piece.CliffType));
    }

    [InstallTheory]
    [InlineData(1, 0, 3, 3)]
    [InlineData(-1, 0, 3, 3)]
    [InlineData(0, 1, 3, 3)]
    [InlineData(0, -1, 3, 3)]
    [InlineData(1, 0, 15, 0)] // none there: the map's first, whatever the corners around name
    [InlineData(0, 1, 15, 0)]
    public void A_ramps_side_takes_the_type_at_its_upper_end(int right, int up, int named, int expected)
    {
        var files = TestGame.Files;

        // The ramp climbs from two corners before the middle to it, one corner to each side; each corner names a type of
        // its own along the ramp, the upper end's `named`.
        var terrain = Typed(13, 13, "");
        TerrainTile Of(int along, int across) => terrain.At(6 + (right * along) - (up * across), 6 + (up * along) + (right * across));
        for (var across = -4; across <= 4; across++)
        {
            for (var along = -4; along <= 4; along++)
            {
                var corner = Of(along, across);
                corner.CliffLevel = along >= 0 && across is >= -2 and <= 2 ? 3 : 2;
                corner.IsRamp = along is >= -2 and <= 0 && across is >= -1 and <= 1;
                corner.CliffTexture = along switch { -2 => 1, -1 => 2, 0 => named, _ => 4 };
            }
        }

        var (pieces, tiles) = Cliffs.Of(terrain, files, GraphicsMode.Sd);
        var sides = pieces.Where(piece => piece.Model.Contains("Trans", StringComparison.Ordinal)).ToList();

        Assert.Equal(2, sides.Count);
        Assert.All(sides, side => Assert.Equal(expected, side.CliffType));
        Assert.All(sides, side => Assert.Equal((1 + Math.Abs(right), 1 + Math.Abs(up)), (side.Across, side.Up))); // two tiles, along the ramp

        // The corners the sides share with the plateau's cliffs take the sides' ground, none where the upper end names none.
        foreach (var across in new[] { -2, 2 })
        {
            Assert.Equal(named == 15 ? null : expected, tiles.GroundType(6 - (up * across), 6 + (right * across)));
        }
    }

    [Fact]
    public void A_corner_takes_the_ground_of_the_upper_then_the_right_of_the_cliffs_around_it()
    {
        // The middle corner up, its four cliffs of four types.
        var terrain = Typed(9, 9, "3,3=1 4,3=2 3,4=3 4,4=4");
        terrain.At(4, 4).CliffLevel = 3;

        var tiles = Cliffs.Of(terrain, new NoGameFiles(), GraphicsMode.Sd).Tiles;

        Assert.Equal(4, tiles.GroundType(4, 4));
        Assert.Equal(3, tiles.GroundType(3, 4)); // left: the upper of the two
        Assert.Equal(2, tiles.GroundType(4, 3)); // below: the right of the two
        Assert.Equal(1, tiles.GroundType(3, 3));
        Assert.Null(tiles.GroundType(2, 3));
    }

    [Fact]
    public void A_corner_above_its_cliffs_foot_takes_the_types_upper_ground()
    {
        var terrain = Typed(9, 9, "");
        terrain.At(4, 4).CliffLevel = 3;

        var tiles = Cliffs.Of(terrain, new NoGameFiles(), GraphicsMode.Sd).Tiles;

        Assert.True(tiles.Upper(4, 4));
        Assert.False(tiles.Upper(3, 4));
        Assert.False(tiles.Upper(1, 1)); // by no cliff
    }

    [InstallTheory]
    [InlineData(0, 1)] // the first variation
    [InlineData(1, 0)]
    [InlineData(5, 0)] // counts round, does not stop at the last
    public void A_cliffs_variation_counts_round_the_models_there_are(int variation, int even)
    {
        var files = TestGame.Files;

        // BAAA has variations 0 and 1.
        var terrain = Typed(5, 5, "2,1=0");
        terrain.At(2, 2).CliffLevel = 3;
        terrain.At(2, 1).Variation = 0;
        terrain.At(2, 1).CliffVariation = variation << 1;

        var piece = Cliffs.Of(terrain, files, GraphicsMode.Sd).Pieces.Single(p => (p.Column, p.Row) == (2, 1));

        Assert.EndsWith($"BAAA{(even == 1 ? 0 : 1)}.mdx", piece.Model);
    }

    // A corner's bump as above: the shapes its four cliffs take, all corners of one variation but one that names a type.
    [InstallTheory]
    [InlineData(0, "6,4=2", 1, "ABAA0 BAAA1 AABA0 AAAB1")] // the right two have their type, and so their variation, from it
    [InlineData(1, "6,4=2", 0, "ABAA0 BAAA0 AABA0 AAAB0")] // the first variation where none names a type
    public void A_cliff_has_its_variation_from_the_corner_that_names_its_type(int all, string named, int its, string expected)
    {
        var terrain = Typed(9, 9, named);
        terrain.At(4, 4).CliffLevel = 3;
        foreach (var corner in terrain.TerrainTiles)
        {
            (corner.Variation, corner.CliffVariation) = (0, (corner.CliffTexture == 15 ? all : its) << 1);
        }

        var pieces = Cliffs.Of(terrain, TestGame.Files, GraphicsMode.Sd).Pieces;

        Assert.Equal(expected, string.Join(" ", pieces.OrderBy(piece => piece.Row).ThenBy(piece => piece.Column).Select(piece => piece.Model[^9..^4])));
    }

    [InstallFact]
    public void Each_cliff_type_has_its_texture()
    {
        var files = TestGame.Files;

        var terrain = InstallMaps.Terrain(InstallMaps.LostTemple);
        foreach (var mode in new[] { GraphicsMode.Sd, GraphicsMode.Hd })
        {
            var textures = Cliffs.Textures(terrain, files, mode);
            Assert.Equal(terrain.CliffTypes.Count, textures.Count);
            Assert.All(textures, texture => Assert.NotNull(files.File(texture, mode)));
        }
    }

    // What the map has below ReplaceableTextures\Cliff, and what the types Ice_Cliff1, Ice_Cliff0 and GCliff0 have then. All of it was
    // tried in World Editor 3.0.1.
    [InstallTheory]
    [InlineData("", GraphicsMode.Sd, "- - -")]
    [InlineData("Cliff1.blp", GraphicsMode.Sd, "Cliff1 - -")]
    [InlineData("Cliff1.blp", GraphicsMode.De, "Cliff1 - -")]
    [InlineData("Cliff0.dds", GraphicsMode.Sd, "- Cliff0 Cliff0")]
    [InlineData("Cliff0.blp Cliff1.blp Cliff0_diffuse.dds", GraphicsMode.Sd, "Cliff1 Cliff0 Cliff0")]
    [InlineData("Cliff0.blp Cliff1.blp Cliff0_diffuse.dds", GraphicsMode.Hd, "Cliff1 Cliff0_diffuse Cliff0_diffuse")]
    [InlineData("_HD.w3mod Cliff0_diffuse.dds", GraphicsMode.Hd, "- Cliff0_diffuse Cliff0_diffuse")]
    [InlineData("_HD.w3mod Cliff0_diffuse.dds", GraphicsMode.De, "- - -")]
    public void A_cliff_texture_of_the_map_under_its_old_name_is_that_of_every_type_that_had_it(string has, GraphicsMode mode, string expected)
    {
        var names = has.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var folder = names.Contains("_HD.w3mod") ? @"_HD.w3mod\" : "";
        using var files = new MapsFiles([.. names.Select(name => folder + @"ReplaceableTextures\Cliff\" + name), @"TerrainArt\Icecrown\Ice_Cliff1.blp"]);
        var terrain = Grids.Flat(2, 2);
        terrain.CliffTypes.AddRange(new[] { "CIsn", "CIrb", "CGdi" }.Select(type => (CliffType)type.FromRawcode()));

        var textures = Cliffs.Textures(terrain, files, mode);

        string[] own = [@"TerrainArt\Icecrown\Ice_Cliff1.blp", @"TerrainArt\Icecrown\Ice_Cliff0.blp", @"TerrainArt\Dungeon2\GCliff0.blp"];
        Assert.Equal(expected.Split(' ').Zip(own, (name, its) => name == "-" ? its : $@"ReplaceableTextures\Cliff\{name}.blp"), textures);
    }

    [Fact]
    public void Every_cliff_a_brush_raises_is_of_the_type_chosen()
    {
        var terrain = Typed(15, 15, "");
        var brush = new Brush(BrushShape.Square, 2, 0);
        var start = new StrokeStart(-1, 0, 2, 4);
        GroundTools.Use(terrain, GroundTool.CliffUp, 7 * 128f, 7 * 128f, brush, start, at => terrain.TerrainTiles[at]);

        var pieces = Cliffs.Of(terrain, new NoGameFiles(), GraphicsMode.Sd).Pieces;

        Assert.NotEmpty(pieces);
        Assert.All(pieces, piece => Assert.Equal(4, piece.CliffType));
        Assert.All(pieces, piece => Assert.Equal(4, terrain.At(piece.Column, piece.Row).CliffTexture));
    }

    [InstallTheory]
    [InlineData(GraphicsMode.Sd, 2)]
    [InlineData(GraphicsMode.Hd, 2)]
    [InlineData(GraphicsMode.Sd, 3)]
    [InlineData(GraphicsMode.Hd, 3)]
    public void Three_cliff_ups_in_one_place_have_a_model_for_every_cliff_tile(GraphicsMode mode, int size)
    {
        // On Lost Temple's snow cliff.
        var terrain = Grids.Flat(15, 15);
        terrain.CliffTypes.Add(CliffType.I_Snow);
        var brush = new Brush(BrushShape.Square, size, 0);
        for (var level = 2; level < 5; level++)
        {
            var start = new StrokeStart(-1, 0, level, 0);
            GroundTools.Use(terrain, GroundTool.CliffUp, 7 * 128f, 7 * 128f, brush, start, at => terrain.TerrainTiles[at]);
        }

        var (pieces, _) = Cliffs.Of(terrain, TestGame.Files, mode);

        Assert.All(pieces, piece => Assert.NotNull(TestGame.Files.File(piece.Model, mode)));
    }

    [InstallTheory]
    [InlineData(2)]
    [InlineData(3)]
    public void The_ramp_tool_on_a_cliff_makes_a_ramp_with_its_two_sides(int size)
    {
        // A straight snow cliff: rows 6 and up a level higher.
        var terrain = Grids.Flat(12, 12);
        terrain.CliffTypes.Add(CliffType.I_Snow);
        foreach (var index in Enumerable.Range(6 * 12, 6 * 12))
        {
            terrain.TerrainTiles[index].CliffLevel = 3;
        }

        var brush = new Brush(BrushShape.Square, size, 0);
        var start = new StrokeStart(-1, 0, 2, 0);
        GroundTools.Use(terrain, GroundTool.Ramp, 6 * 128f, 5.9f * 128f, brush, start, at => terrain.TerrainTiles[at]);
        var (pieces, _) = Cliffs.Of(terrain, TestGame.Files, GraphicsMode.Sd);

        static bool Side(CliffPiece piece) => piece.Model.Contains("CliffTrans", StringComparison.Ordinal);
        Assert.Equal(2, pieces.Count(Side));
        Assert.DoesNotContain(pieces, piece => !Side(piece) && piece.Column is (5 or 6));
        Assert.All(pieces, piece => Assert.NotNull(TestGame.Files.File(piece.Model, GraphicsMode.Sd)));
    }

    // The game's tables, with a map that has some files.
    private sealed class MapsFiles(string[] paths) : IGameFiles, IMapImports, IDisposable
    {
        private GameAssets? _assets;

        private GameAssets Assets => _assets ??= new GameAssets(() => this);

        public byte[]? ReadImport(string path) => paths.Contains(path) ? [1] : null;

        public byte[]? File(string path, GraphicsMode mode, string? tileset = null) => Assets.File(path, mode, tileset);

        public bool Has(string path, GraphicsMode mode, string? tileset = null) => Assets.Has(path, mode, tileset);

        public bool IsMaps(string path) => Assets.IsMaps(path);

        public bool IsMaps(string path, GraphicsMode mode) => Assets.IsMaps(path, mode);

        public IReadOnlyList<string> List(string folder, string extension, GraphicsMode mode) => [];

        public IReadOnlyList<MetaRow>? Table(string path) => TestGame.Files.Table(path);

        public void Dispose() => _assets?.Dispose();
    }

    // Flat ground whose corners name no cliff type but those in `named` ("column,row=type"), among six types.
    private static MapEnvironment Typed(int columns, int rows, string named)
    {
        var terrain = Grids.Flat(columns, rows);
        foreach (var type in new[] { "CIsn", "CIrb", "CLgr", "CBde", "CYsq", "CLdi" })
        {
            terrain.CliffTypes.Add((CliffType)type.FromRawcode());
        }

        foreach (var corner in terrain.TerrainTiles)
        {
            corner.CliffTexture = 15;
        }

        foreach (var part in named.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var numbers = part.Split(',', '=').Select(int.Parse).ToArray();
            terrain.At(numbers[0], numbers[1]).CliffTexture = numbers[2];
        }

        return terrain;
    }
}
