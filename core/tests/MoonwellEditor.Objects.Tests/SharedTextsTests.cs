using War3Net.Build.Audio;
using War3Net.Build.Extensions;

namespace MoonwellEditor.Objects.Tests;

/// <summary>
/// An entry of the strings file that is an object's text, and that another file of the map may name too. None of these needs an
/// install.
/// </summary>
public sealed class SharedTextsTests
{
    [Theory]
    [InlineData("war3map.w3i")]
    [InlineData("war3map.wtg")]
    [InlineData("war3map.wct")]
    [InlineData("war3map.j")]
    [InlineData("war3map.lua")]
    [InlineData("war3mapSkin.txt")]
    public void An_entry_that_another_file_names_keeps_its_text(string name)
    {
        using var files = Named();
        File.WriteAllBytes(Path.Combine(files.Folder, name), [1, 0, .. "TRIGSTR_3 TRIGSTR_12"u8, 0]);

        Assert.Equal("Guard", EntryAfterARename(files));
    }

    [Fact]
    public void An_entry_that_only_the_object_names_gets_the_new_text()
    {
        using var files = Named();
        File.WriteAllText(Path.Combine(files.Folder, "war3map.j"), "call SetMapName(\"TRIGSTR_120\")");

        Assert.Equal("Knight", EntryAfterARename(files));
    }

    [Fact]
    public void What_a_file_that_cannot_be_read_names_is_not_known()
    {
        using var files = Named();
        using var held = new FileStream(Path.Combine(files.Folder, "war3map.j"), FileMode.Create, FileAccess.Write, FileShare.None);

        Assert.Equal("Guard", EntryAfterARename(files));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void An_entry_that_a_sound_names_as_dialogue_keeps_its_text(bool text)
    {
        using var files = Named();
        WriteSounds(files, MapSoundsFormatVersion.v3, new Sound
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
            DialogueTextKey = text ? 12 : -1,
            DialogueSpeakerNameKey = text ? -1 : 12,
        });

        Assert.Equal("Guard", EntryAfterARename(files));
    }

    [Fact]
    public void A_sound_from_before_dialogue_keys_does_not_hold_entry_zero()
    {
        using var files = Named(number: 0);
        WriteSounds(files, MapSoundsFormatVersion.v1, new Sound
        {
            Name = "gg_snd_Old",
            FilePath = "old.wav",
            EaxSetting = "",
        });

        Assert.Equal("Knight", EntryAfterARename(files, number: 0));
    }

    [Fact]
    public void A_sounds_file_with_an_unknown_format_version_keeps_the_entry_and_lets_the_edit_succeed()
    {
        using var files = Named();
        File.WriteAllBytes(Path.Combine(files.Folder, MapSounds.FileName), BitConverter.GetBytes(999));

        Assert.Equal("Guard", EntryAfterARename(files));
    }

    private static void WriteSounds(TempMap files, MapSoundsFormatVersion version, Sound sound)
    {
        using var bytes = new MemoryStream();
        using var writer = new BinaryWriter(bytes);
        writer.Write(new MapSounds(version) { Sounds = [sound] });
        writer.Flush();
        File.WriteAllBytes(Path.Combine(files.Folder, MapSounds.FileName), bytes.ToArray());
    }

    // A map where the Footman's name is entry 12 (or another number).
    private static TempMap Named(int number = 12)
    {
        var files = TempMap.Of(null);
        var skins = ObjectFile.Empty(ObjectKind.Unit);
        skins.AddOriginal("hfoo").Set("unam", 0, 0, new FieldValue.Text($"TRIGSTR_{number:000}"));
        File.WriteAllBytes(Path.Combine(files.Folder, KindFiles.NameOf(ObjectKind.Unit, skin: true)), skins.ToBytes());
        File.WriteAllText(Path.Combine(files.Folder, "war3map.wts"), $"STRING {number}\r\n{{\r\nGuard\r\n}}\r\n");
        return files;
    }

    // The entry's text once the Footman has got another name.
    private static string? EntryAfterARename(TempMap files, int number = 12)
    {
        var map = OpenedMap.Open(files.Map, TestGame.Export);
        Assert.Equal("Guard", map.Object(ObjectKind.Unit, "hfoo").Name);

        map.Set(ObjectKind.Unit, "hfoo", "unam", 0, "Knight");

        Assert.Equal("Knight", map.Object(ObjectKind.Unit, "hfoo").Name);
        return map.Strings.Get(number);
    }
}
