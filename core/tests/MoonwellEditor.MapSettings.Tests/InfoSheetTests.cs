using System.Globalization;
using MoonwellEditor.Terrain;
using War3Net.Build.Audio;
using War3Net.Build.Common;
using War3Net.Build.Extensions;
using War3Net.Build.Info;

namespace MoonwellEditor.MapSettings.Tests;

/// <summary>The settings in the map's info that are single values.</summary>
public sealed class InfoSheetTests : IDisposable
{
    private readonly SettingsMap _map = new();

    public static TheoryData<SettingSheet> InfoSheets =>
        [SettingSheet.Description, SettingSheet.Options, SettingSheet.Water, SettingSheet.LoadingScreen];

    public void Dispose() => _map.Dispose();

    // The parts of the map that have something which is not saved.
    private string[] Changed() => [.. _map.Map.State().Parts.Where(part => part.Value.Changes > 0).Select(part => part.Key)];

    [Theory]
    [MemberData(nameof(InfoSheets))]
    public void A_new_map_has_all_as_World_Editor_has_it(SettingSheet sheet)
    {
        var view = _map.Sheets.View(sheet);

        Assert.Null(view.ReadOnly);
        Assert.NotEmpty(view.Fields);
        Assert.All(view.Fields, field =>
        {
            Assert.False(field.Changed, $"{field.Id} has {field.Value}, not {field.Base}.");
            Assert.NotEmpty(field.Label);
            Assert.NotEmpty(field.Category);
            Assert.True(field.Type != FieldType.Choice || view.Choices[field.Choice!].Entries.Count > 1, field.Id);
        });
    }

    [InstallTheory]
    [MemberData(nameof(InfoSheets))]
    public void Every_choice_can_be_read_again(SettingSheet sheet)
    {
        using var map = new SettingsMap(install: true);
        if (map.Has(sheet, "fog"))
        {
            map.Set(sheet, "fog", "1");
        }

        var view = map.Sheets.View(sheet);
        foreach (var field in view.Fields.Where(field => field.Type == FieldType.Choice))
        {
            foreach (var choice in view.Choices[field.Choice!].Entries)
            {
                map.Set(sheet, field.Id, choice.Value);
                Assert.Equal(choice.Value, map.Field(sheet, field.Id).Value);
                _ = TerrainPart.CopyOf(map.Info);
            }
        }
    }

    [InstallFact]
    public void Every_weather_of_the_game_is_offered()
    {
        using var map = new SettingsMap(install: true);
        var view = map.Sheets.View(SettingSheet.Options);
        var offered = view.Choices[view.Fields.Single(field => field.Id == "weather").Choice!].Entries.Select(entry => entry.Value).ToList();

        // World Editor's 48, and none.
        Assert.Equal(49, offered.Count);
        Assert.Superset(new HashSet<string>(["RAhs", "RAls", "RLhs", "RLls"]), offered.ToHashSet());
    }

    [Theory]
    [MemberData(nameof(InfoSheets))]
    public void Every_setting_keeps_another_value_through_a_save(SettingSheet sheet)
    {
        // What hides others comes first, so that they are there.
        string[] switches = ["fog", "defaultZoom", "minZoom", "maxZoom", "alphaTileColor", "waterTint", "waterOverride"];
        foreach (var id in switches.Where(id => id != "waterTint" && _map.Has(sheet, id)))
        {
            _map.Set(sheet, id, "1");
        }

        if (sheet == SettingSheet.LoadingScreen)
        {
            _map.Set(sheet, "screen", "5");
        }

        var wanted = new Dictionary<string, string>();
        foreach (var field in _map.Sheets.View(sheet).Fields.Where(field =>
            !switches.Contains(field.Id) && field.Id is not ("language" or "screenFile" or "screen")))
        {
            wanted[field.Id] = Another(field, _map.Sheets.View(sheet).Choices);
            _map.Set(sheet, field.Id, wanted[field.Id]);
        }

        _map.Save();

        Assert.NotEmpty(wanted);
        Assert.All(wanted, each =>
        {
            var field = _map.Field(sheet, each.Key);
            Assert.Equal((each.Value, true), (field.Value, field.Changed));
        });

        _map.Sheets.Reset(sheet);

        Assert.DoesNotContain(_map.Sheets.View(sheet).Fields, field => field.Changed);
    }

