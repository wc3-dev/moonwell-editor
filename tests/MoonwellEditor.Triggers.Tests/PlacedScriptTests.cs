using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using MoonwellEditor.Files;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Triggers.Tests;

/// <summary>
/// The first thing placed on a Lua map, then a save of the map's triggers. They run without the game: the map is World
/// Editor's own save of one with nothing but a start location, and the game's list of trigger functions is an empty one.
/// </summary>
public sealed class PlacedScriptTests
{
    private const string Regions = """
        function CreateRegions()
        local we

        gg_rct_Region_000 = Rect(-256.0, -128.0, 256.0, 128.0)
        end


        """;

    // A map's own code round its first region, in World Editor's order: InitGlobals, the custom script item, the region,
    // the map's custom script code, the trigger, then the players' functions.
    private const string Ordered = $"""
        gg_rct_Region_000 = nil
        gg_trg_Wave = nil
        function InitGlobals()
        end

        function Item()
        end

        {Regions}function Header()
        end
        function Trig_Wave_Actions()
        end

        function InitTrig_Wave()
        gg_trg_Wave = CreateTrigger()
        TriggerAddAction(gg_trg_Wave, Trig_Wave_Actions)
        end

        function InitCustomTriggers()
        InitTrig_Wave()
        end

        function InitCustomPlayerSlots()
        end

        function InitCustomTeams()
        end

        function main()
        CreateRegions()
        InitBlizzard()
        InitGlobals()
        InitCustomTriggers()
        end

        function config()
        InitCustomPlayerSlots()
        InitCustomTeams()
        end
        """;

    private static readonly IMapStore Map = MapStore.Open(
        Path.Combine(AppContext.BaseDirectory, "fixtures", "we-heavy-archive", "ObjectEditorTest.w3x"));

    // The map's own script. It starts with InitGlobals: with no variables, no triggers and nothing placed that has a
    // variable, World Editor writes no line before it.
    private static readonly string Script = Encoding.UTF8.GetString(Map.Read("war3map.lua")!);

    [Theory]
    [InlineData(MapRegions.FileName, "gg_rct_Region_000 = nil\r\n", "CreateRegions", "CreateRegions")]
    [InlineData(MapCameras.FileName, "gg_cam_Camera_000 = nil\r\n", "CreateCameras", "CreateCameras")]
    [InlineData(MapUnits.FileName, "", "CreateUnitsForPlayer0 CreatePlayerBuildings CreatePlayerUnits CreateAllUnits", "CreateAllUnits")]
    [InlineData(MapDoodads.FileName, "gg_dest_LTlt_0000 = nil\r\n", "Doodad000000_DropItems CreateAllDestructables", "CreateAllDestructables")]
    public void A_first_thing_and_then_the_triggers_keep_every_function_in_World_Editors_order(
        string file, string globals, string made, string call)
    {
        var written = SaveTriggers(PlaceFirst(Script, file), Document(), out var problem);

        Assert.Null(problem);
        Assert.StartsWith(globals + "function InitGlobals()\r\n", written);
        Assert.Contains($"\r\n{call}()\r\nInitBlizzard()\r\n", written);
        Assert.Equal(
            $"InitGlobals {made} InitCustomPlayerSlots InitCustomTeams main config",
            string.Join(" ", Regex.Matches(written!, @"(?m)^function (\w+)\(").Select(match => match.Groups[1].Value)));
    }

    // Its variable is the script's only one, so the script has none while the part is written again.
    [Fact]
    public void A_maps_only_region_can_be_renamed_and_removed_again()
    {
        var first = First(MapRegions.FileName);
        var renamed = With(first, reader => reader.ReadMapRegions(), (writer, regions) => writer.Write(regions), regions =>
            regions.Regions[0].Name = "Gate");
        var placed = PlaceFirst(Script, MapRegions.FileName);

        var written = Save(placed, MapRegions.FileName, first, renamed, out var problem);

        Assert.Null(problem);
        Assert.Equal(placed.Replace("gg_rct_Region_000", "gg_rct_Gate", StringComparison.Ordinal), written);

        written = Save(written!, MapRegions.FileName, renamed, Map.Read(MapRegions.FileName)!, out problem);

        Assert.Null(problem);
        Assert.Equal(Script, written);
    }

    [Fact]
    public void A_script_with_no_functions_is_left_as_it_is_and_says_so()
    {
        var before = Map.Read(MapRegions.FileName)!;

        Assert.Null(Save("x = 1\r\n", MapRegions.FileName, before, First(MapRegions.FileName), out var problem));
        Assert.Equal(Texts.Get("app.triggers.partCut", ("part", Texts.Get("app.triggers.part.regions"))), problem);
    }

    [Fact]
    public void A_first_region_and_then_the_triggers_put_the_maps_own_code_where_World_Editor_has_it()
    {
        var nothingPlaced = Ordered
            .Replace("gg_rct_Region_000 = nil\n", "", StringComparison.Ordinal)
            .Replace(Regions, "", StringComparison.Ordinal)
            .Replace("main()\nCreateRegions()\n", "main()\n", StringComparison.Ordinal);

        var written = SaveTriggers(PlaceFirst(nothingPlaced, MapRegions.FileName), DocumentOfOrdered(), out var problem);

        Assert.Null(problem);
        Assert.Equal(Ordered, written);
    }

