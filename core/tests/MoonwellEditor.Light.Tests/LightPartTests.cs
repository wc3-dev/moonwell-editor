using Moonwell.MapFiles;
using War3Net.Build.Extensions;
using War3Net.Build.Import;

namespace MoonwellEditor.Light.Tests;

public sealed class LightPartTests : IDisposable
{
    private const string Terrain = "079d2a69-355a-4d2d-ba0a-fe2ce2e17f10.mdl";
    private const string Units = "d02387a5-99c4-44ae-8a9e-2b9b8c130bea.mdl";

    private static readonly LightPlace TerrainColor = Place(LightQuality.Color);

    private TempMap _files = TempMap.Of("we-lights");

    [Fact]
    public void World_Editors_lights_are_read_and_nothing_of_them_is_written_again()
    {
        var (map, light) = Open();

        var shown = light.Shown(GraphicsMode.De);

        Assert.True(shown.Terrain.Own);
        Assert.True(shown.Units.Own);
        Assert.Empty(shown.Terrain.Problem);
        var lamp = Assert.Single(shown.Terrain.Lamps);
        Assert.Equal(Enum.GetValues<LightQuality>(), lamp.Values.Select(value => value.Quality));
        Assert.Equal(11, lamp.Values[(int)LightQuality.Color].Points.Count);
        Assert.Equal([0.298039f, 0.513726f, 1f], lamp.Values[(int)LightQuality.Color].Points[0].Value);
        Assert.Null(lamp.Values[(int)LightQuality.Color].Line);
        Assert.Single(lamp.Values[(int)LightQuality.AmbientIntensity].Points);
        Assert.Equal(97, lamp.Values[(int)LightQuality.Direction].Line!.Count);
        Assert.Equal(Fixtures.Bytes($"we-lights/{Units}"), light.Models.Units);

        // An edit that is taken back leaves every file as it was.
        light.Turn(LightKind.Units, false, GraphicsMode.De);
        map.Undo();
        Assert.False(map.State().Dirty);
        Assert.Empty(map.Save().Written);
    }

    [Fact]
    public void A_light_that_is_turned_off_keeps_its_path_and_leaves_the_list_of_imports()
    {
        var (map, light) = Open();

        light.Turn(LightKind.Terrain, false, GraphicsMode.De);

        Assert.Null(light.Models.Terrain);
        Assert.Equal(1, map.State().Parts["light"].Changes);
        map.Save();
        var file = LightFile.Read(Saved(LightFile.FileName));
        Assert.Equal((false, Terrain), (file.TerrainCustomLightOn, file.TerrainModelPath)); // as World Editor writes it
        Assert.Equal((true, Units), (file.UnitCustomLightOn, file.UnitModelPath));
        Assert.Equal([Units], Imports());

        // On again it is what it was, also when the map was opened anew.
        (map, light) = Open();
        light.Turn(LightKind.Terrain, true, GraphicsMode.De);
        map.Save();
        Assert.Equal(Fixtures.Bytes("we-lights/war3map.w3l"), Saved(LightFile.FileName));
        Assert.Equal([Units, Terrain], Imports());
        Assert.Equal(Fixtures.Bytes($"we-lights/{Terrain}"), Saved(Terrain));
    }

    [Fact]
    public void An_enabled_light_without_a_path_is_not_added_to_the_list_of_imports()
    {
        var file = LightFile.Read(Fixtures.Bytes("we-lights/war3map.w3l"));
        Assert.True(file.TerrainCustomLightOn);
        file.TerrainModelPath = "";
        Put(LightFile.FileName, file.ToBytes());

        var (map, light) = Open();
        light.Turn(LightKind.Units, false, GraphicsMode.De);
        map.Save();

        Assert.DoesNotContain("", Imports());
    }

