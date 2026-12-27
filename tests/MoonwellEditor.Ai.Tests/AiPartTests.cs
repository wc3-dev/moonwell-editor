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
