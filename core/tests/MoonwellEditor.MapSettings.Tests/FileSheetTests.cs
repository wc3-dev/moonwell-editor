using MoonwellEditor.Imports;

namespace MoonwellEditor.MapSettings.Tests;

/// <summary>The settings in the map's text files.</summary>
public sealed class FileSheetTests : IDisposable
{
    private readonly SettingsMap _map = new();

    public static TheoryData<SettingSheet> FileSheets =>
        [SettingSheet.Preferences, SettingSheet.PostProcessing, SettingSheet.Constants, SettingSheet.Interface];

    public void Dispose() => _map.Dispose();

    [Theory]
    [MemberData(nameof(FileSheets))]
    public void Every_setting_keeps_another_value_through_a_save_and_none_leaves_no_file(SettingSheet sheet)
    {
        var fields = _map.Sheets.View(sheet).Fields;
        Assert.NotEmpty(fields);
        Assert.DoesNotContain(fields, field => field.Changed);

        var wanted = fields.ToDictionary(field => field.Id, Another);
        _map.Sheets.Set(sheet, [.. wanted.Select(each => new NewValue(each.Key, 0, each.Value))]);
        Assert.True(_map.Map.State().Dirty);
        _map.Save();

        var now = _map.Sheets.View(sheet).Fields;
        Assert.All(now, field => Assert.True(field.Changed, field.Id));
        Assert.All(now, field => Assert.True(SettingValues.Same(field.Type, field.Meta, wanted[field.Id], field.Value), $"{field.Id}: {field.Value}"));

        _map.Sheets.Set(sheet, [.. wanted.Select(each => new NewValue(each.Key, 0, null))]);
        _map.Save();
        Assert.All(SettingFiles.Names, name => Assert.Null(_map.Text(name)));
    }

    [Theory]
    [MemberData(nameof(FileSheets))]
    public void A_file_with_settings_is_no_imported_file(SettingSheet sheet)
    {
        var field = _map.Sheets.View(sheet).Fields[0];
        _map.Set(sheet, field.Id, Another(field));
        _map.Map.Save();
        Assert.Empty(_map.Map.Part<ImportsPart>().ImportsWith(""));
        _map.Save();
        var imports = _map.Map.Part<ImportsPart>();
        Assert.Empty(imports.ImportsWith(""));

        _map.Map.Do(imports, edit => imports.Put(edit, "a.blp", [1]));
        _map.Save();

        Assert.Equal(["a.blp"], ImportList.Paths(MapStore.Open(_map.Location).Read(ImportList.FileName)));
        Assert.True(_map.Field(sheet, field.Id).Changed);
    }

    [Fact]
    public void A_file_is_written_as_World_Editor_writes_it()
    {
        _map.Sheets.Set(SettingSheet.Constants,
        [
            new NewValue("MaxHeroLevel", 0, "25"),
            new NewValue("HeroFactorXP", 0, "80, 70,60,50"),
            new NewValue("DamageBonusNormal", 0, "1,2.125,1,.7,1,1,.05,1"),
            new NewValue("RallyZOffset", 0, "222.25"),
            new NewValue("DefenseArmor", 0, "0.05"),
            new NewValue("TWN1.DependencyOr", 0, "ogre,etol,unpl"),
            new NewValue("TWN1.Name", 0, "Some \"Hall\", or two"),
            new NewValue("GlobalExperience", 0, "1"),
        ]);
        _map.Set(SettingSheet.PostProcessing, "ASSAO.Radius", "55.5");
        _map.Set(SettingSheet.PostProcessing, "ASSAO.BlurPassCount", "4");
        _map.Set(SettingSheet.PostProcessing, "Tonemap.Enabled", "1");
        _map.Set(SettingSheet.Preferences, "TimeOfDay", "0");
        _map.Set(SettingSheet.Preferences, "EnforceTerrainLimits", "1");
        _map.Save();

        Assert.Equal(
            """
            [Misc]
            DamageBonusNormal=1.00,2.12,1.00,0.70,1.00,1.00,0.05,1.00
            DefenseArmor=0.05
            GlobalExperience=1
            HeroFactorXP=80,70,60,50
            MaxHeroLevel=25
            RallyZOffset=222.250000

            [TWN1]
            DependencyOr=ogre,etol,unpl
            Name=Some "Hall", or two


            """.ReplaceLineEndings("\n"),
            _map.Text("war3mapMisc.txt"));
        Assert.Equal("[ASSAO]\nBlurPassCount=4\nRadius=55.500000\n\n[Tonemap]\nEnabled=1\n\n", _map.Text("war3mapPostProcessing.txt"));
        Assert.Equal("[MapExtraInfo]\nEnforceTerrainLimits=true\nTimeOfDay=0\n\n", _map.Text("war3mapExtra.txt"));
    }