    // A save of the triggers would take the players' functions there for custom script items, and they would be gone.
    [Fact]
    public void A_script_with_the_regions_after_the_players_functions_is_left_as_it_is_and_says_so()
    {
        var script = Ordered
            .Replace(Regions, "", StringComparison.Ordinal)
            .Replace("function main()", Regions + "function main()", StringComparison.Ordinal);

        Assert.Null(SaveTriggers(script, DocumentOfOrdered(), out var problem));
        Assert.Equal(Texts.Get("app.triggers.scriptCut"), problem);
    }

    [Fact]
    public void A_custom_script_items_function_may_have_the_name_of_one_World_Editor_writes_after_the_triggers()
    {
        var script = Ordered.Replace("Item()", "InitUpgrades()", StringComparison.Ordinal);

        var written = SaveTriggers(script, DocumentOfOrdered("InitUpgrades"), out var problem);

        Assert.Null(problem);
        Assert.Equal(script, written);
    }

    private static TriggerDocument Document() => TriggerDocument.Read(
        Map.Read(TriggerDocument.TriggersFile),
        Map.Read(TriggerDocument.CustomTextFile),
        TriggerCatalog.Read(path => path == @"UI\TriggerData.txt" ? "[TriggerCategories]"u8.ToArray() : null));

    // The triggers and custom script code of the script in World Editor's order.
    private static TriggerDocument DocumentOfOrdered(string item = "Item")
    {
        var document = Document();
        var category = document.Add(TriggerItemKind.Category, document.Tree()[0].Id);
        document.SetCode(document.Add(TriggerItemKind.Script, category), $"function {item}()\nend\n");
        document.SetHeader("", "function Header()\nend");
        document.Rename(document.Add(TriggerItemKind.Trigger, category), "Wave");
        return document;
    }

    private static string? SaveTriggers(string script, TriggerDocument document, out string? problem)
    {
        using var reader = new BinaryReader(new MemoryStream(Map.Read(MapInfo.FileName)!));
        return TriggerScript.Write(script, document, reader.ReadMapInfo(), null, out problem);
    }

    // The script after a save that puts the first thing in one of the map's files.
    private static string PlaceFirst(string script, string file)
    {
        var written = Save(script, file, Map.Read(file)!, First(file), out var problem);

        Assert.Null(problem);
        return written!;
    }

    // The script after a save that changes one of the map's files.
    private static string? Save(string script, string file, byte[] before, byte[] after, out string? problem)
    {
        PlacedScript.Sources Files(byte[] bytes) => new(name => name == file ? bytes : Map.Read(name), (_, _) => null, _ => false);

        return PlacedScript.Write(
            script, Files(before), Files(after), new HashSet<string> { file }, named: [], triggers: null, out problem);
    }

    // One of the map's files with the first thing in it.
    private static byte[] First(string file)
    {
        var map = Map.Read(file)!;
        return file switch
        {
            MapRegions.FileName => With(map, reader => reader.ReadMapRegions(), (writer, regions) => writer.Write(regions), regions =>
                regions.Regions.Add(new Region { Name = "Region 000", Left = -256f, Bottom = -128f, Right = 256f, Top = 128f, AmbientSound = "" })),
            MapCameras.FileName => With(map, reader => reader.ReadMapCameras(), (writer, cameras) => writer.Write(cameras), cameras =>
                cameras.Cameras.Add(new Camera { Name = "Camera 000", TargetDistance = 1650f, AngleOfAttack = 304f, FieldOfView = 70f, FarClippingPlane = 5000f })),
            MapUnits.FileName => With(map, reader => reader.ReadMapUnits(), (writer, units) => writer.Write(units), units =>
                units.Units.Add(new UnitData
                {
                    TypeId = "hpea".FromRawcode(),
                    SkinId = "hpea".FromRawcode(),
                    Scale = Vector3.One,
                    HP = -1,
                    MP = -1,
                    TargetAcquisition = -1,
                    HeroLevel = 1,
                    MapItemTableId = -1,
                    CustomPlayerColorId = -1,
                    WaygateDestinationRegionId = -1,
                    RandomData = new RandomUnitAny { Level = 1 },
                })),
            // The script makes one that drops an item; the state marks it so for the game.
            _ => With(map, reader => reader.ReadMapDoodads(), (writer, doodads) => writer.Write(doodads), doodads =>
                doodads.Doodads.Add(new DoodadData
                {
                    TypeId = "LTlt".FromRawcode(),
                    SkinId = "LTlt".FromRawcode(),
                    Scale = Vector3.One,
                    Life = 100,
                    State = DoodadState.NonSolidInvisible,
                    MapItemTableId = -1,
                    ItemTableSets = { new RandomItemSet { Items = { new RandomItemSetItem { ItemId = "ratf".FromRawcode(), Chance = 100 } } } },
                })),
        };
    }

    private static byte[] With<T>(byte[] file, Func<BinaryReader, T> read, Action<BinaryWriter, T> write, Action<T> change)
    {
        using var reader = new BinaryReader(new MemoryStream(file));
        var value = read(reader);
        change(value);
        using var bytes = new MemoryStream();
        using var writer = new BinaryWriter(bytes);
        write(writer, value);
        writer.Flush();
        return bytes.ToArray();
    }
}