    [Fact]
    public void A_text_stays_in_the_maps_strings_and_a_new_one_gets_an_entry_there()
    {
        _map.Put("war3map.wts", "\uFEFFSTRING 7\r\n{\r\nBefore\r\n}\r\n\r\n");
        _map.PutInfo(info => info.MapName = "TRIGSTR_007");

        _map.Set(SettingSheet.Description, "name", "After");
        _map.Set(SettingSheet.Description, "description", "One\nTwo, \"three\"");

        Assert.Equal(("TRIGSTR_007", "TRIGSTR_008"), (_map.Info.MapName, _map.Info.MapDescription));
        _map.Save();
        Assert.Equal(
            "\uFEFFSTRING 7\r\n{\r\nAfter\r\n}\r\n\r\nSTRING 8\r\n{\r\nOne\r\nTwo, \"three\"\r\n}\r\n\r\n", _map.Text("war3map.wts"));
        Assert.Equal("One\nTwo, \"three\"", _map.Field(SettingSheet.Description, "description").Value);
    }

    // As World Editor 3.0.1 has them in its boxes.
    [Theory]
    [InlineData(SettingSheet.Options, "maxZoomDistance", "1250", "3000")]
    [InlineData(SettingSheet.Options, "fogHeightStart", "-100000", "100000")]
    [InlineData(SettingSheet.Options, "fogOpacity", "0", "1")]
    [InlineData(SettingSheet.PostProcessing, "ASSAO.HorizonAngleThreshold", "0.1", "0.8")]
    [InlineData(SettingSheet.PostProcessing, "ASSAO.Radius", "0", "10000000")]
    public void The_limits_of_World_Editor_itself_are_within_them(SettingSheet sheet, string field, string least, string most)
    {
        _map.Set(SettingSheet.Options, "maxZoom", "1");
        _map.Set(SettingSheet.Options, "fog", "1");
        foreach (var value in new[] { least, most })
        {
            _map.Set(sheet, field, value);
            Assert.Null(_map.Field(sheet, field).Warning);
        }

        _map.Set(sheet, field, "-200000");
        Assert.StartsWith("Below World Editor's limit of ", _map.Field(sheet, field).Warning, StringComparison.Ordinal);
    }

    [Fact]
    public void The_common_screen_has_the_last_crest_and_another_starts_without_one()
    {
        _map.Set(SettingSheet.LoadingScreen, "screen", "5");
        _map.Set(SettingSheet.LoadingScreen, "crest", Shown(PlayerRaceHud.Orc));
        _map.Set(SettingSheet.LoadingScreen, "screen", "2");
        Assert.Equal(PlayerRaceHud.Orc, _map.Info.RaceHud);

        _map.Sheets.Reset(SettingSheet.LoadingScreen);
        Assert.Equal((-1, PlayerRaceHud.Forsaken), (_map.Info.LoadingScreenBackgroundNumber, _map.Info.RaceHud));

        _map.Set(SettingSheet.LoadingScreen, "screenFile", @"war3mapImported\Screen.mdx");
        Assert.Equal(PlayerRaceHud.Selectable, _map.Info.RaceHud);

        static string Shown(PlayerRaceHud crest) => ((int)crest).ToString(CultureInfo.InvariantCulture);
    }

    [Fact]
    public void The_waters_own_color_lets_all_through_once_it_is_put_back()
    {
        _map.Set(SettingSheet.Water, "waterOverride", "1");
        _map.Set(SettingSheet.Water, "waterOverrideColor", "#c08040");
        Assert.Equal(255, _map.Info.HDWaterOverrideColor.A);

        _map.Sheets.Reset(SettingSheet.Water);
        Assert.Equal(0, _map.Info.HDWaterOverrideColor.ToArgb());
    }