    [Fact]
    public void What_nobody_knows_stays_and_what_is_as_it_was_stays_to_the_last_byte()
    {
        const string File = "[CustomSkin]\nDefeatMusic=Sound\\Lost.mp3\nIdlePeon=Peon.blp\n// a comment\n";
        _map.Put("war3mapSkin.txt", File);

        _map.Set(SettingSheet.Interface, "Errors.Noair", "No air, please");
        Assert.True(_map.Map.Undo());
        _map.Save();
        Assert.Equal(File, _map.Text("war3mapSkin.txt"));

        _map.Set(SettingSheet.Interface, "Errors.Noair", "No air, please");
        _map.Set(SettingSheet.Interface, "IdlePeon", null);
        _map.Save();
        Assert.Equal("[CustomSkin]\nDefeatMusic=Sound\\Lost.mp3\n\n[Errors]\nNoair=TRIGSTR_003\n\n", _map.Text("war3mapSkin.txt"));
        Assert.Equal("No air, please", _map.Field(SettingSheet.Interface, "Errors.Noair").Value);

        _map.Sheets.Reset(SettingSheet.Interface);
        _map.Save();
        Assert.Null(_map.Text("war3mapSkin.txt"));
    }

    [Fact]
    public void A_path_stands_in_the_file_itself_and_an_underscore_comes_before_letters()
    {
        _map.Put("war3mapSkin.txt", "[FrameDef]\nARMORTIP_HERO=One\nARMOR_HERO=Two\narmor_zero=Three\n");

        _map.Set(SettingSheet.Interface, "CommandButtonDisabledArtPath", "Off, or not\\");
        _map.Save();

        Assert.Equal(
            "[CustomSkin]\nCommandButtonDisabledArtPath=Off, or not\\\n\n[FrameDef]\nARMOR_HERO=Two\narmor_zero=Three\nARMORTIP_HERO=One\n\n",
            _map.Text("war3mapSkin.txt"));
    }

    [Fact]
    public void A_text_that_is_changed_again_keeps_its_entry()
    {
        _map.Set(SettingSheet.Interface, "FrameDef.GOLD", "Coins");
        _map.Save();
        _map.Set(SettingSheet.Interface, "FrameDef.GOLD", "Money");
        _map.Save();

        Assert.Equal("[FrameDef]\nGOLD=TRIGSTR_003\n\n", _map.Text("war3mapSkin.txt"));
        Assert.DoesNotContain("STRING 4", _map.Text("war3map.wts"), StringComparison.Ordinal);
        Assert.Equal("Money", _map.Field(SettingSheet.Interface, "FrameDef.GOLD").Value);
    }

    // As World Editor 3.0.1 writes them.
    [InstallTheory]
    [InlineData("UpkeepGoldTax", "0.35,1.5,0.30, .125", "0.35,1.50,0.30,0.12")]
    [InlineData("TWN1.XPFactor", "0,1.5,1", "0,1.50,1.00")]
    [InlineData("TWN4.XPFactor", "0,1.5", "0.00,1.50")]
    [InlineData("UpkeepUsage", "55, 7", "55,7")]
    [InlineData("DamageBonusHero", "1.005,1.015,0,0,0,0,0,0", "1.00,1.01,0.00,0.00,0.00,0.00,0.00,0.00")]
    [InlineData("AICallForHelp", "899.877", "899.877014")]
    [InlineData("AgiAttackSpeedBonus", "0.353", "0.353")]
    [InlineData("DecayTime", "3", "3.0")]
    [InlineData("RallyZOffset", "199.876", "199.876007")]
    public void A_number_has_the_decimals_that_World_Editor_gives_it_and_one_that_a_list_had_stays(string field, string typed, string written)
    {
        using var map = new SettingsMap(install: true);
        map.Set(SettingSheet.Constants, field, typed);
        map.Save();

        Assert.Contains($"\n{field.Split('.')[^1]}={written}\n", map.Text("war3mapMisc.txt"), StringComparison.Ordinal);
    }

