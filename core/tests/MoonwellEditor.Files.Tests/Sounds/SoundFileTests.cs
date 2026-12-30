using System.Buffers.Binary;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Files.Sounds;

namespace MoonwellEditor.Files.Tests.Sounds;

public class SoundFileTests
{
    [Theory]
    [InlineData(1000)]
    [InlineData(1234)]
    public void A_wave_plays_as_long_as_its_data(int milliseconds)
    {
        var file = SoundBytes.Wav(milliseconds);
        Assert.Equal(new SoundFile(SoundFormat.Wav, milliseconds), SoundFile.Read(file));

        // One with a chunk of an odd size before the sound, and with less of it than it says.
        byte[] other = [.. file[..36], .. "LIST"u8, 3, 0, 0, 0, 1, 2, 3, 0, .. file[36..^4000]];
        Assert.Equal(new SoundFile(SoundFormat.Wav, milliseconds - 500), SoundFile.Read(other));
    }

    [Fact]
    public void An_ogg_plays_until_the_sample_its_last_page_ends_with()
    {
        var file = new byte[200];
        "OggS"u8.CopyTo(file);
        "\u0001vorbis"u8.CopyTo(file.AsSpan(28));
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(40), 44100);
        "OggS"u8.CopyTo(file.AsSpan(100));
        BinaryPrimitives.WriteInt64LittleEndian(file.AsSpan(106), 66150);

        Assert.Equal(new SoundFile(SoundFormat.Ogg, 1500), SoundFile.Read(file));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_flac_says_how_many_samples_it_has(bool tagged)
    {
        var file = new byte[60];
        "fLaC"u8.CopyTo(file);
        BinaryPrimitives.WriteUInt64BigEndian(file.AsSpan(18), (48000UL << 44) | 120000);

        // A tag of 5 bytes before it, as some programs write.
        byte[] tag = tagged ? [.. "ID3"u8, 4, 0, 0, 0, 0, 0, 5, 1, 2, 3, 4, 5] : [];
        Assert.Equal(new SoundFile(SoundFormat.Flac, 2500), SoundFile.Read([.. tag, .. file]));
    }

    // The game's and World Editor's (3.0.1.24371) lengths of files made with ffmpeg: the first frame, the file's size without its tag.
    [Theory]
    [InlineData(new byte[] { 0xFF, 0xFB, 0x60, 0xC0 }, 24_294, 2455)] // 80 kilobits: 93 frames of 261 or 262 bytes
    [InlineData(new byte[] { 0xFF, 0xFB, 0x80, 0xC0 }, 1_162_240, 82_991)] // 112 kilobits: 3178 of 365 or 366
    [InlineData(new byte[] { 0xFF, 0xFB, 0x94, 0x00 }, 117_504, 7368)] // 48000 samples a second: 306 of 384
    [InlineData(new byte[] { 0xFF, 0xF3, 0x80, 0xC4 }, 58_932, 7444)] // MPEG 2, 22050 samples a second: 282 of 208 or 209
    public void An_mp3_is_as_long_as_the_game_works_out_from_its_first_frame(byte[] frame, int size, int milliseconds)
    {
        var file = new byte[size];
        frame.CopyTo(file, 0);
        Assert.Equal(new SoundFile(SoundFormat.Mp3, milliseconds), SoundFile.Read(file));

        // A tag does not count.
        byte[] tag = [.. "ID3"u8, 3, 0, 0, 0, 0, 8, 0, .. new byte[1024]];
        Assert.Equal(new SoundFile(SoundFormat.Mp3, milliseconds), SoundFile.Read([.. tag, .. file]));
    }

    [Theory]
    [InlineData(new byte[] { 0xFF, 0xFB, 0x50, 0x00 }, 36, 128, 3343)]
    [InlineData(new byte[] { 0xFF, 0xF3, 0x84, 0x64 }, 21, 223, 10_704)] // MPEG 2: twice as long as it plays
    public void An_mp3_can_say_how_many_frames_it_has(byte[] frame, int at, int frames, int milliseconds)
    {
        var file = new byte[34_759];
        frame.CopyTo(file, 0);
        "Xing"u8.CopyTo(file.AsSpan(at));
        file[at + 7] = 1;
        BinaryPrimitives.WriteInt32BigEndian(file.AsSpan(at + 8), frames);
        Assert.Equal(new SoundFile(SoundFormat.Mp3, milliseconds), SoundFile.Read(file));
    }