    [Theory]
    [InlineData("A", "\"Environment\\\\DNC\\\\DNCAshenvale\\\\")]
    [InlineData("M", "\"Environment/DNC/DNCLordaeron/")]
    public void A_light_has_its_path_as_World_Editor_writes_it(string light, string start)
    {
        _map.Set(SettingSheet.Options, "lightEnvironment", light);
        _map.Save();
        Assert.Contains($"SetDayNightModels( {start}", _map.Text("war3map.j"), StringComparison.Ordinal);
    }

    [Fact]
    public void A_setting_is_no_change_of_the_terrain()
    {
        _map.Set(SettingSheet.Water, "cliffWaves", "0");
        Assert.Equal(["mapSettings"], Changed());

        _map.Map.Save();
        Assert.Empty(Changed());
        Assert.True(_map.Map.Undo());
        Assert.Equal(["mapSettings"], Changed());
        _map.Set(SettingSheet.Water, "cliffWaves", "0");
        Assert.False(_map.Map.State().Dirty);
        Assert.Empty(Changed());
    }

    [Fact]
    public void A_screen_that_follows_its_file_is_a_change_of_the_settings()
    {
        _map.Set(SettingSheet.LoadingScreen, "screenFile", @"war3mapImported\Screen.mdx");
        _map.Save();
        Assert.Empty(Changed());

        var terrain = _map.Map.Part<TerrainPart>();
        var files = new FileChanges(new Dictionary<string, string> { [@"war3mapImported\Screen.mdx"] = @"Screens\One.mdx" }, []);
        _map.Map.Do(terrain, edit => terrain.FollowFiles(edit, files));

        Assert.Equal(["mapSettings"], Changed());
        Assert.True(_map.Map.Undo());
        Assert.Empty(Changed());
    }

    [Fact]
    public void An_info_that_cannot_be_written_back_says_so_before_an_edit_and_after_it()
    {
        _map.PutInfo(info => info.MapAuthor = "ABCDEF");
        var bytes = MapStore.Open(_map.Location).Read("war3map.w3i")!;
        bytes[bytes.AsSpan().IndexOf("ABCDEF"u8)] = 0xE9;
        _map.Put("war3map.w3i", bytes);

        string?[] before = [_map.Sheets.View(SettingSheet.Description).ReadOnly, _map.Players.View().ReadOnly, _map.Technology.View().ReadOnly];
        var refused = Assert.Throws<RefusedException>(() => _map.Set(SettingSheet.Description, "name", "Another"));

        Assert.All(before, why => Assert.Equal(refused.Message, why));
        Assert.Equal(refused.Message, _map.Sheets.View(SettingSheet.Description).ReadOnly);
        Assert.Null(_map.Sheets.View(SettingSheet.Constants).ReadOnly);
    }

    [Fact]
    public void A_text_that_is_emptied_names_no_entry()
    {
        _map.Put("war3map.wts", "STRING 7\r\n{\r\nBefore\r\n}\r\n");
        _map.PutInfo(info => info.MapName = "TRIGSTR_007");

        _map.Set(SettingSheet.Description, "name", "");
        Assert.Equal("", _map.Info.MapName);

        Assert.True(_map.Map.Undo());
        Assert.Equal("Before", _map.Field(SettingSheet.Description, "name").Value);
        Assert.False(_map.Map.State().Dirty);
    }

    [Theory]
    [InlineData("TRIGSTR_007")]
    [InlineData("Before")]
    public void The_map_goes_by_its_new_name_and_data_at_once_and_by_the_old_after_an_undo(string name)
    {
        _map.Put("war3map.wts", "STRING 7\r\n{\r\nBefore\r\n}\r\n");
        _map.PutInfo(info => info.MapName = name);
        (string?, string?) Told() => (_map.Map.State().Title, _map.Map.State().Options?.DataSet);
        Assert.Equal(("Before", "Default"), Told());

        _map.Set(SettingSheet.Description, "name", "After");
        _map.Set(SettingSheet.Options, "dataSet", "1");
        Assert.Equal(("After", "Custom"), Told());

        _map.Map.Undo();
        _map.Map.Undo();
        Assert.Equal(("Before", "Default"), Told());
        _map.Map.Redo();
        Assert.Equal(("After", "Default"), Told());

        _map.Save();
        Assert.Equal(("After", "Default"), Told());
    }

