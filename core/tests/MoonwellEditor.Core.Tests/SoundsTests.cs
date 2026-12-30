using System.Text.Json;
using MoonwellEditor.Files;

namespace MoonwellEditor.Core.Tests;

/// <summary>The map's sounds through the messages of a page: what plays them follows, down to the script.</summary>
public sealed class SoundsTests
{
    private const string Tone = "war3mapImported/testtone.wav";

    [Fact]
    public async Task A_region_follows_the_name_of_its_sound_and_plays_none_once_it_is_gone()
    {
        using var map = await WithTone();
        var sound = (await map.Page.Ask("sounds.add", new { paths = new[] { Tone }, music = false }))[0].GetInt32();
        Assert.Equal("gg_snd_testtone", Assert.Single((await map.Page.Ask("terrain.sounds")).EnumerateArray()).GetString());
        await map.Page.Ask(
            "terrain.setRegion", new { left = 0, bottom = 0, right = 128, top = 128, name = "Camp", sound = "gg_snd_testtone" });
        Assert.Equal("", await map.Save());
        Assert.Contains("SetSoundPosition(gg_snd_testtone,", map.Script);

        await map.Page.Ask("sounds.rename", new { number = sound, name = "Horn" });
        Assert.Equal("gg_snd_Horn", await SoundOfCamp(map));
        Assert.Equal("", await map.Save());
        Assert.Contains("gg_snd_Horn = CreateSound(\"war3mapImported/testtone.wav\", false, false, false, 0, 0, \"DefaultEAXON\")", map.Script);
        Assert.Contains("SetSoundPosition(gg_snd_Horn,", map.Script);
        Assert.DoesNotContain("gg_snd_testtone", map.Script);

        await map.Page.Ask("sounds.remove", new { numbers = new[] { sound } });
        Assert.Equal("", await SoundOfCamp(map));
        Assert.Equal("", await map.Save());
        Assert.DoesNotContain("gg_snd_", map.Script);

        // Both are one step.
        await map.Page.Ask("map.undo");
        Assert.Equal("gg_snd_Horn", await SoundOfCamp(map));
        Assert.Equal("", await map.Save());
        Assert.Contains("SetSoundPosition(gg_snd_Horn,", map.Script);
    }

    [Fact]
    public async Task A_page_gets_the_sounds_their_files_and_what_is_refused()
    {
        using var map = await WithTone();

        Assert.Empty((await map.Page.Ask("sounds.list")).GetProperty("sounds").EnumerateArray());
        Assert.Empty((await map.Page.Ask("sounds.game")).EnumerateArray());
        var file = await map.Page.Ask("sounds.file", new { path = Tone });
        Assert.Equal(("wav", 1000, true), (
            file.GetProperty("format").GetString(), file.GetProperty("milliseconds").GetInt32(), file.GetProperty("imported").GetBoolean()));

        Assert.Equal("noSoundFile", await map.Page.Refused("sounds.add", new { paths = new[] { "none.wav" }, music = false }));
        await map.Page.Ask("sounds.add", new { paths = new[] { Tone, Tone }, music = false });
        Assert.Equal("soundNameTaken", await map.Page.Refused("sounds.rename", new { number = 1, name = "testtone01" }));
        Assert.Equal("noSound", await map.Page.Refused("sounds.set", new { numbers = new[] { 1, 9 }, volume = 3 }));
        await map.Page.Ask("sounds.set", new { numbers = new[] { 1, 2 }, volume = 300, is3D = true });
        var sounds = (await map.Page.Ask("sounds.list")).GetProperty("sounds").EnumerateArray().ToList();
        Assert.All(sounds, sound => Assert.Equal((127, true), (sound.GetProperty("volume").GetInt32(), sound.GetProperty("is3D").GetBoolean())));
        Assert.Equal(2, (await map.Page.Ask("map.current")).GetProperty("state").GetProperty("parts").GetProperty("sounds").GetProperty("changes").GetInt32());
    }

