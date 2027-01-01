using System.Collections.Concurrent;
using System.Globalization;
using MoonwellEditor.Files;
using War3Net.Build.Extensions;
using War3Net.Build.Script;

namespace MoonwellEditor.Triggers.Tests;

public sealed class TriggerDocumentTests
{
    private static TriggerDocument Read(
        byte[]? triggers, byte[]? customText = null, byte[]? layout = null, TriggerCatalog? catalog = null) => TriggerDocument.Read(
        name => name switch
        {
            MapTriggers.FileName => triggers,
            MapCustomTextTriggers.FileName => customText,
            CardLayout.FileName => layout,
            _ => null,
        },
        catalog ?? InstallCatalog.Catalog);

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

    // War3Net reads a text with a NUL in it and does not write one, and it would make room for as much as the length says.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_script_that_is_damaged_is_shown_read_only(bool nul)
    {
        var customText = Bytes(writer => writer.Write(
            new MapCustomTextTriggers(MapCustomTextTriggersFormatVersion.v1, MapCustomTextTriggersSubVersion.v4)
            {
                GlobalCustomScriptComment = "", GlobalCustomScriptCode = new CustomTextTrigger { Code = "print(1)" },
            }));
        var at = customText.AsSpan().IndexOf("print"u8);
        if (nul)
        {
            customText[at + 5] = 0;
        }
        else
        {
            BitConverter.GetBytes(int.MaxValue).CopyTo(customText, at - sizeof(int));
        }

        var document = Read(null, customText, catalog: MadeCatalog.Of("[TriggerTypes]\ninteger=0,1,1,X\n"));

        Assert.NotNull(document.Problem);
        Assert.StartsWith("print", document.HeaderCode);
        Assert.Empty(document.FilesFor(_ => customText));
    }

    // All that reads, shows and writes them calls itself for each, and a stack that overflows ends the program. War3Net's reader is the
    // first of it.
    [Theory]
    [InlineData(238, null)]
    [InlineData(239, "\"Deep\" has more than 240 functions or array indexes inside each other.")]
    [InlineData(20_000, "the file has too many things inside each other")]
    public void Triggers_with_too_much_inside_each_other_are_a_problem_and_never_written(int more, string? why)
    {
        var set = new TriggerFunction { Type = TriggerFunctionType.Action, Name = "SetVariable", IsEnabled = true };
        set.Parameters.Add(new TriggerFunctionParameter
        {
            Type = TriggerFunctionParameterType.Variable, Value = "Count", ArrayIndexer = Functions.Typed("1"),
        });
        set.Parameters.Add(Functions.Typed("5"));
        var triggers = new MapTriggers(MapTriggersFormatVersion.v7, MapTriggersSubVersion.v4);
        triggers.TriggerItems.Add(TriggerFiles.NewRoot());
        triggers.TriggerItems.Add(new TriggerDefinition(TriggerItemType.Gui)
        {
            Id = ItemIds.Of(TriggerItemType.Gui, 0), ParentId = 0, Name = "Deep", Description = "", IsEnabled = true, Functions = { set },
        });
        var file = Bytes(writer => writer.Write(triggers));

        // The variable, with no function and with an index: what stands for the index comes next.
        byte[] indexed = [.. BitConverter.GetBytes((int)TriggerFunctionParameterType.Variable), .. "Count\0"u8, .. BitConverter.GetBytes(0), .. BitConverter.GetBytes(1)];
        var at = file.AsSpan().IndexOf(indexed);
        file = [.. file[..at], .. Enumerable.Repeat(indexed, more).SelectMany(each => each), .. file[at..]];

        var document = Read(file, catalog: MadeCatalog.Of("""
            [TriggerTypes]
            AnyGlobal=0,0,0,X
            Null=0,0,0,X
            [TriggerActions]
            SetVariable=0,AnyGlobal,Null
            """));

        Assert.Equal(why == null ? null : Texts.Get("trigger.unreadable", ("reason", why)), document.Problem);
        Assert.Equal(why == null ? 2 : 1, document.Tree.Count);
        if (why != null)
        {
            Assert.Empty(document.FilesFor(_ => file));
        }
    }

