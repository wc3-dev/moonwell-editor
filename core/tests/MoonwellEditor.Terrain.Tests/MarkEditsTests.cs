using System.Text;
using MoonwellEditor.Bridge;
using War3Net.Build.Audio;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;

namespace MoonwellEditor.Terrain.Tests;

public sealed class MarkEditsTests
{
    [InstallFact]
    public void Regions_are_drawn_on_the_grid_renamed_and_removed_each_as_one_edit()
    {
        using var map = new EditedMap(InstallMaps.WarChasers);
        var drawn = new DrawnMap(map.Terrain, GraphicsMode.Sd);
        RegionMark Region(int number) => RegionMark.Of(map.State.Regions).Single(region => region.Number == number);
        int Set(SetRegionArgs args) => map.Do(edit => MarkEdits.Set(edit, args));
        TerrainError Refused(SetRegionArgs args) => (TerrainError)Assert.Throws<RefusedException>(() => Set(args)).Code;
        var count = map.State.Regions.All.Count;

        var number = Set(new SetRegionArgs(Left: 300, Bottom: 140, Right: 10, Top: 20));

        var region = Region(number);
        Assert.Equal(count + 1, number);
        Assert.Equal(("Region 000", 0f, 32f, 288f, 128f), (region.Name, region.Left, region.Bottom, region.Right, region.Top));
        Assert.Equal("gg_rct_Region_000", region.Ref);
        Assert.NotNull(drawn.Follow().Regions);
        drawn.AssertWhole();
        Set(new SetRegionArgs(number, Right: 512, Top: 512, Name: "Spawn Point"));
        Assert.Equal(("Spawn Point", 512f, 0f), (Region(number).Name, Region(number).Right, Region(number).Left));
        Assert.Equal(TerrainError.MarkName, Refused(new SetRegionArgs(number, Name: Region(1).Name)));
        Assert.Equal(TerrainError.MarkName, Refused(new SetRegionArgs(number, Name: " ")));
        Assert.Equal(TerrainError.BadSize, Refused(new SetRegionArgs(Left: 0, Bottom: 0, Right: 10, Top: 10)));
        Assert.Equal(TerrainError.BadSize, Refused(new SetRegionArgs()));
        Assert.Equal(TerrainError.NoMark, Refused(new SetRegionArgs(999, Name: "Nowhere")));

        Assert.Equal(["war3map.w3r"], map.Map.Save().Written);
        Assert.Contains(map.Saved("war3map.w3r", reader => reader.ReadMapRegions()).Regions, saved => saved.Name == "Spawn Point");
        map.Do(edit => MarkEdits.Remove(edit, new MarksArgs([number], [])));
        Assert.Equal(count, map.State.Regions.All.Count);
        Assert.True(map.Map.Undo());
        Assert.Equal("Spawn Point", Region(number).Name);
        Assert.True(map.Map.Undo());
        Assert.Equal("Region 000", Region(number).Name);
        Assert.Equal("Region 001", Region(Set(new SetRegionArgs(Left: 0, Bottom: 0, Right: 64, Top: 64))).Name);
        drawn.Follow();
        drawn.AssertWhole();
    }

    [Fact]
    public void Several_regions_move_equally_far_and_get_a_colour_in_one_edit()
    {
        using var map = Small();
        RegionMark Region(int number) => RegionMark.Of(map.Terrain.State.Regions).Single(region => region.Number == number);
        (float, float, float, float) Edges(int number) => Region(number) is var at ? (at.Left, at.Bottom, at.Right, at.Top) : default;
        var one = map.Terrain.Do(edit => MarkEdits.Set(edit, new SetRegionArgs(Left: 0, Bottom: 0, Right: 64, Top: 64)));
        var two = map.Terrain.Do(edit => MarkEdits.Set(edit, new SetRegionArgs(Left: 96, Bottom: 0, Right: 192, Top: 64, Color: 0x123456)));

        // Half a cell more than one to the right would be rounded one way for some edges and the other for the rest.
        map.Terrain.Do(edit => MarkEdits.Set(edit, new SetRegionsArgs([one, two], X: 48, Y: -32)));
        Assert.Equal(((64f, -32f, 128f, 32f), (160f, -32f, 256f, 32f)), (Edges(one), Edges(two)));
        Assert.Equal(0x123456, Region(two).Color);

        map.Terrain.Do(edit => MarkEdits.Set(edit, new SetRegionsArgs([one, two], Color: 0xABCDEF)));
        Assert.Equal((0xABCDEF, 0xABCDEF, 64f), (Region(one).Color, Region(two).Color, Region(one).Left));

        var refused = Assert.Throws<RefusedException>(
            () => map.Terrain.Do(edit => MarkEdits.Set(edit, new SetRegionsArgs([one, 999], X: 32))));
        Assert.Equal((TerrainError.NoMark, 64f), ((TerrainError)refused.Code, Region(one).Left));
        Assert.True(map.Map.Undo());
        Assert.True(map.Map.Undo());
        Assert.Equal((0f, 96f, 0x123456), (Region(one).Left, Region(two).Left, Region(two).Color));
    }

