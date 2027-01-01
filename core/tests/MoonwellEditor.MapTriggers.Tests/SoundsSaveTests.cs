using System.Text;
using Moonwell.GameData;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Files.Sounds;
using MoonwellEditor.Session;
using MoonwellEditor.Sounds;
using MoonwellEditor.Triggers;

namespace MoonwellEditor.MapTriggers.Tests;

/// <summary>What becomes of the script and the triggers when the map's sounds are edited.</summary>
public sealed class SoundsSaveTests
{
    private const string Rain = "Abilities/Spells/Demon/RainOfFire/";
    private const string Tone = "war3mapImported/testtone.wav";

    private const string List = """
        [TriggerTypes]
        sound=0,1,1,X
        [TriggerActions]
        StartSound=0,sound
        _StartSound_DisplayName="Play"
        _StartSound_Parameters="Play ",~Sound
        """;

    private const string Library = """
        native CreateTrigger takes nothing returns trigger
        native TriggerAddAction takes trigger t, code c returns triggeraction
        native StartSound takes sound s returns nothing
        """;

    [InstallFact]
    public void The_script_gets_the_sounds_as_World_Editor_writes_them()
    {
        using var map = EditedMap.Small(install: true);
        PutTone(map);

        // As in tests/fixtures/we-sounds.
        var numbers = map.Sounds.Add([$"{Rain}RainOfFireLoop1.flac", $"{Rain}RainOfFireTarget1.flac"], music: false);
        var music = Assert.Single(map.Sounds.Add([$"{Rain}RainOfFireTarget2.flac"], music: true));
        Assert.Equal("", map.Save());
        AssertSounds("made", map);

        map.Sounds.Rename(numbers[0], "TestLoop");
        map.Sounds.Change(new SetSoundsArgs(
            [numbers[0]], Looping: true, Volume: 100, FadeIn: 11, FadeOut: 22, Pitch: 1.5f, MinDistance: 700, MaxDistance: 2900,
            DistanceCutoff: 2800, Effect: "HeroAcksEAX", Channel: 22));
        map.Sounds.Change(new SetSoundsArgs(
            [numbers[1]], FadeIn: 127, FadeOut: 127, Pitch: 2, MinDistance: 100000, MaxDistance: 100000, DistanceCutoff: 100000));
        map.Sounds.Rename(music, "TestMusic");
        map.Sounds.Add([Tone], music: false);
        map.Sounds.Add(["Sound/Music/mp3Music/AllianceBattleMarch.ogg"], music: true);
        Assert.Equal("", map.Save());
        AssertSounds("edited", map);

        // Without any, the script is what it was.
        map.Sounds.Remove([.. map.Sounds.Shown().Sounds.Select(sound => sound.Number)]);
        Assert.Equal("", map.Save());
        Assert.DoesNotContain("InitSounds", map.Script);
        Assert.DoesNotContain("gg_snd_", map.Script);
    }

    // As when the game was updated beside the editor, which then does not find its files where they were.
    [InstallFact]
    public void A_sound_of_the_game_that_cannot_be_read_does_not_keep_the_map_from_being_saved()
    {
        var game = new ChangedGame(TestGame.Files);
        using var map = EditedMap.Small(install: true, sounds: new GameSounds(game));
        map.Sounds.Add([$"{Rain}RainOfFireLoop1.flac", $"{Rain}RainOfFireTarget1.flac"], music: false);

        game.Unreadable = $"{Rain}RainOfFireTarget1.flac";
        var note = $"The map was saved, but the game's {game.Unreadable} could not be read, so the script has 4 seconds as its length.";
        Assert.Equal(note, map.Save());
        Assert.False(map.Map.State().Dirty);
        Assert.Contains("SetSoundDuration(gg_snd_RainOfFireLoop1, ", map.Script);
        Assert.Contains("SetSoundDuration(gg_snd_RainOfFireTarget1, 4000)", map.Script);

        // It is measured again until it can be read.
        Assert.Equal(note, map.Save());
        game.Unreadable = null;
        Assert.Equal("", map.Save());
        Assert.Contains("SetSoundDuration(gg_snd_RainOfFireTarget1, 3000)", map.Script);
        Assert.Empty(map.Map.Save().Written);
    }