    [Fact]
    public async Task Another_file_in_the_place_of_a_sound_counts_whatever_it_is_called()
    {
        using var map = await WithTone();
        await map.Page.Ask("sounds.add", new { paths = new[] { Tone }, music = false });
        await map.Save();
        Assert.Contains("SetSoundDuration(gg_snd_testtone, 1000)", map.Script);

        await map.Page.Ask("imports.remove", new { paths = new[] { Tone.Replace('/', '\\') } });
        await map.Save();
        Assert.Contains("SetSoundDuration(gg_snd_testtone, 4000)", map.Script);

        // The game plays it for the sound, though the sound names another extension.
        await Upload("war3mapImported\\testtone.ogg", SoundBytes.Wav(2000));
        var file = await map.Page.Ask("sounds.file", new { path = Tone });
        Assert.Equal(("wav", 2000, "war3mapImported\\testtone.ogg"), (
            file.GetProperty("format").GetString(), file.GetProperty("milliseconds").GetInt32(), file.GetProperty("path").GetString()));
        await map.Save();
        Assert.Contains("gg_snd_testtone = CreateSound(\"war3mapImported/testtone.wav\"", map.Script);
        Assert.Contains("SetSoundDuration(gg_snd_testtone, 2000)", map.Script);

        async Task Upload(string path, byte[] bytes)
        {
            var upload = (await map.Page.Ask("imports.upload", new { bytes = Convert.ToBase64String(bytes) })).GetInt32();
            await map.Page.Ask("imports.add", new { files = new[] { new { path, upload } } });
        }
    }

    [Theory]
    [InlineData("any", "deDE")]
    [InlineData("hd", "")]
    [InlineData("de", "")]
    public async Task A_sound_keeps_its_file_when_that_becomes_one_for_a_language_or_a_graphics_mode(string mode, string locale)
    {
        using var map = await WithTone();
        await map.Page.Ask("sounds.add", new { paths = new[] { Tone }, music = false });
        await map.Save();
        await map.Page.Ask("imports.move", new { files = new[] { new { path = Tone.Replace('/', '\\'), mode, locale } } });

        await map.Save();
        Assert.Contains("SetSoundDuration(gg_snd_testtone, 1000)", map.Script);
        Assert.Contains("CreateSound(\"war3mapImported/testtone.wav\"", map.Script);
        await map.Page.Ask("sounds.add", new { paths = new[] { Tone }, music = false });
        await map.Save();
        Assert.Contains("SetSoundDuration(gg_snd_testtone01, 1000)", map.Script);

        // The Files page finds the sounds, and they follow the file.
        var path = (await map.Page.Ask("sounds.file", new { path = Tone })).GetProperty("path").GetString()!;
        Assert.EndsWith(@".w3mod\war3mapImported\testtone.wav", path);
        var uses = (await map.Page.Ask("imports.uses", new { paths = new[] { path } }))[0].GetProperty("uses").EnumerateArray();
        Assert.Equal(["sound 1", "sound 2"], uses.Select(use => $"{use.GetProperty("user").GetString()} {use.GetProperty("id").GetString()}"));
        await map.Page.Ask("imports.move", new { files = new[] { new { path, name = @"war3mapImported\horn.wav" } } });
        var sounds = (await map.Page.Ask("sounds.list")).GetProperty("sounds").EnumerateArray();
        Assert.All(sounds, sound => Assert.Equal("war3mapImported/horn.wav", sound.GetProperty("path").GetString()));
    }

    [Fact]
    public async Task Another_file_for_the_only_language_that_a_sound_has_one_for_has_its_length_in_the_script()
    {
        using var map = await WithTone();
        await map.Page.Ask("sounds.add", new { paths = new[] { Tone }, music = false });
        await map.Page.Ask("imports.move", new { files = new[] { new { path = Tone.Replace('/', '\\'), locale = "deDE" } } });
        await map.Save();

        var upload = (await map.Page.Ask("imports.upload", new { bytes = Convert.ToBase64String(SoundBytes.Wav(2000)) })).GetInt32();
        const string path = @"_Locales\deDE.w3mod\war3mapImported\testtone.wav";
        await map.Page.Ask("imports.add", new { files = new[] { new { path, upload } }, replace = true });
        await map.Save();
        Assert.Contains("SetSoundDuration(gg_snd_testtone, 2000)", map.Script);
    }

