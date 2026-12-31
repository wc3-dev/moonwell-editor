using System.Text;
using MoonwellEditor.Imports;
using MoonwellEditor.Objects;
using MoonwellEditor.Session;
using War3Net.Build.Extensions;
using War3Net.Build.Object;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Ai.Tests;

/// <summary>The AIs that are edited with an open map.</summary>
public sealed class AiPartTests : IDisposable
{
    private static readonly AiPlace Builds = new(AiList.Builds);

    // As the game's own list has "And", whose sides are empty at first.
    private static readonly TriggerCatalog AndFunctions = TriggerCatalog.ForAi(_ => """
        [TriggerCategories]
        [TriggerConditions]
        GetBooleanAnd=0,boolcall,boolcall
        _GetBooleanAnd_Defaults=_,_
        _GetBooleanAnd_UseWithAI=1

        """u8.ToArray());

    private readonly TempMap _files = TempMap.Of("we-3.0");
    private readonly OpenMap _map;
    private readonly AiPart _part;

    public AiPartTests()
    {
        _map = Open(_files.Map, TestGame.Export, () => NoFunctions.Catalog);
        _part = _map.Part<AiPart>();
    }

    // Outside the map, beside its folder.
    private string File1 => Path.Combine(_files.Root, "one.wai");

    [Fact]
    public void An_edit_of_a_file_is_undone_and_saved_with_the_map()
    {
        var before = Put(File1);
        var id = _part.Open(File1);
        Assert.False(_map.State().Dirty);

        _part.Edit(id, ai => AiEdits.Name(ai, "Changed"));

        Assert.Equal([new AiEntryView(File1, "Changed", AiRace.Human, false, true, null)], _part.List);
        Assert.Equal(1, _map.State().Parts["ai"].Changes);
        Assert.Equal(before, File.ReadAllBytes(File1));

        _map.Undo();
        Assert.Equal("Just another Warcraft III AI", Assert.Single(_part.List).Name);
        Assert.False(_map.State().Dirty);
        _map.Redo();

        Assert.Equal([File1], _map.Save().Written);
        Assert.False(_map.State().Dirty);
        Assert.Equal("Changed", AiFile.Read(File.ReadAllBytes(File1), NoFunctions.Catalog).Name);
        Assert.Empty(_map.Save().Written);

        // Undone after the save, it is as it was before, which is not saved.
        _map.Undo();
        Assert.True(_map.State().Dirty);
        _map.Save();
        Assert.Equal(before, File.ReadAllBytes(File1));
    }

    [Fact]
    public void An_edit_that_changes_nothing_is_none()
    {
        Put(File1);
        var id = _part.Open(File1);

        _part.Edit(id, ai => AiEdits.Name(ai, ai.Name));
        _part.Edit(id, ai => AiEdits.Move(ai, Builds, [2], 2));

        Assert.False(_map.State().CanUndo);
    }

    [Fact]
    public void A_file_that_changed_on_disk_is_not_written_over()
    {
        Put(File1);
        var id = _part.Open(File1);
        _part.Edit(id, ai => AiEdits.Name(ai, "Changed"));
        var other = AiFile.Write(NewAi.Of(AiRace.Orc, NoFunctions.Catalog));
        File.WriteAllBytes(File1, other);

        Assert.Equal(MapError.OutsideChanged, Refused(() => _map.Save()));
        Assert.Equal(other, File.ReadAllBytes(File1));
        Assert.True(_map.State().Dirty);

        // Closed without its edits, it can be opened as it is there now.
        Assert.Equal(AiError.AiUnsaved, Refused(() => _part.Close(id, discard: false)));
        _part.Close(id, discard: true);
        Assert.Empty(_part.List);
        Assert.False(_map.State().Dirty);
        Assert.Equal(AiRace.Orc, _part.View(_part.Open(File1)).Entry.Race);
    }

    [Fact]
    public void Undo_brings_back_the_edits_of_a_file_that_was_closed_without_them()
    {
        Put(File1);
        var id = _part.Open(File1);
        _part.Edit(id, ai => AiEdits.Name(ai, "Changed"));
        _part.Close(id, discard: true);

        _map.Undo();

        Assert.Equal(("Changed", true), (Assert.Single(_part.List).Name, _part.List[0].Changed));

        // One that is saved leaves the list when it is closed.
        _map.Save();
        _part.Close(_part.Open(File1), discard: false);
        Assert.Empty(_part.List);
    }

    [Fact]
    public void Undo_leaves_a_file_alone_that_was_opened_again_as_another_one()
    {
        Put(File1);
        var id = _part.Open(File1);
        _part.Edit(id, ai => AiEdits.Name(ai, "Changed"));
        _part.Close(id, discard: true);
        var other = AiFile.Write(NewAi.Of(AiRace.Orc, NoFunctions.Catalog));
        File.WriteAllBytes(File1, other);
        _part.Open(File1);

        _map.Undo();
        Assert.Equal(AiRace.Orc, Assert.Single(_part.List).Race);
        _map.Undo();
        _map.Save();

        Assert.Equal(other, File.ReadAllBytes(File1));
    }

