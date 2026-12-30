using War3Net.Build.Audio;
using War3Net.Build.Extensions;

namespace MoonwellEditor.Sounds.Tests;

public sealed class SoundPartTests : IDisposable
{
    private const string FileName = MapSounds.FileName;
    private const string Tone = "war3mapImported/testtone.wav";

    private static readonly Lazy<GameSounds> Game = new(() => new GameSounds(TestGame.Files));

    private readonly TempMap _files = TempMap.Of(null);

    [Fact]
    public void World_Editors_sounds_show_with_its_usual_values_for_those_the_file_leaves_out()
    {
        var (map, sounds) = Open("edited");

        var shown = sounds.Shown();

        Assert.Null(shown.Problem);
        Assert.Equal(["TestLoop", "RainOfFireTarget1", "TestMusic", "testtone", "AllianceBattleMarch"], shown.Sounds.Select(sound => sound.Name));
        var loop = shown.Sounds[0];
        Assert.Equal("gg_snd_TestLoop", loop.ScriptName);
        Assert.Equal((true, true, true, false, false), (loop.Looping, loop.Is3D, loop.StopOutOfRange, loop.Music, loop.Imported));
        Assert.Equal((100, 1.5f, 11, 22, 22), (loop.Volume, loop.Pitch, loop.FadeIn, loop.FadeOut, loop.Channel));
        Assert.Equal((700f, 2900f, 2800f, "HeroAcksEAX"), (loop.MinDistance, loop.MaxDistance, loop.DistanceCutoff, loop.Effect));
        Assert.True(shown.Sounds[2].Music);
        Assert.Equal(1, shown.Sounds[2].Pitch);
        Assert.Equal(3000, shown.Sounds[2].DistanceCutoff);
        Assert.True(shown.Sounds[3].Imported);

        // An edit that is taken back leaves the file as it was.
        sounds.Remove([loop.Number]);
        Assert.Equal(1, map.State().Parts["sounds"].Changes);
        map.Undo();
        Assert.False(map.State().Dirty);
        Assert.Empty(map.Save().Written);
    }

    [Fact]
    public void A_file_with_a_long_name_gives_a_name_that_a_sound_can_have()
    {
        var lines = new string('_', 90) + "a";
        var (long1, long2) = (new string('b', 120), new string('b', 121));
        foreach (var name in new[] { lines, long1, long2 })
        {
            Put($"{name}.wav", SoundBytes.Wav(10));
        }

        var (_, sounds) = Open(null);
        sounds.Add([$"{lines}.wav", $"{long1}.wav", $"{long2}.wav"], music: false);

        var most = SoundRules.MostName;
        Assert.Equal(
            ["gg_snd_Sound", "gg_snd_" + new string('b', most), "gg_snd_" + new string('b', most - 2) + "01"],
            sounds.Shown().Sounds.Select(sound => sound.ScriptName));
    }

    [InstallFact]
    public void Sounds_that_are_added_are_those_World_Editor_adds()
    {
        var (map, sounds) = Open(null, Game.Value);
        const string folder = "Abilities/Spells/Demon/RainOfFire/";

        sounds.Add([folder + "RainOfFireLoop1.flac", folder + "RainOfFireTarget1.flac"], music: false);
        sounds.Add([folder + "RainOfFireTarget2.flac"], music: true);
        map.Save();

        Assert.Equal(Fixtures.Bytes("we-sounds/made.w3s"), OnDisk());
        // Of music only the file and the name count.
        Assert.All(sounds.Shown().Sounds, sound => Assert.True(sound.FromGame != sound.Music && !sound.Changed));
    }