    // A protected map can list a file that is not there.
    [Fact]
    public async Task A_damaged_file_of_a_sound_counts_as_none()
    {
        const string ForDe = @"_DE.w3mod\war3mapImported\testtone.wav";
        using var map = await WithTone();
        await map.Page.Ask("sounds.add", new { paths = new[] { Tone }, music = false });
        await Import(ForDe, SoundBytes.Wav(3000));
        await map.Save();
        DamagedFile.In(map.OnDisk.Path, ForDe);
        await map.Reopen();

        var file = await map.Page.Ask("sounds.file", new { path = Tone });
        Assert.Equal((1000, @"war3mapImported\testtone.wav"), (file.GetProperty("milliseconds").GetInt32(), file.GetProperty("path").GetString()));
        await map.Page.Ask("sounds.add", new { paths = new[] { Tone }, music = false });
        await Import(@"war3mapImported\testtone.wav", SoundBytes.Wav(2000), replace: true);
        await map.Page.Ask("sounds.rename", new { number = 1, name = "Horn" });

        Assert.Equal("", await map.Save());
        Assert.Contains("SetSoundDuration(gg_snd_Horn, 2000)", map.Script);
        Assert.Contains("SetSoundDuration(gg_snd_testtone01, 2000)", map.Script);

        async Task Import(string path, byte[] bytes, bool replace = false)
        {
            var upload = (await map.Page.Ask("imports.upload", new { bytes = Convert.ToBase64String(bytes) })).GetInt32();
            await map.Page.Ask("imports.add", new { files = new[] { new { path, upload } }, replace });
        }
    }

    // The Files page asks the sounds too.
    [Fact]
    public async Task Sounds_whose_file_another_program_had_show_once_it_can_be_read()
    {
        using var files = TempMap.Of("we-3.0");
        Directory.CreateDirectory(Path.Combine(files.Folder, "war3mapImported"));
        File.WriteAllBytes(Path.Combine(files.Folder, @"war3mapImported\testtone.wav"), SoundBytes.Wav(1000));
        var sounds = Path.Combine(files.Folder, "war3map.w3s");
        File.WriteAllBytes(sounds, Fixtures.Bytes("we-sounds/edited.w3s"));
        using var page = new Page();
        await page.Core.Start();
        await page.Ask("map.open", new { path = files.Map });
        using (new FileStream(sounds, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Equal(0, await Uses());
            var none = await page.Ask("sounds.list");
            Assert.Equal((0, JsonValueKind.String), (none.GetProperty("sounds").GetArrayLength(), none.GetProperty("problem").ValueKind));
        }

        Assert.Equal(1, await Uses());
        var list = await page.Ask("sounds.list");
        Assert.Equal((5, JsonValueKind.Null), (list.GetProperty("sounds").GetArrayLength(), list.GetProperty("problem").ValueKind));
        await page.Ask("sounds.remove", new { numbers = new[] { list.GetProperty("sounds")[0].GetProperty("number").GetInt32() } });

        async Task<int> Uses() =>
            (await page.Ask("imports.uses", new { paths = new[] { @"war3mapImported\testtone.wav" } }))[0].GetProperty("uses").GetArrayLength();
    }

    private static async Task<string> SoundOfCamp(ScriptedMap map) =>
        (await map.Page.Ask("terrain.scene", new { mode = "sd" })).GetProperty("regions").EnumerateArray()
            .Single(region => region.GetProperty("name").GetString() == "Camp").GetProperty("sound").GetString()!;

    private static async Task<ScriptedMap> WithTone()
    {
        var map = await ScriptedMap.Open();
        var path = Tone.Replace('/', '\\');
        map.OnDisk.Write([(path, SoundBytes.Wav(1000)), (ImportList.FileName, ImportList.With(map.OnDisk.Read(ImportList.FileName), path, 0)!)]);
        await map.Reopen();
        return map;
    }
}