    // An archive can have a file by such a name, and a light that is off names it all the same.
    [Theory]
    [InlineData("a:b.mdl")]
    [InlineData("con.mdl")]
    public void A_light_that_is_named_as_no_file_of_a_folder_can_be_gets_another_name(string name)
    {
        var file = LightFile.Read(Fixtures.Bytes("we-lights/war3map.w3l"));
        (file.TerrainCustomLightValue, file.TerrainModelPath) = (0, name);
        Put(LightFile.FileName, file.ToBytes());
        var (map, light) = Open();

        light.Use(LightKind.Terrain, Fixtures.Bytes("we-lights/classic.mdl"));
        map.Save();

        Assert.False(map.State().Dirty);
        var path = LightFile.Read(Saved(LightFile.FileName)).TerrainModelPath;
        Assert.NotEqual(name, path);
        Assert.Equal(Fixtures.Bytes("we-lights/classic.mdl"), Saved(path));
    }

    [Fact]
    public void One_drag_of_a_point_is_one_edit_and_only_that_line_of_the_model_changes()
    {
        var (map, light) = Open();

        foreach (var hour in new[] { 12.5f, 13f, 13.5f })
        {
            LightEdits.Set(light, new SetLightPointArgs(LightKind.Terrain, 0, LightQuality.Color, 5, hour, Trail: 1));
        }

        map.Save();
        var (before, after) = (Lines(Fixtures.Bytes($"we-lights/{Terrain}")), Lines(Saved(Terrain)));
        Assert.Equal(before.Length, after.Length);
        Assert.Equal("37117", Assert.Single(after.Except(before)).Trim().Split(':')[0]); // 3367 + 13.5 / 24 * 60000
        Assert.Equal(Fixtures.Bytes("we-lights/war3map.w3l"), Saved(LightFile.FileName));

        map.Undo();
        Assert.Equal(Fixtures.Bytes($"we-lights/{Terrain}"), light.Models.Terrain);
        Assert.False(map.State().CanUndo);
    }

    [Fact]
    public void Points_are_added_changed_and_taken_away()
    {
        var (_, light) = Open();
        LightTimeline Color() => light.Shown(GraphicsMode.De).Terrain.Lamps[0].Values[(int)LightQuality.Color];
        var count = Color().Points.Count;

        var at = LightEdits.Add(light, new AddLightPointArgs(LightKind.Terrain, 0, LightQuality.Color, 18));
        LightEdits.Set(light, new SetLightPointArgs(LightKind.Terrain, 0, LightQuality.Color, at, Value: [1, 0, 0]));

        Assert.Equal(count + 1, Color().Points.Count);
        Assert.Equal([1f, 0f, 0f], Color().Points[at].Value);
        var evening = DayLights.At(light.Models.Terrain!, 18, sky: true)!.Color;
        Assert.True(evening[0] > 0.5f && evening[1] == 0 && evening[2] == 0);

        LightEdits.Remove(light, new RemoveLightPointArgs(LightKind.Terrain, 0, LightQuality.Color, at));
        Assert.Equal(count, Color().Points.Count);
        Assert.Equal(LightError.FirstPoint, Refused(() => LightEdits.Remove(light, new RemoveLightPointArgs(LightKind.Terrain, 0, LightQuality.Color, 0))));
        Assert.Equal(LightError.NoPoint, Refused(() => LightEdits.Remove(light, new RemoveLightPointArgs(LightKind.Terrain, 0, LightQuality.Color, 99))));
        Assert.Equal(LightError.NoPoint, Refused(() => LightEdits.Add(light, new AddLightPointArgs(LightKind.Terrain, 7, LightQuality.Color, 3))));

        LightEdits.Hold(light, new HoldLightArgs(LightKind.Terrain, 0, LightQuality.Color, 0));
        Assert.Equal([0.298039f, 0.513726f, 1f], Assert.Single(Color().Points).Value);
    }