    [Fact]
    public void A_copy_into_the_folder_of_the_map_is_an_edit_of_the_map()
    {
        var there = _part.Create(NewAi.Of(AiRace.Human, NoFunctions.Catalog));
        _map.Save();
        var path = Path.Combine(_files.Map, there);
        var before = File.ReadAllBytes(path);

        // One that is there gives way as an edit does, and a new one is in the map's list.
        Assert.Equal(there, _part.Make(path, NewAi.Of(AiRace.Orc, NoFunctions.Catalog)));
        Assert.Equal(before, File.ReadAllBytes(path));
        Assert.Equal(AiRace.Orc, _part.View(there).Entry.Race);
        Assert.Equal(@"ais\Copy.wai", _part.Make(Path.Combine(_files.Map, "ais", "Copy.wai"), NewAi.Of(AiRace.Undead, NoFunctions.Catalog)));
        Assert.All(_part.List, ai => Assert.True(ai.InMap));

        _map.Save();
        Assert.Contains(@"ais\Copy.wai", ImportList.Paths(File.ReadAllBytes(Path.Combine(_files.Map, ImportList.FileName))));
        _map.Undo();
        _map.Undo();
        Assert.Equal(AiRace.Human, _part.View(there).Entry.Race);
    }

    [Fact]
    public void A_file_that_is_gone_is_written_again()
    {
        Put(File1);
        var id = _part.Open(File1);
        _part.Edit(id, ai => AiEdits.Name(ai, "Changed"));
        File.Delete(File1);

        Assert.Equal([File1], _map.Save().Written);
        Assert.True(File.Exists(File1));
    }

    [Fact]
    public void A_new_AI_is_in_its_file_at_once()
    {
        var id = _part.Make(File1, NewAi.Of(AiRace.Undead, NoFunctions.Catalog));

        Assert.Equal(File1, id);
        Assert.Equal(AiRace.Undead, Assert.Single(_part.List).Race);
        Assert.False(_map.State().Dirty);
        Assert.True(File.Exists(File1));
        Assert.Equal(AiError.AiOpen, Refused(() => _part.Make(File1, NewAi.Of(AiRace.Orc, NoFunctions.Catalog))));
    }

    [Fact]
    public void A_file_that_is_no_AI_is_refused()
    {
        File.WriteAllText(File1, "no AI");

        Assert.Equal(AiError.AiUnreadable, Refused(() => _part.Open(File1)));
        Assert.Equal(MapError.OutsideFile, Refused(() => _part.Open(Path.Combine(_files.Root, "none.wai"))));
        Assert.Equal(AiError.NoAi, Refused(() => _part.View("none.wai")));
        Assert.Empty(_part.List);
    }

    [Fact]
    public void The_page_gets_all_that_an_AI_has()
    {
        Put(File1);
        var id = _part.Open(File1);
        _part.Edit(id, ai => AiEdits.Build(ai, 6, new AiBuildLine(AiBuildKind.Expansion, "", AiTowns.Any), add: true));
        _part.Edit(id, ai => AiEdits.Wave(ai, 1, new AiWaveLine(0, 60), add: true));

        var ai = _part.View(id);

        Assert.Contains(AiOptions.Melee, ai.Options);
        Assert.DoesNotContain(AiOptions.BuyItems, ai.Options);
        Assert.Equal([1, 1, 2, 3, 4, 5, 2], ai.Builds.Select(build => build.Count));
        Assert.Equal(new AiBuildLine(AiBuildKind.Expansion, "", AiTowns.Any), ai.Builds[^1].Line);
        Assert.Equal([false, true], ai.Waves.Select(wave => wave.Repeated));
        Assert.Equal(2, Assert.Single(ai.Groups).Waves);
        Assert.Equal("Hpal", ai.Heroes[0].Code);
        Assert.Equal(["AHad", "AHds", "AHhb", "AHre"], ai.Heroes[0].Abilities.Order()); // from the map's objects
        Assert.Equal(new AiWhenView(AiWhen.Always, null), ai.Builds[0].When);
        Assert.Equal([2, 0, 1], ai.Orders[4].Heroes);
    }

    [Fact]
    public void A_new_AI_is_in_the_map_with_its_script()
    {
        var id = _part.Create(NewAi.Of(AiRace.Undead, NoFunctions.Catalog));

        Assert.Equal(@"war3mapImported\NewAI.wai", id);
        Assert.Equal(new AiEntryView(id, "Just another Warcraft III AI", AiRace.Undead, true, false, null), Assert.Single(_part.List));
        Assert.Equal(new AiScriptView(@"war3mapImported\NewAI.ai", AiScriptState.Made, null), _part.View(id).Script);
        Assert.Equal(@"war3mapImported\NewAI2.wai", _part.Create(NewAi.Of(AiRace.Orc, NoFunctions.Catalog)));

        _map.Undo();
        Assert.Single(_part.List);
        _map.Save();

        var saved = Open(_files.Map, TestGame.Export, () => NoFunctions.Catalog);
        Assert.Subset(ImportList.Paths(saved.Read(ImportList.FileName)).ToHashSet(), new HashSet<string> { @"war3mapImported\NewAI.ai", id });
        Assert.Equal(AiScriptState.Made, saved.Part<AiPart>().View(id).Script!.State);
    }

    [Fact]
    public void The_script_of_an_AI_in_the_map_follows_its_edits_and_undo()
    {
        var id = _part.Create(NewAi.Of(AiRace.Human, NoFunctions.Catalog));
        var before = Script();

        _part.Edit(id, ai => AiEdits.Attack(ai, null, null, 77));

        Assert.Equal(77, _part.View(id).InitialDelay);
        Assert.Contains("77", Script(), StringComparison.Ordinal);
        Assert.Equal(AiScriptState.Made, _part.View(id).Script!.State);

        // One undo takes back both.
        _map.Undo();
        Assert.NotEqual(77, _part.View(id).InitialDelay);
        Assert.Equal(before, Script());

        _part.Edit(id, ai => AiEdits.Name(ai, ai.Name));
        Assert.True(_map.State().CanRedo);

        string Script() => Encoding.UTF8.GetString(_map.ReadImport(@"war3mapImported\NewAI.ai")!);
    }