    [InstallFact]
    public void The_numbers_that_the_standard_list_has_are_within_the_limits()
    {
        using var map = new SettingsMap(install: true);
        map.Set(SettingSheet.Constants, "UpkeepUsage", "55,80,10000,10000");
        Assert.Null(map.Field(SettingSheet.Constants, "UpkeepUsage").Warning);

        map.Set(SettingSheet.Constants, "UpkeepUsage", "55,80,20000,10000");
        Assert.NotNull(map.Field(SettingSheet.Constants, "UpkeepUsage").Warning);
    }

    [Fact]
    public void World_Editors_limits_are_told_and_not_kept_to()
    {
        _map.Set(SettingSheet.Constants, "MaxHeroLevel", "20000");

        var field = _map.Field(SettingSheet.Constants, "MaxHeroLevel");
        Assert.Equal("20000", field.Value);
        Assert.StartsWith("Above World Editor's limit of ", field.Warning, StringComparison.Ordinal);

        _map.Set(SettingSheet.Interface, "CommandButtonDisabledArtPath", "");
        Assert.Null(_map.Field(SettingSheet.Interface, "CommandButtonDisabledArtPath").Warning);
    }

    [Fact]
    public void A_file_that_is_no_text_stays_and_says_so()
    {
        byte[] file = [.. "[Misc]\r\nMaxHeroLevel="u8, 0xFF, 0xFE];
        _map.Put("war3mapMisc.txt", file);

        Assert.Equal("war3mapMisc.txt is not UTF-8 text, so it stays as it is.", _map.Sheets.View(SettingSheet.Constants).ReadOnly);
        Assert.Equal(
            MapSettingsError.MapSettingsFile,
            Assert.Throws<RefusedException>(() => _map.Set(SettingSheet.Constants, "MaxHeroLevel", "5")).Code);

        _map.Set(SettingSheet.Preferences, "SkyModel", "4");
        _map.Save();
        Assert.Equal(file, MapStore.Open(_map.Location).Read("war3mapMisc.txt"));
    }

    [Fact]
    public void A_file_that_is_no_text_names_the_maps_files_all_the_same()
    {
        _map.Put("war3mapSkin.txt", [.. "[CustomSkin]\r\nIdlePeon=war3mapImported\\Peon.blp\r\n[FrameDef]\r\nGOLD=M"u8, 0xFC, .. "nze\r\n"u8]);

        var use = Assert.Single(_map.Map.Part<MapSettingsPart>().FileUses());
        Assert.Equal((FileUser.File, @"war3mapImported\Peon.blp", "war3mapSkin.txt", false), (use.User, use.File, use.Name, use.Follows));
    }

    [Fact]
    public void A_text_that_the_strings_cannot_hold_stands_in_the_file_as_one_line()
    {
        _map.Set(SettingSheet.Interface, "FrameDef.GOLD", "One\n}\nTwo");
        _map.Save();

        Assert.Equal("[FrameDef]\nGOLD=One } Two\n\n", _map.Text("war3mapSkin.txt"));
        Assert.Equal("One } Two", _map.Field(SettingSheet.Interface, "FrameDef.GOLD").Value);
    }

    [Fact]
    public void A_file_that_another_program_changed_is_not_written_over()
    {
        Assert.False(_map.Field(SettingSheet.Constants, "MaxHeroLevel").Changed);
        MapStore.Open(_map.Location).Write([("war3mapMisc.txt", "[Misc]\r\nMaxHeroLevel=5\r\n"u8.ToArray())]);

        Assert.Equal(
            MapError.ChangedOnDisk, Assert.Throws<RefusedException>(() => _map.Set(SettingSheet.Constants, "MaxHeroLevel", "6")).Code);
    }

    [Theory]
    [InlineData("war3mapMisc.txt")]
    [InlineData("war3mapSkin.txt")]
    [InlineData("war3mapExtra.txt")]
    public void Nor_is_it_once_a_picture_that_moved_took_its_path_along(string name)
    {
        _map.Put("war3mapMisc.txt", "[Misc]\nMaxHeroLevel=5\n");
        _map.Put("war3mapSkin.txt", "[CustomSkin]\nIdlePeon=war3mapImported\\Peon.blp\n");
        Move();

        MapStore.Open(_map.Location).Write([(name, "[Misc]\nMaxHeroLevel=9\n"u8.ToArray())]);

        Assert.Equal(MapError.ChangedOnDisk, Assert.Throws<RefusedException>(() => _map.Map.Save()).Code);
        _map.Map.Undo();
        Assert.Equal(MapError.ChangedOnDisk, Assert.Throws<RefusedException>(() => _map.Map.Save()).Code);
        Assert.Equal("[Misc]\nMaxHeroLevel=9\n", _map.Text(name));
    }