    [Fact]
    public void A_light_that_was_both_in_World_Editor_is_two_once_they_differ()
    {
        var both = LightFile.Read(Fixtures.Bytes("we-lights/war3map.w3l"));
        both.SingleLightValue = 1;
        Put(LightFile.FileName, both.ToBytes());
        Put(Terrain, Fixtures.Bytes($"we-lights/{Units}"));
        var (map, light) = Open();

        light.Edit(TerrainColor, (model, value) => Timelines.Set(model, value, 1, 4, null));
        map.Save();
        Assert.False(LightFile.Read(Saved(LightFile.FileName)).SingleLightOn);

        light.Copy(LightKind.Terrain);
        Assert.Equal(light.Models.Terrain, light.Models.Units);
        map.Save();
        Assert.Equal(Saved(Terrain), Saved(Units));
    }

    [Fact]
    public void A_map_without_lights_gets_its_first_from_a_file()
    {
        _files.Dispose();
        _files = TempMap.Of(null);
        var (map, light) = Open();
        Assert.Equal(OwnLights.None, light.Models);
        Assert.Equal(LightError.Off, Refused(() => light.Copy(LightKind.Units)));

        light.Use(LightKind.Units, LightFiles.Read(Fixtures.PathOf("we-lights/exported.mdx")));
        map.Save();

        var file = LightFile.Read(Saved(LightFile.FileName));
        Assert.Equal((true, false), (file.UnitCustomLightOn, file.TerrainCustomLightOn));
        Assert.EndsWith(".mdl", file.UnitModelPath);
        Assert.Equal([file.UnitModelPath], Imports());
        var model = LightModel.Read(Saved(file.UnitModelPath));
        Assert.Equal(LightModelFormat.Mdl, model.Format);

        // Turned off before a save, there is nothing left of one.
        map.Undo();
        Assert.Equal(OwnLights.None, light.Models);
    }

    [Theory]
    [InlineData(@"war3mapImported\shared.mdl")]
    [InlineData("war3mapImported/shared.mdl")]
    public void A_model_in_a_folder_stays_in_the_list_of_imports(string path)
    {
        const string Shared = @"war3mapImported\shared.mdl";
        Directory.CreateDirectory(Path.Combine(_files.Folder, "war3mapImported"));
        Put(Shared, Fixtures.Bytes("we-lights/classic.mdl"));
        var file = LightFile.Read(Saved(LightFile.FileName));
        file.TerrainModelPath = path;
        Put(LightFile.FileName, file.ToBytes());
        Put(ImportList.FileName, ImportList.With(Saved(ImportList.FileName), Shared, ImportedFileFlags.UNK1 | ImportedFileFlags.UNK2)!);
        var (map, light) = Open();
        Assert.Empty(light.Shown(GraphicsMode.De).Terrain.Problem);

        light.Turn(LightKind.Units, false, GraphicsMode.De);
        map.Save();
        Assert.Contains(Shared, Imports());

        light.Use(LightKind.Terrain, Fixtures.Bytes($"we-lights/{Terrain}"));
        map.Save();

        Assert.Contains(Shared, Imports());
        Assert.Equal(Fixtures.Bytes("we-lights/classic.mdl"), Saved(Shared));
    }

    [Fact]
    public void An_export_can_be_imported_again_in_both_forms()
    {
        var (_, light) = Open();
        var model = light.ModelNow(LightKind.Terrain, GraphicsMode.De);

        foreach (var name in new[] { "light.mdl", "light.mdx" })
        {
            var path = LightFiles.Write(Path.Combine(_files.Folder, name), model);
            var again = DayLights.At(LightFiles.Read(path), 18, sky: true)!;
            var before = DayLights.At(light.Models.Terrain!, 18, sky: true)!;
            Assert.Equal(before.Toward, again.Toward);
            Assert.Equal(before.Color, again.Color);
            Assert.Equal((before.Ambient[0], before.Sky), (again.Ambient[0], again.Sky));
        }

        LightEdits.Add(light, new AddLightPointArgs(LightKind.Terrain, 0, LightQuality.ShadowIntensity, 12));
        var changing = light.ModelNow(LightKind.Terrain, GraphicsMode.De);
        Assert.Equal(LightError.NotExported, Refused(() => LightFiles.Write(Path.Combine(_files.Folder, "other.mdx"), changing)));
        Assert.Equal(LightError.NotALight, Refused(() => LightFiles.Read(Path.Combine(_files.Folder, "nothing.mdl"))));
        Assert.Equal(LightError.NotALight, Refused(() => LightFiles.Read(Path.Combine(_files.Folder, "war3map.w3l"))));
    }

