using System.Text;
using System.Text.Json;
using Moonwell.MapFiles;
using MoonwellEditor.Files;
using War3Net.Build.Audio;
using War3Net.Build.Extensions;
using War3Net.Build.Info;

namespace MoonwellEditor.Core.Tests;

/// <summary>What of a map names its imported files, and follows them.</summary>
public sealed class FileUsersTests
{
    private const string Icon = @"war3mapImported\BTNSword.blp";

    [Fact]
    public async Task An_object_follows_its_files_in_one_undo()
    {
        using var map = await ScriptedMap.Open();
        await Import(map, (Icon, "icon"), (@"war3mapImported\Ship.mdx", "model"), (@"war3mapImported\Ship_Portrait.mdx", "model"));
        await SetUnit(map, ("uico", Icon), ("umdl", "war3mapImported/Ship.mdl"));

        Assert.Equal(["object h000 Icon - Game Interface"], await Uses(map, Icon));
        Assert.Equal(["object h000 Model File"], await Uses(map, @"war3mapImported\Ship.mdx"));
        Assert.Equal(["object h000 Model File"], await Uses(map, @"war3mapImported\Ship_Portrait.mdx"));

        Assert.Empty(await Move(map, (Icon, @"Icons\BTNBlade.dds"), (@"war3mapImported\Ship.mdx", @"units\Boat.mdx")));

        Assert.Equal((@"Icons\BTNBlade.dds", "units/Boat.mdl"), (await Field(map, "uico"), await Field(map, "umdl")));
        Assert.Equal(["object h000 Icon - Game Interface"], await Uses(map, @"Icons\BTNBlade.dds"));
        await map.Page.Ask("map.undo");
        Assert.Equal((Icon, "war3mapImported/Ship.mdl"), (await Field(map, "uico"), await Field(map, "umdl")));
        await map.Page.Ask("map.redo");
        Assert.Equal((@"Icons\BTNBlade.dds", "units/Boat.mdl"), (await Field(map, "uico"), await Field(map, "umdl")));

        // What it names is gone then: only its user can say what it is to have.
        await map.Page.Ask("imports.remove", new { paths = new[] { @"units\Boat.mdx" } });
        Assert.Equal("units/Boat.mdl", await Field(map, "umdl"));
    }

