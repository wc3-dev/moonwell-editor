using War3Net.Build.Environment;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Map.Tests;

public sealed class CliffsTests(ITestOutputHelper output)
{
    [Fact]
    public void A_tile_one_level_higher_at_its_top_left_is_CliffsBAAA()
    {
        var files = InstallGameFiles.Open();
        if (files == null)
        {
            output.WriteLine(InstallMaps.NoInstall);
            return;
        }

        var terrain = Grids.Flat(2, 2);
        terrain.CliffTypes.Add(War3Net.Build.Environment.CliffType.L_Dirt);
        terrain.At(0, 1).CliffLevel = 3;

        var (pieces, tiles) = Cliffs.Of(terrain, files, "sd");

        var piece = Assert.Single(pieces);
        Assert.Equal(@"Doodads\Terrain\Cliffs\CliffsBAAA0.mdx", piece.Model);
        Assert.Equal((0, 0), (piece.Column, piece.Row));
        Assert.Equal(0f, piece.BaseZ);
        Assert.True(tiles.Covered(0, 0));
        Assert.Equal(0, tiles.GroundType(0, 0));
        Assert.Equal(0, tiles.GroundType(1, 1));
    }

    [Fact]
    public void A_ramp_takes_CliffTrans_models_at_its_sides()
    {
        var files = InstallGameFiles.Open();
        if (files == null)
        {
            output.WriteLine(InstallMaps.NoInstall);
            return;
        }

        // A ramp up along y, from level 2 (rows 0 and 1) to 3 (row 2); its middle columns, 1 and 2, are ramp-flagged.
        var terrain = Grids.Flat(4, 3);
        terrain.CliffTypes.Add(War3Net.Build.Environment.CliffType.L_Dirt);
        for (var column = 0; column < 4; column++)
        {
            terrain.At(column, 2).CliffLevel = 3;
            terrain.At(column, 0).IsRamp = column is 1 or 2;
            terrain.At(column, 1).IsRamp = column is 1 or 2;
            terrain.At(column, 2).IsRamp = column is 1 or 2;
        }

        var (pieces, tiles) = Cliffs.Of(terrain, files, "sd");

        Assert.Equal(
            [(0, 0, @"Doodads\Terrain\CliffTrans\CliffTransBHLA0.mdx"), (2, 0, @"Doodads\Terrain\CliffTrans\CliffTransHBAL0.mdx")],
            pieces.Select(piece => (piece.Column, piece.Row, piece.Model)).ToArray());
        Assert.True(tiles.Covered(0, 0)); // under the side's model
        Assert.True(tiles.Covered(0, 1));
        Assert.False(tiles.Covered(1, 1)); // the ramp's middle is ground
        Assert.False(tiles.Covered(1, 0));
    }

    [Fact]
    public void BaseZ_is_the_lowest_cliff_level()
    {
        var files = InstallGameFiles.Open();
        if (files == null)
        {
            output.WriteLine(InstallMaps.NoInstall);
            return;
        }

        var terrain = Grids.Flat(2, 2);
        terrain.CliffTypes.Add(War3Net.Build.Environment.CliffType.L_Dirt);
        foreach (var tile in terrain.TerrainTiles)
        {
            tile.CliffLevel = 4;
        }

        terrain.At(1, 1).CliffLevel = 5;

        var piece = Assert.Single(Cliffs.Of(terrain, files, "sd").Pieces);

        Assert.Equal(256f, piece.BaseZ);
        Assert.Equal(@"Doodads\Terrain\Cliffs\CliffsABAA0.mdx", piece.Model);
    }