    [Fact]
    public void A_script_that_was_written_otherwise_stays_until_it_is_made_anew()
    {
        var id = _part.Create(NewAi.Of(AiRace.Human, NoFunctions.Catalog));
        var script = _part.View(id).Script!.Path;
        Import(script, "// my own"u8.ToArray());
        Assert.Equal(AiScriptState.Other, _part.View(id).Script!.State);

        _part.Edit(id, ai => AiEdits.Name(ai, "Changed"));
        Assert.Equal("// my own"u8.ToArray(), _map.ReadImport(script));

        _part.WriteScript(id);
        Assert.Equal(AiScriptState.Made, _part.View(id).Script!.State);

        // Without one, an edit makes it.
        _map.Do(_part, edit => _map.Part<ImportsPart>().Remove(edit, [script]));
        Assert.Equal(AiScriptState.None, _part.View(id).Script!.State);
        _part.Edit(id, ai => AiEdits.Name(ai, "Again"));
        Assert.Equal(AiScriptState.Made, _part.View(id).Script!.State);
    }

    [InstallFact]
    public void The_script_waits_for_a_condition_that_is_not_complete()
    {
        var map = Open(_files.Map, TestGame.Install, () => InstallAis.Catalog);
        var part = map.Part<AiPart>();
        var id = part.Create(NewAi.Of(AiRace.Human, InstallAis.Catalog));
        var conditions = new AiPlace(AiList.Conditions);

        part.Edit(id, ai => AiEdits.NewConditionAt(ai, 0, LoneCondition.New("GetBooleanAnd", InstallAis.Catalog)));

        var script = part.View(id).Script!;
        Assert.Equal(AiScriptState.Old, script.State);
        Assert.Contains("Untitled Condition", script.Problem, StringComparison.Ordinal);
        Assert.Equal(AiError.NoScript, Refused(() => part.WriteScript(id)));

        part.Edit(id, ai => AiEdits.Ask(ai, conditions, 0, _ => LoneCondition.New("OperatorCompareBoolean", InstallAis.Catalog)));
        Assert.Equal(AiScriptState.Made, part.View(id).Script!.State);
    }

    [Fact]
    public void An_AI_of_a_file_goes_into_the_map_as_it_is_now()
    {
        Put(File1);
        var file = _part.Open(File1);
        _part.Edit(file, ai => AiEdits.Name(ai, "Changed"));

        var id = _part.AddToMap(file, null, replace: false);

        Assert.Equal(@"war3mapImported\one.wai", id);
        Assert.Equal([id, File1], _part.List.Select(ai => ai.Id));
        Assert.Equal("Changed", _part.List[0].Name);

        _part.Edit(file, ai => AiEdits.Name(ai, "More"));
        Assert.Equal("Changed", _part.List[0].Name);
        Assert.Equal(ImportsError.PathTaken, Refused(() => _part.AddToMap(file, null, replace: false)));
        Assert.Equal(id, _part.AddToMap(file, null, replace: true));
        Assert.Equal("More", _part.List[0].Name);
        Assert.Equal(@"ais\two.wai", _part.AddToMap(file, "ais/two", replace: false));
        Assert.Equal(ImportsError.BadPath, Refused(() => _part.AddToMap(file, "a:b", replace: false)));
    }

    [Fact]
    public void An_AI_in_the_map_moves_and_goes_with_its_script()
    {
        var id = _part.Create(NewAi.Of(AiRace.Human, NoFunctions.Catalog));

        var moved = _part.Move(id, "ais/Rush");

        Assert.Equal(@"ais\Rush.wai", moved);
        Assert.Equal(new AiScriptView(@"ais\Rush.ai", AiScriptState.Made, null), _part.View(moved).Script);
        Assert.Equal(AiError.NoAi, Refused(() => _part.View(id)));

        _part.Remove(moved);
        Assert.Empty(_part.List);
        Assert.Null(_map.ReadImport(@"ais\Rush.ai"));

        _map.Undo();
        _map.Undo();
        Assert.Equal(id, Assert.Single(_part.List).Id);
    }

    [Fact]
    public void A_file_in_the_folder_of_the_map_is_the_AI_of_the_map()
    {
        var id = _part.Create(NewAi.Of(AiRace.Human, NoFunctions.Catalog));
        _map.Save();

        Assert.Equal(id, _part.Open(Path.Combine(_files.Map, id)));
        Assert.Single(_part.List);
    }

    [Fact]
    public void An_AI_in_the_map_that_cannot_be_read_says_why()
    {
        Import(@"ais\broken.wai", "no AI"u8.ToArray());

        Assert.NotNull(Assert.Single(_part.List).Problem);
        Assert.Equal(AiError.AiUnreadable, Refused(() => _part.View(@"ais\broken.wai")));
        Assert.Equal(AiError.AiUnreadable, Refused(() => _part.Edit(@"ais\broken.wai", ai => AiEdits.Name(ai, "x"))));
    }