    [Fact]
    public void A_text_that_a_sound_has_for_its_dialogue_too_stays()
    {
        _map.Put("war3map.wts", "STRING 7\r\n{\r\nBefore\r\n}\r\n");
        _map.PutInfo(info => info.MapName = "TRIGSTR_007");
        var sounds = new MapSounds(MapSoundsFormatVersion.v3);
        sounds.Sounds.Add(new Sound
        {
            Name = "gg_snd_Line",
            FilePath = "line.wav",
            EaxSetting = "",
            SoundName = "",
            FacialAnimationLabel = "",
            FacialAnimationGroupLabel = "",
            FacialAnimationSetFilepath = "",
            Unk2 = "",
            Unk5 = "",
            Unk7 = "",
            DialogueTextKey = 7,
            DialogueSpeakerNameKey = -1,
        });
        using var bytes = new MemoryStream();
        using (var writer = new BinaryWriter(bytes))
        {
            writer.Write(sounds);
        }

        _map.Put(MapSounds.FileName, bytes.ToArray());

        _map.Set(SettingSheet.Description, "name", "After");

        Assert.Equal(("TRIGSTR_008", "Before"), (_map.Info.MapName, _map.Map.Strings.Get(7)));
        Assert.Equal("After", _map.Field(SettingSheet.Description, "name").Value);
    }

    [Fact]
    public void A_map_without_strings_gets_a_file_of_them_and_the_script_names_the_new_text()
    {
        _map.Remove("war3map.wts");

        _map.Set(SettingSheet.Description, "name", "My Map");
        Assert.True(_map.Map.Undo());
        Assert.False(_map.Map.State().Dirty);
        Assert.True(_map.Map.Redo());
        Assert.Equal("", _map.Save());

        Assert.Equal("\uFEFFSTRING 0\r\n{\r\nMy Map\r\n}\r\n\r\n", _map.Text("war3map.wts"));
        Assert.Contains("SetMapName( \"TRIGSTR_000\" )", _map.Text("war3map.j"), StringComparison.Ordinal);
    }

    [Fact]
    public void An_entry_that_something_else_names_too_is_left_to_that()
    {
        _map.Put("war3map.wts", "STRING 7\r\n{\r\nBefore\r\n}\r\n");
        _map.PutInfo(info => (info.MapName, info.MapAuthor) = ("TRIGSTR_007", "TRIGSTR_007"));

        _map.Set(SettingSheet.Description, "name", "After");

        Assert.Equal("Before", _map.Field(SettingSheet.Description, "author").Value);
        Assert.Equal("After", _map.Field(SettingSheet.Description, "name").Value);
        Assert.True(_map.Map.Undo());
        Assert.Equal("TRIGSTR_007", _map.Info.MapName);
        Assert.False(_map.Map.State().Dirty);
    }

    [Fact]
    public void What_counts_for_nothing_is_left_out()
    {
        Assert.False(_map.Has(SettingSheet.Options, "fogColor"));
        Assert.False(_map.Has(SettingSheet.LoadingScreen, "crest"));
        Assert.False(_map.Has(SettingSheet.LoadingScreen, "prologueTitle"));

        _map.Set(SettingSheet.Options, "fog", "1");
        _map.Set(SettingSheet.LoadingScreen, "screen", "2");
        _map.PutInfo(info => info.PrologueScreenTitle = "Once");

        Assert.True(_map.Has(SettingSheet.Options, "fogColor"));
        Assert.True(_map.Has(SettingSheet.LoadingScreen, "crest"));
        Assert.True(_map.Has(SettingSheet.LoadingScreen, "prologueTitle"));
    }