    // The file has how many items of each type there ever were, and War3Net makes one for each that is not in it. With a number
    // near two billion that takes all memory; the one here is harmless without the check.
    [Fact]
    public void A_damaged_number_of_items_is_a_problem()
    {
        var triggers = Bytes(writer => writer.Write(new MapTriggers(MapTriggersFormatVersion.v7, MapTriggersSubVersion.v4)));
        BitConverter.GetBytes(1_000_000).CopyTo(triggers, 12);

        Assert.Contains("1000000", Read(triggers, catalog: MadeCatalog.Of("[TriggerTypes]\ninteger=0,1,1,X\n")).Problem);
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

    // A trigger made of functions is whole without that file. Of the others the map's script alone has the code then.
    [Theory]
    [InlineData(TriggerItemKind.Trigger, false)]
    [InlineData(TriggerItemKind.Script, true)]
    public void Without_the_file_with_the_texts_those_that_need_one_are_read_only(TriggerItemKind kind, bool readOnly)
    {
        var catalog = MadeCatalog.Of("[TriggerCategories]");
        var made = TriggerDocument.Read(_ => null, catalog);
        made.Edit(edits => edits.Add(kind, 0));

        var document = Read(made.FilesFor(_ => null).ToDictionary()[MapTriggers.FileName], catalog: catalog);

        Assert.Equal(readOnly ? Texts.Get("trigger.unpaired", ("triggers", 1), ("texts", 0)) : null, document.Problem);
    }

    // As another program may have written it. World Editor gives each an id of its own.
    [Fact]
    public void Items_of_one_id_get_ids_of_their_own_and_stay_what_they_were()
    {
        var catalog = MadeCatalog.Of("[TriggerTypes]\ninteger=0,1,1,X\n");
        var made = TriggerDocument.Read(_ => null, catalog);
        made.Edit(edits =>
        {
            foreach (var name in new[] { "One", "Two" })
            {
                var category = edits.Add(TriggerItemKind.Category, 0);
                edits.SetCode(edits.Add(TriggerItemKind.Script, category), $"// {name}");
                edits.AddVariable(new VariableInput(name, "integer", false, 1, name.Length.ToString(CultureInfo.InvariantCulture)), category);
                edits.Add(TriggerItemKind.Trigger, category);
            }
        });
        var files = made.FilesFor(_ => null).ToDictionary();
        using var reader = new BinaryReader(new MemoryStream(files[MapTriggers.FileName]));
        var twins = reader.ReadMapTriggers(catalog.ForWar3Net);
        foreach (var item in twins.TriggerItems)
        {
            // The second of each kind has the id of the first.
            item.Id &= ~1;
            item.ParentId &= ~1;
        }

        twins.Variables.ForEach(variable => (variable.Id, variable.ParentId) = (variable.Id & ~1, variable.ParentId & ~1));
        files[MapTriggers.FileName] = Bytes(writer => writer.Write(twins));

        var document = TriggerDocument.Read(files.GetValueOrDefault, catalog);

        Assert.Null(document.Problem);
        Assert.Equal(made.Tree, document.Tree);
        Assert.Equal(made.Tree.Select(item => made.State.CodeOf(item.Id)), document.Tree.Select(item => document.State.CodeOf(item.Id)));
        var variables = document.Tree.Where(item => item.Kind == TriggerItemKind.Variable);
        Assert.Equal(["One", "Two"], variables.Select(item => document.Variable(item.Id, new NoNames()).Name));
        document.Edit(edits => edits.Delete(variables.Last().Id));
        Assert.Equal(made.Tree.Count - 1, document.Tree.Count);
    }
}