    [Fact]
    public void A_file_that_cannot_be_read_when_it_is_opened_again_is_not_written_over()
    {
        Put(File1);
        _part.Close(_part.Open(File1), discard: false);
        File.WriteAllText(File1, "another file");
        Assert.Equal(AiError.AiUnreadable, Refused(() => _part.Open(File1)));

        Assert.Empty(_map.Save().Written);
        Assert.Equal("another file", File.ReadAllText(File1));
        Assert.Empty(_part.List);

        // Once the other program is done with it, it is none of what a save looks at, and it can be opened.
        var other = AiFile.Write(NewAi.Of(AiRace.Orc, NoFunctions.Catalog));
        File.WriteAllBytes(File1, other);
        Import("a.blp", [1]);
        _map.Save();
        Assert.Equal(AiRace.Orc, _part.View(_part.Open(File1)).Entry.Race);
    }

    [Fact]
    public void A_file_that_is_open_is_read_again_when_it_is_opened_again()
    {
        Put(File1);
        var id = _part.Open(File1);
        File.WriteAllBytes(File1, AiFile.Write(NewAi.Of(AiRace.Orc, NoFunctions.Catalog)));

        _part.Open(File1);
        Assert.Equal(AiRace.Orc, Assert.Single(_part.List).Race);

        // One with edits keeps them.
        _part.Edit(id, ai => AiEdits.Name(ai, "Changed"));
        Put(File1);
        _part.Open(File1);
        Assert.Equal(("Changed", AiRace.Orc), (Assert.Single(_part.List).Name, _part.List[0].Race));
    }

    [Fact]
    public void A_file_whose_closing_is_undone_is_open_after_a_save()
    {
        Put(File1);
        var id = _part.Open(File1);
        _part.Edit(id, ai => AiEdits.Name(ai, "Changed"));
        _part.Close(id, discard: true);
        _map.Undo();
        _map.Save();
        Assert.Equal("Changed", Assert.Single(_part.List).Name);

        // So is one that was closed after a save, once the edit before that is undone.
        _part.Close(id, discard: false);
        Assert.Empty(_part.List);
        _map.Undo();
        _map.Save();
        Assert.Equal("Just another Warcraft III AI", Assert.Single(_part.List).Name);
    }

    [Fact]
    public void Closing_a_file_without_its_changes_is_made_again_by_a_redo()
    {
        Put(File1);
        var id = _part.Open(File1);
        _part.Edit(id, ai => AiEdits.Name(ai, "Changed"));
        _part.Close(id, discard: true);
        _map.Undo();

        _map.Redo();

        Assert.Empty(_part.List);
    }

    [Fact]
    public void An_edit_of_a_file_that_was_saved_without_the_map_is_unsaved_once_it_is_undone()
    {
        var before = Put(File1);
        var id = _part.Open(File1);
        _part.Edit(id, ai => AiEdits.Name(ai, "Changed"));
        Import("a.blp", [1]);

        // The map's own file cannot be written.
        var inTheWay = Directory.CreateDirectory(Path.Combine(_files.Map, ".a.blp.writing"));
        Assert.Equal(MapError.MapFile, Refused(() => _map.Save()));
        _map.Undo();
        _map.Undo();

        Assert.NotEqual(before, File.ReadAllBytes(File1));
        Assert.Equal(1, _map.State().Parts["ai"].Changes);
        Assert.True(_map.State().Dirty);

        inTheWay.Delete();
        _map.Save();
        Assert.Equal(before, File.ReadAllBytes(File1));
        Assert.False(_map.State().Dirty);
    }