    [Fact]
    public void Each_color_of_the_water_turns_the_other_off()
    {
        _map.Set(SettingSheet.Water, "waterTint", "1");
        _map.Set(SettingSheet.Water, "waterOverride", "1");

        Assert.Equal("0", _map.Field(SettingSheet.Water, "waterTint").Value);
        Assert.False(_map.Info.MapFlags.HasFlag(MapFlags.HasWaterTintingColor));
    }

    [Fact]
    public void A_file_takes_the_place_of_the_games_loading_screen()
    {
        _map.Set(SettingSheet.LoadingScreen, "screen", "2");
        _map.Set(SettingSheet.LoadingScreen, "screenFile", @"war3mapImported\Screen.mdx");

        Assert.Equal((-1, @"war3mapImported\Screen.mdx"), (_map.Info.LoadingScreenBackgroundNumber, _map.Info.LoadingScreenPath));
        Assert.Equal("file", _map.Field(SettingSheet.LoadingScreen, "screen").Value);

        _map.Set(SettingSheet.LoadingScreen, "screen", "1");

        Assert.Equal((1, ""), (_map.Info.LoadingScreenBackgroundNumber, _map.Info.LoadingScreenPath));
    }

    [Theory]
    [InlineData(SettingSheet.Options, "dataSet", "7", ObjectsError.BadValue)]
    [InlineData(SettingSheet.Options, "fog", "yes", ObjectsError.BadValue)]
    [InlineData(SettingSheet.Water, "waterEdge", "much", ObjectsError.NotNumber)]
    [InlineData(SettingSheet.Water, "waterEdge", "1.5", ObjectsError.NotNumber)]
    [InlineData(SettingSheet.Description, "name", "a\0b", ObjectsError.BadText)]
    [InlineData(SettingSheet.Description, "nothing", "1", MapSettingsError.NoSetting)]
    public void What_no_setting_takes_is_refused(SettingSheet sheet, string id, string value, object error)
    {
        var refused = Assert.Throws<RefusedException>(() => _map.Set(sheet, id, value));

        Assert.Equal(error, refused.Code);
        Assert.False(_map.Map.State().Dirty);
    }

    [Fact]
    public void An_older_info_gets_the_latest_format_with_the_first_setting_that_needs_it()
    {
        _map.PutInfo(info =>
        {
            info.FormatVersion = MapInfoFormatVersion.v25;
            info.GameDataVersion = GameDataVersion.TFT;
        });
        Assert.Equal("100", _map.Field(SettingSheet.Water, "waterMaxOpacity").Value);
        Assert.Equal("1", _map.Field(SettingSheet.Options, "dataVersion").Value);

        _map.Set(SettingSheet.Options, "maskedAreas", "0");
        Assert.Equal(MapInfoFormatVersion.v25, _map.Info.FormatVersion);

        _map.Set(SettingSheet.Water, "waterEdge", "40");

        var info = _map.Info;
        Assert.Equal((MapInfoFormatVersion.v39, 7003), (info.FormatVersion, (int)info.EditorVersion));
        Assert.Equal((40, 100, 10), (info.HDWaterEdgeSoftness, info.HDWaterMaxOpacity, info.HDWaterReflectivity));
        Assert.Equal((1250, 1250, 1250), (info.ForceDefaultCameraZoom, info.ForceMinCameraZoom, info.ForceMaxCameraZoom));
        Assert.Equal((GameDataVersion.TFT, SupportedModes.SD | SupportedModes.HD), (info.GameDataVersion, info.SupportedModes));
        Assert.All(info.Players, player => Assert.Equal(PlayerRaceHud.Selectable, player.RaceHud));

        Assert.True(_map.Map.Undo());
        Assert.Equal(MapInfoFormatVersion.v25, _map.Info.FormatVersion);
    }

