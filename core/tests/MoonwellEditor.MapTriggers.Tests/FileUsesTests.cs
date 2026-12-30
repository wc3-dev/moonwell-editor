using MoonwellEditor.Session;
using MoonwellEditor.Triggers;

namespace MoonwellEditor.MapTriggers.Tests;

/// <summary>Which files the map's triggers and its script name.</summary>
public sealed class FileUsesTests
{
    private const string Fire = @"war3mapImported\Fire.mdx";

    // An import can have such signs in its path, and they end a name in any other text.
    [Theory]
    [InlineData(@"war3mapImported\Rain.mp3")]
    [InlineData(@"war3mapImported\Rain, Thunder.mp3")]
    [InlineData(@"war3mapImported\Rain=Thunder.mp3")]
    [InlineData("Rain, Thunder.mp3")]
    public void A_variable_that_starts_with_the_path_of_a_file_names_it(string path)
    {
        using var map = WithStrings();

        AddVariable(map, path);

        var use = Assert.Single(map.Triggers.FileUses(), use => use.File == path);
        Assert.Equal((FileUser.Variable, "Song", true), (use.User, use.Name, use.Follows));
    }

    [Theory]
    [InlineData("PlayMusic(\"war3mapImported\\\\Rain, Thunder.mp3\")")]
    [InlineData("PlayMusic('war3mapImported\\\\Rain, Thunder.mp3')")]
    [InlineData("PlayMusic([[war3mapImported\\Rain, Thunder.mp3]])")]
    public void Code_names_a_file_with_a_comma_in_its_path(string code)
    {
        using var map = WithStrings();

        map.Triggers.Edit(edits => edits.SetHeader(null, code));

        var use = Assert.Single(map.Triggers.FileUses(), use => use.File == @"war3mapImported\Rain, Thunder.mp3");
        Assert.Equal((FileUser.Script, false), (use.User, use.Follows));
    }

    [Fact]
    public void Two_texts_beside_each_other_are_two_names()
    {
        using var map = WithStrings();

        map.Triggers.Edit(edits => edits.SetHeader(null, "Play(\"One.mp3\", \"Two.mp3\")"));

        Assert.Equal(["One.mp3", "Two.mp3"], map.Triggers.FileUses().Where(use => use.User == FileUser.Script).Select(use => use.File));
    }

    // Its script keeps its own triggers.
    [Fact]
    public void What_a_protected_maps_script_names_is_told_also_with_a_trigger_added()
    {
        using var map = EditedMap.Protected();
        map.Rewrite(script => script + "\nfunction Fire() AddSpecialEffect(\"war3mapImported\\\\Fire.mdx\", 0, 0) end\n");
        Assert.Contains(map.Triggers.FileUses(), use => use.File == Fire);

        map.Triggers.Edit(edits => edits.Add(TriggerItemKind.Trigger, 0));
        Assert.Contains(map.Triggers.FileUses(), use => use.File == Fire);

        map.Save();
        Assert.Contains(map.Triggers.FileUses(), use => use.File == Fire);
    }

    // What the script has from the triggers is told once, and once it is without them no more.
    [Fact]
    public void What_the_last_variable_named_is_told_no_more_once_the_script_is_without_it()
    {
        using var map = WithStrings();
        var id = AddVariable(map, Fire);
        map.Save();
        Assert.Contains("Fire.mdx", map.Script);
        Assert.Equal(FileUser.Variable, Assert.Single(map.Triggers.FileUses(), use => use.File == Fire).User);

        var before = map.Triggers.FileUsesVersion;
        map.Triggers.Edit(edits => edits.Delete(id));
        map.Save();

        Assert.DoesNotContain("Fire.mdx", map.Script);
        Assert.DoesNotContain(map.Triggers.FileUses(), use => use.File == Fire);
        Assert.NotEqual(before, map.Triggers.FileUsesVersion);
    }

    // The script cannot have the triggers while one has no value, and goes on naming what it named.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void What_the_triggers_that_the_script_kept_name_is_told_until_it_has_others(bool opensAgain)
    {
        using var map = WithStrings();
        var variable = AddVariable(map, Fire);
        Assert.Equal("", map.Save());
        map.Triggers.Edit(edits => edits.AddFunction(edits.Add(TriggerItemKind.Trigger, 0), new FunctionPlace(), FunctionKind.Action, "Say"));
        Assert.NotEqual("", map.Save());
        if (opensAgain)
        {
            map.Reopen();
        }

        map.Triggers.Edit(edits => edits.Delete(variable));

        Assert.Equal((FileUser.File, "war3map.lua"), Told());
        map.Save();
        Assert.Equal((FileUser.File, "war3map.lua"), Told());

        (FileUser User, string Name) Told() =>
            Assert.Single(map.Triggers.FileUses().Where(use => use.File == Fire).Select(use => (use.User, use.Name)));
    }

    private static EditedMap WithStrings() => EditedMap.Small(functions: name =>
        name == @"UI\TriggerData.txt" ? "[TriggerTypes]\nstring=0,1,1,String\n[TriggerActions]\nSay=0,string\n"u8.ToArray() : null);

    private static int AddVariable(EditedMap map, string initial) =>
        map.Triggers.Edit(edits => edits.AddVariable(new VariableInput("Song", "string", false, 1, initial), 0));
}
