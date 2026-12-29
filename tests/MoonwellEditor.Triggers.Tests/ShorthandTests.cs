namespace MoonwellEditor.Triggers.Tests;

/// <summary>Lines as the user types them, for a trigger that runs when a unit dies.</summary>
public sealed class ShorthandTests
{
    private readonly Trial _trial = new()
    {
        Things = [new MapThing("rect", "gg_rct_Graveyard", "Graveyard"), new MapThing("rect", "gg_rct_Arena", "Arena")],
        Units = [new Choice("hfoo", "Footman"), new Choice("ugho", "Ghoul"), new Choice("earc", "Archer"), new Choice("Hpal", "Paladin")],
    };

    private readonly int _id;

    public ShorthandTests()
    {
        _trial.AddVariable("Wave", "integer");
        _trial.AddVariable("Boss", "unit");
        _trial.AddVariable("SpawnPoint", "location");
        _id = _trial.Add(TriggerItemKind.Trigger);
        _trial.AddFunction(_id, FunctionKind.Event, "TriggerRegisterAnyUnitEventBJ");
        _trial.AddFunction(_id, FunctionKind.Action, "CreateNUnitsAtLoc");
    }

    // A number is never read as another one.
    [Theory]
    [InlineData("wait 1.5s", "wait", "1.5s")]
    [InlineData("every 0.03sec", "every", "0.03sec")]
    [InlineData("wait 2s", "wait", "2s")]
    [InlineData("add +1.5 -2 7% 5. x2", "add", "+1.5", "-2", "7%", "5", "x2")]
    public void A_number_with_letters_behind_it_is_one_word(string line, params string[] words)
    {
        Assert.Equal(words, Words.Typed(line).Select(word => word.Text));
        Assert.Equal(words.Select(word => word.TrimEnd('%')), Words.In(line));
    }

    // What the line says is between < and >, and what the game fills in between ( and ).
    [InstallTheory]
    [InlineData("add 50 gold killing owner", "Add <50> to <Owner of (Killing unit)>.<Current gold>")]
    [InlineData("killing owner add gold 50", "Add <50> to <Owner of (Killing unit)>.<Current gold>")]
    [InlineData(
        "create 3 footman player 2 graveyard",
        "Create <3> <Footman> for <Player 2 (Blue)> at <Center of Graveyard <gen>> facing {Default building facing (270)} degrees")]
    [InlineData(
        "create 2 footman for owner of killing unit at position of triggering unit facing 90",
        "Create <2> <Footman> for <Owner of (Killing unit)> at <Position of (Triggering unit)> facing <90.00> degrees")]
    [InlineData("pick every unit in graveyard", "Pick every unit in <Units in Graveyard <gen>> and do (Actions).")]
    [InlineData("wait 2", "Wait <2.00> seconds")]
    [InlineData("wait 1.5", "Wait <1.50> seconds")]
    [InlineData("set wave 5", "Set <Wave> = <5>")]
    [InlineData("set boss last created", "Set <Boss> = <Last created unit>")]
    [InlineData("kill triggering", "Kill <Triggering unit>")]
    [InlineData("display \"hello there\" to all players", "Display to <All players> the text: <hello there>")]
    [InlineData("show text Hello there", "Display to {All players} the text: <Hello there>")]
    [InlineData("custom script call DoIt()", "Custom script:   <call DoIt()>")]
    [InlineData("move triggering 100, -200", "Move <Triggering unit> instantly to <Point(100.00, -200.00)>")]
    [InlineData("kill Footman 0001", "Kill <Footman 0001 <gen>>")]
    [InlineData("Footman 0001", "Kill <Footman 0001 <gen>>")]
    public void An_action_is_read_from_a_few_words(string line, string sentence) =>
        Assert.Equal(sentence, Sentence(Read(FunctionKind.Action, line)[0]));

    [InstallTheory]
    [InlineData("wave greater 5", "<Wave> <Greater than> <5>")]
    [InlineData("triggering hero", "<(Triggering unit) is A Hero> {Equal to} {True}")]
    [InlineData("type triggering footman", "<Unit-type of (Triggering unit)> {Equal to} <Footman>")]
    public void A_condition_needs_no_word_for_the_comparison(string line, string sentence) =>
        Assert.Equal(sentence, Sentence(Read(FunctionKind.Condition, line)[0]));

    [InstallTheory]
    [InlineData("every 5", "Every <5.00> seconds of game time")]
    [InlineData("unit enters arena", "A unit enters <Arena <gen>>")]
    [InlineData("dies", "A unit <Dies>")]
    [InlineData("init", "Map initialization")]
    [InlineData("chat -kill", "{Player 1 (Red)} types a chat message containing <-kill> as {An exact match}")]
    public void An_event_is_read_too(string line, string sentence) =>
        Assert.Equal(sentence, Sentence(Read(FunctionKind.Event, line)[0]));