    [InstallFact]
    public void Sounds_that_are_changed_and_imported_are_as_in_World_Editor()
    {
        var (map, sounds) = Open("made", Game.Value);
        var numbers = sounds.Shown().Sounds.Select(sound => sound.Number).ToList();

        sounds.Rename(numbers[0], "TestLoop");
        sounds.Change(new SetSoundsArgs([numbers[0]], Looping: true, Volume: 100, FadeIn: 11, FadeOut: 22, Pitch: 1.5f, Effect: "HeroAcksEAX", Channel: 22));
        sounds.Change(new SetSoundsArgs([numbers[0]], MinDistance: 700, MaxDistance: 2900, DistanceCutoff: 2800));

        // Each is kept to the most it can be.
        sounds.Change(new SetSoundsArgs(
            [numbers[1]], FadeIn: 500, FadeOut: 500, Pitch: 9, MinDistance: 1e6f, MaxDistance: 1e6f, DistanceCutoff: 1e6f));
        sounds.Rename(numbers[2], "Test Music!");
        sounds.Add([Tone], music: false);
        sounds.Add(["Sound/Music/mp3Music/AllianceBattleMarch.ogg"], music: true);
        map.Save();

        Assert.Equal(Fixtures.Bytes("we-sounds/edited.w3s"), OnDisk());

        // Back to what the game has, but for its name.
        Assert.True(sounds.Shown().Sounds[0].Changed);
        sounds.Reset([numbers[0], numbers[1]]);
        Assert.False(sounds.Shown().Sounds[0].Changed);
        Assert.Equal(SoundError.NoGameValues, Refused(() => sounds.Reset([sounds.Shown().Sounds[3].Number])));
        sounds.Rename(numbers[0], "RainOfFireLoop1");
        sounds.Rename(numbers[2], "RainOfFireTarget2");
        sounds.Remove([.. sounds.Shown().Sounds.Skip(3).Select(sound => sound.Number)]);
        map.Save();
        Assert.Equal(Fixtures.Bytes("we-sounds/made.w3s"), OnDisk());
    }

    [Fact]
    public void A_second_sound_of_a_file_gets_a_name_of_its_own()
    {
        var (map, sounds) = Open(null);
        Put("war3mapImported/2nd Horn!.mp3", [1]);

        sounds.Add([Tone, Tone, @"war3mapImported\testtone.wav"], music: false);
        sounds.Add(["war3mapImported/2nd Horn!.mp3"], music: true);

        Assert.Equal(["testtone", "testtone01", "testtone02", "2ndHorn"], sounds.Shown().Sounds.Select(sound => sound.Name));
        Assert.All(sounds.Shown().Sounds.Take(3), sound => Assert.Equal(Tone, sound.Path));
        Assert.Equal(4, map.State().Parts["sounds"].Changes);
        Assert.Equal(new SoundFile(SoundFormat.Wav, 1000), sounds.FileOf(Tone));
        Assert.Equal(SoundFile.None, sounds.FileOf("war3mapImported/none.wav"));

        // All or none.
        Assert.Equal(SoundError.NoSoundFile, Refused(() => sounds.Add([Tone, "war3mapImported/none.wav"], music: false)));
        Assert.Equal(4, sounds.Shown().Sounds.Count);
    }

    [Fact]
    public async Task The_page_loads_a_file_of_the_games_by_the_path_it_has_now()
    {
        var game = new GameSounds(new GameOfSounds("Sound/Music/mp3Music/Orc1.ogg"));
        var map = new MapSubject(map => [map.Strings, new SoundPart(map, game)]);
        map.Open(_files.Map, false);
        using var runner = new MessageRunner([map, new SoundsSubject(map)]);

        // As older maps name it.
        Assert.Contains("\"path\":\"Sound/Music/mp3Music/Orc1.ogg\"", await File("Sound/Music/mp3Music/Orc1.mp3"));
        Assert.Contains("\"path\":\"Sound/NoSuch.mp3\"", await File("Sound/NoSuch.mp3"));

        Task<string> File(string path)
        {
            var reply = new TaskCompletionSource<string>();
            runner.Receive($$"""{"id":1,"command":"sounds.file","args":{"path":"{{path}}"} }""", reply.SetResult);
            return reply.Task;
        }
    }

    [Fact]
    public void A_name_that_cannot_be_is_refused()
    {
        var (map, sounds) = Open("edited");
        var number = sounds.Shown().Sounds[0].Number;

        Assert.Equal(SoundError.SoundNameTaken, Refused(() => sounds.Rename(number, "testtone")));
        Assert.Equal(SoundError.NotAName, Refused(() => sounds.Rename(number, " _!")));
        Assert.Equal(SoundError.NotAName, Refused(() => sounds.Rename(number, new string('a', SoundRules.MostName + 1))));
        Assert.Equal(SoundError.NoSound, Refused(() => sounds.Rename(99, "Horn")));
        sounds.Rename(number, "TestLoop");
        Assert.False(map.State().CanUndo);
        sounds.Rename(number, "Testtone");
        Assert.Equal("gg_snd_Testtone", sounds.Shown().Sounds[0].ScriptName);
    }

