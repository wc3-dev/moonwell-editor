using System.Text;
using MoonwellEditor.Files;
using War3Net.Build.Extensions;
using War3Net.Build.Script;

namespace MoonwellEditor.Core.Tests;

/// <summary>Maps with a file that cannot be read: all else in them is shown, edited and saved.</summary>
public sealed class DamagedMapsTests : IDisposable
{
    private const string Import = @"war3mapImported\BTNSword.blp";

    private readonly TempMap _files = TempMap.OfArchive("we-heavy-archive/ObjectEditorTest.w3x");
    private readonly Page _page = new();

    public void Dispose()
    {
        _page.Dispose();
        _files.Dispose();
    }

    [Theory]
    [InlineData("war3map.wtg")]
    [InlineData("war3map.wct")]
    [InlineData("war3map.w3l")]
    [InlineData("war3map.w3s")]
    [InlineData("war3map.w3r")]
    [InlineData("war3map.w3c")]
    [InlineData("war3map.w3e")]
    [InlineData("war3map.doo")]
    [InlineData("war3mapUnits.doo")]
    [InlineData("war3map.triggerlayout.json")]
    [InlineData("war3map.w3u")]
    [InlineData("war3mapSkin.w3u")]
    [InlineData("war3map.wts")]
    [InlineData("war3map.w3i")]
    [InlineData("war3map.lua")]
    [InlineData("war3mapMisc.txt")]
    public async Task A_damaged_file_keeps_nothing_else_from_being_saved(string name)
    {
        var stored = Damage(name);
        var script = name == "war3map.lua" ? null : OnDisk.Read("war3map.lua");
        await Open();

        await AddImport();
        await Save();
        await _page.Ask("objects.set", new { kind = "item", id = "ratf", values = new[] { new { field = "igol", level = 0, value = "77" } } });
        await Save();

        Assert.Equal([1, 2, 3], OnDisk.Read(Import));
        Assert.NotNull(OnDisk.Read("war3map.w3t"));
        Assert.True(Assert.Throws<MapArchiveException>(() => OnDisk.Read(name)).OfFile);
        Assert.Equal(stored, Stored(name));
        if (script != null)
        {
            Assert.Equal(script, OnDisk.Read("war3map.lua"));
        }

        // Another map of it, and the copy that is played.
        var other = Path.Combine(_files.Folder, "Other.w3x");
        await _page.Ask("map.saveAs", new { path = other });
        Assert.Equal([1, 2, 3], MapStore.Open(other).Read(Import));
    }

    [Theory]
    [InlineData("war3map.w3u", "unit")]
    [InlineData("war3mapSkin.w3u", "unit")]
    public async Task Objects_whose_file_is_damaged_are_read_only(string name, string kind)
    {
        Damage(name);
        var map = await Open();

        Assert.Contains(
            $"{name} is damaged in the map archive and cannot be read. A save leaves it as it is.",
            map.GetProperty("problems").EnumerateArray().Select(problem => problem.GetString()));
        Assert.Equal("readOnly", await _page.Refused(
            "objects.set", new { kind, id = "hfoo", values = new[] { new { field = "uhpm", level = 0, value = "77" } } }));
    }

    [Fact]
    public async Task Texts_whose_file_is_damaged_stay_as_the_map_has_them()
    {
        Damage("war3map.wts");
        var map = await Open();

        Assert.StartsWith("TRIGSTR_", (await _page.Ask("map.current")).GetProperty("state").GetProperty("title").GetString());
        Assert.Contains(map.GetProperty("problems").EnumerateArray(), problem => problem.GetString()!.StartsWith("war3map.wts is damaged", StringComparison.Ordinal));
    }

    // It has only the places of the cards, and what the script keeps.
    [InstallFact]
    public async Task Triggers_are_shown_and_edited_without_the_file_of_the_cards_places()
    {
        const string Layout = "war3map.triggerlayout.json";
        var stored = Damage(Layout);
        using var page = new Page(Page.OfInstall);
        await page.Core.Start();
        await page.Ask("map.open", new { path = _files.Map });

        var tree = await page.Ask("triggers.tree");
        Assert.Equal(System.Text.Json.JsonValueKind.Null, tree.GetProperty("problem").ValueKind);
        await page.Ask("triggers.add", new { kind = "trigger", parent = tree.GetProperty("items")[0].GetProperty("id").GetInt32() });
        Assert.Equal("", (await page.Ask("map.save")).GetProperty("note").GetString());

        Assert.Equal(stored, Stored(Layout));
    }