    // As in tests/fixtures/we-sounds: a sound for each case of World Editor's rules, which it wrote the script of.
    [InstallFact]
    public void Every_value_is_written_by_the_rules_of_World_Editor()
    {
        using var map = EditedMap.Small(install: true);
        (string File, int Length)[] files =
        [
            ("war3mapImported/a.wav", 1234), ("war3mapImported/b.wav", 1360), ("war3mapImported/c.mp3", 2455), ("war3mapImported/e.flac", 2639),
            ("war3mapImported/f.mp3", 281600), ("war3mapImported/g.mp3", 82991), ("own/folder/h.wav", 279), ("own/folder/Unlisted.wav", 503),
            // World Editor gives one that is not there the length of the sound before it.
            ("war3mapImported/none.wav", 503),
        ];
        foreach (var (file, length) in files)
        {
            Put(map, file, length);
        }

        map.PutFile("war3map.w3s", Fixtures.Bytes("we-sounds/rules.w3s"));
        Assert.Equal("", map.Save());
        AssertSounds("rules", map);
    }

    [InstallFact]
    public void In_a_campaign_map_an_edit_changes_the_lines_of_its_sound_alone()
    {
        using var map = EditedMap.Of("Campaign/Classic/TFT/HumanX04.w3x");
        var before = map.Script.Split('\n');
        var sound = map.Sounds.Shown().Sounds.First(each => each is { Music: false, Volume: > 50 });

        map.Sounds.Change(new SetSoundsArgs([sound.Number], Volume: 33));
        Assert.Equal("", map.Save());

        var after = map.Script.Split('\n');
        Assert.Equal($"    call SetSoundVolume( {sound.ScriptName}, 33 )", Assert.Single(after.Except(before)).TrimEnd());
        Assert.Equal(before.Length, after.Length);

        map.Sounds.Rename(sound.Number, "Renamed");
        Assert.Equal("", map.Save());
        Assert.DoesNotContain(sound.ScriptName + " ", map.Script);
        Assert.Equal(before.Length, map.Script.Split('\n').Length);
    }

    [Fact]
    public void The_triggers_follow_a_renamed_sound_and_hold_nothing_once_it_is_gone()
    {
        using var map = Named(out var sound, out var trigger);

        map.Sounds.Rename(sound, "Trumpet");
        Assert.Equal("", map.Save());
        Assert.Contains("StartSound(gg_snd_Trumpet)", map.Script);
        Assert.DoesNotContain("gg_snd_testtone", map.Script);

        var uses = map.Triggers.Uses(new HashSet<string> { "gg_snd_Trumpet" });
        Assert.Equal([new TriggerUser(trigger, "Untitled Trigger 001", InText: false)], uses.Users);
        Assert.Equal(["Untitled Trigger 001"], uses.Emptied);

        map.Triggers.Document.Copy(trigger, "0");
        map.Sounds.Remove([sound]);
        Assert.Null(Value(map, trigger));
        Assert.Equal(1, map.Map.State().Parts["triggers"].Changes);
        Assert.Empty(map.Triggers.Uses(new HashSet<string> { "gg_snd_Trumpet" }).Users);

        // What was copied before does not bring the name back.
        map.Triggers.Edit(edits => edits.Paste(trigger, new FunctionPlace()));
        Assert.Null(Value(map, trigger, 1));
        map.Map.Undo();

        Assert.True(map.Map.Undo());
        Assert.Equal("gg_snd_Trumpet", Value(map, trigger));
        Assert.Equal("", map.Save());
        Assert.Contains("StartSound(gg_snd_Trumpet)", map.Script);
    }

