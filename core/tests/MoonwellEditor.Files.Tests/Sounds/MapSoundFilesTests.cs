using MoonwellEditor.Files.Sounds;

namespace MoonwellEditor.Files.Tests.Sounds;

public sealed class MapSoundFilesTests
{
    // What the game plays in Definitive Edition, and what it plays by for a path, whatever the extension.
    [Fact]
    public void The_file_of_a_sound_is_the_one_for_Definitive_Edition_then_the_one_for_all_and_then_any_other()
    {
        var files = new List<string>
        {
            @"_DE.w3mod\a\tone.ogg", @"a\tone.wav", @"_HD.w3mod\a\tone.wav", @"_Locales\deDE.w3mod\A\Tone.mp3", @"other\a\tone.wav",
        };
        var expected = files.Take(4).ToList();
        foreach (var file in expected)
        {
            Assert.Equal(file, Find("a/tone.wav"));
            files.Remove(file);
        }

        Assert.Null(Find("a/tone.wav"));

        string? Find(string path) => new MapSoundFiles(
            each => files.Contains(each, StringComparer.OrdinalIgnoreCase) ? [1] : null,
            extension => [.. files.Where(file => file.EndsWith(extension, StringComparison.OrdinalIgnoreCase))]).Find(path)?.Path;
    }
}