    [Theory]
    [InlineData(InstallMaps.LostTemple)]
    [InlineData(InstallMaps.Stromguarde)]
    [InlineData(InstallMaps.WarChasers)]
    [InlineData(InstallMaps.EkrezemsMaze)]
    public void Every_cliff_and_ramp_finds_its_model(string map)
    {
        var files = InstallGameFiles.Open();
        var store = InstallMaps.Open(map);
        if (files == null || store == null)
        {
            output.WriteLine(InstallMaps.NoInstall);
            return;
        }

        var terrain = MapReader.Read(store).Terrain!;
        foreach (var mode in new[] { "sd", "hd" })
        {
            var (pieces, _) = Cliffs.Of(terrain, files, mode);
            var missing = pieces.Select(piece => piece.Model).Distinct()
                .Where(model => files.File(model, mode) == null).ToList();
            output.WriteLine($"{mode}: {pieces.Count} pieces ({pieces.Count(piece => piece.Model.Contains("Trans"))} ramp sides), {pieces.Select(piece => piece.Model).Distinct().Count()} models");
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

        var pieces = Cliffs.Of(terrain, new NoGameFiles(), "sd").Pieces;

        Assert.Equal(expected, pieces.OrderBy(piece => piece.Row).ThenBy(piece => piece.Column).Select(piece => piece.CliffType));
    }

    [Theory]
    [InlineData(1, 0, 3, 3)]
    [InlineData(-1, 0, 3, 3)]
    [InlineData(0, 1, 3, 3)]
    [InlineData(0, -1, 3, 3)]
    [InlineData(1, 0, 15, 0)] // none there: the map's first, whatever the corners around name
    [InlineData(0, 1, 15, 0)]
    public void A_ramps_side_takes_the_type_at_its_upper_end(int right, int up, int named, int expected)
    {
        var files = InstallGameFiles.Open();
        if (files == null)
        {
            output.WriteLine(InstallMaps.NoInstall);
            return;
        }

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

        var (pieces, tiles) = Cliffs.Of(terrain, files, "sd");
        var sides = pieces.Where(piece => piece.Model.Contains("Trans", StringComparison.Ordinal)).ToList();

        Assert.Equal(2, sides.Count);
        Assert.All(sides, side => Assert.Equal(expected, side.CliffType));

        // The corners the sides share with the plateau's cliffs take the sides' ground.
        foreach (var across in new[] { -2, 2 })
        {
            Assert.Equal(expected, tiles.GroundType(6 - (up * across), 6 + (right * across)));
        }
    }

    [Fact]
    public void A_corner_takes_the_ground_of_the_upper_then_the_right_of_the_cliffs_around_it()
    {
        // The middle corner up, its four cliffs of four types.
        var terrain = Typed(9, 9, "3,3=1 4,3=2 3,4=3 4,4=4");
        terrain.At(4, 4).CliffLevel = 3;

        var tiles = Cliffs.Of(terrain, new NoGameFiles(), "sd").Tiles;

        Assert.Equal(4, tiles.GroundType(4, 4));
        Assert.Equal(3, tiles.GroundType(3, 4)); // left: the upper of the two
        Assert.Equal(2, tiles.GroundType(4, 3)); // below: the right of the two
        Assert.Equal(1, tiles.GroundType(3, 3));
        Assert.Null(tiles.GroundType(2, 3));
    }

    [Fact]
    public void Every_cliff_a_brush_raises_is_of_the_type_chosen()
    {
        var terrain = Typed(15, 15, "");
        GroundTools.Use(
            terrain, GroundTool.CliffUp, 7 * 128f, 7 * 128f, new Brush(BrushShape.Square, 2, 0), new StrokeStart(-1, 0, 2, 4), _ => { });

        var pieces = Cliffs.Of(terrain, new NoGameFiles(), "sd").Pieces;

        Assert.NotEmpty(pieces);
        Assert.All(pieces, piece => Assert.Equal(4, piece.CliffType));
        Assert.All(pieces, piece => Assert.Equal(4, terrain.At(piece.Column, piece.Row).CliffTexture));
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

    [Fact]
    public void Each_cliff_type_has_its_texture()
    {
        var files = InstallGameFiles.Open();
        var store = InstallMaps.Open(InstallMaps.LostTemple);
        if (files == null || store == null)
        {
            output.WriteLine(InstallMaps.NoInstall);
            return;
        }

        var terrain = MapReader.Read(store).Terrain!;
        foreach (var mode in new[] { "sd", "hd" })
        {
            var textures = Cliffs.Textures(terrain, files, mode);
            Assert.Equal(terrain.CliffTypes.Count, textures.Count);
            Assert.All(textures, texture => Assert.NotNull(files.File(texture, mode)));
        }
    }

    [Theory]
    [InlineData("sd", 2)]
    [InlineData("hd", 2)]
    [InlineData("sd", 3)]
    [InlineData("hd", 3)]
    public void Three_cliff_ups_in_one_place_have_a_model_for_every_cliff_tile(string mode, int size)
    {
        var files = InstallGameFiles.Open();
        if (files == null)
        {
            output.WriteLine(InstallMaps.NoInstall);
            return;
        }

        // Gate row E2: Cliff up three times in one place, on Lost Temple's snow cliff.
        var terrain = Grids.Flat(15, 15);
        terrain.CliffTypes.Add(War3Net.Build.Environment.CliffType.I_Snow);
        var brush = new Brush(BrushShape.Square, size, 0);
        for (var level = 2; level < 5; level++)
        {
            GroundTools.Use(terrain, GroundTool.CliffUp, 7 * 128f, 7 * 128f, brush, new StrokeStart(-1, 0, level, 0), _ => { });
        }

        var (pieces, _) = Cliffs.Of(terrain, files, mode);

        var missing = pieces.Where(piece => files.File(piece.Model, mode) == null).Select(piece => $"{piece.Column},{piece.Row} {piece.Model}");
        Assert.Empty(missing);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public void A_ramp_brush_across_a_cliff_makes_a_ramp_with_its_two_sides(int size)
    {
        var files = InstallGameFiles.Open();
        if (files == null)
        {
            output.WriteLine(InstallMaps.NoInstall);
            return;
        }

        // A straight snow cliff: rows 6 and up a level higher. Gate row E1's ramp across it, in the middle.
        var terrain = Grids.Flat(12, 12);
        terrain.CliffTypes.Add(War3Net.Build.Environment.CliffType.I_Snow);
        foreach (var (column, row) in Enumerable.Range(0, 12).SelectMany(column => Enumerable.Range(6, 6).Select(row => (column, row))))
        {
            terrain.At(column, row).CliffLevel = 3;
        }

        GroundTools.Use(
            terrain, GroundTool.Ramp, 6 * 128f, 5 * 128f, new Brush(BrushShape.Square, size, 0), new StrokeStart(-1, 0, 2, 0), _ => { });
        var (pieces, _) = Cliffs.Of(terrain, files, "sd");

        var near = pieces.Where(piece => piece.Row is >= 3 and <= 6).Select(piece => $"{piece.Column},{piece.Row} {piece.Model}").ToList();
        output.WriteLine(string.Join(Environment.NewLine, near));
        var (first, last) = (6 - (size - 1), 6 + (size - 1));
        Assert.Equal(2, pieces.Count(piece => piece.Model.Contains("CliffTrans", StringComparison.Ordinal)));
        Assert.DoesNotContain(pieces, piece => !piece.Model.Contains("CliffTrans", StringComparison.Ordinal)
            && piece.Column >= first - 1 && piece.Column <= last);
        Assert.All(pieces, piece => Assert.NotNull(files.File(piece.Model, "sd")));
    }
}