    [Fact]
    public void A_change_of_several_sounds_is_one_edit()
    {
        var (map, sounds) = Open("edited");
        var numbers = sounds.Shown().Sounds.Take(2).Select(sound => sound.Number).ToList();

        sounds.Change(new SetSoundsArgs(numbers, Volume: 70));

        Assert.Equal([70, 70], sounds.Shown().Sounds.Take(2).Select(sound => sound.Volume));
        map.Undo();
        Assert.Equal([100, 127], sounds.Shown().Sounds.Take(2).Select(sound => sound.Volume));
        Assert.False(map.State().CanUndo);
    }

    [Fact]
    public void A_file_of_an_older_layout_is_written_in_todays_once_it_is_edited()
    {
        var old = new MapSounds(MapSoundsFormatVersion.v1);
        old.Sounds.Add(new Sound
        {
            Name = "gg_snd_Horn", FilePath = @"Sound\Horn.wav", EaxSetting = "DefaultEAXON", Volume = 90, Pitch = 1, MaxDistance = 5000,
        });
        Put(FileName, Bytes(old));
        var (map, sounds) = Opened();

        Assert.Null(sounds.Shown().Problem);
        sounds.Rename(1, "Trumpet");
        map.Undo();
        Assert.Empty(map.Save().Written);
        sounds.Rename(1, "Trumpet");
        map.Save();

        using var reader = new BinaryReader(new MemoryStream(OnDisk()));
        var file = reader.ReadMapSounds();
        Assert.Equal(MapSoundsFormatVersion.v3, file.FormatVersion);
        var sound = Assert.Single(file.Sounds);
        Assert.Equal(("gg_snd_Trumpet", @"Sound\Horn.wav", 90, 5000f), (sound.Name, sound.FilePath, sound.Volume, sound.MaxDistance));
        Assert.Equal((-1, -1), (sound.DialogueTextKey, sound.DialogueSpeakerNameKey));
    }

    [Fact]
    public void Sounds_that_cannot_be_read_or_written_back_stay_as_they_are()
    {
        Put(FileName, [3, 0, 0, 0, 9, 0, 0, 0, 1]);
        var (_, sounds) = Opened();
        Assert.NotNull(sounds.Shown().Problem);
        Assert.Equal(SoundError.SoundFile, Refused(() => sounds.Add([Tone], music: false)));

        Put(FileName, [.. Fixtures.Bytes("we-sounds/edited.w3s"), 7]);
        (_, sounds) = Opened();
        Assert.Equal(5, sounds.Shown().Sounds.Count);
        Assert.Equal(SoundError.SoundFile, Refused(() => sounds.Remove([1])));
    }

    [Fact]
    public void Sounds_that_another_program_changed_are_not_written_over()
    {
        var (map, sounds) = Open("edited");
        _ = sounds.Shown();
        Put(FileName, Fixtures.Bytes("we-sounds/made.w3s"));

        Assert.Equal(MapError.ChangedOnDisk, Refused(() => sounds.Remove([1])));
        Assert.False(map.State().Dirty);
    }

    public void Dispose() => _files.Dispose();

    private static object Refused(Action edit) => Assert.Throws<RefusedException>(edit).Code;

    private static byte[] Bytes(MapSounds file)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write(file);
        }

        return stream.ToArray();
    }

    private (OpenMap Map, SoundPart Sounds) Open(string? fixture, GameSounds? game = null)
    {
        if (fixture != null)
        {
            Put(FileName, Fixtures.Bytes($"we-sounds/{fixture}.w3s"));
        }

        Put(Tone, SoundBytes.Wav(1000));
        Put(ImportList.FileName, ImportList.With(null, Tone.Replace('/', '\\'), 0)!);
        return Opened(game);
    }

    private (OpenMap Map, SoundPart Sounds) Opened(GameSounds? game = null)
    {
        game ??= new GameSounds(new NoGameFiles());
        var map = new OpenMap(MapStore.Open(_files.Map), map => [map.Strings, new SoundPart(map, game)]);
        return (map, map.Part<SoundPart>());
    }

    private void Put(string name, byte[] bytes)
    {
        var path = Path.Combine(_files.Folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes);
    }

    private byte[] OnDisk() => File.ReadAllBytes(Path.Combine(_files.Folder, FileName));
}