    [Theory]
    [InlineData(MapInfoFormatVersion.v8)]
    [InlineData(MapInfoFormatVersion.v10)]
    [InlineData(MapInfoFormatVersion.v11)]
    public void A_beta_info_without_camera_margins_can_be_raised_and_saved(MapInfoFormatVersion version)
    {
        var original = _map.Info.CameraBoundsComplements!;
        var cameraLine = _map.Text("war3map.j")!.Split("\r\n").Single(line => line.Contains("SetCameraBounds", StringComparison.Ordinal));
        _map.PutInfo(info =>
        {
            info.FormatVersion = version;
            info.CameraBoundsComplements = null;
        });

        _map.Set(SettingSheet.Water, "waterEdge", "40");
        _map.Save();

        Assert.Equal(MapInfoFormatVersion.v39, _map.Info.FormatVersion);
        Assert.Equal("40", _map.Field(SettingSheet.Water, "waterEdge").Value);
        Assert.Equal(
            (original.Left, original.Right, original.Bottom, original.Top),
            (_map.Info.CameraBoundsComplements!.Left, _map.Info.CameraBoundsComplements.Right, _map.Info.CameraBoundsComplements.Bottom, _map.Info.CameraBoundsComplements.Top));
        Assert.Equal(
            cameraLine,
            _map.Text("war3map.j")!.Split("\r\n").Single(line => line.Contains("SetCameraBounds", StringComparison.Ordinal)));
    }

    [Fact]
    public void A_beta_info_whose_camera_bounds_disagree_with_the_playable_size_falls_back_to_zero_margins()
    {
        _map.PutInfo(info =>
        {
            info.FormatVersion = MapInfoFormatVersion.v11;
            info.CameraBoundsComplements = null;
            info.PlayableMapAreaWidth += 2;
        });

        _map.Set(SettingSheet.Water, "waterEdge", "40");
        _map.Save();

        Assert.Equal(MapInfoFormatVersion.v39, _map.Info.FormatVersion);
        Assert.Equal(
            (0, 0, 0, 0),
            (_map.Info.CameraBoundsComplements!.Left, _map.Info.CameraBoundsComplements.Right, _map.Info.CameraBoundsComplements.Bottom, _map.Info.CameraBoundsComplements.Top));
    }

    // Somebody wrote it behind World Editor's lines.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_weathers_variable_stays_while_a_line_in_main_uses_it(bool lua)
    {
        using var map = new SettingsMap(lua: lua);
        var (file, own, local, next) = lua
            ? ("war3map.lua", "MyWeather(we)", "local we\r\n", "SetAmbientDaySound(")
            : ("war3map.j", "    call MyWeather( we )", "    local weathereffect we\r\n", "    call SetAmbientDaySound(");
        map.Set(SettingSheet.Options, "weather", "SNbs");
        map.Save();
        map.Put(file, map.Text(file)!.Replace(next, own + "\r\n" + next, StringComparison.Ordinal));

        map.Set(SettingSheet.Options, "weather", null);
        Assert.Equal("", map.Save());
        Assert.Contains(local, map.Text(file), StringComparison.Ordinal);
        Assert.DoesNotContain("AddWeatherEffect", map.Text(file), StringComparison.Ordinal);

        // The rest goes on being written, and the weather comes back.
        map.Set(SettingSheet.Options, "weather", "RAhr");
        Assert.Equal("", map.Save());
        Assert.Contains("RAhr", map.Text(file), StringComparison.Ordinal);
        Assert.Equal(2, map.Text(file)!.Split(local).Length);

        map.Put(file, map.Text(file)!.Replace(own + "\r\n", "", StringComparison.Ordinal));
        map.Set(SettingSheet.Options, "weather", null);
        Assert.Equal("", map.Save());
        Assert.DoesNotContain(local, map.Text(file), StringComparison.Ordinal);
    }