    // The path is then that of no file any more, which the page tells whoever moved it.
    [Fact]
    public void A_path_stays_in_a_file_that_another_program_changed_before_the_picture_moved()
    {
        const string Theirs = "[CustomSkin]\nIdlePeon=war3mapImported\\Peon.blp\nDefeatMusic=Lost.mp3\n";
        _map.Put("war3mapSkin.txt", "[CustomSkin]\nIdlePeon=war3mapImported\\Peon.blp\n");
        Assert.Single(_map.Map.Part<MapSettingsPart>().FileUses());
        MapStore.Open(_map.Location).Write([("war3mapSkin.txt", Theirs.Select(letter => (byte)letter).ToArray())]);

        Move();

        Assert.False(_map.Map.State().Dirty);
        Assert.Equal(@"war3mapImported\Peon.blp", Assert.Single(_map.Map.Part<MapSettingsPart>().FileUses()).File);
        _map.Save();
        Assert.Equal(Theirs, _map.Text("war3mapSkin.txt"));
    }

    [Fact]
    public void A_file_that_is_no_text_stays_as_another_program_has_it()
    {
        byte[] theirs = [.. "[Misc]\r\nMaxHeroLevel=9"u8, 0xFF];
        _map.Put("war3mapMisc.txt", [.. "[Misc]\r\nMaxHeroLevel="u8, 0xFF, 0xFE]);
        _map.Set(SettingSheet.Preferences, "SkyModel", "4");
        MapStore.Open(_map.Location).Write([("war3mapMisc.txt", theirs)]);

        _map.Save();

        Assert.Equal(theirs, MapStore.Open(_map.Location).Read("war3mapMisc.txt"));
        Assert.Equal("4", _map.Field(SettingSheet.Preferences, "SkyModel").Value);
    }

    [Fact]
    public void A_picture_that_moves_takes_its_path_along()
    {
        _map.Set(SettingSheet.Interface, "IdlePeon", @"war3mapImported\Peon.blp");

        Move();

        Assert.Equal(@"Icons\Worker.blp", _map.Field(SettingSheet.Interface, "IdlePeon").Value);
        var use = Assert.Single(_map.Map.Part<MapSettingsPart>().FileUses());
        Assert.Equal((@"Icons\Worker.blp", "war3mapSkin.txt", "General - Icon - Idle Worker", true), (use.File, use.Name, use.Field, use.Follows));
    }

    [InstallFact]
    public void Constants_take_the_mark_of_a_melee_map()
    {
        using var map = new SettingsMap(install: true);
        map.Set(SettingSheet.Constants, "MaxHeroLevel", "5");
        Assert.Equal("The map is no longer a melee map. It has custom gameplay constants.", map.Save());

        map.Sheets.Reset(SettingSheet.Constants);
        Assert.Equal("The map counts as a melee map now.", map.Save());
    }

    [InstallFact]
    public void The_standard_values_are_those_of_the_maps_data_set()
    {
        using var map = new SettingsMap(install: true);
        Assert.Equal("1", map.Field(SettingSheet.Constants, "GlobalExperience").Value);

        map.Set(SettingSheet.Options, "dataSet", "1");
        map.Set(SettingSheet.Options, "dataVersion", "0");
        Assert.Equal("0", map.Field(SettingSheet.Constants, "GlobalExperience").Base);
        Assert.Equal(233, map.Sheets.View(SettingSheet.Constants).Fields.Count);
        Assert.Equal(876, map.Sheets.View(SettingSheet.Interface).Fields.Count);
        Assert.Equal(32, map.Sheets.View(SettingSheet.PostProcessing).Fields.Count);
    }

    // Has the files follow a picture that gets another path.
    private void Move()
    {
        var part = _map.Map.Part<MapSettingsPart>();
        var files = new FileChanges(new Dictionary<string, string> { [@"war3mapImported\Peon.blp"] = @"Icons\Worker.blp" }, []);
        _map.Map.Do(part, edit => part.FollowFiles(edit, files));
    }

    private static string Another(FieldView field) => field switch
    {
        { Type: FieldType.Bool } => field.Value == "1" ? "0" : "1",
        { Type: FieldType.Choice } => "1",
        { Type: FieldType.ObjectList } => "hfoo",
        { Meta: { } meta } when SettingValues.IsNumbers(meta) => "7,8,9",
        { Type: FieldType.Int } => field.Value == "12" ? "11" : "12",
        { Type: FieldType.Float } => "0.25",
        _ => $"Other {field.Id}",
    };
}