    [Fact]
    public void Lights_that_another_program_changed_meanwhile_are_not_edited()
    {
        var (_, light) = Open();
        _ = light.Models;
        Put(Terrain, Fixtures.Bytes("we-lights/classic.mdl"));

        var refused = Assert.Throws<RefusedException>(() => light.Turn(LightKind.Units, false, GraphicsMode.De));

        Assert.Equal(MapError.ChangedOnDisk, refused.Code);
    }

    [Fact]
    public void Lights_that_cannot_be_read_stay_as_they_are_and_say_so()
    {
        Put(LightFile.FileName, [1, 2, 3]);
        var (_, light) = Open();

        Assert.Contains(LightFile.FileName, light.Shown(GraphicsMode.De).Terrain.Problem);
        Assert.Equal(LightError.LightFile, Refused(() => light.Use(LightKind.Terrain, Fixtures.Bytes("we-lights/classic.mdl"))));

        Put(LightFile.FileName, Fixtures.Bytes("we-lights/war3map.w3l"));
        File.Delete(Path.Combine(_files.Folder, Units));
        (_, light) = Open();
        Assert.Contains(Units, light.Shown(GraphicsMode.De).Units.Problem);
        Assert.Empty(light.Shown(GraphicsMode.De).Units.Lamps);
    }

    [Fact]
    public void World_Editors_points_come_by_their_hours()
    {
        var (_, light) = Open();
        List<float> Hours() => [.. light.Shown(GraphicsMode.De).Units.Lamps[0].Values[(int)LightQuality.Color].Points.Select(point => point.Hour)];

        Assert.Equal(Hours().Order(), Hours());
    }

    [Theory]
    [InlineData(6, 11.5f)] // the later one of the two at 11:06
    [InlineData(12, 21f)] // the last one in time, and the sixth in the file
    public void A_point_goes_to_the_hour_that_it_is_given(int point, float hour)
    {
        var (_, light) = Open();
        LightEdits.Set(light, new SetLightPointArgs(LightKind.Units, 0, LightQuality.Color, point, hour));
        var points = light.Shown(GraphicsMode.De).Units.Lamps[0].Values[(int)LightQuality.Color].Points;
        Assert.Contains(points, each => Math.Abs(each.Hour - hour) < 0.01f);
    }

    [Fact]
    public void The_same_all_day_has_the_value_of_the_point_in_a_line_of_steps()
    {
        var model = System.Text.Encoding.UTF8.GetString(Fixtures.Bytes($"we-lights/{Terrain}")).ReplaceLineEndings("\n");
        var steps = System.Text.Encoding.UTF8.GetBytes(model.Replace("Color 11 {\n\t\tLinear", "Color 11 {\n\t\tDontInterp"));
        var wrong = new List<int>();
        for (var point = 0; point < 11; point++)
        {
            var (_, light) = Open();
            light.Use(LightKind.Terrain, steps);
            LightPoint PointOf(int at) => light.Shown(GraphicsMode.De).Terrain.Lamps[0].Values[(int)LightQuality.Color].Points[at];
            var chosen = PointOf(point);
            LightEdits.Hold(light, new HoldLightArgs(LightKind.Terrain, 0, LightQuality.Color, chosen.Hour));
            if (!PointOf(0).Value.SequenceEqual(chosen.Value))
            {
                wrong.Add(point);
            }
        }

        Assert.Empty(wrong);
    }