    [Fact]
    public void The_weather_and_the_fog_are_in_the_script()
    {
        _map.Set(SettingSheet.Options, "weather", "SNbs");
        _map.Set(SettingSheet.Options, "fog", "1");
        _map.Save();

        Assert.Equal((WeatherType)"SNbs".Reverse().Aggregate(0, (sum, letter) => (sum << 8) | letter), _map.Info.GlobalWeather);
        Assert.Contains("AddWeatherEffect", _map.Text("war3map.j"), StringComparison.Ordinal);
        Assert.Contains("SetTerrainFogEx", _map.Text("war3map.j"), StringComparison.Ordinal);
    }

    [Fact]
    public void The_data_set_changes_the_constants_that_the_game_has()
    {
        _map.Set(SettingSheet.Options, "dataSet", "1");
        _map.Set(SettingSheet.Options, "dataVersion", "0");
        Assert.Equal("custom_v0", _map.Map.Options!.Values);

        Assert.True(_map.Map.Undo());
        Assert.True(_map.Map.Undo());
        Assert.Equal("Default", _map.Map.Options!.DataSet);
    }

    [Fact]
    public void The_facts_are_those_of_the_info()
    {
        var facts = _map.Sheets.View(SettingSheet.Description).Facts;

        Assert.Equal(["Expansion Required", "Map Version", "Editor Version", "Game Version"], facts.Select(fact => fact.Label));
        Assert.Equal("7003", facts[2].Value);
    }

    // Another value than a field has.
    private static string Another(FieldView field, IReadOnlyDictionary<string, ChoiceList> choices) => field switch
    {
        { Type: FieldType.Bool } => field.Value == "1" ? "0" : "1",
        { Type: FieldType.Choice, Choice: { } key } when choices[key].Flags => "4",
        { Type: FieldType.Choice, Choice: { } key } => choices[key].Entries.Last(entry => entry.Value != field.Value).Value,
        { Type: FieldType.Int } => "12",
        { Type: FieldType.Float } => "0.25",
        { Meta: SettingValues.Color } => "#102030",
        _ => $"Other {field.Id}",
    };

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_map_keeps_its_scripts_language_when_all_is_reset(bool lua)
    {
        using var map = new SettingsMap(lua: lua);
        var script = lua ? "war3map.lua" : "war3map.j";
        map.Set(SettingSheet.Options, "fog", "1");

        map.Sheets.Reset(SettingSheet.Options);
        map.Save();

        Assert.Equal("0", map.Field(SettingSheet.Options, "fog").Value);
        Assert.Equal(lua ? ScriptLanguage.Lua : ScriptLanguage.Jass, map.Info.ScriptLanguage);
        Assert.NotNull(map.Text(script));
    }

    [Fact]
    public void A_map_without_a_graphics_mode_has_the_first_two()
    {
        _map.Set(SettingSheet.Options, "modes", "4");
        Assert.Equal(SupportedModes.DE, _map.Info.SupportedModes);

        _map.Set(SettingSheet.Options, "modes", "0");
        Assert.Equal(SupportedModes.SD | SupportedModes.HD, _map.Info.SupportedModes);
        Assert.False(_map.Field(SettingSheet.Options, "modes").Changed);
    }

    [Fact]
    public void The_scripts_heading_has_the_name_and_the_author()
    {
        _map.Set(SettingSheet.Description, "name", "One");
        _map.Set(SettingSheet.Description, "author", "Somebody");
        _map.Save();
        Assert.StartsWith("One, Somebody", Heading(), StringComparison.Ordinal);

        // The name has an entry in the strings now, so the info stays the same.
        _map.Set(SettingSheet.Description, "name", "Two");
        _map.Save();
        Assert.StartsWith("Two, Somebody", Heading(), StringComparison.Ordinal);

        // What is behind a line break would be code.
        _map.Set(SettingSheet.Description, "name", "Three\nFour");
        _map.Save();
        Assert.StartsWith("Three Four, Somebody", Heading(), StringComparison.Ordinal);

        string Heading()
        {
            var lines = _map.Text("war3map.j")!.Split("\r\n");
            return $"{lines[2][3..]}, {lines.First(line => line.StartsWith("//   Map Author: ", StringComparison.Ordinal))[17..]}";
        }
    }
}
