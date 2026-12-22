using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using Moonwell.GameData;
using MoonwellEditor.Files;
using MoonwellEditor.Triggers;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Build.Widget;
using War3Net.CodeAnalysis.Jass;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Model.Tests;

/// <summary>Saves that change one thing of a copy of an install map, and what the script has afterwards.</summary>
[Collection(GameDataCollection.Name)]
public sealed class PlacedPartsSaveTests(GameDataFixture game) : IDisposable
{
    // A JASS map with a camera, item tables and random groups (its triggers use every region); one with regions no
    // trigger uses; a Lua map with regions, a camera and destructables of its script's; one with no regions or cameras.
    private const string Monolith = "Maps/FrozenThrone/Scenario/(4)Monolith.w3x";
    private const string CandyWar = "Maps/FrozenThrone/Scenario/(10)ExtremeCandyWar2004.w3x";
    private const string Hollow = "Maps/ForsakenKingdom/Scenario/(1)ForgottenHollow.w3x";
    private const string Lost = "Maps/FrozenThrone/(4)LostTemple.w3x";

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "MoonwellEditor.Model.Tests", "maps", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, true);
        }
    }

    // The terrain editor's part, as far as a save knows one: files with their bytes.
    private sealed class Changes : IMapPart
    {
        private readonly Dictionary<string, byte[]> _files = [];

        public byte[] this[string name]
        {
            set => _files[name] = value;
        }

        public IEnumerable<(string Name, byte[] Bytes)> Files() => _files.Select(file => (file.Key, file.Value));
    }

    private sealed class Edited(IMapStore store, Session session)
    {
        private readonly Changes _changes = new();

        public bool Lua => Name == "war3map.lua";

        private string Name => store.Read("war3map.lua") != null ? "war3map.lua" : "war3map.j";

        public string Script => Encoding.UTF8.GetString(store.Read(Name)!);

        public void Change<T>(string file, Func<BinaryReader, T> read, Action<BinaryWriter, T> write, Action<T> change)
        {
            using var reader = new BinaryReader(new MemoryStream(session.Track(file)!));
            var value = read(reader);
            change(value);
            using var bytes = new MemoryStream();
            using (var writer = new BinaryWriter(bytes, Encoding.UTF8, leaveOpen: true))
            {
                write(writer, value);
            }

            _changes[file] = bytes.ToArray();
        }

        public void Regions(Action<List<Region>> change) =>
            Change(MapRegions.FileName, r => r.ReadMapRegions(), (w, v) => w.Write(v), v => change(v.Regions));

        public void Cameras(Action<List<Camera>> change) =>
            Change(MapCameras.FileName, r => r.ReadMapCameras(), (w, v) => w.Write(v), v => change(v.Cameras));

        public void Info(Action<MapInfo> change) =>
            Change(MapInfo.FileName, r => r.ReadMapInfo(), (w, v) => w.Write(v), change);

        public void Units(Action<List<UnitData>> change) =>
            Change(MapUnits.FileName, r => r.ReadMapUnits(), (w, v) => w.Write(v), v => change(v.Units));

        public void Doodads(Action<List<DoodadData>> change) =>
            Change(MapDoodads.FileName, r => r.ReadMapDoodads(), (w, v) => w.Write(v), v => change(v.Doodads));

        // The save, and the note it gives; a JASS script it leaves must parse.
        public string Save()
        {
            if (!session.Holds(_changes))
            {
                session.Attach(_changes);
            }

            var note = session.Save().Note;
            if (!Lua)
            {
                JassSyntaxFactory.ParseCompilationUnit(Script);
            }

            return note;
        }
    }

    private Edited? Open(string path)
    {
        if (game.Data == null || GameInstall.Find() is not { } install)
        {
            return null;
        }

        Directory.CreateDirectory(_folder);
        var target = Path.Combine(_folder, Path.GetFileName(path));
        using (var files = GameFiles.Open(install))
        {
            File.WriteAllBytes(target, files.Read(path, "sd")!);
        }

        var store = MapStore.Open(target);
        return new Edited(store, Session.Open(store, game.Data));
    }

    private static int Count(string script, string text) => Regex.Matches(script, Regex.Escape(text)).Count;

    private static Region NewRegion(string name) => new()
    {
        Name = name,
        Left = -256f,
        Bottom = -128f,
        Right = 256f,
        Top = 128f,
        CreationNumber = 9000,
        AmbientSound = "",
    };

    // A region of the map's that nothing but CreateRegions uses, and one a trigger uses.
    private static (string Unused, string Used) RegionNames(string script)
    {
        var names = Regex.Matches(script, @"(?m)^\s*(?:set )?(gg_rct_\w+) = Rect").Select(match => match.Groups[1].Value).ToList();
        int Uses(string name) => Regex.Matches(script, name + @"\b").Count;
        var weather = Regex.Matches(script, @"AddWeatherEffect\(\s*(gg_rct_\w+)").Select(match => match.Groups[1].Value).ToHashSet();
        return (names.First(name => Uses(name) == 2 && !weather.Contains(name)), names.First(name => Uses(name) > 2 && !weather.Contains(name)));
    }

    [Theory]
    [InlineData(Monolith)]
    [InlineData(Hollow)]
    public void A_moved_region_is_made_where_it_is_now_and_nothing_else_changes(string path)
    {
        if (Open(path) is not { } map)
        {
            return;
        }

        var before = map.Script;
        var name = "";
        map.Regions(regions =>
        {
            regions[0].Left = -4096f;
            regions[0].Right = -3968f;
            name = "gg_rct_" + TriggerJass.Identifier(regions[0].Name);
        });

        Assert.Equal("", map.Save());

        var changed = before.Split('\n').Zip(map.Script.Split('\n')).Where(pair => pair.First != pair.Second).ToList();
        var line = Assert.Single(changed).Second;
        Assert.Contains(name + " = Rect(", line);
        Assert.Contains("-4096.0", line);
        Assert.Equal(before.Split('\n').Length, map.Script.Split('\n').Length);
    }

    [Theory]
    [InlineData(Monolith)]
    [InlineData(Hollow)]
    [InlineData(Lost)]
    public void A_new_region_gets_its_variable_and_its_rect_and_weather(string path)
    {
        if (Open(path) is not { } map)
        {
            return;
        }

        map.Regions(regions =>
        {
            var region = NewRegion("Dragon's Lair ");
            region.WeatherType = (WeatherType)"RAhr".FromRawcode();
            regions.Add(region);
        });

        Assert.Equal("", map.Save());

        var script = map.Script;
        Assert.Matches(map.Lua ? @"(?m)^gg_rct_Dragon_s_Lair = nil" : @"(?m)^\s*rect\s+gg_rct_Dragon_s_Lair\s*= null", script);
        Assert.Contains("gg_rct_Dragon_s_Lair = Rect(" + (map.Lua ? "-256.0, -128.0, 256.0, 128.0)" : " -256.0, -128.0, 256.0, 128.0 )"), script);
        Assert.Contains("AddWeatherEffect(" + (map.Lua ? "gg_rct_Dragon_s_Lair, FourCC(\"RAhr\"))" : " gg_rct_Dragon_s_Lair, 'RAhr' )"), script);
        Assert.Equal(1, Count(script, map.Lua ? "\nCreateRegions()" : "call CreateRegions("));
        Assert.Equal(1, Count(script, "function CreateRegions"));
    }

    [Theory]
    [InlineData(CandyWar)]
    [InlineData(Hollow)]
    public void The_regions_removed_take_their_function_and_call_with_them(string path)
    {
        if (Open(path) is not { } map)
        {
            return;
        }

        var (unused, _) = RegionNames(map.Script);
        map.Regions(regions => regions.RemoveAll(region => "gg_rct_" + TriggerJass.Identifier(region.Name) == unused));

        Assert.Equal("", map.Save());
        Assert.DoesNotMatch(unused + @"\b", map.Script);
    }

    [Theory]
    [InlineData(CandyWar)]
    [InlineData(Hollow)]
    public void A_renamed_region_nothing_uses_is_renamed(string path)
    {
        if (Open(path) is not { } map)
        {
            return;
        }

        var (unused, _) = RegionNames(map.Script);
        map.Regions(regions => regions.Single(region => "gg_rct_" + TriggerJass.Identifier(region.Name) == unused).Name = "Renamed Here");

        Assert.Equal("", map.Save());
        Assert.DoesNotMatch(unused + @"\b", map.Script);
        Assert.Equal(2, Regex.Matches(map.Script, @"gg_rct_Renamed_Here\b").Count);
    }

    [Fact]
    public void A_renamed_region_the_script_still_uses_keeps_the_scripts_regions_and_says_so()
    {
        if (Open(CandyWar) is not { } map)
        {
            return;
        }

        var (_, used) = RegionNames(map.Script);
        var before = map.Script;
        map.Regions(regions => regions.Single(region => "gg_rct_" + TriggerJass.Identifier(region.Name) == used).Name = "Renamed Here");

        var note = map.Save();

        Assert.Equal(Texts.Get("app.triggers.partUsed", ("part", Texts.Get("app.triggers.part.regions")), ("name", used)), note);
        Assert.Equal(before, map.Script);
    }

    [Theory]
    [InlineData(Monolith)]
    [InlineData(Hollow)]
    public void A_moved_camera_and_a_new_one_are_written(string path)
    {
        if (Open(path) is not { } map)
        {
            return;
        }

        map.Cameras(cameras =>
        {
            cameras[0].TargetPosition = new Vector2(123f, -456f);
            var first = cameras[0];
            cameras.Add(new Camera
            {
                Name = "Second Look",
                TargetPosition = new Vector2(1f, 2f),
                TargetDistance = 1650f,
                Rotation = 90f,
                AngleOfAttack = first.AngleOfAttack,
                FieldOfView = first.FieldOfView,
                FarClippingPlane = first.FarClippingPlane,
                NearClippingPlane = first.NearClippingPlane,
            });
        });

        Assert.Equal("", map.Save());

        var script = map.Script;
        Assert.Contains("123.0, -456.0, 0.0", script);
        Assert.Matches(map.Lua ? @"(?m)^gg_cam_Second_Look = nil" : @"(?m)^\s*camerasetup\s+gg_cam_Second_Look\s*= null", script);
        Assert.Contains("gg_cam_Second_Look = CreateCameraSetup(", script);
        Assert.Equal(1, Count(script, "function CreateCameras"));
    }

    [Fact]
    public void A_first_camera_gets_the_part_and_mains_call_and_removing_it_takes_them_away()
    {
        if (Open(Lost) is not { } map)
        {
            return;
        }

        var before = map.Script;
        map.Cameras(cameras => cameras.Add(new Camera { Name = "Only", TargetDistance = 1650f }));

        Assert.Equal("", map.Save());
        Assert.Contains("//*  Cameras", map.Script);
        Assert.Equal(1, Count(map.Script, "call CreateCameras("));

        map.Cameras(cameras => cameras.Clear());

        var note = map.Save();
        Assert.True(note == "", note);
        Assert.Equal(before, map.Script);
    }

    [Theory]
    [InlineData(Monolith)]
    [InlineData(Hollow)]
    public void New_camera_bounds_are_set_in_main(string path)
    {
        if (Open(path) is not { } map)
        {
            return;
        }

        var before = map.Script;
        map.Info(info =>
        {
            var margin = info.CameraBoundsComplements!;
            info.CameraBoundsComplements = new(margin.Left + 2, margin.Right, margin.Bottom, margin.Top);
        });

        Assert.Equal("", map.Save());

        var changed = before.Split('\n').Zip(map.Script.Split('\n')).Where(pair => pair.First != pair.Second).ToList();
        var line = Assert.Single(changed);
        Assert.Contains("SetCameraBounds(", line.Second);
        var (was, now) = (float.Parse(Left(line.First), System.Globalization.CultureInfo.InvariantCulture),
            float.Parse(Left(line.Second), System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(was + 256f, now);

        static string Left(string call) => Regex.Match(call, @"SetCameraBounds\(\s*(-?[\d.]+)").Groups[1].Value;
    }

    [Theory]
    [InlineData(Monolith)]
    [InlineData(Hollow)]
    public void A_moved_start_location_is_defined_where_it_is(string path)
    {
        if (Open(path) is not { } map)
        {
            return;
        }

        var before = map.Script;
        map.Units(units =>
        {
            var start = units.First(unit => unit.IsPlayerStartLocation());
            start.Position = new Vector3(640f, -704f, start.Position.Z);
        });

        Assert.Equal("", map.Save());

        Assert.Matches(map.Lua ? @"(?m)^DefineStartLocation\(\d+, 640\.0, -704\.0\)" : @"call DefineStartLocation\( \d+, 640\.0, -704\.0 \)", map.Script);
        Assert.Equal(before.Split('\n').Length, map.Script.Split('\n').Length);
    }

    [Theory]
    [InlineData(Monolith)]
    [InlineData(Hollow)]
    public void A_new_item_table_gets_its_function(string path)
    {
        if (Open(path) is not { } map)
        {
            return;
        }

        map.Info(info =>
        {
            var table = new RandomItemTable { Index = 40, Name = "Loot" };
            var set = new RandomItemSet();
            set.Items.Add(new RandomItemSetItem { ItemId = "ratf".FromRawcode(), Chance = 60 });
            table.ItemSets.Add(set);
            info.RandomItemTables!.Add(table);
        });

        Assert.Equal("", map.Save());

        var script = map.Script;
        Assert.Equal(1, Count(script, "function ItemTable000040_DropItems"));
        Assert.Contains(map.Lua ? "RandomDistAddItem(FourCC(\"ratf\"), 60)" : "call RandomDistAddItem( 'ratf', 60 )", script);
    }

    [Theory]
    [InlineData(Monolith)]
    [InlineData(Hollow)]
    public void A_new_random_group_gets_its_array_and_is_made_before_the_units(string path)
    {
        if (Open(path) is not { } map)
        {
            return;
        }

        var place = 0;
        map.Info(info =>
        {
            place = info.RandomUnitTables!.Count;
            var table = new RandomUnitTable { Index = 77, Name = "Creeps" };
            table.Types.Add(WidgetType.Unit);
            var set = new RandomUnitSet { Chance = 100 };
            set.UnitIds = ["hfoo".FromRawcode()];
            table.UnitSets.Add(set);
            info.RandomUnitTables!.Add(table);
        });

        Assert.Equal("", map.Save());

        var script = map.Script;
        var array = $"gg_rg_{place:D3}";
        Assert.Matches(map.Lua ? $@"(?m)^{array} = __jarray\(0\)" : $@"(?m)^\s*integer array {array}\r?$", script);
        Assert.Contains($"{array}[0] = " + (map.Lua ? "FourCC(\"hfoo\")" : "'hfoo'"), script);
        var call = map.Lua ? "InitRandomGroups()" : "call InitRandomGroups(";
        Assert.InRange(script.LastIndexOf(call, StringComparison.Ordinal), 1, script.LastIndexOf(map.Lua ? "CreateAllUnits()" : "call CreateAllUnits(", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(Monolith)]
    [InlineData(Hollow)]
    public void A_destructable_that_drops_items_is_made_by_the_script_when_marked(string path)
    {
        if (Open(path) is not { } map)
        {
            return;
        }

        var name = "";
        map.Doodads(doodads =>
        {
            var tree = doodads.First(each => each.State == DoodadState.Normal);
            tree.State = DoodadState.NonSolidInvisible;
            var set = new RandomItemSet();
            set.Items.Add(new RandomItemSetItem { ItemId = "ratf".FromRawcode(), Chance = 100 });
            tree.ItemTableSets.Add(set);
            name = tree.GetVariableName();
        });

        Assert.Equal("", map.Save());

        var script = map.Script;
        Assert.Matches(map.Lua ? $@"(?m)^{name} = nil" : $@"(?m)^\s*destructable\s+{name}\s*= null", script);
        Assert.Matches($@"{name} = \w*Destructable\w*\(", script);
        Assert.Matches($@"TriggerRegisterDeathEvent\(\s*t, {name}\s*\)", script);
        var function = Regex.Match(script, @"(Doodad\d{6}_DropItems)\s*\)").Groups[1].Value;
        Assert.Single(Regex.Matches(script, $@"(?m)^function {function}\b"));
        Assert.Equal(1, Count(script, map.Lua ? "\nCreateAllDestructables()" : "call CreateAllDestructables("));
    }

    [Fact]
    public void A_part_changed_by_hand_is_left_while_the_others_are_written()
    {
        if (Open(CandyWar) is not { } map)
        {
            return;
        }

        var target = Path.Combine(_folder, Path.GetFileName(CandyWar));
        var (unused, _) = RegionNames(map.Script);
        var store = MapStore.Open(target);
        var byHand = Regex.Replace(map.Script, $@"set {unused} = Rect\( [^)]*\)", $"set {unused} = Rect( 0.0, 0.0, 32.0, 32.0 )");
        Assert.NotEqual(map.Script, byHand);
        WriteScript(store, byHand);
        map = new Edited(store, Session.Open(store, game.Data!));
        map.Regions(regions => regions[0].Left -= 64f);
        map.Cameras(cameras => cameras[0].TargetPosition = new Vector2(123f, -456f));

        var note = map.Save();

        Assert.Equal(Texts.Get("app.triggers.partCut", ("part", Texts.Get("app.triggers.part.regions"))), note);
        Assert.Contains($"set {unused} = Rect( 0.0, 0.0, 32.0, 32.0 )", map.Script);
        Assert.Contains("123.0, -456.0, 0.0", map.Script);
    }

    private static void WriteScript(IMapStore store, string script) =>
        ((MapArchive)store).Write([("war3map.j", Encoding.UTF8.GetBytes(script))]);
}