    [Fact]
    public void What_a_save_that_failed_part_way_wrote_of_a_new_light_goes_once_that_is_undone()
    {
        _files.Dispose();
        _files = TempMap.Of(null);
        var (map, light) = Open();
        light.Use(LightKind.Terrain, Fixtures.Bytes("we-lights/classic.mdl"));

        // The model is written first.
        HalfSave.Run(map.Store, LightFile.FileName, () => Assert.Throws<RefusedException>(() => map.Save()));
        Assert.Single(Directory.GetFiles(_files.Folder, "*.mdl"));
        map.Undo();
        map.Save();

        Assert.Empty(Directory.GetFiles(_files.Folder, "*.mdl"));
        Assert.False(map.State().Dirty);
    }

    [Fact]
    public void A_light_that_is_the_tilesets_still_is_nothing_when_it_is_turned_off()
    {
        _files.Dispose();
        _files = TempMap.Of(null);
        var (map, light) = Open(new OneLight());

        light.Turn(LightKind.Terrain, true, GraphicsMode.De);
        Assert.True(map.State().Dirty);
        light.Turn(LightKind.Terrain, false, GraphicsMode.De);
        Assert.False(map.State().Dirty);

        light.Turn(LightKind.Terrain, true, GraphicsMode.De);
        LightEdits.Hold(light, new HoldLightArgs(LightKind.Terrain, 0, LightQuality.Color, 12));
        light.Turn(LightKind.Terrain, false, GraphicsMode.De);
        Assert.True(map.State().Dirty);
    }

    [Fact]
    public void A_light_that_is_off_keeps_its_model_when_the_other_one_had_the_same_file()
    {
        var file = LightFile.Read(Saved(LightFile.FileName));
        file.UnitModelPath = Terrain;
        Put(LightFile.FileName, file.ToBytes());
        var (map, light) = Open();
        light.Turn(LightKind.Units, false, GraphicsMode.De);

        light.Edit(TerrainColor, (model, value) => Timelines.Set(model, value, 1, 4, null));
        map.Save();

        file = LightFile.Read(Saved(LightFile.FileName));
        Assert.Equal(Terrain, file.UnitModelPath);
        Assert.Equal(Fixtures.Bytes($"we-lights/{Terrain}"), Saved(Terrain));
        Assert.Equal(light.Models.Terrain, Saved(file.TerrainModelPath));
    }

    [Fact]
    public void A_first_point_later_than_midnight_can_be_taken_away()
    {
        var (_, light) = Open();
        IReadOnlyList<LightPoint> Points() => light.Shown(GraphicsMode.De).Terrain.Lamps[0].Values[(int)LightQuality.Color].Points;
        light.Edit(TerrainColor, (_, value) =>
        {
            value.SetTrack(new LightTrack(value.Track!.Interpolation, null, [.. value.Track.Keys.Skip(1)]));
            return true;
        });
        var second = Points()[1].Hour;

        LightEdits.Remove(light, new RemoveLightPointArgs(LightKind.Terrain, 0, LightQuality.Color, 0));

        Assert.Equal(second, Points()[0].Hour);
    }

    [Theory]
    [InlineData("static ShadowIntensity 0.12,", "static ShadowIntensity ,")]
    [InlineData("static ShadowIntensity 0.12,", "static ShadowIntensity dark,")]
    [InlineData("static ShadowIntensity 0.12,", "static ShadowIntensity nan,")]
    [InlineData("Color 11 {\n\t\tLinear,", "Color 11 {")]
    [InlineData("Color 11 {\n\t\tLinear,", "Color 11 {\n\t\tHermite,")]
    public void A_model_with_a_wrong_value_is_no_light(string right, string wrong)
    {
        var model = System.Text.Encoding.UTF8.GetString(Fixtures.Bytes($"we-lights/{Terrain}")).ReplaceLineEndings("\n");
        Assert.Contains(right, model);

        Assert.NotNull(LightDay.Read(System.Text.Encoding.UTF8.GetBytes(model)));
        Assert.Null(LightDay.Read(System.Text.Encoding.UTF8.GetBytes(model.Replace(right, wrong))));
    }

