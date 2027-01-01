using System.Text;
using System.Text.Json;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Core.Tests;

/// <summary>Maps whose terrain is pieced together from others', made as the page asks for them.</summary>
public sealed class JoinMapsTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "MoonwellEditor.Tests", "maps", Guid.NewGuid().ToString("N"));

    public JoinMapsTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, true);

    [InstallFact]
    public async Task Two_maps_side_by_side_are_as_they_were_but_for_the_seam()
    {
        const int Blend = 4;
        using var page = await Started();
        var (one, other) = (await Look(page, InstallMaps.LostTemple), await Look(page, InstallMaps.Stromguarde));

        var (map, _) = await Join(page, one.Tileset, Blend, one.At(0, 0), other.At(one.Across, 0));

        var ground = Ground(map);
        var margins = InfoOf(map).CameraBoundsComplements!;
        Assert.Equal(0u, ground.Width % 32);
        Assert.Equal(one.Across + other.Across, (int)ground.Width - margins.Left - margins.Right);
        Assert.Equal(Math.Max(one.Up, other.Up), (int)ground.Height - margins.Bottom - margins.Top);
        foreach (var (from, left, first, last) in new[] { (one, 0, 0, one.Across - Blend - 1), (other, one.Across, Blend + 1, other.Across) })
        {
            var theirs = Ground(MapStore.Open(from.Path));

            // Above the lower of the two the ground of both goes on, so there the seam bends away from between them.
            for (var row = 0; row <= from.Up - (2 * Blend); row++)
            {
                for (var column = first; column <= last; column++)
                {
                    var was = theirs.TerrainTiles[((row + from.Bottom) * ((int)theirs.Width + 1)) + column + from.Left];
                    var now = ground.TerrainTiles[((row + margins.Bottom) * ((int)ground.Width + 1)) + column + left + margins.Left];
                    Assert.Equal(theirs.TerrainTypes[was.Texture], ground.TerrainTypes[now.Texture]);
                    Assert.Equal(
                        (was.Height, was.CliffLevel, was.IsRamp, was.IsWater, was.IsBlighted, was.Variation),
                        (now.Height, now.CliffLevel, now.IsRamp, now.IsWater, now.IsBlighted, now.Variation));
                }
            }
        }
    }

    /// <summary>Mirrored first: what was at the part's upper right is at its lower left then.</summary>
    [InstallFact]
    public async Task A_part_that_is_mirrored_and_turned_has_its_ground_where_the_page_shows_it()
    {
        using var page = await Started();
        var one = await Look(page, InstallMaps.LostTemple);
        var piece = one.At(0, 0) with { Right = one.Left + 40, Top = one.Bottom + 24, Mirrored = true, Turns = 1, Levels = 1 };

        var (map, _) = await Join(page, one.Tileset, 4, piece);

        var (ground, theirs) = (Ground(map), Ground(MapStore.Open(one.Path)));
        var margins = InfoOf(map).CameraBoundsComplements!;
        Assert.Equal((24, 40), ((int)ground.Width - margins.Left - margins.Right, (int)ground.Height - margins.Bottom - margins.Top));
        for (var row = 0; row <= 40; row++)
        {
            for (var column = 0; column <= 24; column++)
            {
                var was = theirs.TerrainTiles[((piece.Top - column) * ((int)theirs.Width + 1)) + piece.Right - row];
                var now = ground.TerrainTiles[((row + margins.Bottom) * ((int)ground.Width + 1)) + column + margins.Left];
                Assert.Equal(
                    (theirs.TerrainTypes[was.Texture], was.Height, was.CliffLevel + 1, was.IsWater),
                    (ground.TerrainTypes[now.Texture], now.Height, now.CliffLevel, now.IsWater));
            }
        }
    }

    [InstallFact]
    public async Task Boundary_that_lies_around_a_map_is_not_between_the_pieces()
    {
        using var page = await Started();
        var one = await Look(page, InstallMaps.LostTemple);
        var all = one.At(0, 0) with { Left = 0, Bottom = 0, Right = 160, Top = 160 };
        var painted = Ground(MapStore.Open(one.Path)).TerrainTiles.Index().Where(each => each.Item.IsBoundary).Select(each => (Column: each.Index % 161, Row: each.Index / 161)).ToList();
        var inside = painted.Count(at => at.Column >= one.Left && at.Column < one.Right && at.Row >= one.Bottom && at.Row < one.Top);
        Assert.True(inside < painted.Count);

        var (gap, _) = await Join(page, "L", 4, false, one.At(0, 0), one.At(one.Across, one.Up));
        var (whole, _) = await Join(page, "L", 4, false, all);

        Assert.Equal(2 * inside, Ground(gap).TerrainTiles.Count(corner => corner.IsBoundary));
        Assert.Equal(painted.Count(at => at.Column < 160 && at.Row < 160), Ground(whole).TerrainTiles.Count(corner => corner.IsBoundary));
    }

    /// <summary>The land is as low as the ground under the water beside it.</summary>
    [InstallTheory]
    [InlineData(0)]
    [InlineData(4)]
    public async Task Land_beside_the_water_of_another_map_becomes_its_bank(int blend)
    {
        const float WaterLevel = -0.7f;
        using var page = await Started();
        var land = await Flat("land", "none", 1);
        var water = await Flat("water", "shallow", 2);

        var (map, _) = await Join(page, "L", blend, land.At(0, 0), water.At(land.Across, 0));

        var ground = Ground(map);
        var columns = (int)ground.Width + 1;
        var banks = 0;
        foreach (var at in Enumerable.Range(0, ground.TerrainTiles.Count - columns).Where(at => at % columns < columns - 1))
        {
            var tile = new[] { at, at + 1, at + columns, at + columns + 1 }.Select(index => ground.TerrainTiles[index]).ToList();
            if (!tile.Exists(corner => corner.IsWater && Depth(corner) > 0))
            {
                continue;
            }

            Assert.All(tile.Where(corner => !corner.IsWater), corner => Assert.InRange(Depth(corner), -1f, 0f));
            banks += tile.Exists(corner => !corner.IsWater) ? 1 : 0;
        }

        Assert.True(banks > 0);

        static float Depth(TerrainTile corner) => corner.WaterHeight + WaterLevel - corner.Height - (corner.CliffLevel - 2);

        async Task<Look> Flat(string name, string water, int cliffLevel)
        {
            var path = Path.Combine(_folder, name + ".w3x");
            await page.Ask("newMap.make", new { width = 32, height = 32, tileset = "L", tile = "Ldrt", cliffLevel, water, path });
            return await LookAt(page, path);
        }
    }

    [InstallFact]
    public async Task The_map_can_go_where_one_of_the_joined_is_and_be_a_folder()
    {
        var path = Path.Combine(_folder, "Joined.w3x");
        File.Copy(InstallMaps.PathOf(InstallMaps.LostTemple), path);
        await Over(new MapPlace(path, Folder: false));
        var folder = Path.Combine(_folder, "Folder.w3x");
        await Over(new MapPlace(folder, Folder: true));
        Assert.True(Directory.Exists(folder));

        async Task Over(MapPlace place)
        {
            using var page = await Started(new Answers(null, place));
            var one = await LookAt(page, path);
            var before = Doodads(MapStore.Open(path)).Count;
            var made = await page.Ask("newMap.join", new { pieces = new[] { one.At(0, 0).Args }, tileset = one.Tileset });
            Assert.Equal(place.Path, made.GetProperty("path").GetString());
            Assert.InRange(Doodads(MapStore.Open(place.Path)).Count, before * 9 / 10, before);
        }
    }

    [InstallFact]
    public async Task No_tile_of_a_joined_map_spans_more_than_two_cliff_levels_and_it_opens_with_nothing_to_save()
    {
        using var page = await Started();
        var (one, other) = (await Look(page, InstallMaps.LostTemple), await Look(page, InstallMaps.WarChasers));

        var (map, _) = await Join(page, "L", 4, one.At(0, 0) with { Levels = 3 }, other.At(40, one.Up) with { Turns = 1 }, other.At(-30, 20) with { Mirrored = true });

        var ground = Ground(map);
        var columns = (int)ground.Width + 1;
        for (var at = 0; at < ground.TerrainTiles.Count - columns; at++)
        {
            if (at % columns < columns - 1)
            {
                var levels = new[] { at, at + 1, at + columns, at + columns + 1 }.Select(index => ground.TerrainTiles[index].CliffLevel).ToList();
                Assert.InRange(levels.Max() - levels.Min(), 0, 2);
            }
        }

        await page.Ask("map.open", new { path = map.Path });
        var scene = await page.Ask("terrain.scene", new { mode = "sd" });
        Assert.Empty(scene.GetProperty("problems").EnumerateArray());
        Assert.False((await page.Ask("map.current")).GetProperty("state").GetProperty("dirty").GetBoolean());
        Assert.Empty((await page.Ask("map.save")).GetProperty("written").EnumerateArray());
    }

    [InstallFact]
    public async Task Doodads_come_along_with_the_ground_that_they_stand_on()
    {
        using var page = await Started();
        var one = await Look(page, InstallMaps.LostTemple);

        var (map, notes) = await Join(page, one.Tileset, 0, one.At(0, 0));
        var (without, _) = await Join(page, one.Tileset, 0, false, one.At(0, 0));

        Assert.Empty(notes);
        Assert.Empty(Doodads(without));
        var (theirs, ours) = (Ground(MapStore.Open(one.Path)), Ground(map));
        var margins = InfoOf(map).CameraBoundsComplements!;
        var (across, up) = (ours.Left + ((margins.Left - one.Left) * 128f) - theirs.Left, ours.Bottom + ((margins.Bottom - one.Bottom) * 128f) - theirs.Bottom);
        var before = Doodads(MapStore.Open(one.Path)).Where(doodad => Has(ours, doodad.Position.X + across, doodad.Position.Y + up)).ToList();
        Assert.Equal(
            before.Select(doodad => (doodad.TypeId, MathF.Round(doodad.Position.X + across), MathF.Round(doodad.Position.Y + up), MathF.Round(doodad.Position.Z), doodad.Variation)).Order(),
            Doodads(map).Select(doodad => (doodad.TypeId, MathF.Round(doodad.Position.X), MathF.Round(doodad.Position.Y), MathF.Round(doodad.Position.Z), doodad.Variation)).Order());

        static bool Has(MapEnvironment terrain, float x, float y) => x >= terrain.Left && y >= terrain.Bottom && x <= terrain.Right && y <= terrain.Top;
    }

    /// <summary>
    /// Both maps have a tree of their own by one id, with models by the same names. Only the pictures on those differ, so the second map's
    /// picture, its models, and its tree need other names.
    /// </summary>
    [InstallFact]
    public async Task Two_maps_with_different_types_and_files_by_the_same_names_keep_both()
    {
        const string Tree = "war3mapImported\\Tree", Bark = "war3mapImported\\Bark.blp", Game = "ReplaceableTextures\\LordaeronTree\\LordaeronSummerTree.blp";
        using var page = await Started();
        var first = await Forest("first", bark: 1);
        var second = await Forest("second", bark: 2);

        var (map, notes) = await Join(page, "L", 0, first.At(0, 0), second.At(first.Across, 0), first.At(0, first.Up));

        var trees = Doodads(map).GroupBy(doodad => doodad.TypeId.ToRawcode()).ToDictionary(group => group.Key, group => group.Count());
        Assert.Equal(new Dictionary<string, int> { ["B000"] = 2, ["B001"] = 1, ["B002"] = 1, ["LTlt"] = 2 }, trees);
        Assert.Equal([1], map.Read(Bark));
        Assert.Equal([2], map.Read(Bark.Replace("Bark", "0ark")));
        foreach (var number in new[] { "0", "1" })
        {
            Assert.Equal($"MDLX\0{Bark}\0", Encoding.ASCII.GetString(map.Read($"{Tree}{number}.mdx")!));
            Assert.Equal($"MDLX\0{Bark.Replace("Bark", "0ark")}\0", Encoding.ASCII.GetString(map.Read($"{Tree.Replace("Tree", "0ree")}{number}.mdx")!));
        }

        // One that stands for a file of the game's can be in a map only once.
        Assert.Equal([1], map.Read(Game));
        Assert.Contains("second.w3x", Assert.Single(notes));
        Assert.Contains(Game, notes[0]);
        Assert.Null(map.Read("war3mapImported\\Unused.blp"));

        await page.Ask("map.open", new { path = map.Path });
        Assert.Equal(($"{Tree}.mdl", "Oak of first"), await Shown("B000"));
        Assert.Equal(($"{Tree.Replace("Tree", "0ree")}.mdl", "Oak of second"), await Shown("B001"));
        Assert.Equal("Ash of second", (await Shown("B002")).Name);
        Assert.NotEqual("Ash of second", (await Shown("LTlt")).Name);

        async Task<Look> Forest(string name, byte bark)
        {
            var path = Path.Combine(_folder, name + ".w3x");
            await page.Ask("newMap.make", new { width = 32, height = 32, tileset = "L", tile = "Ldrt", cliffLevel = 2, path });
            await page.Ask("map.open", new { path });
            await Import(Bark, [bark]);
            await Import(Game, [bark]);
            await Import("war3mapImported\\Unused.blp", [bark]);
            await Import(Tree + "0.mdx", Encoding.ASCII.GetBytes($"MDLX\0{Bark}\0"));
            await Import(Tree + "1.mdx", Encoding.ASCII.GetBytes($"MDLX\0{Bark}\0"));
            await page.Ask("objects.create", new { kind = "destructable", baseId = "LTlt", id = "B000" });
            await Set("B000", ("bnam", $"Oak of {name}"), ("bfil", $"{Tree}.mdl"), ("bvar", "2"));
            if (bark == 2)
            {
                await Set("LTlt", ("bnam", $"Ash of {name}"));
            }

            await page.Ask("terrain.place", new { kind = "destructable", typeId = "B000", owner = 0, spots = new[] { new { x = 0, y = 0 } } });
            await page.Ask("terrain.place", new { kind = "destructable", typeId = "LTlt", owner = 0, spots = new[] { new { x = 512, y = 0 } } });
            await page.Ask("map.save");
            return await LookAt(page, path);
        }

        async Task Import(string path, byte[] bytes)
        {
            var upload = (await page.Ask("imports.upload", new { bytes = Convert.ToBase64String(bytes) })).GetInt32();
            await page.Ask("imports.add", new { files = new[] { new { path, upload } } });
        }

        Task Set(string id, params (string Field, string Value)[] values) => page.Ask(
            "objects.set", new { kind = "destructable", id, values = values.Select(value => new { field = value.Field, level = 0, value = value.Value }) });

        async Task<(string Model, string Name)> Shown(string id)
        {
            var fields = (await page.Ask("objects.object", new { kind = "destructable", id })).GetProperty("fields").EnumerateArray().ToList();
            string Value(string field) => fields.First(each => each.GetProperty("id").GetString() == field).GetProperty("value").GetString()!;
            return (Value("bfil"), Value("bnam"));
        }
    }

    /// <summary>The game faces these by their types, so a turned map needs others: World Editor has one for each way.</summary>
    [InstallFact]
    public async Task Gates_and_bridges_of_a_turned_map_lie_across_their_openings()
    {
        using var page = await Started();
        var one = await Look(page, InstallMaps.WarChasers);

        var (same, _) = await Join(page, one.Tileset, 0, one.At(0, 0));
        var (turned, _) = await Join(page, one.Tileset, 0, one.At(0, 0) with { Turns = 1 });

        var (before, after) = (Count(same), Count(turned));
        Assert.True(before["LTg1"] > 0 && before["LTg3"] > 0 && before["YT18"] > 0);
        Assert.Equal((before["LTg3"], before["LTg1"]), (after["LTg1"], after["LTg3"]));
        Assert.Equal((before["YT18"], false), (after["YT16"], after.ContainsKey("YT18")));
        Assert.Null(turned.Read("war3map.w3b"));

        // World Editor moves one whose file has another facing than its type.
        Assert.All(Doodads(turned).Where(doodad => doodad.TypeId.ToRawcode() is "LTg3" or "YT16"), doodad => Assert.Equal(0f, doodad.Rotation));

        static Dictionary<string, int> Count(IMapStore map) =>
            Doodads(map).GroupBy(doodad => doodad.TypeId.ToRawcode()).ToDictionary(group => group.Key, group => group.Count());
    }

    /// <summary>There is no other one for the side then, so the map gets the same with another facing.</summary>
    [InstallFact]
    public async Task A_gate_that_its_map_changes_keeps_the_changes_when_the_map_is_turned()
    {
        using var page = await Started();
        var path = Path.Combine(_folder, "gate.w3x");
        await page.Ask("newMap.make", new { width = 32, height = 32, tileset = "L", tile = "Ldrt", cliffLevel = 2, path });
        await page.Ask("map.open", new { path });
        await page.Ask("objects.set", new { kind = "destructable", id = "LTg1", values = new[] { new { field = "bhps", level = 0, value = "900" } } });
        await page.Ask("terrain.place", new { kind = "destructable", typeId = "LTg1", owner = 0, spots = new[] { new { x = 0, y = 0 } } });
        await page.Ask("map.save");
        var gate = await LookAt(page, path);

        var (map, _) = await Join(page, "L", 0, gate.At(0, 0), gate.At(gate.Across, 0) with { Turns = 1 });

        var types = Doodads(map).OrderBy(doodad => doodad.Position.X).Select(doodad => doodad.TypeId.ToRawcode()).ToList();
        Assert.Equal(2, types.Distinct().Count());
        await page.Ask("map.open", new { path = map.Path });
        Assert.Equal([("900", 270f), ("900", 0f)], [await Shown(types[0]), await Shown(types[1])]);

        async Task<(string Life, float Facing)> Shown(string id)
        {
            var fields = (await page.Ask("objects.object", new { kind = "destructable", id })).GetProperty("fields").EnumerateArray().ToList();
            string Value(string field) => fields.First(each => each.GetProperty("id").GetString() == field).GetProperty("value").GetString()!;
            return (Value("bhps"), float.Parse(Value("bfxr"), System.Globalization.CultureInfo.InvariantCulture));
        }
    }

    /// <summary>World Editor and the game still take these for all cliffs of dirt, whatever texture their type names.</summary>
    [InstallFact]
    public async Task The_cliff_textures_that_a_map_has_under_their_old_names_come_along()
    {
        const string Old = "ReplaceableTextures\\Cliff\\Cliff0.blp", Other = "ReplaceableTextures\\Cliff\\Other.blp";
        using var page = await Started();
        var path = Path.Combine(_folder, "cliffs.w3x");
        await page.Ask("newMap.make", new { width = 32, height = 32, tileset = "L", tile = "Ldrt", cliffLevel = 2, path });
        await page.Ask("map.open", new { path });
        foreach (var name in new[] { Old, Other })
        {
            var upload = (await page.Ask("imports.upload", new { bytes = Convert.ToBase64String([1]) })).GetInt32();
            await page.Ask("imports.add", new { files = new[] { new { path = name, upload } } });
        }

        await page.Ask("map.save");
        var cliffs = await LookAt(page, path);

        var (map, _) = await Join(page, "L", 0, cliffs.At(0, 0));

        Assert.Equal([1], map.Read(Old));
        Assert.Null(map.Read(Other));
    }

    [InstallFact]
    public async Task What_no_map_can_be_is_refused_before_anything_is_made()
    {
        using var page = await Started();
        var one = await Look(page, InstallMaps.LostTemple);
        object Args(string tileset, params Piece[] pieces) =>
            new { pieces = pieces.Select(piece => piece.Args).ToList(), tileset, path = Path.Combine(_folder, "none.w3x") };

        Assert.Equal("badSize", await page.Refused("newMap.join", Args("L", one.At(0, 0), one.At(400, 0))));
        Assert.Equal("badSize", await page.Refused("newMap.join", Args("L", one.At(0, 0) with { Right = 999 })));
        Assert.Equal("badSize", await page.Refused("newMap.join", Args("L", one.At(0, 0) with { Right = one.Left + 8 })));
        Assert.Equal("noType", await page.Refused("newMap.join", Args("?", one.At(0, 0))));
        Assert.Equal("badRequest", await page.Refused("newMap.join", Args("L")));
        Assert.Equal("mapFile", await page.Refused("newMap.join", Args("L", one.At(0, 0) with { Path = Path.Combine(_folder, "gone.w3x") })));
        Assert.Equal("mapFile", await page.Refused("newMap.piece", new { path = Path.Combine(_folder, "gone.w3x") }));
        Assert.Equal("noDialogs", await page.Refused("newMap.askPieces", new { }));
        Assert.Empty(Directory.GetFileSystemEntries(_folder));
    }

    private static async Task<Page> Started(IDialogs? dialogs = null)
    {
        var page = new Page(Page.OfInstall with { Dialogs = dialogs });
        await page.Core.Start();
        return page;
    }

    private static Task<Look> Look(Page page, string map) => LookAt(page, InstallMaps.PathOf(map));

    private static async Task<Look> LookAt(Page page, string path)
    {
        var look = await page.Ask("newMap.piece", new { path });
        var playable = look.GetProperty("playable");
        int Side(string name) => playable.GetProperty(name).GetInt32();
        return new Look(path, look.GetProperty("tileset").GetString()!, Side("left"), Side("bottom"), Side("right"), Side("top"), look);
    }

    private Task<(IMapStore Map, IReadOnlyList<string> Notes)> Join(Page page, string tileset, int blend, params Piece[] pieces) =>
        Join(page, tileset, blend, true, pieces);

    private async Task<(IMapStore Map, IReadOnlyList<string> Notes)> Join(Page page, string tileset, int blend, bool doodads, params Piece[] pieces)
    {
        var path = Path.Combine(_folder, Guid.NewGuid().ToString("N") + ".w3x");
        var made = await page.Ask("newMap.join", new { pieces = pieces.Select(piece => piece.Args).ToList(), tileset, doodads, blend, path });
        return (MapStore.Open(made.GetProperty("path").GetString()!), [.. made.GetProperty("notes").EnumerateArray().Select(note => note.GetString()!)]);
    }

    private static MapEnvironment Ground(IMapStore map) => Read(map, MapEnvironment.FileName, reader => reader.ReadMapEnvironment());

    private static MapInfo InfoOf(IMapStore map) => Read(map, MapInfo.FileName, reader => reader.ReadMapInfo());

    private static List<DoodadData> Doodads(IMapStore map) => Read(map, MapDoodads.FileName, reader => reader.ReadMapDoodads()).Doodads;

    private static T Read<T>(IMapStore map, string name, Func<BinaryReader, T> read)
    {
        using var reader = new BinaryReader(new MemoryStream(map.Read(name)!));
        return read(reader);
    }
}

/// <summary>What the page is told of a map, and its playable area.</summary>
internal sealed record Look(string Path, string Tileset, int Left, int Bottom, int Right, int Top, JsonElement Told)
{
    public int Across => Right - Left;

    public int Up => Top - Bottom;

    /// <summary>Its playable area as a piece at a place.</summary>
    public Piece At(int left, int bottom) => new(Path, Left, Bottom, Right, Top, left, bottom);
}

/// <summary>A piece as the page sends it.</summary>
internal sealed record Piece(string Path, int Left, int Bottom, int Right, int Top, int X, int Y)
{
    public int Turns { get; init; }

    public bool Mirrored { get; init; }

    public int Levels { get; init; }

    public object Args => new
    {
        path = Path, part = new { left = Left, bottom = Bottom, right = Right, top = Top }, left = X, bottom = Y, turns = Turns, mirrored = Mirrored, levels = Levels,
    };
}
