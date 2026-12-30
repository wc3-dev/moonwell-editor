using War3Net.Build.Info;

namespace MoonwellEditor.MapScript.Tests;

public sealed class ScriptFileTests
{
    [Fact]
    public void An_archive_may_have_its_script_in_a_folder_and_a_folder_map_only_at_the_top()
    {
        static byte[]? InFolder(string name) => name.StartsWith(@"scripts\", StringComparison.Ordinal) ? [] : null;

        Assert.Equal(@"scripts\war3map.j", ScriptFile.Find(ScriptLanguage.Jass, archive: true, InFolder));
        Assert.Equal(@"scripts\war3map.lua", ScriptFile.Find(ScriptLanguage.Lua, archive: true, InFolder));
        Assert.Null(ScriptFile.Find(ScriptLanguage.Jass, archive: false, InFolder));
        Assert.Equal("war3map.j", ScriptFile.Find(ScriptLanguage.Jass, archive: true, _ => []));
    }

    [Fact]
    public void A_script_that_is_not_utf8_has_no_text()
    {
        Assert.Equal("Café", ScriptFile.TextOf(ScriptFile.BytesOf("Café")));
        Assert.Null(ScriptFile.TextOf([0x43, 0x61, 0x66, 0xE9]));
    }
}