    [Theory]
    [InlineData("map.reload", "{}")]
    [InlineData("map.saveAs", """{"path":"Copy"}""")]
    public async Task A_file_stays_open_when_the_map_is_read_anew(string command, string args)
    {
        Put(File1);
        var gone = Path.Combine(_files.Root, "gone.wai");
        Put(gone);
        var known = new GameFunctions(() => TestGame.Export, () => NoFunctions.Catalog);
        var subject = new MapSubject(map => [new ObjectsPart(map, TestGame.Export), map.Strings, new ImportsPart(map), new AiPart(map, known)]);
        subject.Open(_files.Map, false);
        subject.Need().Part<AiPart>().Open(gone);
        subject.Need().Part<AiPart>().Open(File1);
        File.Delete(gone);
        File.WriteAllBytes(File1, AiFile.Write(NewAi.Of(AiRace.Orc, NoFunctions.Catalog)));
        using var runner = new MessageRunner([subject]);
        var reply = new TaskCompletionSource<string>();
        args = args.Replace("Copy", Path.Combine(_files.Root, "Copy").Replace(@"\", @"\\", StringComparison.Ordinal), StringComparison.Ordinal);

        runner.Receive($$"""{"id":1,"command":"{{command}}","args":{{args}}}""", reply.SetResult);

        Assert.Contains("\"ok\":true", await reply.Task, StringComparison.Ordinal);
        Assert.Equal(new AiEntryView(File1, "Just another Warcraft III AI", AiRace.Orc, false, false, null), Assert.Single(subject.Need().Part<AiPart>().List));
    }

    [Fact]
    public void An_AI_of_the_map_that_changed_on_disk_is_not_written_over()
    {
        var path = Path.Combine(_files.Map, "raid.wai");
        Put(path);
        Assert.Equal("Just another Warcraft III AI", Assert.Single(_part.List).Name);
        var other = AiFile.Write(NewAi.Of(AiRace.Orc, NoFunctions.Catalog));

        // Before an edit, that is refused.
        File.WriteAllBytes(path, other);
        Assert.Equal(MapError.ChangedOnDisk, Refused(() => _part.Edit("raid.wai", ai => AiEdits.Name(ai, "Changed"))));
        Assert.False(_map.State().CanUndo);

        // After one, the save is.
        Put(path);
        _part.Edit("raid.wai", ai => AiEdits.Name(ai, "Changed"));
        File.WriteAllBytes(path, other);
        Assert.Equal(MapError.ChangedOnDisk, Refused(() => _map.Save()));
        Assert.Equal(other, File.ReadAllBytes(path));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_script_that_changed_on_disk_since_it_followed_its_AI_is_not_written_over(bool isThere)
    {
        var id = _part.Create(NewAi.Of(AiRace.Human, NoFunctions.Catalog));
        var script = Path.Combine(_files.Map, _part.View(id).Script!.Path);
        _map.Save();
        if (!isThere)
        {
            _map.Do(_part, edit => _map.Part<ImportsPart>().Remove(edit, [_part.View(id).Script!.Path]));
            _map.Save();
        }

        _part.Edit(id, ai => AiEdits.Name(ai, "Changed"));
        File.WriteAllText(script, "// my own");

        Assert.Equal(MapError.ChangedOnDisk, Refused(() => _map.Save()));
        Assert.Equal("// my own", File.ReadAllText(script));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void An_AI_of_the_map_can_be_edited_again_after_each_save(bool archive)
    {
        using var files = archive ? TempMap.OfArchive() : TempMap.Of("we-3.0");
        var map = Open(files.Map, TestGame.Export, () => NoFunctions.Catalog);
        var part = map.Part<AiPart>();
        var id = part.Create(NewAi.Of(AiRace.Human, NoFunctions.Catalog));
        foreach (var name in new[] { "One", "Two", "Three" })
        {
            part.Edit(id, ai => AiEdits.Name(ai, name));
            map.Save();
        }

        id = part.Move(id, "ais/Rush");
        part.Edit(id, ai => AiEdits.Name(ai, "Four"));
        map.Save();
        part.Edit(id, ai => AiEdits.Name(ai, "Five"));
        map.Undo();
        map.Undo();
        part.Edit(id, ai => AiEdits.Name(ai, "Six"));
        map.Save();

        Assert.Equal("Six", AiFile.Read(MapStore.Open(files.Map).ReadImport(@"ais\Rush.wai")!, NoFunctions.Catalog).Name);
        Assert.Equal(AiScriptState.Made, part.View(id).Script!.State);
    }

    [Fact]
    public void An_AI_that_came_into_the_folder_of_the_map_later_is_the_maps()
    {
        Assert.Empty(_part.List);
        var path = Path.Combine(_files.Map, "raid.wai");
        Put(path);

        Assert.Equal("raid.wai", _part.Open(path));
        Assert.True(Assert.Single(_part.List).InMap);
        Assert.False(_map.State().CanUndo);

        // One that was taken out, and is on disk until a save, comes back as an edit.
        _part.Remove("raid.wai");
        Assert.Equal("raid.wai", _part.Open(path));
        _part.Edit("raid.wai", ai => AiEdits.Name(ai, "Changed"));
        _map.Save();
        _map.Save();
        Assert.Equal("Changed", AiFile.Read(File.ReadAllBytes(path), NoFunctions.Catalog).Name);
        Assert.Equal("raid.wai", Assert.Single(_part.List).Id);

        File.WriteAllText(Path.Combine(_files.Map, "none.txt"), "no AI");
        Assert.Equal(AiError.AiUnreadable, Refused(() => _part.Open(Path.Combine(_files.Map, "none.txt"))));
    }

    [Fact]
    public void A_copy_into_the_folder_of_the_map_leaves_a_script_alone_that_is_there()
    {
        // Also one that came there since the files were looked through.
        Assert.Empty(_part.List);
        File.WriteAllText(Path.Combine(_files.Map, "raid.ai"), "// my own");
        var path = Path.Combine(_files.Map, "raid.wai");

        _part.Make(path, NewAi.Of(AiRace.Human, NoFunctions.Catalog));
        Assert.Equal("// my own"u8.ToArray(), _map.ReadImport("raid.ai"));
        Assert.Equal(AiScriptState.Other, _part.View("raid.wai").Script!.State);

        // The editor's own goes with its AI.
        _part.WriteScript("raid.wai");
        _part.Make(path, NewAi.Of(AiRace.Orc, NoFunctions.Catalog));
        Assert.Equal(AiScriptState.Made, _part.View("raid.wai").Script!.State);

        // To add one to the map is refused until the page has asked about both.
        Put(File1);
        _map.Do(_part, edit => _map.Part<ImportsPart>().Remove(edit, ["raid.wai"]));
        Assert.Equal(ImportsError.PathTaken, Refused(() => _part.AddToMap(_part.Open(File1), "raid.wai", replace: false)));
    }

    [Fact]
    public void A_script_of_ones_own_outlives_a_condition_that_is_not_complete()
    {
        var map = Open(_files.Map, TestGame.Export, () => AndFunctions);
        var part = map.Part<AiPart>();
        var id = part.Create(NewAi.Of(AiRace.Human, AndFunctions));
        var script = part.View(id).Script!.Path;
        map.Do(part, edit => map.Part<ImportsPart>().Put(edit, script, "// my own\nx"u8.ToArray(), replace: true));

        part.Edit(id, ai => AiEdits.NewConditionAt(ai, 0, LoneCondition.New("GetBooleanAnd", AndFunctions)));
        Assert.Equal(AiScriptState.Other, part.View(id).Script!.State);
        Assert.NotNull(part.View(id).Script!.Problem);
        part.Edit(id, ai => AiEdits.Remove(ai, new AiPlace(AiList.Conditions), [0]));

        Assert.Equal("// my own\nx"u8.ToArray(), map.ReadImport(script));
        Assert.Equal(AiScriptState.Other, part.View(id).Script!.State);

        // The editor's own waits, and follows again.
        part.WriteScript(id);
        part.Edit(id, ai => AiEdits.NewConditionAt(ai, 0, LoneCondition.New("GetBooleanAnd", AndFunctions)));
        part.Edit(id, ai => AiEdits.Attack(ai, null, null, 77));
        Assert.Equal(AiScriptState.Old, part.View(id).Script!.State);
        part.Edit(id, ai => AiEdits.Remove(ai, new AiPlace(AiList.Conditions), [0]));
        Assert.Equal(AiScriptState.Made, part.View(id).Script!.State);
    }

    [Fact]
    public void A_condition_of_an_AI_in_the_map_keeps_its_number_through_edits_undo_and_a_move()
    {
        var map = Open(_files.Map, TestGame.Export, () => AndFunctions);
        var part = map.Part<AiPart>();
        var id = part.Create(NewAi.Of(AiRace.Human, AndFunctions));
        part.Edit(id, ai => AiEdits.NewConditionAt(ai, 0, LoneCondition.New("GetBooleanAnd", AndFunctions)));
        int Number() => part.View(id).Conditions[0].Asks!.Id;
        var number = Number();
        var bytes = AiFile.Write(part.Data(id));

        part.Edit(id, ai => AiEdits.Ask(
            ai, new AiPlace(AiList.Conditions), 0, asks => LoneCondition.With(asks!, "0/p0", ParameterKind.Function, "GetBooleanAnd", AndFunctions)));
        Assert.Equal(number, Number());
        part.Edit(id, ai => AiEdits.Attack(ai, null, null, 77));
        Assert.Equal(number, Number());
        map.Undo();
        map.Undo();
        Assert.Equal(number, Number());
        Assert.Equal(bytes, AiFile.Write(part.Data(id)));
        map.Save();
        id = part.Move(id, "other");
        Assert.Equal(number, Number());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_script_of_an_AI_that_another_one_replaces_goes_with_it(bool added)
    {
        var map = Open(_files.Map, TestGame.Export, () => AndFunctions);
        var part = map.Part<AiPart>();
        var there = part.Move(part.Create(NewAi.Of(AiRace.Orc, AndFunctions)), "one");
        var ai = AiEdits.NewConditionAt(NewAi.Of(AiRace.Human, AndFunctions), 0, LoneCondition.New("GetBooleanAnd", AndFunctions));
        File.WriteAllBytes(File1, AiFile.Write(ai));

        // The page has asked about both, or Windows about the AI, whose script is the editor's.
        _ = added ? part.AddToMap(part.Open(File1), there, replace: true) : part.Make(Path.Combine(_files.Map, there), ai);

        var view = part.View(there);
        Assert.Equal((AiRace.Human, AiScriptState.None), (view.Entry.Race, view.Script!.State));
        Assert.NotNull(view.Script.Problem);
        Assert.Null(map.ReadImport("one.ai"));

        map.Undo();
        Assert.Equal(AiScriptState.Made, part.View(there).Script!.State);
    }

    [Fact]
    public void An_AI_can_get_a_path_that_differs_only_in_capital_letters()
    {
        var id = _part.Create(NewAi.Of(AiRace.Human, NoFunctions.Catalog));

        var moved = _part.Move(id, @"war3mapImported\newai.wai");

        Assert.Equal(@"war3mapImported\newai.wai", moved);
        Assert.Equal(moved, Assert.Single(_part.List).Id);
        _map.Undo();
        Assert.Equal(id, Assert.Single(_part.List).Id);
    }

    [Fact]
    public void A_script_that_is_exported_into_the_folder_of_the_map_is_in_the_map()
    {
        Import("raid.ai", [1]);
        _map.Save();

        Assert.Equal("raid.ai", _part.Export(Path.Combine(_files.Map, "raid.ai"), [2]));
        Assert.Equal([2], _map.ReadImport("raid.ai"));
        Assert.Equal([1], File.ReadAllBytes(Path.Combine(_files.Map, "raid.ai")));
        _map.Undo();
        Assert.Equal([1], _map.ReadImport("raid.ai"));

        Assert.Equal(ImportsError.BadPath, Refused(() => _part.Export(Path.Combine(_files.Map, "war3map.j"), [2])));
        var outside = Path.Combine(_files.Root, "raid.ai");
        Assert.Equal(outside, _part.Export(outside, [2]));
        Assert.Equal([2], File.ReadAllBytes(outside));
    }

    [Theory]
    [InlineData("move")]
    [InlineData("remove")]
    [InlineData("edit")]
    public void An_AI_and_its_script_are_one_although_that_came_from_elsewhere(string what)
    {
        Put(Path.Combine(_files.Map, "raid.wai"));
        Assert.Single(_part.List);
        File.WriteAllBytes(
            Path.Combine(_files.Map, "raid.ai"),
            Encoding.UTF8.GetBytes(AiScript.Of(NewAi.Of(AiRace.Human, NoFunctions.Catalog), NoFunctions.Catalog)));

        switch (what)
        {
            case "move":
                Assert.Equal("rush.wai", _part.Move("raid.wai", "rush"));
                Assert.NotNull(_map.ReadImport("rush.ai"));
                break;
            case "remove":
                _part.Remove("raid.wai");
                Assert.Empty(_part.List);
                break;
            default:
                _part.Edit("raid.wai", ai => AiEdits.Attack(ai, null, null, 77));
                Assert.Equal(AiScriptState.Made, _part.View("raid.wai").Script!.State);
                break;
        }

        _map.Save();
        Assert.Equal(what == "edit", File.Exists(Path.Combine(_files.Map, "raid.ai")));
    }

    [Fact]
    public void An_AI_with_a_path_that_no_new_file_can_have_can_be_edited()
    {
        Put(Path.Combine(_files.Map, "Überfall.wai"));
        var id = Assert.Single(_part.List).Id;

        _part.Edit(id, ai => AiEdits.Name(ai, "Changed"));

        Assert.Equal("Changed", _part.List[0].Name);
        var script = _part.View(id).Script!;
        Assert.Equal(AiScriptState.None, script.State);
        Assert.Contains("Ü", script.Problem, StringComparison.Ordinal);
        Assert.Null(_map.ReadImport(script.Path));
    }

    [Fact]
    public void An_AI_that_another_program_has_locked_does_not_hide_the_others()
    {
        var path = Path.Combine(_files.Map, "raid.wai");
        Put(path);
        Put(Path.Combine(_files.Map, "rush.wai"));
        using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Equal([true, false], _part.List.Select(ai => ai.Problem != null));
        }

        // It is read once it can be, and the page is told.
        var version = _map.State().Parts["ai"].Version;
        Assert.All(_part.List, ai => Assert.Null(ai.Problem));
        Assert.NotEqual(version, _map.State().Parts["ai"].Version);
    }

    [Fact]
    public void An_AI_whose_script_another_program_has_locked_can_be_looked_at_and_edited()
    {
        Put(Path.Combine(_files.Map, "raid.wai"));
        var script = Path.Combine(_files.Map, "raid.ai");
        File.WriteAllText(script, "x");
        using var locked = new FileStream(script, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        _part.Edit("raid.wai", ai => AiEdits.Name(ai, "Changed"));

        Assert.Equal(("Changed", AiScriptState.Other), (_part.View("raid.wai").Entry.Name, _part.View("raid.wai").Script!.State));
    }

    [Theory]
    [InlineData("AHhb,AHds,AHre,AHadX", "AHds,AHhb,AHre")]
    [InlineData("_", "")]
    [InlineData("AHhb,A'b\"", "AHhb")]
    public void A_hero_learns_only_what_is_an_id(string list, string learns)
    {
        var objects = _map.Part<ObjectsPart>();
        objects.Set(ObjectKind.Unit, "Hpal", [new NewValue("uhab", 0, list)]);
        var id = _part.Create(NewAi.Of(AiRace.Orc, NoFunctions.Catalog));

        _part.Edit(id, ai => AiEdits.Hero(ai, 0, "Hpal", HeroAbilities.Of(objects, "Hpal")));

        Assert.Equal(learns, string.Join(',', _part.View(id).Heroes[0].Abilities.Order()));
        Assert.Equal(learns, string.Join(',', _part.View(id).Heroes[0].Skills[0].Distinct().Order()));
    }

    [Fact]
    public void A_custom_object_of_a_file_has_the_name_of_its_base_when_it_has_none_of_its_own()
    {
        // What the map calls the base is nothing to an object that is based on it.
        _map.Part<ObjectsPart>().Set(ObjectKind.Unit, "hfoo", [new NewValue("unam", 0, "Guard")]);
        var units = new UnitObjectData(ObjectDataFormatVersion.v3);
        units.NewUnits.Add(Unit("h001", "uhpm", ObjectDataType.Int, 900));
        units.NewUnits.Add(Unit("h002", "unam", ObjectDataType.String, "Sentry"));
        using var data = new MemoryStream();
        using (var writer = new BinaryWriter(data))
        {
            writer.Write(new ObjectData(ObjectDataFormatVersion.v3) { UnitData = units });
        }

        File.WriteAllBytes(File1, AiFile.Write(NewAi.Of(AiRace.Human, NoFunctions.Catalog) with
        {
            Objects = new AiObjects("data.w3o", "", [.. data.ToArray()]),
        }));

        var names = _part.View(_part.Open(File1)).Names;

        Assert.Equal(("Footman", "Sentry"), (names["h001"], names["h002"]));

        static SimpleObjectModification Unit(string id, string field, ObjectDataType type, object value)
        {
            var unit = new SimpleObjectModification { OldId = "hfoo".FromRawcode(), NewId = id.FromRawcode() };
            unit.Modifications.Add(new SimpleObjectDataModification { Id = field.FromRawcode(), Type = type, Value = value });
            return unit;
        }
    }

    [InstallFact]
    public void The_AIs_of_a_map_are_listed_and_can_be_edited_and_copied()
    {
        using var files = TempMap.OfInstall(InstallMaps.Monolith);
        var map = Open(files.Map, TestGame.Install, () => InstallAis.Catalog);
        var part = map.Part<AiPart>();

        Assert.Equal(8, part.List.Count);
        Assert.All(part.List, ai => Assert.True(ai is { InMap: true, Changed: false, Problem: null }));

        // World Editor made each script, some with a date in it.
        Assert.All(part.List, ai => Assert.Equal(AiScriptState.Made, part.View(ai.Id).Script!.State));
        var beast = part.List.Single(ai => ai.Id.Contains("Beast", StringComparison.Ordinal));
        Assert.NotEmpty(part.View(beast.Id).Builds);
        part.Edit(beast.Id, ai => AiEdits.Name(ai, "Beasts"));
        Assert.Equal("Beasts", part.View(beast.Id).Entry.Name);
        Assert.Contains("Beasts", Encoding.UTF8.GetString(map.ReadImport(part.View(beast.Id).Script!.Path)!), StringComparison.Ordinal);

        var copy = part.Make(Path.Combine(files.Root, "copy.wai"), part.Data(beast.Id));
        part.Edit(copy, ai => AiEdits.Name(ai, "x"));
        Assert.Equal("x", part.View(copy).Entry.Name);
    }

    [InstallFact]
    public void A_hero_starts_with_the_skills_that_World_Editor_gives_it()
    {
        var objects = Open(_files.Map, TestGame.Install, () => InstallAis.Catalog).Part<ObjectsPart>();
        foreach (var race in new[] { AiRace.Human, AiRace.Orc, AiRace.Undead, AiRace.NightElf })
        {
            var ai = NewAi.Of(race, NoFunctions.Catalog);
            foreach (var (place, hero) in ai.Heroes.Index())
            {
                var none = AiEdits.Hero(ai, place, "", HeroAbilities.None);
                Assert.Equal(AiFile.Write(ai), AiFile.Write(AiEdits.Hero(none, place, hero, HeroAbilities.Of(objects, hero))));
            }
        }
    }

    [InstallFact]
    public void The_types_of_a_race_are_those_that_World_Editor_puts_in_the_first_group()
    {
        var objects = Open(_files.Map, TestGame.Install, () => InstallAis.Catalog).Part<ObjectsPart>();
        foreach (var race in new[] { AiRace.Human, AiRace.Orc, AiRace.Undead, AiRace.NightElf })
        {
            var ai = NewAi.Of(race, NoFunctions.Catalog);
            var types = AiTypes.Of(objects, race);

            Assert.Subset(types.Units.ToHashSet(), ai.Groups[0].Units.Skip(AiData.HeroCount).Select(unit => unit.Code).ToHashSet());
            Assert.Subset(types.Heroes.ToHashSet(), ai.Heroes.ToHashSet());
            Assert.Equal(4, types.Heroes.Count);
            Assert.Contains(ai.Hall, types.Buildings);
            Assert.InRange(types.Units.Count, 10, 30);
            Assert.InRange(types.Buildings.Count, 10, 30);
            Assert.InRange(types.Upgrades.Count, 10, 40);
        }
    }

    [InstallFact]
    public void Conditions_are_told_in_words()
    {
        File.Copy(Fixtures.PathOf("we-ai/a1-conditions.wai"), File1);
        var map = Open(_files.Map, TestGame.Install, () => InstallAis.Catalog);
        var part = map.Part<AiPart>();

        var ai = part.View(part.Open(File1));

        Assert.NotEmpty(ai.Conditions);
        Assert.All(ai.Conditions, condition => Assert.Equal(FunctionKind.Condition, condition.Asks!.Kind));
        Assert.Contains(ai.Conditions, condition => condition.Asks!.Sentence.Any(part => part.Text == "(Current gold amount)"));

        // One of a file has the map's names in it, and its parameters can be set.
        part.Edit(File1, data => AiEdits.Ask(data, new AiPlace(AiList.Conditions), 0, _ =>
            LoneCondition.With(LoneCondition.New("OperatorCompareInteger", InstallAis.Catalog), "0/p0", ParameterKind.Function, "GetFoodMade", InstallAis.Catalog)));
        part.Edit(File1, data => AiEdits.Ask(data, new AiPlace(AiList.Conditions), 0, asked =>
            LoneCondition.With(asked!, "0/p0/p0", ParameterKind.Value, "hhou", InstallAis.Catalog)));
        Assert.Equal("(Supply provided by Farm)", part.View(File1).Conditions[0].Asks!.Sentence[0].Text);
        Assert.Equal(ObjectKind.Unit, part.Choices(File1, new AiPlace(AiList.Conditions), 0, "0/p0/p0").Object);

        // World Editor's suffix tells those of one name apart.
        map.Part<ObjectsPart>().Set(ObjectKind.Unit, "hhou", [new NewValue("unsf", 0, "(Old)")]);
        Assert.Equal("(Supply provided by Farm (Old))", part.View(File1).Conditions[0].Asks!.Sentence[0].Text);
    }

    public void Dispose() => _files.Dispose();

    private static OpenMap Open(string map, GameData game, Func<TriggerCatalog> functions)
    {
        var known = new GameFunctions(() => game, functions);
        return new OpenMap(MapStore.Open(map), opened => [new ObjectsPart(opened, game), opened.Strings, new ImportsPart(opened), new AiPart(opened, known)]);
    }

    private static Enum Refused(Action run) => Assert.Throws<RefusedException>(run).Code;

    private void Import(string path, byte[] bytes) =>
        _map.Do(_part, edit => _map.Part<ImportsPart>().Put(edit, path, bytes, replace: true));

    private static byte[] Put(string path)
    {
        var bytes = AiFile.Write(NewAi.Of(AiRace.Human, NoFunctions.Catalog));
        File.WriteAllBytes(path, bytes);
        return bytes;
    }
}