    [Fact]
    public void Code_of_the_users_is_told_and_does_not_follow()
    {
        using var map = Named(out var sound, out var trigger);
        var code = map.Triggers.Edit(edits => edits.Add(TriggerItemKind.Script, 0));
        map.Triggers.Edit(edits => edits.SetCode(code, "function Mine()\nStartSound(gg_snd_testtone)\nend"));
        map.Triggers.Edit(edits => edits.SetHeader(null, "-- gg_snd_testtone2 is another one"));
        Assert.Equal("", map.Save());
        map.Reopen();

        var uses = map.Triggers.Uses(new HashSet<string> { "gg_snd_testtone" });

        Assert.Equal([trigger, code], uses.Users.Select(user => user.Id));
        Assert.Equal([false, true], uses.Users.Select(user => user.InText));
        Assert.Single(uses.Emptied);
        map.Sounds.Rename(sound, "Trumpet");
        Assert.Contains("gg_snd_testtone", map.Save());
    }

    // A map whose files of triggers do not go together: they are shown, and stay as they are.
    [Fact]
    public void Triggers_that_are_read_only_are_told_and_lose_nothing()
    {
        using var map = Named(out _, out var trigger);
        File.WriteAllBytes(Path.Combine(map.Location, "war3map.wct"), [.. map.OnDisk("war3map.wct")!, 0, 0, 0, 0]);
        map.Reopen();
        Assert.NotNull(map.Triggers.Tree.Problem);

        var uses = map.Triggers.Uses(new HashSet<string> { "gg_snd_testtone" });

        Assert.Equal([trigger], uses.Users.Select(user => user.Id));
        Assert.Empty(uses.Emptied);
    }

    [Fact]
    public void Another_file_at_the_path_of_a_sound_gives_it_another_length()
    {
        using var map = Named(out var sound, out _, "testtone.wav");
        Assert.Contains("SetSoundDuration(gg_snd_testtone, 1000)", map.Script);

        // The script's own length stays for as long as the file is the same: another World Editor measured it.
        map.Rewrite(script => script.Replace("testtone, 1000)", "testtone, 987)", StringComparison.Ordinal));
        map.Sounds.Change(new SetSoundsArgs([sound], Volume: 50));
        Assert.Equal("", map.Save());
        Assert.Contains("SetSoundDuration(gg_snd_testtone, 987)", map.Script);

        map.PutFile("testtone.wav", SoundBytes.Wav(2500));
        Assert.Equal("", map.Save());
        Assert.Contains("SetSoundDuration(gg_snd_testtone, 2500)", map.Script);
    }

    [Fact]
    public void A_sounds_file_can_be_called_like_a_sound_in_the_script()
    {
        using var map = EditedMap.Small();
        PutTone(map, "gg_snd_Horn.wav");
        map.Sounds.Add(["gg_snd_Horn.wav"], music: false);

        Assert.Equal("", map.Save());
    }

    [Fact]
    public void Another_file_gives_a_sound_its_length_also_after_a_save_that_failed()
    {
        using var map = EditedMap.Small();
        PutTone(map, "tone.wav");
        map.Sounds.Add(["tone.wav"], music: false);
        Assert.Equal("", map.Save());

        map.PutFile("tone.wav", SoundBytes.Wav(2500));
        map.Triggers.Edit(edits => edits.Add(TriggerItemKind.Comment, 0));
        map.SaveHalf("war3map.wtg");
        Assert.Equal("", map.Save());

        Assert.Contains("SetSoundDuration(gg_snd_tone, 2500)", map.Script);
    }

    [Fact]
    public void Another_file_gives_a_sound_its_length_whatever_its_name()
    {
        using var map = EditedMap.Small();
        PutTone(map, "tone.wav");
        map.Sounds.Add(["tone.wav"], music: false);
        map.PutFile("tone.bin", SoundBytes.Wav(1000));
        map.Map.Do(map.Sounds, edit => map.Map.FilesChanged(
            edit, new FileChanges(new Dictionary<string, string> { ["tone.wav"] = "tone.bin" }, [], _ => true)));
        Assert.Equal("", map.Save());
        Assert.Contains("CreateSound(\"tone.bin\"", map.Script);

        map.PutFile("tone.bin", SoundBytes.Wav(2500));
        Assert.Equal("", map.Save());

        Assert.Contains("SetSoundDuration(gg_snd_tone, 2500)", map.Script);
    }