    [Fact]
    public void A_file_of_another_kind_is_no_mp3()
    {
        var random = new Random(1);
        for (var i = 0; i < 100; i++)
        {
            // The head of an M4A file, and then what could be anything.
            var file = new byte[66_000];
            random.NextBytes(file);
            "\0\0\0\u0020ftypM4A "u8.CopyTo(file);
            Assert.Equal(SoundFile.None, SoundFile.Read(file));
        }
    }

    [Fact]
    public void An_mp3_can_have_something_before_its_first_frame()
    {
        // 128 kilobits and 44100 samples a second: 417 bytes a frame.
        var file = new byte[100 + (3 * 417)];
        for (var frame = 0; frame < 3; frame++)
        {
            new byte[] { 0xFF, 0xFB, 0x90, 0x00 }.CopyTo(file, 100 + (frame * 417));
        }

        Assert.Equal(SoundFormat.Mp3, SoundFile.Read(file).Format);
        Assert.Equal(SoundFormat.Mp3, SoundFile.Read(file[..517]).Format);
        Assert.Equal(SoundFile.None, SoundFile.Read([.. file[..517], .. new byte[417]]));
    }

    [Fact]
    public void What_is_no_sound_has_no_length()
    {
        Assert.Equal(SoundFile.None, SoundFile.Read(null));
        Assert.Equal(SoundFile.None, SoundFile.Read([]));
        Assert.Equal(SoundFile.None, SoundFile.Read("a text"u8.ToArray()));
        foreach (var format in new[] { SoundBytes.Wav(100), [.. "OggS"u8], [.. "fLaC"u8], [0xFF, 0xFB, 0x90, 0x00] })
        {
            for (var length = 0; length < Math.Min(format.Length, 45); length++)
            {
                Assert.Equal(0, SoundFile.Read(format[..length]).Milliseconds);
            }
        }

        Assert.True(SoundFile.IsNamedSo("a/B.Flac"));
        Assert.False(SoundFile.IsNamedSo("a.wav/b"));
    }

    // The label, the values and the lengths that World Editor 3.0.1 gave these.
    [InstallFact]
    public void The_games_sounds_have_the_row_of_its_tables_they_are_played_by()
    {
        var sounds = new GameSounds(TestGame.Files);
        var none = new MapSoundFiles(_ => null, _ => []);

        Assert.InRange(sounds.All.Count, 8000, 20000);
        Assert.Equal(sounds.All.Count, sounds.All.DistinctBy(sound => sound.Path.ToLowerInvariant()).Count());
        var rain = sounds.Find(@"Abilities\Spells\Demon\RainOfFire\RainOfFireLoop1.wav")!;
        Assert.Equal(new GameSound("Abilities/Spells/Demon/RainOfFire/RainOfFireLoop1.flac", "RainOfFireLoop", false), rain);
        var label = sounds.Label("RainOfFireLoop")!;
        Assert.Equal((127, 13, 750f, 3000f, 3000f), (label.Volume, label.Channel, label.MinDistance, label.MaxDistance, label.DistanceCutoff));
        Assert.True(label is { Is3D: true, Looping: false, Effect: "SpellsEAX" });
        Assert.Equal("StarfallTarget", sounds.Find("Abilities/Spells/Demon/RainOfFire/RainOfFireTarget1.flac")!.Label);
        Assert.Equal("H01Arthas02", sounds.Find("Sound/Dialogue/HumanCampaign/Human01/H01Arthas02.flac")!.Label);
        var march = sounds.Find("Sound/Music/mp3Music/AllianceBattleMarch.mp3")!;
        Assert.True(march is { Music: true, Label: "AllianceBattleMarch" });
        Assert.Equal(march.Path, sounds.PathOf("Sound/Music/mp3Music/AllianceBattleMarch.mp3"));
        Assert.EndsWith(".ogg", march.Path);

        Assert.Equal(4000, sounds.FileOf(rain.Path, none).Milliseconds);
        Assert.All(SoundFile.Extensions, kind => Assert.Equal(4000, sounds.FileOf(Path.ChangeExtension(rain.Path, kind), none).Milliseconds));
        Assert.Equal(new SoundFile(SoundFormat.Wav, 100), sounds.FileOf(rain.Path, new MapSoundFiles(_ => SoundBytes.Wav(100), _ => [])));
        Assert.Equal(SoundFile.None, sounds.FileOf("Sound/NoSuch.wav", none));
    }
}
