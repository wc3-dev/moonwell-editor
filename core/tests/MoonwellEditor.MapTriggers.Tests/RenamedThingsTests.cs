using System.Text;
using MoonwellEditor.Files;
using MoonwellEditor.Triggers;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Script;

namespace MoonwellEditor.MapTriggers.Tests;

/// <summary>What becomes of the triggers when something on the map gets another name in the script.</summary>
public sealed class RenamedThingsTests
{
    private const string TriggersFile = War3Net.Build.Script.MapTriggers.FileName;

    private const string List = """
        [TriggerTypes]
        rect=0,1,1,X
        [TriggerActions]
        RemoveRect=0,rect
        _RemoveRect_DisplayName="Remove"
        _RemoveRect_Parameters="Remove ",~Region
        """;

    private const string Library = """
        native CreateTrigger takes nothing returns trigger
        native TriggerAddAction takes trigger t, code c returns triggeraction
        native RemoveRect takes rect r returns nothing
        """;

    private static readonly string StillUsed =
        Texts.Get("script.partUsed", ("part", Texts.Get("script.part.regions")), ("name", "gg_rct_Old"));

    // How often the game's list of functions was read, and whether it has none from now on.
    private int _reads;
    private bool _noFunctions;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_triggers_follow_a_renamed_region_in_one_step(bool opensAgain)
    {
        using var map = Named(out var trigger);
        if (opensAgain)
        {
            map.Reopen();
        }

        map.RenameRegion("New");

        Assert.Equal(1, map.Map.State().Parts["triggers"].Changes);
        Assert.Equal("gg_rct_New", Region(map, trigger));
        Assert.Equal("", map.Save());
        Assert.Contains("RemoveRect(gg_rct_New)", map.Script);
        Assert.DoesNotContain("gg_rct_Old", map.Script);

        Assert.True(map.Map.Undo());
        Assert.Equal(!opensAgain, map.Map.State().CanUndo);
        Assert.Equal("gg_rct_Old", Region(map, trigger));
        Assert.Equal("", map.Save());
        Assert.Contains("RemoveRect(gg_rct_Old)", map.Script);
        Assert.DoesNotContain("gg_rct_New", map.Script);

        Assert.True(map.Map.Redo());
        Assert.Equal("gg_rct_New", Region(map, trigger));
    }

    // The script has nothing of those.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void What_is_switched_off_follows_too(bool onlyFunction)
    {
        using var map = Named(out var trigger);
        map.Triggers.Edit(edits =>
        {
            if (onlyFunction)
            {
                edits.EnableFunction(trigger, "0", false);
            }
            else
            {
                edits.SetOptions(trigger, new TriggerOptions(Enabled: false));
            }
        });
        Assert.Equal("", map.Save());

        map.RenameRegion("New");
        Assert.Equal("", map.Save());
        map.Triggers.Edit(edits =>
        {
            edits.EnableFunction(trigger, "0", true);
            edits.SetOptions(trigger, new TriggerOptions(Enabled: true));
        });

        Assert.Equal("", map.Save());
        Assert.Contains("RemoveRect(gg_rct_New)", map.Script);
    }

    [Fact]
    public void Code_of_the_users_does_not_follow_and_the_save_says_so()
    {
        using var map = Named(out _);
        var code = map.Triggers.Edit(edits => edits.Add(TriggerItemKind.Script, 0));
        SetCode("gg_rct_Old");
        Assert.Equal("", map.Save());

        map.RenameRegion("New");

        Assert.Contains(StillUsed, map.Save());
        Assert.Contains("gg_rct_Old = Rect(", map.Script);
        SetCode("gg_rct_New");
        Assert.Equal("", map.Save());
        Assert.DoesNotContain("gg_rct_Old", map.Script);

        void SetCode(string region) => map.Triggers.Edit(edits => edits.SetCode(code, $"function Mine()\nRemoveRect({region})\nend"));
    }

    [Fact]
    public void Triggers_that_do_not_name_it_are_not_read_for_it()
    {
        using var map = Named(out _);
        map.Regions(regions => regions.Add(new Region { Name = "Other", Right = 64f, Top = 64f }));
        Assert.Equal("", map.Save());
        map.Reopen();
        _reads = 0;
        var version = map.Map.State().Parts["triggers"].Version;

        map.RenameRegion("Another");

        Assert.Equal(0, _reads);
        Assert.NotNull(map.Triggers.Document);
        Assert.Equal(1, _reads);
        map.RenameRegion("Yet Another");
        Assert.Equal((version, 0), (map.Map.State().Parts["triggers"].Version, map.Map.State().Parts["triggers"].Changes));
    }

    // Triggers that are shown read only, a file that cannot be read, and a game without the list of functions.
    [Theory]
    [InlineData("unpaired")]
    [InlineData("broken")]
    [InlineData("noFunctions")]
    public void The_region_gets_its_name_when_the_triggers_cannot_be_edited(string why)
    {
        using var map = Named(out _);
        var file = map.OnDisk(TriggersFile)!;
        _noFunctions = why == "noFunctions";
        if (!_noFunctions)
        {
            map.Map.Store.Write([why == "broken" ? (TriggersFile, file = file[..^1]) : (MapCustomTextTriggers.FileName, NoTexts())]);
        }

        map.Reopen();

        map.RenameRegion("New");

        Assert.Equal(StillUsed, map.Save());
        Assert.Equal(file, map.OnDisk(TriggersFile));
        Assert.Contains("RemoveRect(gg_rct_Old)", map.Script);
        using var reader = new BinaryReader(new MemoryStream(map.OnDisk(MapRegions.FileName)!));
        Assert.Equal("New", reader.ReadMapRegions().Regions[^1].Name);
    }

    // The small map with a region "Old" and a trigger that takes it away, saved.
    private EditedMap Named(out int trigger)
    {
        var map = EditedMap.Small(functions: path =>
        {
            _reads += path == @"UI\TriggerData.txt" ? 1 : 0;
            return path switch
            {
                @"UI\TriggerData.txt" when !_noFunctions => Encoding.UTF8.GetBytes(List),
                @"scripts\common.j" => Encoding.UTF8.GetBytes(Library),
                _ => null,
            };
        });
        map.Regions(regions => regions.Add(new Region { Name = "Old", Right = 64f, Top = 64f }));
        var added = map.Triggers.Edit(edits =>
        {
            var id = edits.Add(TriggerItemKind.Trigger, 0);
            edits.AddFunction(id, new FunctionPlace(), FunctionKind.Action, "RemoveRect");
            edits.SetParameter(id, "0/p0", ParameterKind.Variable, "gg_rct_Old");
            return id;
        });
        Assert.Equal("", map.Save());
        Assert.Contains("RemoveRect(gg_rct_Old)", map.Script);
        trigger = added;
        return map;
    }

    private static string Region(EditedMap map, int trigger) =>
        map.Triggers.Document.Trigger(trigger, map.Triggers.Names).Actions[0].Sentence.Single(part => part.Parameter != null).Parameter!.Value;

    private static byte[] NoTexts()
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write(new MapCustomTextTriggers(MapCustomTextTriggersFormatVersion.v1, MapCustomTextTriggersSubVersion.v4)
            {
                GlobalCustomScriptComment = "",
                GlobalCustomScriptCode = new CustomTextTrigger { Code = "" },
            });
        }

        return stream.ToArray();
    }
}
