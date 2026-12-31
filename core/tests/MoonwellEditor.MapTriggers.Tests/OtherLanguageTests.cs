using MoonwellEditor.MapScript;
using War3Net.Build.Info;
using Xunit.Abstractions;

namespace MoonwellEditor.MapTriggers.Tests;

/// <summary>What a save makes of the script when the map's info says the other language.</summary>
public sealed class OtherLanguageTests(ITestOutputHelper output)
{
    [InstallTheory]
    [InlineData("Maps/FrozenThrone/Community/2023Season2/(2)EchoIsles_S2_v2.2.w3x")]
    [InlineData("Maps/FrozenThrone/Community/2023Season2/(4)TwistedMeadows_S2_v1.1.w3x")]
    [InlineData("Maps/FrozenThrone/(2)EchoIsles.w3x")]
    [InlineData("Maps/FrozenThrone/(6)UpperKingdom.w3x")]
    public void A_script_that_goes_to_the_other_language_and_back_is_World_Editors_again(string name)
    {
        using var map = EditedMap.Of(name);
        var (script, lua) = (map.Script, map.Lua);

        map.Info(Switch);
        output.WriteLine(map.Save());

        Assert.NotEqual(lua, map.Lua);
        Assert.Single(ScriptFile.Names, file => map.OnDisk(file) != null);
        if (map.Lua)
        {
            Assert.DoesNotContain("endfunction", map.Script, StringComparison.Ordinal);
        }

        map.Info(Switch);
        output.WriteLine(map.Save());

        Assert.Equal(lua, map.Lua);
        Assert.Equal(script, map.Script);
    }

    [InstallFact]
    public void A_folders_script_changes_its_language_too_and_an_undone_change_leaves_it()
    {
        using var map = EditedMap.Unpacked("Maps/FrozenThrone/(2)EchoIsles.w3x");
        var script = map.Script;

        map.Info(Switch);
        map.Info(Switch);
        map.Save();
        Assert.Equal(script, map.Script);

        map.Info(Switch);
        map.Save();
        Assert.True(map.Lua);
        Assert.Null(map.OnDisk("war3map.j"));
    }

    [InstallFact]
    public void A_map_with_scripts_of_its_own_says_that_it_cannot()
    {
        using var own = EditedMap.Of("Campaign/Classic/ROC/Orc05.w3m");
        using var none = EditedMap.Of("Maps/FrozenThrone/(2)EchoIsles.w3x");

        Assert.Equal(
            "The map has scripts of its own in the triggers. World Editor changes a map's script language only without them.",
            own.Triggers.AgainstOtherLanguage());
        Assert.Null(none.Triggers.AgainstOtherLanguage());
    }

    private static void Switch(MapInfo info) =>
        info.ScriptLanguage = info.ScriptLanguage == ScriptLanguage.Lua ? ScriptLanguage.Jass : ScriptLanguage.Lua;
}