    // The triggers know both by the same name.
    [Theory]
    [InlineData("Region 000")]
    [InlineData("Region_000")]
    [InlineData("Region-000")]
    public void A_region_is_drawn_beside_one_with_the_default_name(string name)
    {
        using var map = Small();
        map.Terrain.Do(edit => MarkEdits.Set(edit, new SetRegionArgs(Left: 0, Bottom: 0, Right: 64, Top: 64, Name: name)));

        map.Terrain.Do(edit => MarkEdits.Set(edit, new SetRegionArgs(Left: 128, Bottom: 0, Right: 192, Top: 64)));

        Assert.Equal("Region 001", RegionMark.Of(map.Terrain.State.Regions)[^1].Name);
    }

    [Theory]
    [InlineData("Camera 001")]
    [InlineData("Camera_001")]
    public void A_camera_is_made_beside_one_with_the_default_name(string name)
    {
        using var map = Small();
        map.Terrain.Do(edit => MarkEdits.Set(edit, new SetCameraArgs(X: 0, Y: 0, Name: name)));

        map.Terrain.Do(edit => MarkEdits.Set(edit, new SetCameraArgs(X: 64, Y: 0)));

        Assert.Equal("Camera 002", map.Terrain.State.Cameras.All.Values.Last().Name);
    }

    [InstallFact]
    public void Another_part_of_the_map_sees_the_regions_as_they_are_before_a_save()
    {
        using var map = new EditedMap(InstallMaps.WarChasers);
        string[] Names()
        {
            using var reader = new BinaryReader(new MemoryStream(map.Map.Now("war3map.w3r")!));
            return [.. reader.ReadMapRegions().Regions.Select(region => region.Name)];
        }

        var before = Names();
        map.Do(edit => MarkEdits.Set(edit, new SetRegionArgs(Left: 0, Bottom: 0, Right: 64, Top: 64, Name: "Drawn Here")));
        Assert.Equal([.. before, "Drawn Here"], Names());
        Assert.Null(map.Terrain.Now("war3map.w3c"));

        map.Map.Undo();
        Assert.Equal(before, Names());
        map.Map.Redo();
        map.Map.Save();
        Assert.Null(map.Terrain.Now("war3map.w3r"));
        Assert.Equal([.. before, "Drawn Here"], Names());
    }

    [InstallFact]
    public void A_region_has_a_colour_a_weather_and_a_sound()
    {
        using var map = new EditedMap(InstallMaps.WarChasers);
        int Set(SetRegionArgs args) => map.Do(edit => MarkEdits.Set(edit, args));
        var weathers = map.State.Types.Weathers();
        Assert.Contains(weathers, weather => weather is { Id: "RAhr", Name: "Ashenvale Rain (Heavy)" });
        Assert.All(["RAhs", "RAls", "RLhs", "RLls"], rain => Assert.Contains(weathers, weather => weather.Id == rain));
        Assert.Equal(
            TerrainError.NoType,
            Assert.Throws<RefusedException>(() => Set(new SetRegionArgs(1, Weather: "RAxx"))).Code);
        var sounds = map.Terrain.Sounds();
        Assert.All(sounds, sound => Assert.StartsWith("gg_snd_", sound));
        Assert.NotEmpty(sounds);

        Set(new SetRegionArgs(1, Color: 0x102030, Weather: "RAls", Sound: sounds[0]));

        map.Map.Save();
        var saved = RegionMark.Of(new Numbered<War3Net.Build.Environment.Region>(
            map.Saved("war3map.w3r", reader => reader.ReadMapRegions()).Regions))[0];
        Assert.Equal((0x102030, "RAls", sounds[0]), (saved.Color, saved.Weather, saved.Sound));
        Set(new SetRegionArgs(1, Weather: "", Sound: ""));
        Assert.Equal(("", ""), (RegionMark.Of(map.State.Regions)[0].Weather, RegionMark.Of(map.State.Regions)[0].Sound));
    }