    // The game's own data and many maps name a model without its extension.
    [Theory]
    [InlineData("umdl", "Old.mdx", "Hero.mdx", "Hero")]
    [InlineData("umdl", "Old.mdx", "Hero_v1.2.mdx", "Hero_v1.2.mdx")]
    [InlineData("uico", "Old.blp", "BTNHero.blp", "BTNHero")]
    [InlineData("uico", "Old.blp", "BTNHero_v1.2.dds", "BTNHero_v1.2.dds")]
    public async Task An_object_that_names_a_file_without_its_extension_follows_it(string field, string file, string to, string named)
    {
        using var map = await ScriptedMap.Open();
        await Import(map, (@"war3mapImported\" + file, "file"));
        await SetUnit(map, (field, @"war3mapImported\Old"));

        await Move(map, (@"war3mapImported\" + file, @"war3mapImported\" + to));

        Assert.Equal(@"war3mapImported\" + named, await Field(map, field));
        Assert.Single(await Uses(map, @"war3mapImported\" + to));
        await map.Page.Ask("map.undo");
        Assert.Equal(@"war3mapImported\Old", await Field(map, field));
    }

    [Theory]
    [InlineData(@"war3mapImported\Fire, big.blp", "uico")]
    [InlineData(@"war3mapImported\Fire, big.mdx", "umdl")]
    public async Task An_object_follows_a_file_with_a_comma_in_its_path(string path, string field)
    {
        using var map = await ScriptedMap.Open();
        await Import(map, (path, "file"), (@"war3mapImported\Fire.blp", "icon"));
        await SetUnit(map, (field, path));

        Assert.Single(await Uses(map, path));
        Assert.Empty(await Uses(map, @"war3mapImported\Fire.blp"));
        Assert.Empty(await Move(map, (path, @"Other, small" + Path.GetExtension(path))));
        Assert.Equal("Other, small" + Path.GetExtension(path), await Field(map, field));
    }

    // Each part of a list between commas is a file. The small export has no list of models, but any text can be one.
    [Fact]
    public async Task A_list_of_files_stays_when_one_gets_a_comma_in_its_path()
    {
        const string Axe = @"war3mapImported\Axe.mdx";
        const string List = Axe + @",war3mapImported\Bow.mdx";
        using var map = await ScriptedMap.Open();
        await Import(map, (Axe, "model"), (@"war3mapImported\Bow.mdx", "model"));
        await SetUnit(map, ("utub", List));

        Assert.Single(await Move(map, (Axe, @"war3mapImported\Axe, big.mdx")));
        Assert.Equal(List, await Field(map, "utub"));

        await Move(map, (@"war3mapImported\Bow.mdx", "Bow.mdx"));
        Assert.Equal(Axe + ",Bow.mdx", await Field(map, "utub"));
    }

    // A tree of several shapes has a file for each, with its number before the extension.
    [Theory]
    [InlineData("1", @"war3mapImported\Oak.mdl", "Oak.mdx")]
    [InlineData("3", @"war3mapImported\Oak.mdl", "Oak0.mdx", "Oak1.mdx", "Oak2.mdx")]
    [InlineData("10", @"war3mapImported\Oak", "Oak0.mdx", "Oak1.mdx")]
    public async Task A_tree_follows_the_models_of_its_variations(string shapes, string model, params string[] files)
    {
        using var export = WithVariations();
        using var archive = TempMap.OfArchive("we-heavy-archive/ObjectEditorTest.w3x");
        using var page = await Tree(export, archive, shapes, model, files);
        var paths = files.Select(file => @"war3mapImported\" + file).ToList();

        foreach (var path in paths)
        {
            Assert.Equal(["object B000 Model File"], await Uses(page, path));
        }

        Assert.Empty(await Move(page, [.. paths.Select(path => (path, path.Replace(@"war3mapImported\Oak", @"Trees\Pine", StringComparison.Ordinal)))]));
        Assert.Equal(model.Replace(@"war3mapImported\Oak", @"Trees\Pine", StringComparison.Ordinal), await ModelOfTree(page));
    }

    // No path stands for all of them then.
    [Theory]
    [InlineData(@"Trees\Oak1.mdx")]
    [InlineData(@"war3mapImported\Oak.mdx")]
    public async Task A_tree_stays_where_only_some_of_its_models_go(string to)
    {
        using var export = WithVariations();
        using var archive = TempMap.OfArchive("we-heavy-archive/ObjectEditorTest.w3x");
        using var page = await Tree(export, archive, "3", @"war3mapImported\Oak.mdl", "Oak0.mdx", "Oak1.mdx", "Oak2.mdx");

        Assert.Equal(["object B000 Model File"], await Move(page, (@"war3mapImported\Oak1.mdx", to)));
        Assert.Equal(@"war3mapImported\Oak.mdl", await ModelOfTree(page));
    }

    [Fact]
    public async Task A_file_for_one_graphics_mode_leaves_its_name_to_the_other()
    {
        using var map = await ScriptedMap.Open();
        await Import(map, (Icon, "icon"), (@"_HD.w3mod\" + Icon, "icon in Reforged"));
        await SetUnit(map, ("uico", Icon));

        Assert.Empty(await Move(map, (@"_HD.w3mod\" + Icon, @"_HD.w3mod\Icons\BTNSword.blp")));
        Assert.Equal(Icon, await Field(map, "uico"));

        Assert.Empty(await Move(map, (Icon, @"Icons\BTNSword.blp")));
        Assert.Equal(@"Icons\BTNSword.blp", await Field(map, "uico"));
    }

    [Fact]
    public async Task A_light_follows_its_model_and_goes_off_without_it()
    {
        const string Other = "we-lights/079d2a69-355a-4d2d-ba0a-fe2ce2e17f10.mdl";
        using var map = await ScriptedMap.Open();
        await map.Page.Ask("light.import", new { kind = "terrain", path = Fixtures.PathOf("we-lights/classic.mdl") });
        await map.Save();
        var path = LightFile.Read(map.OnDisk.Read(LightFile.FileName)!).TerrainModelPath;
        Assert.Equal(["light Light for the terrain"], await Uses(map, path));

        Assert.Empty(await Move(map, (path, @"lights\Evening.mdl")));
        Assert.Equal("", await map.Save());

        Assert.Equal(@"lights\Evening.mdl", LightFile.Read(map.OnDisk.Read(LightFile.FileName)!).TerrainModelPath);
        Assert.Equal(Fixtures.Bytes("we-lights/classic.mdl"), map.OnDisk.Read(@"lights\Evening.mdl"));
        Assert.Null(map.OnDisk.Read(path));
        Assert.Contains(@"SetDayNightModels(""lights\\Evening.mdl""", map.Script);
        Assert.Equal([@"lights\Evening.mdl"], ImportList.Paths(map.OnDisk.Read(ImportList.FileName)));

        await map.Page.Ask("imports.add", new { files = new[] { new { path = @"lights\Evening.mdl", source = Fixtures.PathOf(Other) } }, replace = true });
        await map.Save();
        Assert.Equal(Fixtures.Bytes(Other), map.OnDisk.Read(@"lights\Evening.mdl"));

        await map.Page.Ask("imports.remove", new { paths = new[] { @"lights\Evening.mdl" } });
        Assert.False(await IsOn());
        await map.Save();
        Assert.Null(map.OnDisk.Read(@"lights\Evening.mdl"));
        Assert.Empty(ImportList.Paths(map.OnDisk.Read(ImportList.FileName)));
        await map.Page.Ask("map.undo");
        Assert.True(await IsOn());

        async Task<bool> IsOn() =>
            (await map.Page.Ask("light.lights", new { mode = "sd" })).GetProperty("terrain").GetProperty("own").GetBoolean();
    }

    [Fact]
    public async Task A_light_has_its_missing_model_once_that_is_imported()
    {
        using var map = await ScriptedMap.Open();
        await map.Page.Ask("light.import", new { kind = "terrain", path = Fixtures.PathOf("we-lights/classic.mdl") });
        await map.Save();
        var path = LightFile.Read(map.OnDisk.Read(LightFile.FileName)!).TerrainModelPath;
        map.OnDisk.Write([(path, null), (ImportList.FileName, null)]);
        await map.Reopen();
        Assert.Contains("no such model", await Problem());

        await map.Page.Ask("imports.add", new { files = new[] { new { path, source = Fixtures.PathOf("we-lights/classic.mdl") } } });
        Assert.Equal("", await Problem());
        await map.Save();
        await map.Page.Ask("light.turn", new { kind = "terrain", on = false, mode = "sd" });

        async Task<string> Problem() =>
            (await map.Page.Ask("light.lights", new { mode = "sd" })).GetProperty("terrain").GetProperty("problem").GetString()!;
    }

    [Fact]
    public async Task A_light_whose_model_moved_to_one_graphics_mode_does_not_write_it_back()
    {
        using var map = await ScriptedMap.Open();
        await map.Page.Ask("light.import", new { kind = "terrain", path = Fixtures.PathOf("we-lights/classic.mdl") });
        await map.Save();
        var path = LightFile.Read(map.OnDisk.Read(LightFile.FileName)!).TerrainModelPath;

        await map.Page.Ask("imports.move", new { files = new[] { new { path, mode = "hd" } } });
        await map.Save();

        Assert.Equal([@"_HD.w3mod\" + path], ImportList.Paths(map.OnDisk.Read(ImportList.FileName)));
    }

    // The light takes its model from the map with the save of the undo.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_lights_model_that_moved_is_in_the_map_again_once_that_was_undone_and_made_again_with_saves_between(bool each)
    {
        using var map = await ScriptedMap.Open();
        await map.Page.Ask("light.import", new { kind = "terrain", path = Fixtures.PathOf("we-lights/classic.mdl") });
        await map.Save();
        var path = LightFile.Read(map.OnDisk.Read(LightFile.FileName)!).TerrainModelPath;
        await map.Page.Ask("imports.move", new { files = new[] { new { path, mode = "hd" } } });
        await map.Save();

        for (var times = 0; times < 2; times++)
        {
            await Walk("map.undo", each);
            Assert.Empty(ImportList.Paths(map.OnDisk.Read(ImportList.FileName)));
            Assert.Null(map.OnDisk.Read(path));
            await Walk("map.redo", false);
            Assert.Equal(Fixtures.Bytes("we-lights/classic.mdl"), map.OnDisk.Read(@"_HD.w3mod\" + path));
            Assert.Equal([@"_HD.w3mod\" + path], ImportList.Paths(map.OnDisk.Read(ImportList.FileName)));
        }

        async Task Walk(string step, bool savesBetween)
        {
            await map.Page.Ask(step);
            if (savesBetween)
            {
                await map.Save();
            }

            await map.Page.Ask(step);
            await map.Save();
        }
    }

    [Fact]
    public async Task Sounds_follow_down_to_the_script()
    {
        const string Horn = @"war3mapImported\Horn.wav";
        using var map = await ScriptedMap.Open();
        await Import(map, (Horn, Wave(1500)), (@"war3mapImported\Theme.wav", Wave(100)));
        await map.Page.Ask("sounds.add", new { paths = new[] { "war3mapImported/Horn.wav" }, music = false });
        await map.Page.Ask("sounds.add", new { paths = new[] { "war3mapImported/Theme.wav" }, music = true });
        Assert.Equal("", await map.Save());
        Assert.Equal(["sound Horn"], await Uses(map, Horn));
        Assert.Contains("SetSoundDuration(gg_snd_Horn, 1500)", map.Script);

        Assert.Empty(await Move(map, (Horn, @"Sound\Horn.wav"), (@"war3mapImported\Theme.wav", @"Sound\Theme.wav")));
        Assert.Equal("", await map.Save());

        Assert.Contains("gg_snd_Horn = CreateSound(\"Sound/Horn.wav\", false", map.Script);
        Assert.Contains("SetSoundDuration(gg_snd_Horn, 1500)", map.Script);
        Assert.Contains("gg_snd_Theme = \"Sound/Theme.wav\"", map.Script);
        using var reader = new BinaryReader(new MemoryStream(map.OnDisk.Read(MapSounds.FileName)!));
        Assert.Equal(["Sound/Horn.wav", "Sound/Theme.wav"], reader.ReadMapSounds().Sounds.Select(sound => sound.FilePath));

        // Another file at the same path plays for another time.
        await Import(map.Page, replace: true, (@"Sound\Horn.wav", Wave(2500)));
        await map.Save();
        Assert.Contains("SetSoundDuration(gg_snd_Horn, 2500)", map.Script);

        await map.Page.Ask("map.undo");
        await map.Page.Ask("map.undo");
        await map.Save();
        Assert.Contains("gg_snd_Horn = CreateSound(\"war3mapImported/Horn.wav\", false", map.Script);
        Assert.Contains("SetSoundDuration(gg_snd_Horn, 1500)", map.Script);
    }

    [Fact]
    public async Task A_sound_follows_the_file_that_plays_for_its_path()
    {
        const string Mp3 = @"war3mapImported\Horn.mp3";
        const string Wav = @"war3mapImported\Horn.wav";
        using var map = await ScriptedMap.Open();
        await Import(map, (Wav, Wave(100)));
        await map.Page.Ask("sounds.add", new { paths = new[] { "war3mapImported/Horn.wav" }, music = false });
        await Import(map, (Mp3, "another"));

        // With a file of its very path, no other stands for it.
        Assert.Empty(await Uses(map, Mp3));
        await Move(map, (Mp3, @"Sound\Other.mp3"));
        Assert.Equal(["sound Horn"], await Uses(map, Wav));

        await map.Page.Ask("map.undo");
        await map.Page.Ask("imports.remove", new { paths = new[] { Wav } });
        Assert.Equal(["sound Horn"], await Uses(map, Mp3));
        Assert.Empty(await Move(map, (Mp3, @"Sound\Horn.mp3")));
        Assert.Equal(["sound Horn"], await Uses(map, @"Sound\Horn.mp3"));
    }

    [Fact]
    public async Task Only_a_disabled_icon_goes_with_another_file()
    {
        using var map = await ScriptedMap.Open();
        await Import(
            map,
            (@"war3mapImported\Play.mdx", "model"), (@"war3mapImported\Display.mdx", "model"),
            (Icon, "icon"), (@"war3mapImported\DISBTNSword.blp", "icon"), (@"ReplaceableTextures\CommandButtonsDisabled\DISBTNSword.blp", "icon"),
            (@"war3mapImported\tance.blp", "icon"), (@"war3mapImported\Distance.blp", "icon"));
        await SetUnit(map, ("uico", Icon), ("umdl", @"war3mapImported\Play.mdl"));

        Assert.Empty(await Uses(map, @"war3mapImported\Display.mdx"));
        Assert.Single(await Uses(map, @"war3mapImported\DISBTNSword.blp"));
        Assert.Single(await Uses(map, @"ReplaceableTextures\CommandButtonsDisabled\DISBTNSword.blp"));

        await map.Page.Ask("objects.set", new
        {
            kind = "unit", id = "h000", values = new[] { new { field = "uico", level = 0, value = @"war3mapImported\tance.blp" } },
        });
        Assert.Single(await Uses(map, @"war3mapImported\tance.blp"));
        Assert.Empty(await Uses(map, @"war3mapImported\Distance.blp"));
    }

    [Fact]
    public async Task A_sound_stays_with_the_file_it_plays_when_another_kind_of_it_is_moved()
    {
        using var map = await ScriptedMap.Open();
        await Import(map, ("Horn.mp3", Wave(100)), ("Horn.flac", Wave(200)));
        await map.Page.Ask("sounds.add", new { paths = new[] { "Horn.wav" }, music = false });
        Assert.Equal("Horn.mp3", (await map.Page.Ask("sounds.file", new { path = "Horn.wav" })).GetProperty("path").GetString());

        Assert.Empty(await Uses(map, "Horn.flac"));
        await Move(map, ("Horn.flac", "Other.flac"));

        var sound = (await map.Page.Ask("sounds.list")).GetProperty("sounds")[0];
        Assert.Equal("Horn.wav", sound.GetProperty("path").GetString());
    }

    [Fact]
    public async Task A_sound_stays_with_the_file_it_plays_whatever_kind_it_names()
    {
        using var map = await ScriptedMap.Open();
        await Import(map, ("Horn.wav", Wave(100)), ("Horn.mp3", Wave(200)));
        await map.Page.Ask("sounds.add", new { paths = new[] { "Horn.ogg" }, music = false });

        await Move(map, ("Horn.mp3", "Other.mp3"));
        Assert.Equal("Horn.ogg", (await map.Page.Ask("sounds.list")).GetProperty("sounds")[0].GetProperty("path").GetString());

        // With all of them moved it goes with the one that it played.
        await map.Page.Ask("map.undo");
        Assert.Empty(await Move(map, ("Horn.mp3", "Other.mp3"), ("Horn.wav", "Mine.wav")));
        Assert.Equal("Mine.ogg", (await map.Page.Ask("sounds.list")).GetProperty("sounds")[0].GetProperty("path").GetString());
    }

    [Fact]
    public async Task A_sound_that_a_language_has_keeps_its_path()
    {
        using var map = await ScriptedMap.Open();
        await Import(map, (@"war3mapImported\Intro.wav", Wave(100)), (@"_Locales\deDE.w3mod\war3mapImported\Intro.mp3", "German"));
        await map.Page.Ask("sounds.add", new { paths = new[] { "war3mapImported/Intro.mp3" }, music = false });

        await Move(map, (@"war3mapImported\Intro.wav", @"war3mapImported\Old.wav"));

        var sound = (await map.Page.Ask("sounds.list")).GetProperty("sounds")[0];
        Assert.Equal("war3mapImported/Intro.mp3", sound.GetProperty("path").GetString());
    }

    [Fact]
    public async Task A_sound_of_the_games_whose_file_is_moved_plays_one_of_the_maps()
    {
        const string Own = @"Sound\Horn.flac";
        using var map = await ScriptedMap.Open();
        await Import(map, (Own, Wave(1000)));
        await map.Page.Ask("sounds.add", new { paths = new[] { "Sound/Horn.flac" }, music = false });
        Assert.Equal("", await map.Save());

        // One of the game's has the name of its row and is not marked as imported, also when the map has a file in its place.
        var sounds = Read();
        sounds.Sounds[0].SoundName = "HornRow";
        sounds.Sounds[0].Flags = 0;
        using var changed = new MemoryStream();
        using (var writer = new BinaryWriter(changed))
        {
            writer.Write(sounds);
        }

        map.OnDisk.Write([(MapSounds.FileName, changed.ToArray())]);
        await map.Reopen();
        Assert.False((await map.Page.Ask("sounds.list")).GetProperty("sounds")[0].GetProperty("imported").GetBoolean());

        Assert.Empty(await Move(map, (Own, @"war3mapImported\horn.flac")));

        var sound = (await map.Page.Ask("sounds.list")).GetProperty("sounds")[0];
        Assert.Equal(
            ("war3mapImported/horn.flac", true), (sound.GetProperty("path").GetString(), sound.GetProperty("imported").GetBoolean()));
        await map.Save();
        Assert.Equal("HornRow", Read().Sounds[0].SoundName);

        MapSounds Read()
        {
            using var reader = new BinaryReader(new MemoryStream(map.OnDisk.Read(MapSounds.FileName)!));
            return reader.ReadMapSounds();
        }
    }

    [Fact]
    public async Task Music_in_the_place_of_the_games_own_follows_its_file_into_the_script()
    {
        const string Own = @"Sound\Music\mp3Music\Human1.ogg";
        using var map = await ScriptedMap.Open();
        await Import(map, (Own, Wave(1000)));
        await map.Page.Ask("sounds.add", new { paths = new[] { "Sound/Music/mp3Music/Human1.ogg" }, music = true });
        Assert.Equal("", await map.Save());

        // A piece of the game's has the name of its row, in the file and in the script.
        using var reader = new BinaryReader(new MemoryStream(map.OnDisk.Read(MapSounds.FileName)!));
        var sounds = reader.ReadMapSounds();
        sounds.Sounds[0].SoundName = "Human1";
        using var changed = new MemoryStream();
        using (var writer = new BinaryWriter(changed))
        {
            writer.Write(sounds);
        }

        var script = map.Script.Replace("\"Sound/Music/mp3Music/Human1.ogg\"", "\"Human1\"", StringComparison.Ordinal);
        map.OnDisk.Write([(MapSounds.FileName, changed.ToArray()), ("war3map.lua", Encoding.UTF8.GetBytes(script))]);
        await map.Reopen();

        Assert.Empty(await Move(map, (Own, @"war3mapImported\Theme.ogg")));
        Assert.Equal("", await map.Save());

        var line = map.Script.Split('\n').Last(line => line.StartsWith("gg_snd_Human1 = ", StringComparison.Ordinal));
        Assert.Equal("gg_snd_Human1 = \"war3mapImported/Theme.ogg\"", line.Trim());
    }

    [Theory]
    [InlineData(@"Icons\BTNSword.blp", @"Icons\DISBTNSword.blp")]
    [InlineData(Icon, @"ReplaceableTextures\CommandButtonsDisabled\DISBTNSword.blp")]
    public async Task An_icon_and_its_disabled_one_leave_nothing_behind(string icon, string disabled)
    {
        const string Disabled = @"war3mapImported\DISBTNSword.blp";
        using var map = await ScriptedMap.Open();
        await Import(map, (Icon, "icon"), (Disabled, "icon"));
        await SetUnit(map, ("uico", Icon));

        var behind = await Move(map, (Icon, icon), (Disabled, disabled));

        Assert.Equal(icon, await Field(map, "uico"));
        Assert.Empty(behind);
    }

    [Theory]
    [InlineData("PREM")]
    [InlineData("ATCH")]
    public async Task A_number_before_a_path_is_no_part_of_it(string chunk)
    {
        // What an emitter gives off comes right behind its latitude, and what is on an attachment point behind its last key frame.
        var behind = chunk == "PREM" ? "\0\0\0\0\0\0\0\0\0\0\0\0\0\0\u0034B" : "";
        var node = new string('\0', 92) + (chunk == "ATCH" ? "\0\0\u0034B" : "");
        var thing = Size(node.Length + 4) + node + behind + "war3mapImported\\Spark.mdl".PadRight(260, '\0') + new string('\0', 8);
        var things = Size(thing.Length + 4) + thing;
        var model = "MDLXVERS" + Size(4) + Size(800) + chunk + Size(2 * things.Length) + things + things;
        using var map = await ScriptedMap.Open();
        await Import(map, ("Fountain.mdx", model), (@"war3mapImported\Spark.mdx", "model"));

        Assert.Equal(["file Fountain.mdx"], await Uses(map, @"war3mapImported\Spark.mdx"));

        static string Size(int size) => Encoding.Latin1.GetString(BitConverter.GetBytes(size));
    }

    [Fact]
    public async Task An_effect_of_Reforged_is_named_by_its_model()
    {
        using var map = await ScriptedMap.Open();
        await Import(map, ("Lamp.mdx", "\0\0\0\0war3mapImported/Glow.pkfx\0"), (@"war3mapImported\Glow.pkfx", "effect"));

        Assert.Equal(["file Lamp.mdx"], await Uses(map, @"war3mapImported\Glow.pkfx"));
    }

    [Fact]
    public async Task A_text_that_is_a_word_does_not_follow_a_file_of_that_name()
    {
        using var map = await ScriptedMap.Open();
        await Import(map, ("Ship.mdx", "model"));
        await SetUnit(map, ("unam", "Ship"), ("umdl", "Ship"));

        await Move(map, ("Ship.mdx", @"units\Boat.mdx"));

        Assert.Equal(("Ship", @"units\Boat"), (await Field(map, "unam"), await Field(map, "umdl")));
        await map.Page.Ask("objects.set", new { kind = "unit", id = "h000", values = new[] { new { field = "unam", level = 0, value = @"units\Boat" } } });
        Assert.Equal(["object h000 Model File"], await Uses(map, @"units\Boat.mdx"));

        await Move(map, (@"units\Boat.mdx", @"units\Raft.mdx"));

        Assert.Equal((@"units\Boat", @"units\Raft"), (await Field(map, "unam"), await Field(map, "umdl")));
    }

    [Fact]
    public async Task The_loading_screen_follows()
    {
        using var map = await ScriptedMap.Open();
        map.OnDisk.Write(
            [(MapInfo.FileName, Changed(map.OnDisk.Read(MapInfo.FileName)!, info => info.LoadingScreenPath = @"war3mapImported\Loading.mdx"))]);
        await map.Reopen();
        await Import(map, (@"war3mapImported\Loading.mdx", ""));
        Assert.Equal(["screen Loading screen"], await Uses(map, @"war3mapImported\Loading.mdx"));

        Assert.Empty(await Move(map, (@"war3mapImported\Loading.mdx", "Loading.mdx")));
        await map.Save();
        Assert.Equal("Loading.mdx", Info(map).LoadingScreenPath);

        await map.Page.Ask("map.undo");
        await map.Save();
        Assert.Equal(@"war3mapImported\Loading.mdx", Info(map).LoadingScreenPath);
    }

    [Fact]
    public async Task What_does_not_follow_a_file_is_told()
    {
        using var map = await ScriptedMap.Open();
        map.OnDisk.Write([("war3mapSkin.txt", Encoding.UTF8.GetBytes("[FrameDef]\r\nGOLD=Gold\r\n[CustomSkin]\r\nGoldIcon=war3mapImported\\Hull.blp\r\n"))]);
        await map.Reopen();
        await Import(map, (@"war3mapImported\Hull.blp", "x"), ("Ship.mdx", "\0\0\0war3mapImported\\Hull.tga\0\0\0"), ("readme.txt", "none"));

        Assert.Equal(["file Ship.mdx", "file war3mapSkin.txt"], await Uses(map, @"war3mapImported\Hull.blp"));
        Assert.Empty(await Uses(map, "readme.txt"));
        Assert.Equal(["file Ship.mdx"], await Move(map, (@"war3mapImported\Hull.blp", @"Textures\Hull.blp")));
        Assert.Equal(["file war3mapSkin.txt"], await Uses(map, @"Textures\Hull.blp"));
    }

    [Fact]
    public async Task A_file_of_settings_that_another_program_changed_follows_nothing_and_that_is_told()
    {
        const string Skin = "[CustomSkin]\r\nGoldIcon=war3mapImported\\Hull.blp\r\n";
        using var map = await ScriptedMap.Open();
        map.OnDisk.Write([("war3mapSkin.txt", Encoding.UTF8.GetBytes(Skin))]);
        await map.Reopen();
        await Import(map, (@"war3mapImported\Hull.blp", "x"));
        Assert.Equal(["file war3mapSkin.txt"], await Uses(map, @"war3mapImported\Hull.blp"));

        map.OnDisk.Write([("war3mapSkin.txt", Encoding.UTF8.GetBytes(Skin + "DefeatMusic=Lost\r\n"))]);

        Assert.Equal(["file war3mapSkin.txt"], await Move(map, (@"war3mapImported\Hull.blp", @"Textures\Hull.blp")));
        await map.Save();
        Assert.Equal(Skin + "DefeatMusic=Lost\r\n", Encoding.UTF8.GetString(map.OnDisk.Read("war3mapSkin.txt")!));
    }

    // As in a protected map. World Editor's own lines for sounds and lights are told by those, which are in files of their own.
    [Theory]
    [InlineData(@"war3mapImported\Fire.mdx", "\n")]
    [InlineData(@"war3mapImported\Dark.mdx", "\n")]
    [InlineData(@"war3mapImported\Horn.wav", "\n")]
    [InlineData(@"war3mapImported\Fire.mdx", " ")]
    public async Task What_a_script_without_trigger_files_uses_is_told(string path, string between)
    {
        using var map = await ScriptedMap.Open();
        var script = string.Join(
            between,
            "function InitSounds()", @"gg_snd_Horn = CreateSound(""war3mapImported\\Horn.wav"", false, false, false, 0, 0, """")", "end",
            "function Night()", @"SetDayNightModels(""war3mapImported\\Dark.mdx"", ""war3mapImported\\Dark.mdx"")", "end",
            "function Fire()", @"AddSpecialEffect(""war3mapImported\\Fire.mdx"", 0, 0)", "end");
        map.OnDisk.Write([("war3map.lua", Encoding.UTF8.GetBytes(script)), ("war3map.wtg", null), ("war3map.wct", null)]);
        await map.Reopen();
        await Import(map, (path, "x"));

        Assert.Equal(["file war3map.lua"], await Uses(map, path));
    }

    // The script names other files after a save, though no trigger was edited since. That of a texture with a name is in the script alone.
    [InstallFact]
    public async Task What_the_script_named_before_a_save_is_told_no_more_after_it()
    {
        const string Mask = @"ReplaceableTextures\CameraMasks\White_mask.blp";
        const string Fire = @"war3mapImported\Fire.mdx";
        using var files = TempMap.OfArchive("we-heavy-archive/ObjectEditorTest.w3x");
        using var page = new Page(Page.OfInstall);
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });
        await Import(page, (Mask, "x"), (Fire, "x"));
        var trigger = (await page.Ask("triggers.add", new { kind = "trigger", parent = 0 })).GetInt32();
        await page.Ask("triggers.addFunction", new { trigger, place = new { }, kind = "action", name = "CinematicFadeBJ" });
        await page.Ask("triggers.setParameter", new { trigger, path = "0/p2", kind = "preset", value = "CineFilterTextureWhite" });
        var variable = (await page.Ask("triggers.addVariable", new
        {
            parent = 0, variable = new { name = "Fire", type = "string", isArray = false, size = 0, initial = Fire },
        })).GetInt32();
        await page.Ask("map.save");
        Assert.Equal(["file war3map.lua"], await Uses(page, Mask));
        Assert.Equal(["variable Fire"], await Uses(page, Fire));

        await page.Ask("triggers.delete", new { id = trigger });
        await page.Ask("triggers.delete", new { id = variable });
        Assert.Equal(["file war3map.lua"], await Uses(page, Mask));
        await page.Ask("map.save");

        Assert.Empty(await Uses(page, Mask));
        Assert.Empty(await Uses(page, Fire));
    }

    [InstallFact]
    public async Task Triggers_follow_in_their_values_and_not_in_what_the_user_wrote()
    {
        using var files = TempMap.OfArchive("we-heavy-archive/ObjectEditorTest.w3x");
        using var page = new Page(Page.OfInstall);
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });
        await Import(page, (@"war3mapImported\Fire.mdx", "x"), (@"Units\Human\Footman\Footman.mdx", "x"));
        var trigger = (await page.Ask("triggers.add", new { kind = "trigger", parent = 0 })).GetInt32();
        await page.Ask("triggers.addFunction", new { trigger, place = new { }, kind = "action", name = "AddSpecialEffectLocBJ" });
        await page.Ask("triggers.setPoint", new { trigger, path = "0/p0", x = 0, y = 0 });
        await page.Ask("triggers.setParameter", new { trigger, path = "0/p1", kind = "value", value = @"war3mapImported\Fire.mdl" });
        await page.Ask("triggers.addVariable", new
        {
            parent = 0, variable = new { name = "Fire", type = "string", isArray = false, size = 0, initial = @"war3mapImported\Fire.mdl" },
        });
        await page.Ask("triggers.setHeader", new { comment = "", code = "-- \"war3mapImported\\\\Fire.mdx\"" });
        await page.Ask("map.save");

        var name = (await page.Ask("triggers.trigger", new { id = trigger })).GetProperty("name").GetString();
        Assert.Equal([$"trigger {name}", "variable Fire", "script "], await Uses(page, @"war3mapImported\Fire.mdx"));
        Assert.True((await page.Ask("imports.uses", new { paths = new[] { @"Units\Human\Footman\Footman.mdx" } }))[0].GetProperty("ofGame").GetBoolean());

        Assert.Equal(["script "], await Move(page, (@"war3mapImported\Fire.mdx", @"Flames.mdx")));
        await page.Ask("map.save");
        Assert.Contains("Flames.mdl", Script());
        Assert.DoesNotContain("Fire.mdl", Script());

        // A map whose triggers are not looked at follows as well.
        await page.Ask("map.open", new { path = files.Map });
        Assert.Empty(await Move(page, ("Flames.mdx", @"fx\Flames.mdx")));
        Assert.Equal("", (await page.Ask("map.save")).GetProperty("note").GetString());
        Assert.Contains(@"""fx\\Flames.mdl""", Script());
        await page.Ask("map.undo");
        await page.Ask("map.save");
        Assert.DoesNotContain(@"fx\\", Script());

        string Script() => Encoding.UTF8.GetString(MapStore.Open(files.Map).Read("war3map.lua")!);
    }

    private static Task Import(ScriptedMap map, params (string Path, string Text)[] files) => Import(map.Page, files);

    private static Task Import(Page page, params (string Path, string Text)[] files) => Import(page, replace: false, files);

    [Fact]
    public async Task Each_file_of_a_list_of_music_is_named_by_it()
    {
        using var files = TempMap.Of("we-3.0");
        MapStore.Open(files.Map).Write(
        [
            (@"war3mapImported\One.mp3", [1]), (@"war3mapImported\Two.mp3", [1]), (@"war3mapImported\A;B.mp3", [1]),
            ("war3mapSkin.txt", Encoding.UTF8.GetBytes(
                "[Human]\r\nMusic_V1=war3mapImported\\One.mp3;war3mapImported\\Two.mp3\r\nMusic_V0=war3mapImported\\A;B.mp3\r\n")),
        ]);
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });

        foreach (var name in new[] { "One", "Two", "A;B" })
        {
            Assert.Equal(["file war3mapSkin.txt"], await Uses(page, $@"war3mapImported\{name}.mp3"));
        }
    }

    [Fact]
    public async Task An_archive_can_list_a_file_by_a_name_in_other_letters()
    {
        const string hero = @"war3mapImported\英雄.mdx";
        using var map = TempMap.OfArchive();
        byte[] list = [1, 0, 0, 0, 1, 0, 0, 0, 13, .. Encoding.UTF8.GetBytes(hero), 0];
        MapStore.Open(map.Map).Write([(ImportList.FileName, list), ("a.txt", [1])]);
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = map.Map });

        Assert.Empty(await Uses(page, "a.txt"));
        await Move(page, ("a.txt", "b.txt"));
        var folder = Path.Combine(map.Root, "out");
        Directory.CreateDirectory(folder);
        var left = (await page.Ask("imports.export", new { paths = new[] { hero, "b.txt" }, folder })).GetProperty("left");
        Assert.Equal(hero, Assert.Single(left.EnumerateArray()).GetProperty("path").GetString());
        Assert.True(File.Exists(Path.Combine(folder, "b.txt")));

        // Nothing is in it, so there is nothing to write under its proper name but the list.
        await Move(page, (hero, @"war3mapImported\Hero.mdx"));
        await page.Ask("map.save");
        var saved = MapStore.Open(map.Map);
        Assert.Equal([1], saved.Read("b.txt"));
        Assert.Contains(@"war3mapImported\Hero.mdx", ImportList.Paths(saved.Read(ImportList.FileName)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_folder_saved_as_an_archive_lists_the_files_that_lie_in_it(bool edited)
    {
        const string sword = @"war3mapImported\Sword.blp";
        const string attack = @"war3mapImported\攻击.blp";
        using var files = TempMap.Of("we-3.0");
        MapStore.Open(files.Map).Write([(sword, [1, 2, 3]), (attack, [1]), ("Half\ud800.txt", [1]), ("gone.txt", [1])]);
        var copy = Path.Combine(files.Root, "Copy.w3x");
        using var page = new Page(Page.OfExport with { Dialogs = new Answers(null, new MapPlace(copy, Folder: false)) });
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });
        List<string> all = [sword, attack, "late.txt", "SOURCE.md"];
        if (edited)
        {
            await page.Ask("imports.remove", new { paths = new[] { "gone.txt" } });
        }
        else
        {
            await page.Ask("imports.list");
            all.Add("gone.txt");
        }

        // It came after the page had seen the files.
        MapStore.Open(files.Map).Write([("late.txt", [4])]);
        var note = (await page.Ask("map.saveAs")).GetProperty("note").GetString();

        var archive = MapStore.Open(copy);
        Assert.Equal([1, 2, 3], archive.Read(sword));
        Assert.Equal([1], archive.Read(attack));
        Assert.Equal([4], archive.Read("late.txt"));
        Assert.Equal(all.Order(), ImportList.Paths(archive.Read(ImportList.FileName)).Order());
        Assert.Contains("Half", note);
        Assert.DoesNotContain(attack, note);

        // The folder is as it was.
        Assert.Null(MapStore.Open(files.Map).Read(ImportList.FileName));
        Assert.Equal([1], MapStore.Open(files.Map).Read(attack));
    }

    private static async Task Import(Page page, bool replace, params (string Path, string Text)[] files)
    {
        var given = new List<object>();
        foreach (var (path, text) in files)
        {
            var bytes = Convert.ToBase64String(Encoding.Latin1.GetBytes(text));
            given.Add(new { path, upload = (await page.Ask("imports.upload", new { bytes })).GetInt32() });
        }

        Assert.Equal(files.Length, (await page.Ask("imports.add", new { files = given, replace })).GetProperty("added").GetArrayLength());
    }

    // A sound of silence that plays so many milliseconds: 8 bytes each.
    private static string Wave(int milliseconds)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream))
        {
            var length = milliseconds * 8;
            writer.Write("RIFF"u8);
            writer.Write(36 + length);
            writer.Write("WAVEfmt "u8);
            writer.Write(16);
            writer.Write((short)1);
            writer.Write((short)1);
            writer.Write(8000);
            writer.Write(8000);
            writer.Write((short)1);
            writer.Write((short)8);
            writer.Write("data"u8);
            writer.Write(length);
            writer.Write(new byte[length]);
        }

        return Encoding.Latin1.GetString(stream.ToArray());
    }

    private static Task<List<string>> Uses(ScriptedMap map, string path) => Uses(map.Page, path);

    private static async Task<List<string>> Uses(Page page, string path) =>
        Shown((await page.Ask("imports.uses", new { paths = new[] { path } }))[0].GetProperty("uses"));

    private static Task<List<string>> Move(ScriptedMap map, params (string Path, string To)[] files) => Move(map.Page, files);

    private static async Task<List<string>> Move(Page page, params (string Path, string To)[] files) => Shown((await page.Ask(
        "imports.move",
        new
        {
            files = files.Select(file => new { path = file.Path, name = file.To.Replace(@"_HD.w3mod\", "", StringComparison.Ordinal) }),
        })).GetProperty("behind"));

    private static List<string> Shown(JsonElement uses) =>
    [
        .. uses.EnumerateArray().Select(use =>
        {
            var (user, name, field) = (Text("user"), Text("name"), Text("field"));
            return user == "object" ? $"{user} {Text("id")} {field}" : $"{user} {name}";

            string Text(string of) => use.GetProperty(of).GetString()!;
        }),
    ];

    private static async Task SetUnit(ScriptedMap map, params (string Field, string Value)[] values)
    {
        Assert.Equal("h000", (await map.Page.Ask("objects.create", new { kind = "unit", baseId = "hfoo", id = "h000" })).GetString());
        await map.Page.Ask("objects.set", new
        {
            kind = "unit", id = "h000", values = values.Select(each => new { field = each.Field, level = 0, value = each.Value }),
        });
    }

    private static async Task<string> Field(ScriptedMap map, string field) =>
        (await map.Page.Ask("objects.object", new { kind = "unit", id = "h000" })).GetProperty("fields").EnumerateArray()
            .Single(each => each.GetProperty("id").GetString() == field).GetProperty("value").GetString()!;

    // The small export leaves out the row for how many variations a destructable has.
    private static ExportCopy WithVariations()
    {
        const string Row = "C;X1;Y10;K\"bvar\"\nC;X2;K\"numVar\"\nC;X3;K\"DestructableData\"\nC;X4;K0\nC;X5;K\"art\"\nC;X8;K\"int\"\nE\n";
        var export = new ExportCopy();
        export.Change(
            "units/destructablemetadata.slk",
            text => text.Replace("\r", "", StringComparison.Ordinal).Replace("Y9;D0", "Y10;D0", StringComparison.Ordinal).TrimEnd()[..^1] + Row);
        return export;
    }

    // A map with models, and a tree of one of them.
    private static async Task<Page> Tree(ExportCopy export, TempMap map, string shapes, string model, params string[] files)
    {
        var page = new Page(Page.OfExport with { GameExport = export.Folder });
        await page.Core.Start();
        await page.Ask("map.open", new { path = map.Map });
        var source = Path.Combine(map.Folder, "model.mdx");
        await File.WriteAllTextAsync(source, "model");
        await page.Ask("imports.add", new { files = files.Select(file => new { path = @"war3mapImported\" + file, source }), replace = false });
        await page.Ask("objects.create", new { kind = "destructable", baseId = "LTlt", id = "B000" });
        object[] values = [new { field = "bvar", level = 0, value = shapes }, new { field = "bfil", level = 0, value = model }];
        await page.Ask("objects.set", new { kind = "destructable", id = "B000", values });
        return page;
    }

    private static async Task<string> ModelOfTree(Page page) =>
        (await page.Ask("objects.object", new { kind = "destructable", id = "B000" })).GetProperty("fields").EnumerateArray()
            .Single(each => each.GetProperty("id").GetString() == "bfil").GetProperty("value").GetString()!;

    private static MapInfo Info(ScriptedMap map)
    {
        using var reader = new BinaryReader(new MemoryStream(map.OnDisk.Read(MapInfo.FileName)!));
        return reader.ReadMapInfo();
    }

    private static byte[] Changed(byte[] bytes, Action<MapInfo> change)
    {
        using var reader = new BinaryReader(new MemoryStream(bytes));
        var info = reader.ReadMapInfo();
        change(info);
        return Written(writer => writer.Write(info));
    }

    private static byte[] Written(Action<BinaryWriter> write)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream))
        {
            write(writer);
        }

        return stream.ToArray();
    }
}