    [InstallFact]
    public void If_makes_the_condition_with_it()
    {
        var meaning = Read(FunctionKind.Action, "if wave greater 5")[0];

        Assert.Equal("<Wave> <Greater than> <5>", Sentence(meaning));
        Add(meaning);

        var added = _trial.View(_id).Actions[1];
        Assert.Equal("IfThenElseMultiple", added.Name);
        Assert.Equal("Wave Greater than 5", Trial.Sentence(Assert.Single(added.Blocks[0].Functions)));
    }

    [InstallFact]
    public void What_it_says_is_what_is_added()
    {
        foreach (var line in new[] { "create 3 footman killing owner graveyard facing 90", "set boss triggering", "wait 3", "order triggering attack graveyard" })
        {
            foreach (var meaning in Read(FunctionKind.Action, line))
            {
                Add(meaning);
                var added = _trial.View(_id).Actions[^1];
                Assert.Equal(string.Concat(meaning.Sentence.Select(part => part.Text)), Shown(added));
            }
        }
    }

    [InstallFact]
    public void Words_that_mean_nothing_are_told()
    {
        Assert.Equal(["blargh"], Read(FunctionKind.Action, "wait 2 blargh")[0].Unused);
        Assert.Empty(Read(FunctionKind.Action, "  "));
    }

    [InstallFact]
    public void The_values_of_a_function_that_is_there_change_with_a_few_words()
    {
        var change = Read(FunctionKind.Action, "2 footman killing owner", "1")[0];
        Assert.True(change.Changes);

        _trial.Edit(edits => edits.Fill(_id, "1", change.Values));

        Assert.Equal(
            "Create 2 Footman for (Owner of (Killing unit)) at (Center of (Playable map area)) facing Default building facing (270) degrees",
            Trial.Sentence(_trial.View(_id).Actions[0]));

        // One that begins with another verb is a new line.
        Assert.False(Read(FunctionKind.Action, "kill triggering", "1")[0].Changes);
    }

    [InstallFact]
    public void A_function_changes_for_what_a_line_means()
    {
        var path = _trial.AddFunction(_id, FunctionKind.Action, "DoNothing");
        var kill = Read(FunctionKind.Action, "kill triggering")[0];
        path = _trial.Edit(edits => edits.ChangeFunction(_id, path, kill.Name, kill.Values, kill.Test));
        Assert.Equal("Kill Triggering unit", Shown(_trial.View(_id).Actions[^1]));

        var hero = Read(FunctionKind.Action, "if triggering hero")[0];
        _trial.Edit(edits => edits.ChangeFunction(_id, path, hero.Name, hero.Values, hero.Test));
        var condition = Assert.Single(_trial.View(_id).Actions[^1].Blocks[0].Functions);
        Assert.StartsWith("(Triggering unit) is A Hero", Shown(condition), StringComparison.Ordinal);
    }

    [InstallTheory]
    [InlineData("unit enters arena", FunctionKind.Event, "A unit enters <Arena <gen>>")]
    [InlineData("wave greater 5", FunctionKind.Condition, "<Wave> <Greater than> <5>")]
    [InlineData("add 50 gold killing owner", FunctionKind.Action, "Add <50> to <Owner of (Killing unit)>.<Current gold>")]
    public void A_line_of_no_kind_is_what_it_fits_best(string line, FunctionKind kind, string sentence)
    {
        var read = Read(null, line);
        Assert.Equal((kind, sentence), (read[0].Kind, Sentence(read[0])));
        Assert.InRange(read.Count, 1, 8);
    }

    [InstallFact]
    public void Every_function_can_be_found_by_its_title()
    {
        var missed = InstallCatalog.Catalog.Functions
            .Where(function => function.Offered && function.Kind != FunctionKind.Call)
            .GroupBy(function => (function.Kind, function.Title))
            .AsParallel()
            .Where(same => !Read(same.Key.Kind, same.Key.Title).Any(meaning => meaning.Title == same.Key.Title))
            .Select(same => same.Key.Title);
        Assert.Empty(missed);
    }

    private IReadOnlyList<Meaning> Read(FunctionKind? kind, string line, string? changes = null) => _trial.Triggers.Meanings(
        _id, new FunctionPlace(), kind, line, changes, [new Choice("gg_unit_hfoo_0001", "Footman 0001")], _trial);

    private void Add(Meaning meaning) => _trial.Edit(edits =>
        edits.AddFunction(_id, new FunctionPlace(), FunctionKind.Action, meaning.Name, meaning.Values, meaning.Test));

    private static string Sentence(Meaning meaning) => string.Concat(meaning.Sentence.Select(part => part.Said switch
    {
        true => $"<{part.Text}>",
        false => $"{{{part.Text}}}",
        _ => part.Text,
    }));

    private static string Shown(FunctionView function) => string.Concat(
        function.Sentence.Select(part => part.Parameter == null ? part.Text : ViewMaker.Bare(part.Text)));
}
