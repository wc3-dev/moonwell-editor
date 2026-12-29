using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Build.Widget;

namespace MoonwellEditor.Core.Tests;

/// <summary>New maps, made as the page asks for them.</summary>
public sealed class NewMapTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "MoonwellEditor.Tests", "maps", Guid.NewGuid().ToString("N"));

    public NewMapTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, true);

    /// <summary>
    /// Every file is World Editor's, byte for byte, but for what it leaves to chance (the ground's variations, where the start
    /// location stands, two fields of the player), the name of the tree's top, and the minimap, whose picture is drawn another
    /// way.
    /// </summary>
    [InstallTheory]
    [InlineData("north", 96, 64, "N", "Ndrt", 3, "shallow")]
    [InlineData("sunken", 32, 128, "Z", "Zdrt", 2, "deep")]
    public async Task A_new_map_is_as_World_Editor_makes_it(
        string name, int width, int height, string tileset, string tile, int cliffLevel, string water)
    {
        var theirs = MapStore.Open(Fixtures.PathOf($"we-new-maps/{name}.w3m"));
        using var page = await Started();

        var ours = await Make(page, new { width, height, tileset, tile, cliffLevel, water, path = At(name) });

        foreach (var file in new[]
        {
            "war3map.wpm", "war3map.shd", "war3map.doo", "war3map.w3r", "war3map.w3c", "war3map.w3grp", "war3map.w3l", "war3map.wts",
            "war3map.wct", "conversation.json",
        })
        {
            Assert.True(theirs.Read(file).AsSpan().SequenceEqual(ours.Read(file)), file);
        }

        Assert.Equal(Without(Ground(theirs)), Without(Ground(ours)));
        Assert.Equal(Start(theirs) with { X = 0, Y = 0 }, Start(ours) with { X = 0, Y = 0 });
        Assert.Equal(Info(theirs, 0, 0), Info(ours, 0, 0));
        Assert.Equal(Script(theirs), Script(ours));
        Assert.Equal(Triggers(theirs, @"Untitled \d+"), Triggers(ours, Regex.Escape(name + ".w3x")));

        // Only the place of the start location's mark differs, which is the third and the fourth number.
        var (marks, ourMarks) = (theirs.Read("war3map.mmp")!, ours.Read("war3map.mmp")!);
        Assert.Equal([.. marks[..12], .. marks[20..]], (byte[])[.. ourMarks[..12], .. ourMarks[20..]]);

        static byte[] Without(MapEnvironment terrain)
        {
            foreach (var corner in terrain.TerrainTiles)
            {
                (corner.Variation, corner.CliffVariation) = (0, 0);
            }

            return Bytes(writer => writer.Write(terrain));
        }

        static byte[] Info(IMapStore map, float x, float y)
        {
            var info = InfoOf(map);
            info.Players[0].StartPosition = new(x, y);

            // World Editor writes what its memory held into these.
            (info.Players[0].RaceHud, info.Players[0].Flags) = (default, default);
            return Bytes(writer => writer.Write(info));
        }

        static string Script(IMapStore map) =>
            Regex.Replace(Encoding.UTF8.GetString(map.Read("war3map.j")!), @"(DefineStartLocation\( 0), .+ \)", "$1 )");

        // The top of the tree has the map's name, which World Editor's have only once they are saved again.
        static string Triggers(IMapStore map, string top) =>
            Regex.Replace(Encoding.Latin1.GetString(map.Read("war3map.wtg")!), top, "The top");
    }

    [InstallFact]
    public async Task A_tileset_that_Classic_has_no_textures_of_says_so_and_shows_another_modes()
    {
        using var page = await Started();
        var tilesets = (await page.Ask("newMap.tilesets", new { mode = "sd" })).EnumerateArray().ToList();

        var without = tilesets.Where(tileset => tileset.GetProperty("modes").GetArrayLength() < 3).ToList();

        Assert.Equal(["P", "e", "R", "u"], without.Select(tileset => tileset.GetProperty("letter").GetString()));
        Assert.All(without, tileset =>
            Assert.Equal(["hd", "de"], tileset.GetProperty("modes").EnumerateArray().Select(each => each.GetString())));
        foreach (var tile in tilesets.Select(tileset => tileset.GetProperty("tiles")[0]))
        {
            var texture = tile.GetProperty("texture").GetString()!;
            Assert.True(await page.Core.File("/assets/icon", $"?path={Uri.EscapeDataString(texture)}&mode=sd") != null, texture);
        }

        // The minimap's picture has the ground's colour, not black.
        var map = await Make(page, new { width = 32, height = 32, tileset = "u", tile = "uCc1", cliffLevel = 2, path = At("under") });
        var picture = Textures.Decode(map.Read("war3mapMap.blp")!)!;
        Assert.All(picture.Pixels[..3], part => Assert.InRange(part, 20, 100));
    }

    [InstallFact]
    public async Task World_Editors_dry_map_is_a_melee_map_with_the_start_location_in_its_middle()
    {
        using var page = await Started();

        var map = await Make(page, new { width = 64, height = 64, tileset = "L", tile = "Lgrs", cliffLevel = 2, path = At("dry") });

        Assert.True(InfoOf(map).MapFlags.HasFlag(MapFlags.MeleeMap));
        Assert.Equal((0f, -256f, 0f), (Start(map).X, Start(map).Y, Start(map).Z));
        Assert.Equal(new(0, -256), InfoOf(map).Players[0].StartPosition);
        var ground = Ground(map);
        Assert.All(ground.TerrainTiles, corner => Assert.Equal((4, 0f, 2), (corner.Texture, corner.Height, corner.CliffLevel)));
        Assert.Contains("DefineStartLocation( 0, 0.0, -256.0 )", Encoding.UTF8.GetString(map.Read("war3map.j")!));

        // Rock is no ground to build a town on.
        var rock = await Make(page, new { width = 64, height = 64, tileset = "L", tile = "Lrok", cliffLevel = 2, path = At("rock") });
        Assert.False(InfoOf(rock).MapFlags.HasFlag(MapFlags.MeleeMap));
    }

    [InstallFact]
    public async Task Every_tileset_that_World_Editor_offers_makes_a_map_that_opens_with_nothing_to_save()
    {
        using var page = await Started();
        var tilesets = (await page.Ask("newMap.tilesets", new { mode = "sd" })).EnumerateArray().ToList();
        Assert.Equal(22, tilesets.Count);
        foreach (var tileset in tilesets)
        {
            var letter = tileset.GetProperty("letter").GetString()!;
            var tile = tileset.GetProperty("tiles").EnumerateArray().Last().GetProperty("id").GetString();

            var map = await Make(page, new { width = 32, height = 32, tileset = letter, tile, cliffLevel = 0, lua = true, path = At(letter + "-map") });

            Assert.False(Ground(map).IsCustomTileset, letter);
            Assert.Equal((char)Ground(map).Tileset, (char)InfoOf(map).Tileset);
            await page.Ask("map.open", new { path = map.Path });
            var scene = await page.Ask("terrain.scene", new { mode = "sd" });
            Assert.Empty(scene.GetProperty("problems").EnumerateArray());
            Assert.False((await page.Ask("map.current")).GetProperty("state").GetProperty("dirty").GetBoolean());
            Assert.Empty((await page.Ask("map.save")).GetProperty("written").EnumerateArray());
        }
    }

    [InstallFact]
    public async Task A_map_in_Lua_goes_on_being_saved_with_its_script()
    {
        using var page = await Started();
        var map = await Make(page, new { width = 160, height = 96, tileset = "Z", tile = "Zgrs", cliffLevel = 2, lua = true, path = At("lua") });
        Assert.Null(map.Read("war3map.j"));
        Assert.Contains("SetAmbientDaySound(\"SunkenRuinsDay\")", Encoding.UTF8.GetString(map.Read("war3map.lua")!));
        await page.Ask("map.open", new { path = map.Path });

        await page.Ask("terrain.place", new { kind = "unit", typeId = "hfoo", owner = 0, spots = new[] { new { x = 512, y = 512 } } });
        var report = await page.Ask("map.save");

        Assert.Equal("The map is no longer a melee map. It has units of players.", report.GetProperty("note").GetString());
        Assert.Contains("BlzCreateUnitWithSkin(p, FourCC(\"hfoo\")", Encoding.UTF8.GetString(map.Read("war3map.lua")!));
        var tree = await page.Ask("triggers.tree");
        Assert.Equal(JsonValueKind.Null, tree.GetProperty("problem").ValueKind);
        Assert.Contains(tree.GetProperty("items").EnumerateArray(), item => item.GetProperty("name").GetString() == "Melee Initialization");
    }

    [InstallFact]
    public async Task Random_heights_make_the_ground_as_uneven_as_World_Editor_does()
    {
        using var page = await Started();

        var map = await Make(page, new
        {
            width = 64, height = 64, tileset = "L", tile = "Ldrt", cliffLevel = 2, randomHeights = true, path = At("uneven"),
        });

        var heights = Ground(map).TerrainTiles.Select(corner => corner.Height * 128f).ToList();
        Assert.InRange(heights.Average(), -3, 3);
        Assert.InRange(Math.Sqrt(heights.Average(height => height * height)), 14, 22);
        Assert.InRange(heights.Max(MathF.Abs), 35, 64);
    }

    [InstallFact]
    public async Task A_map_goes_where_the_dialog_says_also_as_a_folder()
    {
        var args = new { width = 32, height = 32, tileset = "L", tile = "Ldrt", cliffLevel = 2 };
        var place = Path.Combine(_folder, "Folder.w3x");
        using (var page = await Started(new Answers(null, new MapPlace(place, Folder: true))))
        {
            Assert.Equal(place, (await page.Ask("newMap.make", args)).GetString());
            Assert.True((await page.Ask("map.open", new { path = place })).GetProperty("archive").ValueKind == JsonValueKind.False);
            Assert.Equal(17, Directory.GetFiles(place).Length);
            Assert.Equal([place], Directory.GetFileSystemEntries(_folder));

            // A folder with a map in it is no place for another one.
            Assert.Equal("notWritten", await page.Refused("newMap.make", args));
            Assert.Equal(17, Directory.GetFiles(place).Length);
        }

        // Windows has asked whether to replace an archive.
        var file = At("Taken");
        await File.WriteAllTextAsync(file, "another map");
        using (var page = await Started(new Answers(null, new MapPlace(file, Folder: false))))
        {
            Assert.Equal(file, (await page.Ask("newMap.make", args)).GetString());
            Assert.Equal(32u, Ground(MapStore.Open(file)).Width);
        }

        using (var page = await Started(new Answers(null)))
        {
            Assert.Equal(JsonValueKind.Null, (await page.Ask("newMap.make", args)).ValueKind);
        }
    }

    [InstallFact]
    public async Task What_cannot_be_made_is_refused_and_leaves_nothing_behind()
    {
        using var page = await Started();
        object With(int width = 64, int height = 64, string tileset = "L", string tile = "Ldrt", int cliffLevel = 2, string? path = null) =>
            new { width, height, tileset, tile, cliffLevel, path = path ?? At("none") };

        Assert.Equal("badSize", await page.Refused("newMap.make", With(width: 70)));
        Assert.Equal("badSize", await page.Refused("newMap.make", With(height: 512)));
        Assert.Equal("badSize", await page.Refused("newMap.make", With(cliffLevel: 15)));
        Assert.Equal("noType", await page.Refused("newMap.make", With(tile: "Zgrs")));
        Assert.Equal("noType", await page.Refused("newMap.make", With(tileset: "?")));
        Assert.Equal("notWritten", await page.Refused("newMap.make", With(path: Path.Combine(_folder, "no", "folder.w3x"))));
        Assert.Equal("noDialogs", await page.Refused("newMap.make", new { width = 64, height = 64, tileset = "L", tile = "Ldrt", cliffLevel = 2 }));
        Assert.Empty(Directory.GetFileSystemEntries(_folder));

        // A path without its extension gets it, and one that is taken is left alone.
        await Make(page, With(path: Path.Combine(_folder, "Arena")));
        Assert.Equal("mapExists", await page.Refused("newMap.make", With(path: At("Arena"))));
        Assert.Equal([At("Arena")], Directory.GetFileSystemEntries(_folder));
    }

    [InstallFact]
    public async Task A_new_map_is_called_a_map_whatever_the_user_typed()
    {
        using var page = await Started(new Answers(null, new MapPlace(Path.Combine(_folder, "Arena.txt"), Folder: false)));

        var made = (await page.Ask("newMap.make", new { width = 32, height = 32, tileset = "L", tile = "Ldrt", cliffLevel = 2 })).GetString();

        Assert.Equal(Path.Combine(_folder, "Arena.txt.w3x"), made);
    }

    private static async Task<Page> Started(IDialogs? dialogs = null)
    {
        var page = new Page(Page.OfInstall with { Dialogs = dialogs });
        await page.Core.Start();
        return page;
    }

    private static async Task<IMapStore> Make(Page page, object args) => MapStore.Open((await page.Ask("newMap.make", args)).GetString()!);

    private static MapEnvironment Ground(IMapStore map) => Read(map, MapEnvironment.FileName, reader => reader.ReadMapEnvironment());

    private static MapInfo InfoOf(IMapStore map) => Read(map, MapInfo.FileName, reader => reader.ReadMapInfo());

    private static (float X, float Y, float Z, int Owner, int Number) Start(IMapStore map)
    {
        var unit = Assert.Single(Read(map, MapUnits.FileName, reader => reader.ReadMapUnits()).Units);
        return (unit.Position.X, unit.Position.Y, unit.Position.Z, unit.OwnerId, unit.CreationNumber);
    }

    private static T Read<T>(IMapStore map, string name, Func<BinaryReader, T> read)
    {
        using var reader = new BinaryReader(new MemoryStream(map.Read(name)!));
        return read(reader);
    }

    private static byte[] Bytes(Action<BinaryWriter> write)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
        {
            write(writer);
        }

        return stream.ToArray();
    }

    private string At(string name) => Path.Combine(_folder, name + ".w3x");
}
