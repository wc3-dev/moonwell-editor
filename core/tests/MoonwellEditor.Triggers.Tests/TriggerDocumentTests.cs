using System.Collections.Concurrent;
using War3Net.Build.Extensions;
using War3Net.Build.Script;

namespace MoonwellEditor.Triggers.Tests;

public sealed class TriggerDocumentTests
{
    private static TriggerDocument Read(byte[]? triggers, byte[]? customText = null, byte[]? layout = null) => TriggerDocument.Read(
        name => name switch
        {
            MapTriggers.FileName => triggers,
            MapCustomTextTriggers.FileName => customText,
            CardLayout.FileName => layout,
            _ => null,
        },
        InstallCatalog.Catalog);

    private static byte[] Bytes(Action<BinaryWriter> write)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream))
        {
            write(writer);
        }

        return stream.ToArray();
    }

    [InstallFact]
    public void Every_map_of_the_install_comes_back_the_same_bytes()
    {
        var wrong = new ConcurrentBag<string>();
        Parallel.ForEach(InstallMaps.All, map =>
        {
            var store = InstallMaps.Open(map);
            var document = TriggerDocument.Read(store.Read, InstallCatalog.Catalog);
            var files = document.FilesFor(store.Read).ToDictionary();
            if (document.Problem != null || !new[] { MapTriggers.FileName, MapCustomTextTriggers.FileName }.All(name =>
                store.Read(name) is not { } bytes || bytes.AsSpan().SequenceEqual(files[name])))
            {
                wrong.Add($"{map}: {document.Problem}");
            }
        });

        Assert.True(InstallMaps.All.Count > 200);
        Assert.Empty(wrong);
    }

    [InstallFact]
    public void A_map_with_no_trigger_files_starts_empty_and_writes_nothing()
    {
        var document = Read(null);

        Assert.Null(document.Problem);
        Assert.Equal(TriggerItemKind.Root, Assert.Single(document.Tree).Kind);
        Assert.Empty(document.FilesFor(_ => null));
    }

    [InstallFact]
    public void Files_that_cannot_be_read_are_a_problem_and_never_written()
    {
        var file = new byte[12];
        var document = Read(file);

        Assert.NotNull(document.Problem);
        Assert.Empty(document.FilesFor(_ => file));
        Assert.Throws<Bridge.RefusedException>(() => document.Edit(edits => edits.Add(TriggerItemKind.Category, 0)));
    }

    [InstallFact]
    public void Lost_Temple_shows_one_category_and_one_trigger()
    {
        var tree = new Trial().Triggers.Tree;

        Assert.Equal([TriggerItemKind.Root, TriggerItemKind.Category, TriggerItemKind.Trigger], tree.Select(item => item.Kind));
        Assert.Equal(["", "Initialization", "Melee Initialization"], tree.Select(item => item.Name));
        Assert.Equal([null, tree[0].Id, tree[1].Id], tree.Select(item => item.Parent));
    }

    // World Editor before 1.31 gave only categories an id, and any number at that.
    [InstallFact]
    public void An_older_format_shows_under_a_root_and_is_read_only()
    {
        var triggers = new MapTriggers(MapTriggersFormatVersion.v7, null) { GameVersion = 2 };
        triggers.TriggerItems.Add(new TriggerCategoryDefinition { Id = 5, Name = "Setup" });
        triggers.TriggerItems.Add(new TriggerCategoryDefinition { Id = 0, Name = "Waves" });
        foreach (var (name, category) in new[] { ("One", 0), ("Two", 5) })
        {
            triggers.TriggerItems.Add(
                new TriggerDefinition { Name = name, Description = "", ParentId = category, IsCustomTextTrigger = true });
        }

        var customText = new MapCustomTextTriggers(MapCustomTextTriggersFormatVersion.v1, null)
        {
            GlobalCustomScriptComment = "",
            GlobalCustomScriptCode = new CustomTextTrigger { Code = "" },
        };
        customText.CustomTextTriggers.Add(new CustomTextTrigger { Code = "// one" });
        customText.CustomTextTriggers.Add(new CustomTextTrigger { Code = "// two" });
        var file = Bytes(writer => writer.Write(triggers));

        var document = Read(file, Bytes(writer => writer.Write(customText)));

        Assert.NotNull(document.Problem);
        Assert.Empty(document.FilesFor(_ => file));
        var tree = document.Tree;
        Assert.Equal(["", "Setup", "Waves", "One", "Two"], tree.Select(item => item.Name));
        Assert.Equal([null, tree[0].Id, tree[0].Id, tree[2].Id, tree[1].Id], tree.Select(item => item.Parent));
        Assert.Equal(5, tree.Select(item => item.Id).Distinct().Count());
        Assert.Equal(["// one", "// two"], tree.Skip(3).Select(item => document.State.CodeOf(item.Id)));
    }

    [InstallFact]
    public void Another_number_of_scripts_than_triggers_is_read_only()
    {
        var trial = new Trial();
        trial.Add(TriggerItemKind.Script);
        var triggers = trial.File(MapTriggers.FileName);
        trial.Save();

        Assert.Null(Read(trial.File(MapTriggers.FileName), trial.File(MapCustomTextTriggers.FileName)).Problem);
        Assert.Contains("1", Read(triggers, trial.File(MapCustomTextTriggers.FileName)).Problem);
    }

    [InstallFact]
    public void A_file_that_would_not_come_back_the_same_is_read_only()
    {
        var store = InstallMaps.Open(InstallMaps.LostTemple);
        byte[] longer = [.. store.Read(MapTriggers.FileName)!, 7];

        var document = Read(longer, store.Read(MapCustomTextTriggers.FileName));

        Assert.NotNull(document.Problem);
        Assert.Equal(3, document.Tree.Count);
    }

    [InstallFact]
    public void A_script_goes_with_its_trigger()
    {
        var trial = new Trial(InstallMaps.ForgottenHollow);
        var script = trial.Triggers.Tree.First(item => item.Kind == TriggerItemKind.Script);

        Assert.NotEqual("", trial.View(script.Id).Code);
    }

    [InstallFact]
    public void A_layout_that_cannot_be_read_is_none()
    {
        var document = Read(null, layout: "not json"u8.ToArray());

        Assert.Null(document.Problem);
        Assert.Empty(document.State.Places);
    }
}