    [Fact]
    public void A_model_that_another_program_has_is_that_lights_trouble_alone_and_is_read_once_it_can_be()
    {
        OpenMap map;
        LightPart light;
        using (new FileStream(Path.Combine(_files.Folder, Units), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            (map, light) = Open();
            var shown = light.Shown(GraphicsMode.De);
            Assert.Equal((true, "", true), (shown.Terrain.Own, shown.Terrain.Problem, shown.Units.Own));
            Assert.Contains(Units, shown.Units.Problem);
            Assert.Equal(Fixtures.Bytes($"we-lights/{Terrain}"), light.Models.Terrain);
            Assert.True(light.MissedUses);
        }

        var told = 0;
        map.Changed += () => told++;
        Assert.Empty(light.Shown(GraphicsMode.De).Units.Problem);
        Assert.Equal(Fixtures.Bytes($"we-lights/{Units}"), light.Models.Units);
        Assert.Equal((1, false), (told, light.MissedUses));
    }

    [Fact]
    public void The_file_that_names_the_lights_is_read_once_another_program_lets_go_of_it()
    {
        LightPart light;
        using (new FileStream(Path.Combine(_files.Folder, LightFile.FileName), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            (_, light) = Open();
            Assert.Contains(LightFile.FileName, light.Shown(GraphicsMode.De).Terrain.Problem);
        }

        Assert.Equal((true, ""), (light.Shown(GraphicsMode.De).Terrain.Own, light.Shown(GraphicsMode.De).Terrain.Problem));
        light.Turn(LightKind.Units, false, GraphicsMode.De);
    }

    [Fact]
    public void A_damaged_model_is_never_written_over()
    {
        var archive = Path.Combine(_files.Root, "Lights.w3x");
        MapCopy.Archive(MapStore.Open(_files.Map), [], archive);
        DamagedFile.In(archive, Units);
        var stored = DamagedFile.Stored(archive, Units);
        var map = new OpenMap(MapStore.Open(archive), map => [map.Strings, new LightPart(map, new OneLight())]);
        var light = map.Part<LightPart>();
        Assert.True(light.Shown(GraphicsMode.De).Terrain.Own);
        Assert.Contains(Units, light.Shown(GraphicsMode.De).Units.Problem);

        light.Edit(TerrainColor, (model, value) => Timelines.Set(model, value, 1, 4, null));
        light.Copy(LightKind.Terrain);
        map.Save();

        Assert.Equal(stored, DamagedFile.Stored(archive, Units));
        var named = LightFile.Read(map.Store.Read(LightFile.FileName)!);
        Assert.Equal(Terrain, named.TerrainModelPath);
        Assert.NotEqual(Units, named.UnitModelPath);
        Assert.Equal(light.Models.Terrain, map.Store.Read(named.UnitModelPath));
    }

    // A map from elsewhere can have a binary model, and a file can be given such a name.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_light_is_written_as_text_under_a_name_for_that(bool binary)
    {
        const string Sun = "sun.mdx";
        var had = Fixtures.Bytes(binary ? "we-lights/exported.mdx" : $"we-lights/{Terrain}");
        Put(Sun, had);
        var file = LightFile.Read(Saved(LightFile.FileName));
        file.TerrainModelPath = Sun;
        Put(LightFile.FileName, file.ToBytes());
        var (map, light) = Open();

        // The other light has a file for text already.
        light.Copy(LightKind.Terrain);
        map.Save();
        file = LightFile.Read(Saved(LightFile.FileName));
        Assert.Equal((Sun, Units), (file.TerrainModelPath, file.UnitModelPath));
        Assert.Equal(had, Saved(Sun));
        IsText(Units);

        // On again it is what it was.
        light.Turn(LightKind.Terrain, false, GraphicsMode.De);
        light.Turn(LightKind.Terrain, true, GraphicsMode.De);
        Assert.Equal(had, light.Models.Terrain);

        LightEdits.Add(light, new AddLightPointArgs(LightKind.Terrain, 0, LightQuality.ShadowIntensity, 5));
        map.Save();
        var path = LightFile.Read(Saved(LightFile.FileName)).TerrainModelPath;
        Assert.EndsWith(".mdl", path);
        IsText(path);
        Assert.Equal(had, Saved(Sun));

        light.Use(LightKind.Terrain, Fixtures.Bytes("we-lights/classic.mdl"));
        map.Save();
        Assert.Equal(Fixtures.Bytes("we-lights/classic.mdl"), Saved(path));

        void IsText(string name) => Assert.Equal(LightModelFormat.Mdl, LightModel.Read(Saved(name)).Format);
    }

    [InstallFact]
    public void A_light_starts_from_the_one_that_lit_the_map()
    {
        _files.Dispose();
        _files = TempMap.Of(null);
        Put("war3map.w3i", Fixtures.Bytes("map-info/war3map.w3i"));
        foreach (var mode in Enum.GetValues<GraphicsMode>())
        {
            var (_, light) = Open(TestGame.Files);
            var before = DayLights.Read("L", TestGame.Files, mode, hour: 18);

            light.Turn(LightKind.Terrain, true, mode);
            light.Turn(LightKind.Units, true, mode);

            var after = DayLights.Read("L", TestGame.Files, mode, hour: 18, own: light.Models);
            foreach (var (one, other) in new[] { (before.Terrain, after.Terrain), (before.Units, after.Units) })
            {
                Near(one.Toward, other.Toward);
                Near(one.Color, other.Color);
                Near(one.Ambient, other.Ambient);
                Assert.Equal(one.Sky, other.Sky, 0.001f);
            }
        }
    }

    [InstallFact]
    public void The_games_different_lights_are_offered_by_their_names()
    {
        var names = DayLights.StockLights(TestGame.Files, GraphicsMode.De).Select(light => light.Name);

        Assert.Equal(["Ashenvale", "Dalaran", "Dungeon", "Felwood", "Lordaeron", "Underground"], names);
    }

    public void Dispose() => _files.Dispose();

    private static LightPlace Place(LightQuality quality) => new AddLightPointArgs(LightKind.Terrain, 0, quality, 0);

    private static LightError Refused(Action edit) => (LightError)Assert.Throws<RefusedException>(edit).Code;

    private static string[] Lines(byte[] model) => System.Text.Encoding.UTF8.GetString(model).Split('\n');

    private static void Near(float[] expected, float[] actual) =>
        Assert.All(expected.Zip(actual), pair => Assert.Equal(pair.First, pair.Second, 0.001f));

    private (OpenMap Map, LightPart Light) Open(IGameFiles? game = null)
    {
        var map = new OpenMap(MapStore.Open(_files.Map), map => [map.Strings, new LightPart(map, game ?? new NoGameFiles())]);
        return (map, map.Part<LightPart>());
    }

    private void Put(string name, byte[] bytes) => File.WriteAllBytes(Path.Combine(_files.Folder, name), bytes);

    private byte[] Saved(string name) => File.ReadAllBytes(Path.Combine(_files.Folder, name));

    private List<string> Imports()
    {
        using var reader = new BinaryReader(new MemoryStream(Saved(ImportList.FileName)));
        return [.. reader.ReadImportedFiles().Files.Select(file => file.FullPath)];
    }

    // A game with one light, which every tileset has.
    private sealed class OneLight : IGameFiles
    {
        public byte[]? File(string path, GraphicsMode mode, string? tileset = null) => path == DayLights.DataFile
            ? System.Text.Encoding.UTF8.GetBytes("[TerrainLights]\nL=\"one.mdl\"\n")
            : Fixtures.Bytes("we-lights/classic.mdl");

        public bool Has(string path, GraphicsMode mode, string? tileset = null) => true;

        public bool IsMaps(string path) => false;

        public IReadOnlyList<string> List(string folder, string extension, GraphicsMode mode) => [];

        public IReadOnlyList<Moonwell.GameData.MetaRow>? Table(string path) => null;
    }
}