    [Fact]
    public void Another_file_gives_a_sound_its_length_once_the_sounds_go_into_the_script()
    {
        using var map = EditedMap.Small();
        PutTone(map, "tone.wav");
        var sound = map.Sounds.Add(["tone.wav"], music: false)[0];
        var code = map.Triggers.Edit(edits => edits.Add(TriggerItemKind.Script, 0));
        map.Triggers.Edit(edits => edits.SetCode(code, "function Mine()\nStartSound(gg_snd_tone)\nend"));
        Assert.Equal("", map.Save());

        map.Sounds.Rename(sound, "Horn");
        map.PutFile("tone.wav", SoundBytes.Wav(2500));
        Assert.NotEqual("", map.Save()); // the code still uses gg_snd_tone
        map.Triggers.Edit(edits => edits.SetCode(code, "function Mine()\nStartSound(gg_snd_Horn)\nend"));
        Assert.Equal("", map.Save());

        Assert.Contains("SetSoundDuration(gg_snd_Horn, 2500)", map.Script);
    }

    // The small map with an imported sound and a trigger that plays it, saved.
    private static EditedMap Named(out int sound, out int trigger, string file = Tone)
    {
        var map = EditedMap.Small(functions: path => path switch
        {
            @"UI\TriggerData.txt" => Encoding.UTF8.GetBytes(List),
            @"scripts\common.j" => Encoding.UTF8.GetBytes(Library),
            _ => null,
        });
        PutTone(map, file);
        sound = Assert.Single(map.Sounds.Add([file], music: false));
        trigger = map.Triggers.Edit(edits =>
        {
            var id = edits.Add(TriggerItemKind.Trigger, 0);
            edits.AddFunction(id, new FunctionPlace(), FunctionKind.Action, "StartSound");
            edits.SetParameter(id, "0/p0", ParameterKind.Variable, "gg_snd_testtone");
            return id;
        });
        Assert.Equal("", map.Save());
        Assert.Contains("StartSound(gg_snd_testtone)", map.Script);
        return map;
    }

    private static string? Value(EditedMap map, int trigger, int action = 0) =>
        map.Triggers.Document.Trigger(trigger, map.Triggers.Names).Actions[action].Sentence
            .Single(part => part.Parameter != null).Parameter! is { Kind: ParameterKind.Variable } parameter ? parameter.Value : null;

    private static void PutTone(EditedMap map, string file = Tone) => Put(map, file, 1000);

    private static void Put(EditedMap map, string file, int milliseconds)
    {
        var path = Path.Combine(map.Location, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, SoundBytes.Wav(milliseconds));
    }

    private static void AssertSounds(string fixture, EditedMap map)
    {
        Assert.Equal(Fixtures.Bytes($"we-sounds/{fixture}.w3s"), map.OnDisk("war3map.w3s"));
        var parts = Encoding.UTF8.GetString(Fixtures.Bytes($"we-sounds/{fixture}.lua")).Split("\n\n");
        Assert.Contains(parts[0] + "\n", map.Script);
        var from = map.Script.IndexOf("function InitSounds()", StringComparison.Ordinal);
        Assert.Equal(parts[1], map.Script[from..(map.Script.IndexOf("\nend\n", from, StringComparison.Ordinal) + "\nend\n".Length)]);
        Assert.Contains("InitSounds()\n", map.Script[map.Script.IndexOf("function main()", StringComparison.Ordinal)..]);
    }

    private sealed class ChangedGame(IGameFiles files) : IGameFiles
    {
        public string? Unreadable { get; set; }

        public byte[]? File(string path, GraphicsMode mode, string? tileset = null) =>
            path == Unreadable ? throw new InvalidDataException("a file is not BLTE-encoded") : files.File(path, mode, tileset);

        public bool Has(string path, GraphicsMode mode, string? tileset = null) => files.Has(path, mode, tileset);

        public bool IsMaps(string path) => files.IsMaps(path);

        public IReadOnlyList<string> List(string folder, string extension, GraphicsMode mode) => files.List(folder, extension, mode);

        public IReadOnlyList<MetaRow>? Table(string path) => files.Table(path);
    }
}
