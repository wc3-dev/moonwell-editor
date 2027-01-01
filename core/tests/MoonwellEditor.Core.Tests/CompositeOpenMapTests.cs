using System.Text;
using System.Text.Json;
using MoonwellEditor.Files;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;
using War3Net.IO.Mpq;
using static MoonwellEditor.Core.Tests.CompositeMapTests;

namespace MoonwellEditor.Core.Tests;

/// <summary>The open map made a composite map with the terrain of others, as the page asks for it.</summary>
public sealed class CompositeOpenMapTests : IDisposable
{
    private const string Tree = "war3mapImported\\Tree", Bark = "war3mapImported\\Bark.blp";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "MoonwellEditor.Tests", "maps", Guid.NewGuid().ToString("N"));

    public CompositeOpenMapTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, true);

    [InstallFact]
    public async Task What_is_on_the_open_map_stays_and_the_other_lies_beside_it()
    {
        const int Blend = 4;
        using var page = await Started();
        var open = await Open(page, InstallMaps.LostTemple);
        var other = await LookAt(page, InstallMaps.PathOf(InstallMaps.WarChasers));
        var (before, units) = (Ground(MapStore.Open(open.Path)), UnitsOf(MapStore.Open(open.Path)));
        var trees = Doodads(MapStore.Open(open.Path));

        await Composite(page, open, Blend, other.At(open.Across, 0));
        await page.Ask("map.save");

        var map = MapStore.Open(open.Path);
        var (ground, margins) = (Ground(map), InfoOf(map).CameraBoundsComplements!);
        Assert.Equal((open.Across + other.Across, Math.Max(open.Up, other.Up)), Playable(ground, margins));
        Assert.Equal((int)ground.Width - margins.Left - margins.Right, InfoOf(map).PlayableMapAreaWidth);

        // All of its ground, also what lies around its playable area, but for where the other lies and meets it.
        var (left, bottom) = ((int)((before.Left - ground.Left) / 128f), (int)((before.Bottom - ground.Bottom) / 128f));
        for (var row = 0; row <= before.Height; row++)
        {
            for (var column = 0; column <= before.Width; column++)
            {
                if (column >= open.Right - Blend - 1 && row >= open.Bottom - Blend - 1 && row <= open.Bottom + other.Up + Blend + 1)
                {
                    continue;
                }

                var was = before.TerrainTiles[(row * ((int)before.Width + 1)) + column];
                var now = ground.TerrainTiles[((row + bottom) * ((int)ground.Width + 1)) + column + left];
                Assert.Equal(
                    (before.TerrainTypes[was.Texture], was.Height, was.CliffLevel, was.IsWater, was.Variation),
                    (ground.TerrainTypes[now.Texture], now.Height, now.CliffLevel, now.IsWater, now.Variation));
            }
        }

        // Nothing of it goes to another place, and no unit goes.
        Assert.Equal(units.Select(PlaceOf), UnitsOf(map).Select(PlaceOf));
        Assert.Equal(MapStore.Open(InstallMaps.PathOf(InstallMaps.LostTemple)).Read("war3map.w3r"), map.Read("war3map.w3r"));
        var (covers, now2) = (before.Left + (open.Right * 128f), Doodads(map).Select(PlaceOf).ToHashSet());
        Assert.All(trees.Where(tree => tree.Position.X < covers - 256f), tree => Assert.Contains(PlaceOf(tree), now2));
        Assert.Contains(Doodads(map), doodad => doodad.Position.X > covers + 1280f);

        static (int TypeId, int X, int Y) PlaceOf(WidgetData thing) => (thing.TypeId, (int)MathF.Round(thing.Position.X), (int)MathF.Round(thing.Position.Y));
    }

    [InstallFact]
    public async Task It_is_one_edit_and_one_that_is_refused_changes_nothing()
    {
        using var page = await Started();
        var open = await Open(page, InstallMaps.LostTemple);
        var other = await Forest(page, "forest", bark: 1);
        await page.Ask("map.open", new { path = open.Path });
        var before = await State(page);
        Assert.False(before.GetProperty("canUndo").GetBoolean());

        Assert.Equal("badSize", await page.Refused("terrain.composite", Args(open, 4, other.At(900, 0))));
        Assert.Equal("badRequest", await page.Refused("terrain.composite", Args(open, 4)));
        Assert.False((await State(page)).GetProperty("canUndo").GetBoolean());

        await Composite(page, open, 4, other.At(open.Across, 0));
        Assert.NotNull(await Model(page, "B000"));
        await page.Ask("map.undo");

        var after = await State(page);
        Assert.Equal((false, false), (after.GetProperty("canUndo").GetBoolean(), after.GetProperty("dirty").GetBoolean()));
        Assert.Empty((await page.Ask("map.save")).GetProperty("written").EnumerateArray());

        await page.Ask("map.redo");
        await page.Ask("map.save");
        var map = MapStore.Open(open.Path);
        Assert.Equal([1], map.Read(Bark));
        Assert.Equal(1, Doodads(map).Count(doodad => doodad.TypeId.ToRawcode() == "B000"));
        Assert.Equal(open.Across + other.Across, InfoOf(map).PlayableMapAreaWidth);
    }

    [InstallFact]
    public async Task A_map_laid_over_the_open_one_takes_its_doodads_but_not_its_units()
    {
        using var page = await Started();
        var other = await Forest(page, "other", bark: 1);
        var open = await Forest(page, "open", bark: 1, baseLevel: 3);
        await page.Ask("terrain.place", new { kind = "unit", typeId = "hfoo", owner = 0, spots = new[] { new { x = -256, y = -256 } } });

        await Composite(page, open, 0, other.At(0, 0));
        await page.Ask("map.save");

        var map = MapStore.Open(open.Path);
        Assert.Equal((32u, 32u), (Ground(map).Width, Ground(map).Height));
        Assert.Equal(2, Ground(map).TerrainTiles[16 * 34].CliffLevel);

        // One of each, the other's: its own type is the same as the open map's.
        Assert.Equal(["B000", "LTlt"], Doodads(map).Select(doodad => doodad.TypeId.ToRawcode()).Order());
        var footman = Assert.Single(UnitsOf(map), unit => unit.TypeId.ToRawcode() == "hfoo");
        Assert.Equal((-256f, -256f, 0f), (footman.Position.X, footman.Position.Y, footman.Position.Z));
    }

    [InstallFact]
    public async Task What_the_open_map_has_by_an_id_stays_as_it_is()
    {
        using var page = await Started();
        var other = await Forest(page, "other", bark: 2);
        var open = await Forest(page, "open", bark: 1);
        await Set(page, "LTlt", ("bnam", "Ash"));

        await Composite(page, open, 0, other.At(open.Across, 0));

        Assert.Equal((Tree + ".mdl", "Oak"), (await Model(page, "B000"), await Shown(page, "B000", "bnam")));
        Assert.Equal("Ash", await Shown(page, "LTlt", "bnam"));
        await page.Ask("map.save");
        var types = Doodads(MapStore.Open(open.Path)).Select(doodad => doodad.TypeId.ToRawcode()).Order().ToList();
        Assert.Equal(["B000", "B001", "B002", "LTlt"], types);
        var (oak, plain) = await Shown(page, "B001", "bnam") == "Oak" ? ("B001", "B002") : ("B002", "B001");
        Assert.Equal(Tree.Replace("Tree", "0ree") + ".mdl", await Model(page, oak));
        Assert.NotEqual("Ash", await Shown(page, plain, "bnam"));
    }

    [InstallFact]
    public async Task Imported_files_come_along_only_when_they_are_to()
    {
        using var page = await Started();
        var (other, open) = (await Forest(page, "other", bark: 1), await LookAt(page, await Blank(page, "open")));
        Assert.Equal(0, open.Told.GetProperty("imports").GetInt32());

        // Two models and the picture on both, but not what nothing of it needs.
        Assert.Equal(3, other.Told.GetProperty("imports").GetInt32());
        Assert.InRange(other.Told.GetProperty("importsSize").GetInt64(), 50, 200);
        await page.Ask("map.open", new { path = open.Path });

        var note = Assert.Single(await Composite(page, open, 0, other.At(open.Across, 0) with { Imports = false }));
        Assert.Contains("other.w3x", note);
        await page.Ask("map.save");
        var map = MapStore.Open(open.Path);
        Assert.Equal(["LTlt"], Doodads(map).Select(doodad => doodad.TypeId.ToRawcode()));
        Assert.Null(map.Read(Bark));

        // A map that has the files already needs none.
        var same = await Forest(page, "same", bark: 1);
        Assert.Empty(await Composite(page, same, 0, other.At(same.Across, 0) with { Imports = false }));
        await page.Ask("map.save");
        Assert.Equal(["B000", "B000", "LTlt", "LTlt"], Doodads(MapStore.Open(same.Path)).Select(doodad => doodad.TypeId.ToRawcode()).Order());

        // And so in a new one.
        var path = Path.Combine(_folder, "new.w3x");
        var made = await page.Ask("newMap.composite", new { pieces = new[] { (other.At(0, 0) with { Imports = false }).Args }, tileset = "L", path });
        Assert.Contains("other.w3x", Assert.Single(made.GetProperty("notes").EnumerateArray()).GetString());
        Assert.Equal(["LTlt"], Doodads(MapStore.Open(path)).Select(doodad => doodad.TypeId.ToRawcode()));
    }

    /// <summary>Many maps are made so that nobody opens them. The game finds their files all the same, by what the data name.</summary>
    [InstallFact]
    public async Task Files_that_a_map_does_not_say_the_names_of_come_along_too()
    {
        using var page = await Started();
        var named = await Forest(page, "named", bark: 2);
        var path = Path.Combine(_folder, "nameless.w3x");
        var store = MapStore.Open(named.Path);
        using (var archive = new MemoryStream())
        {
            var files = store.Sizes().Keys.Where(name => name is not ("war3map.imp" or "(listfile)" or "(attributes)")).Select(name => MpqFile.New(new MemoryStream(store.Read(name)!), name));
            var options = new MpqArchiveCreateOptions { ListFileCreateMode = MpqFileCreateMode.None, AttributesCreateMode = MpqFileCreateMode.None };
            MpqArchive.Create(archive, files, options, leaveOpen: true).Dispose();
            File.WriteAllBytes(path, archive.ToArray());
        }

        Assert.DoesNotContain(MapStore.Open(path).Sizes().Keys, name => name.Contains("Tree") || name.Contains("Bark"));
        var open = await Forest(page, "open", bark: 1);
        var other = await LookAt(page, path);
        Assert.Equal(3, other.Told.GetProperty("imports").GetInt32());

        Assert.Empty(await Composite(page, open, 0, other.At(open.Across, 0)));
        await page.Ask("map.save");

        var map = MapStore.Open(open.Path);
        Assert.Equal([1], map.Read(Bark));
        Assert.Equal([2], map.Read(Bark.Replace("Bark", "0ark")));
        Assert.Equal(Tree.Replace("Tree", "0ree") + ".mdl", await Model(page, "B001"));
    }

    [InstallFact]
    public async Task The_page_is_told_how_the_open_map_is_now()
    {
        using var page = await Started();
        var open = await Forest(page, "open", bark: 1);
        await page.Ask("terrain.setBounds", new { addLeft = 32, addBottom = 0, addRight = 0, addTop = 0, left = 10, bottom = 4, right = 6, top = 8 });

        var told = await page.Ask("terrain.piece");

        Assert.Equal((open.Path, 64, 32), (told.GetProperty("path").GetString(), told.GetProperty("width").GetInt32(), told.GetProperty("height").GetInt32()));
        Assert.Equal(10, told.GetProperty("playable").GetProperty("left").GetInt32());
    }

    private static object Args(Look open, int blend, params Piece[] pieces) =>
        new { pieces = pieces.Select(piece => piece.Args).ToList(), left = 0, bottom = 0, blend };

    private static async Task<IReadOnlyList<string>> Composite(Page page, Look open, int blend, params Piece[] pieces) =>
        [.. (await page.Ask("terrain.composite", Args(open, blend, pieces))).EnumerateArray().Select(note => note.GetString()!)];

    private static async Task<JsonElement> State(Page page) => (await page.Ask("map.current")).GetProperty("state");

    private static (int Across, int Up) Playable(MapEnvironment ground, RectangleMargins margins) =>
        ((int)ground.Width - margins.Left - margins.Right, (int)ground.Height - margins.Bottom - margins.Top);

    private static List<UnitData> UnitsOf(IMapStore map) => Read(map, MapUnits.FileName, reader => reader.ReadMapUnits()).Units;

    private async Task<Look> Open(Page page, string name)
    {
        var path = Path.Combine(_folder, Path.GetFileName(name));
        File.Copy(InstallMaps.PathOf(name), path);
        File.SetAttributes(path, FileAttributes.Normal);
        await page.Ask("map.open", new { path });
        return await LookAt(page, path);
    }

    private async Task<string> Blank(Page page, string name, int cliffLevel = 2)
    {
        var path = Path.Combine(_folder, name + ".w3x");
        await page.Ask("newMap.make", new { width = 32, height = 32, tileset = "L", tile = "Ldrt", cliffLevel, path });
        await page.Ask("map.open", new { path });
        return path;
    }

    // A saved map, which stays open, with a tree of its own and one of the game's.
    private async Task<Look> Forest(Page page, string name, byte bark, int baseLevel = 2)
    {
        var path = await Blank(page, name, baseLevel);
        await Import(Bark, [bark]);
        await Import("war3mapImported\\Unused.blp", [bark]);
        await Import(Tree + "0.mdx", Encoding.ASCII.GetBytes($"MDLX\0{Bark}\0"));
        await Import(Tree + "1.mdx", Encoding.ASCII.GetBytes($"MDLX\0{Bark}\0"));
        await page.Ask("objects.create", new { kind = "destructable", baseId = "LTlt", id = "B000" });
        await Set(page, "B000", ("bnam", "Oak"), ("bfil", $"{Tree}.mdl"), ("bvar", "2"));
        await page.Ask("terrain.place", new { kind = "destructable", typeId = "B000", owner = 0, spots = new[] { new { x = 0, y = 0 } } });
        await page.Ask("terrain.place", new { kind = "destructable", typeId = "LTlt", owner = 0, spots = new[] { new { x = 512, y = 0 } } });
        await page.Ask("map.save");
        return await LookAt(page, path);

        async Task Import(string file, byte[] bytes)
        {
            var upload = (await page.Ask("imports.upload", new { bytes = Convert.ToBase64String(bytes) })).GetInt32();
            await page.Ask("imports.add", new { files = new[] { new { path = file, upload } } });
        }
    }

    private static Task Set(Page page, string id, params (string Field, string Value)[] values) => page.Ask(
        "objects.set", new { kind = "destructable", id, values = values.Select(value => new { field = value.Field, level = 0, value = value.Value }) });

    private static Task<string> Model(Page page, string id) => Shown(page, id, "bfil");

    private static async Task<string> Shown(Page page, string id, string field) =>
        (await page.Ask("objects.object", new { kind = "destructable", id })).GetProperty("fields").EnumerateArray()
            .First(each => each.GetProperty("id").GetString() == field).GetProperty("value").GetString()!;
}