    // Deeper ones, and own script, would end the program.
    [InstallTheory]
    [InlineData(400, false)]
    [InlineData(1200, true)]
    public async Task Triggers_with_too_much_inside_each_other_say_so_and_the_rest_is_saved(int depth, bool indexes)
    {
        using var page = new Page(Page.OfInstall);
        await page.Core.Start();
        await page.Ask("map.open", new { path = _files.Map });
        var trigger = (await page.Ask("triggers.add", new { kind = "trigger", parent = 0 })).GetInt32();
        await page.Ask("triggers.addFunction", new { trigger, place = new { }, kind = "action", name = "DoNothing" });
        await page.Ask("map.save");
        using var reader = new BinaryReader(new MemoryStream(OnDisk.Read(MapTriggers.FileName)!));
        var triggers = reader.ReadMapTriggers(TriggerData.Default);
        triggers.TriggerItems.OfType<TriggerDefinition>().Last().Functions.Add(indexes ? Indexes() : Blocks());
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(triggers);
        OnDisk.Write([(MapTriggers.FileName, stream.ToArray())]);
        var script = Script;

        await page.Ask("map.open", new { path = _files.Map, discard = true });
        var problem = (await page.Ask("triggers.tree")).GetProperty("problem").GetString();
        await page.Ask("terrain.place", new { kind = "unit", typeId = "hfoo", owner = 0, spots = new[] { new { x = 512, y = 512 } } });
        await page.Ask("map.save");

        Assert.EndsWith(" has more than 240 functions or array indexes inside each other.", problem);
        Assert.Equal(stream.ToArray(), OnDisk.Read(MapTriggers.FileName));
        Assert.NotEqual(script, Script);
        Assert.Contains("hfoo", Script);

        TriggerFunction Indexes()
        {
            var index = new TriggerFunctionParameter { Type = TriggerFunctionParameterType.String, Value = "1" };
            for (var at = 0; at < depth; at++)
            {
                index = new TriggerFunctionParameter { Type = TriggerFunctionParameterType.Variable, Value = "Count", ArrayIndexer = index };
            }

            return new TriggerFunction
            {
                Type = TriggerFunctionType.Action, Name = "SetVariable", IsEnabled = true,
                Parameters = { index, new TriggerFunctionParameter { Type = TriggerFunctionParameterType.String, Value = "1" } },
            };
        }

        TriggerFunction Blocks()
        {
            var block = new TriggerFunction { Type = TriggerFunctionType.Action, Name = "DoNothing", IsEnabled = true };
            for (var at = 0; at < depth; at++)
            {
                block.Branch = 1;
                block = new TriggerFunction { Type = TriggerFunctionType.Action, Name = "IfThenElseMultiple", IsEnabled = true, ChildFunctions = { block } };
            }

            return block;
        }
    }

    // What of the script is made from a damaged file cannot be made again. The rest is.
    [Fact]
    public async Task The_script_keeps_what_a_damaged_file_has_and_the_save_says_so()
    {
        await Open();
        await _page.Ask("terrain.setRegion", new { left = 0, bottom = 0, right = 128, top = 128, name = "Camp" });
        await Save();
        Damage("war3map.w3r");
        await Open();

        await _page.Ask("terrain.place", new { kind = "unit", typeId = "hfoo", owner = 0, spots = new[] { new { x = 512, y = 512 } } });
        var note = await Save();

        Assert.Contains("could not be written for the placed units and items: The file war3map.w3r in the map archive", note);
        Assert.Contains("CreateRegions()", Script);
        Assert.DoesNotContain("hfoo", Script);
    }

    [Theory]
    [InlineData("war3map.w3l")]
    [InlineData("war3map.w3s")]
    [InlineData("war3map.lua")]
    [InlineData("war3map.wtg")]
    public async Task Imported_files_can_be_moved_beside_a_damaged_file(string name)
    {
        await Open();
        await AddImport();
        await Save();
        Damage(name);
        await Open();

        Assert.Equal(1, (await _page.Ask("imports.uses", new { paths = new[] { Import } })).GetArrayLength());
        await _page.Ask("imports.move", new { files = new[] { new { path = Import, name = @"Icons\BTNSword.blp" } } });
        await Save();

        Assert.Equal([1, 2, 3], OnDisk.Read(@"Icons\BTNSword.blp"));
        Assert.Null(OnDisk.Read(Import));
    }

    // War3Net makes room for as many bytes as the file says.
    [Fact]
    public async Task A_damaged_length_in_the_scripts_file_keeps_nothing_else_from_being_saved()
    {
        var bytes = OnDisk.Read("war3map.wct")!;
        var text = Array.IndexOf(bytes, (byte)0, 8) + 1;
        BitConverter.GetBytes(0x7FFFFFF0).CopyTo(bytes, text);
        OnDisk.Write([("war3map.wct", bytes)]);
        await Open();

        await _page.Ask("terrain.place", new { kind = "unit", typeId = "hfoo", owner = 0, spots = new[] { new { x = 0, y = 0 } } });
        await Save();

        Assert.Contains("hfoo", Script);
    }

    private IMapStore OnDisk => MapStore.Open(_files.Map);

    private string Script => Encoding.UTF8.GetString(OnDisk.Read("war3map.lua")!);

    private async Task<System.Text.Json.JsonElement> Open()
    {
        await _page.Core.Start();
        return await _page.Ask("map.open", new { path = _files.Map, discard = true });
    }

    private async Task<string> Save() => (await _page.Ask("map.save")).GetProperty("note").GetString()!;

    private async Task AddImport()
    {
        var upload = (await _page.Ask("imports.upload", new { bytes = Convert.ToBase64String([1, 2, 3]) })).GetInt32();
        await _page.Ask("imports.add", new { files = new[] { new { path = Import, upload } } });
    }

    // Damages a file of the map, which gets one first when it has none.
    private byte[] Damage(string name)
    {
        if (OnDisk.Read(name) == null)
        {
            OnDisk.Write([(name, new byte[400])]);
        }

        DamagedFile.In(_files.Map, name);
        return Stored(name);
    }

    private byte[] Stored(string name) => DamagedFile.Stored(_files.Map, name);
}