    [InstallFact]
    public void A_region_is_offered_the_maps_sounds_but_not_its_music()
    {
        using var made = new MadeMap(TestGame.Export);
        var sounds = new MapSounds(MapSoundsFormatVersion.v1)
        {
            Sounds =
            {
                new Sound { Name = "gg_snd_Wind", FilePath = @"Sound\Ambient\Wind.wav", EaxSetting = "", Flags = SoundFlags.Looping | SoundFlags.Is3DSound },
                new Sound { Name = "gg_snd_War", FilePath = @"Sound\Music\War.mp3", EaxSetting = "", Flags = SoundFlags.Music },
            },
        };
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write(sounds);
        }

        made.Put(MapSounds.FileName, stream.ToArray());

        Assert.Equal(["gg_snd_Wind"], made.Terrain.Sounds());
    }

    // As one that a later World Editor writes in another format, or a damaged one.
    [Fact]
    public void A_sound_file_that_cannot_be_read_has_no_sounds()
    {
        var sounds = new MapSounds(MapSoundsFormatVersion.v1)
        {
            Sounds = { new Sound { Name = "gg_snd_Wind", FilePath = @"Sound\Ambient\Wind.wav", EaxSetting = "" } },
        };
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(sounds);
        }

        var file = stream.ToArray();
        using var map = Small();
        map.Put(MapSounds.FileName, file);
        Assert.Equal(["gg_snd_Wind"], map.Terrain.Sounds());

        foreach (byte version in new byte[] { 4, 255 })
        {
            file[0] = version;
            map.Put(MapSounds.FileName, file);
            Assert.Empty(map.Terrain.Sounds());
        }
    }

    // Another program can have written such a name or sound. The rest of the region can be changed, also when the page sends both as
    // they are.
    [Fact]
    public void A_region_keeps_an_odd_name_and_sound_it_has_and_gets_no_other()
    {
        using var map = new MadeMap(TestGame.Export) { GameFiles = new NoGameFiles() };
        map.Put(new MapRegions(MapRegionsFormatVersion.v5)
        {
            Regions = { new Region { Name = "Camp\nTwo", Right = 64, Top = 64, AmbientSound = "gg_snd_Gone" } },
        });
        void Set(SetRegionArgs args) => map.Terrain.Do(edit => { MarkEdits.Set(edit, args); });
        TerrainError Refused(Action act) => (TerrainError)Assert.Throws<RefusedException>(act).Code;

        Set(new SetRegionArgs(1, Right: 512));
        Set(new SetRegionArgs(1, Top: 512, Name: "Camp\nTwo", Sound: "gg_snd_Gone"));

        Assert.Equal((512f, 512f), (map.Terrain.State.Regions.Find(1)!.Right, map.Terrain.State.Regions.Find(1)!.Top));
        Assert.Equal(TerrainError.MarkName, Refused(() => Set(new SetRegionArgs(1, Name: "Camp\nThree"))));
        Assert.Equal(TerrainError.NoType, Refused(() => Set(new SetRegionArgs(1, Sound: "gg_snd_Other"))));
        Set(new SetRegionArgs(1, Name: "Camp", Sound: ""));
        Assert.Equal(TerrainError.NoType, Refused(() => Set(new SetRegionArgs(1, Sound: "gg_snd_Gone"))));
    }

    [Theory]
    [InlineData("Camp\0")]
    [InlineData("Camp\r\nTwo")]
    [InlineData("Camp\tTwo")]
    public void A_new_name_is_one_line_of_text(string name)
    {
        using var map = Small();
        var tables = MapTables.Of(map.Terrain.State.Info);
        void Refused(Action<TerrainEdit> make) =>
            Assert.Equal(TerrainError.MarkName, Assert.Throws<RefusedException>(() => map.Terrain.Do(make)).Code);

        Refused(edit => { MarkEdits.Set(edit, new SetRegionArgs(Left: 0, Bottom: 0, Right: 64, Top: 64, Name: name)); });
        Refused(edit => { MarkEdits.Set(edit, new SetCameraArgs(X: 0, Y: 0, Name: name)); });
        Refused(edit => MapTables.Set(edit, tables with { Items = [new ItemTable(0, name, [])] }));
        Refused(edit => MapTables.Set(edit, tables with { Groups = [new RandomGroup(0, name, [], [])] }));

        Assert.False(map.Map.State().Dirty);
    }

    [InstallFact]
    public void A_camera_is_made_aimed_and_removed()
    {
        using var map = new EditedMap(InstallMaps.WarChasers);
        CameraMark Camera(int number) => CameraMark.Of(map.State.Cameras).Single(camera => camera.Number == number);
        int Set(SetCameraArgs args) => map.Do(edit => MarkEdits.Set(edit, args));
        var count = map.State.Cameras.All.Count;

        var number = Set(new SetCameraArgs(X: 100, Y: 200, Rotation: 90, AngleOfAttack: 304, Distance: 1650));

        var camera = Camera(number);
        Assert.Equal(count + 1, number);
        Assert.Equal(("Camera 001", 100f, 200f, 90f), (camera.Name, camera.X, camera.Y, camera.Rotation));
        Assert.Equal((304f, 1650f, 70f), (camera.AngleOfAttack, camera.Distance, camera.FieldOfView));
        Set(new SetCameraArgs(number, X: 300, Rotation: -90, Distance: 20, FieldOfView: 200, Name: "Intro"));
        camera = Camera(number);
        Assert.Equal(("Intro", 300f, 200f, 270f), (camera.Name, camera.X, camera.Y, camera.Rotation));
        Assert.Equal((304f, 100f, 179f), (camera.AngleOfAttack, camera.Distance, camera.FieldOfView));
        Assert.Equal("gg_cam_Intro", camera.Ref);

        map.Do(edit => MarkEdits.Remove(edit, new MarksArgs([], [number])));
        Assert.Equal(count, map.State.Cameras.All.Count);
        for (var step = 0; step < 3; step++)
        {
            Assert.True(map.Map.Undo());
        }

        Assert.Equal(count, map.State.Cameras.All.Count);
        Assert.False(map.Dirty);
    }

    [Fact]
    public void A_name_that_is_no_UTF8_stays_when_another_region_is_edited()
    {
        using var made = new MadeMap(TestGame.Export) { GameFiles = new NoGameFiles() };
        made.Put(Grids.Flat(33, 33));
        made.Put(new MapRegions(MapRegionsFormatVersion.v5)
        {
            Regions =
            {
                new Region { Name = "S?dost", CreationNumber = 0, Right = 512, Top = 512, AmbientSound = "" },
                new Region { Name = "Other", CreationNumber = 1, Right = 512, Top = 512, AmbientSound = "" },
            },
        });
        var path = Path.Combine(made.Folder, MapRegions.FileName);
        File.WriteAllBytes(path, [.. File.ReadAllBytes(path).Select(letter => letter == '?' ? (byte)0xFC : letter)]);

        var refused = Assert.Throws<RefusedException>(() => made.Terrain.Do(edit => MarkEdits.Set(edit, new SetRegionArgs(2, Color: 0x00FF00))));
        made.Terrain.Do(edit => MarkEdits.Set(edit, new SetCameraArgs(X: 100, Y: 200)));
        made.Map.Save();

        Assert.Equal(TerrainError.TerrainFile, refused.Code);
        Assert.Contains("S\u00FCdost", Encoding.Latin1.GetString(File.ReadAllBytes(path)));
    }

    [Theory]
    [InlineData(16, 48)]
    [InlineData(48, 80)]
    [InlineData(40, 170)]
    public void A_region_off_the_grid_keeps_its_size_when_it_moves(float low, float high)
    {
        using var map = new MadeMap(TestGame.Export) { GameFiles = new NoGameFiles() };
        map.Put(Grids.Flat(33, 33));
        map.Put(new MapRegions(MapRegionsFormatVersion.v5)
        {
            Regions = { new Region { Name = "One", Left = low, Bottom = low, Right = high, Top = high, AmbientSound = "" } },
        });

        map.Terrain.Do(edit => MarkEdits.Set(edit, new SetRegionsArgs([1], X: 64)));

        var region = map.Terrain.State.Regions.Find(1)!;
        Assert.Equal((low + 64, low, high + 64, high), (region.Left, region.Bottom, region.Right, region.Top));
    }

    [Fact]
    public void A_region_after_the_highest_number_gets_the_lowest_that_is_free()
    {
        using var map = Small();
        var regions = new MapRegions(MapRegionsFormatVersion.v5);
        foreach (var number in new[] { 0, int.MaxValue })
        {
            regions.Regions.Add(new Region { Name = $"Old {number}", CreationNumber = number, Right = 64, Top = 64, AmbientSound = "" });
        }

        map.Put(regions);

        var made = map.Terrain.Do(edit => MarkEdits.Set(edit, new SetRegionArgs(Left: 0, Bottom: 0, Right: 64, Top: 64)));

        Assert.Equal(1, map.Terrain.State.Regions.Find(made)!.CreationNumber);
    }

    private static MadeMap Small() => new(TestGame.Export, "small-terrain") { GameFiles = new NoGameFiles() };
}
