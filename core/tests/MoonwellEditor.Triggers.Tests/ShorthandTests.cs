namespace MoonwellEditor.Triggers.Tests;

/// <summary>Lines as the user types them, for a trigger that runs when a unit dies.</summary>
public sealed class ShorthandTests
{
    private readonly Trial _trial = new()
    {
        Things = [new MapThing("rect", "gg_rct_Graveyard", "Graveyard"), new MapThing("rect", "gg_rct_Arena", "Arena")],
        Units = [new Choice("hfoo", "Footman"), new Choice("ugho", "Ghoul"), new Choice("earc", "Archer"), new Choice("Hpal", "Paladin")],
        Abilities = [new Choice("AHhb", "Holy Light")],
    };

    private readonly int _id;

    public ShorthandTests()
    {
        _trial.AddVariable("Wave", "integer");
        _trial.AddVariable("Boss", "unit");
        _trial.AddVariable("SpawnPoint", "location");
        _trial.AddVariable("Txt", "string");
        _trial.AddVariable("Speed", "real");
        _trial.AddVariable("Flag", "boolean");
        _id = _trial.Add(TriggerItemKind.Trigger);
        _trial.AddFunction(_id, FunctionKind.Event, "TriggerRegisterAnyUnitEventBJ");
        _trial.AddFunction(_id, FunctionKind.Action, "CreateNUnitsAtLoc");
    }

    // A number is never read as another one.
    [InstallTheory]
    [InlineData("wait 1.5s", "wait", "1.5s")]
    [InlineData("every 0.03sec", "every", "0.03sec")]
    [InlineData("wait 2s", "wait", "2s")]
    [InlineData("wait 1,2s", "wait", "1,2s")]
    [InlineData("wait 1.5,2.5sec", "wait", "1.5,2.5sec")]
    [InlineData("add +1.5 -2 7% 5. x2", "add", "+1.5", "-2", "7%", "5", "x2")]
    [InlineData("wait .5 -.25 x.5 .5s", "wait", ".5", "-.25", "x", "5", "5s")]
    public void A_number_with_letters_behind_it_is_one_word(string line, params string[] words)
    {
        Assert.Equal(words, Words.Typed(line).Select(word => word.Text));
        Assert.Equal(words.Select(word => word.TrimEnd('%')), Words.In(line));
    }

    [InstallTheory]
    [InlineData("wave >= 5", "wave", ">=", "5")]
    [InlineData("wave!=5", "wave", "!=", "5")]
    [InlineData("set wave = wave * 2 / 3", "set", "wave", "=", "wave", "*", "2", "/", "3")]
    [InlineData("wave+1 wave - 1 wave -1", "wave", "+", "1", "wave", "-", "1", "wave", "-1")]
    [InlineData("chat -kill", "chat", "-", "kill")]
    [InlineData("unit-type on/off hello!", "unit", "type", "on", "off", "hello")]
    [InlineData("boss isn't dead", "boss", "not", "dead")]
    public void A_sign_is_a_word_too(string line, params string[] words) =>
        Assert.Equal(words, Words.Typed(line).Select(word => word.Text));

    [InstallTheory]
    [InlineData("10,000", "10000")]
    [InlineData("1,000,000", "1000000")]
    [InlineData("1,000.5", "1000.5")]
    [InlineData("0,5", "0.5")]
    [InlineData("-1,25", "-1.25")]
    [InlineData("1000,500", "1000.500")]
    [InlineData("50%", "50")]
    [InlineData(".5", ".5")]
    [InlineData(".5,-.25", null)]
    [InlineData("1, 5", null)]
    [InlineData("(1,5)", null)]
    [InlineData("1.5,2.5", null)]
    [InlineData("1,-5", null)]
    public void A_comma_in_a_number_is_for_thousands_or_the_point(string typed, string? digits)
    {
        var word = Assert.Single(Words.Typed(typed));
        Assert.Equal((typed, digits), (word.Text, word.Digits));
    }

    [InstallFact]
    public void Three_numbers_with_commas_are_no_large_one() =>
        Assert.Equal([null, "50"], Words.Typed("50,50,50").Select(word => word.Digits));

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
    [InlineData("set wave = 5", "Set <Wave> = <5>")]
    [InlineData("display \"(Paused)\" to all players", "Display to <All players> the text: <(Paused)>")]
    [InlineData("unpause boss", "<Unpause> <Boss>")]
    [InlineData("pause boss", "<Pause> <Boss>")]
    [InlineData("boss unpause", "<Unpause> <Boss>")]
    [InlineData("turn on collision for boss", "Turn collision for <Boss> <On>.")]
    [InlineData("turn collision on for boss", "Turn collision for <Boss> <On>.")]
    [InlineData("turn collision for boss on", "Turn collision for <Boss> <On>.")]
    [InlineData("turn collision for boss off", "Turn collision for <Boss> <Off>.")]
    [InlineData("enable holy light for player 1", "<Enable> <Holy Light> for <Player 1 (Red)>")]
    [InlineData("enable experience boss", "<Enable> experience gain for <Boss>.")]
    [InlineData("boss explode", "Explode <Boss>.")]
    [InlineData("set wave to 5", "Set <Wave> = <5>")]
    [InlineData("set variable wave to 5", "Set <Wave> = <5>")]
    [InlineData("set speed to 1.5", "Set <Speed> = <1.50>")]
    [InlineData("set boss level to 5", "Set <Boss> Hero-level to <5>, {Hide} level-up graphics")]
    [InlineData("set boss life to 50%", "Set life of <Boss> to <50.00>%")]
    [InlineData("set boss mana to 50", "Set mana of <Boss> to <50.00>%")]
    [InlineData("hide boss", "Hide <Boss>")]
    [InlineData("hide triggering unit", "Hide <Triggering unit>")]
    [InlineData("destroy special effect", "Destroy <Last created special effect>")]
    [InlineData("wait 10 game seconds", "Wait <10.00> game-time seconds")]
    [InlineData("add 100 experience to boss", "Add <100> experience to <Boss>, {Hide} level-up graphics")]
    [InlineData(
        "create special effect on boss",
        "Create a special effect attached to the {overhead} of <Boss> using {Abilities\\Spells\\Other\\TalkToMe\\TalkToMe.mdl}")]
    [InlineData("turn off this trigger", "Turn off <This trigger>")]
    [InlineData("turn off trigger", "Turn off <This trigger>")]
    [InlineData("turn on this trigger", "Turn on <This trigger>")]
    [InlineData("disable this trigger", "Turn off <This trigger>")]
    [InlineData("enable this trigger", "Turn on <This trigger>")]
    [InlineData("turn off untitled trigger 001", "Turn off <Untitled Trigger 001 <gen>>")]
    [InlineData("order triggering unit to attack boss", "Order <Triggering unit> to <Attack> <Boss>")]
    [InlineData("order boss to attack triggering unit", "Order <Boss> to <Attack> <Triggering unit>")]
    [InlineData("order killing unit to move to boss", "Order <Killing unit> to <Move To> <Position of Boss>")]
    [InlineData("order boss to move to killing unit", "Order <Boss> to <Move To> <Position of (Killing unit)>")]
    [InlineData("display \"Hello\" to player 1", "Display to <Player Group - Player 1 (Red)> the text: <Hello>")]
    [InlineData("display \"Hello\" to player 24", "Display to <Player Group - Player 24 (Peanut)> the text: <Hello>")]
    [InlineData("display \"Hello\" to triggering player", "Display to <Player group((Triggering player))> the text: <Hello>")]
    [InlineData("add 10,000 lumber", "Add <10000> to {Player 1 (Red)}.<Current lumber>")]
    [InlineData("give player 1 1,000 gold", "Add <1000> to <Player 1 (Red)>.<Current gold>")]
    [InlineData("wait 0,5 seconds", "Wait <0.50> seconds")]
    [InlineData("set speed 1,5", "Set <Speed> = <1.50>")]
    [InlineData("move boss to 100,200", "Move <Boss> instantly to <Point(100.00, 200.00)>")]
    [InlineData(
        "create 5 footman 1,200",
        "Create <5> <Footman> for {Player 1 (Red)} at <Point(1.00, 200.00)> facing {Default building facing (270)} degrees")]
    [InlineData("wait .5", "Wait <0.50> seconds")]
    [InlineData("move boss to .5,-.25", "Move <Boss> instantly to <Point(0.50, -0.25)>")]
    [InlineData("move triggering 100.25, -200.75", "Move <Triggering unit> instantly to <Point(100.25, -200.75)>")]
    [InlineData("comment this is broken", "-------- <this is broken> --------")]
    [InlineData("comment To do: balance", "-------- <To do: balance> --------")]
    [InlineData("comment to do", "-------- <to do> --------")]
    [InlineData("comment - hello -", "-------- <- hello -> --------")]
    [InlineData("custom script for i = 1, 10 do", "Custom script:   <for i = 1, 10 do>")]
    [InlineData("custom script do", "Custom script:   <do>")]
    [InlineData("custom script script.Parent = nil", "Custom script:   <script.Parent = nil>")]
    [InlineData("custom script call BJDebugMsg(\"hi\")", "Custom script:   <call BJDebugMsg(\"hi\")>")]
    [InlineData("custom script: local s = \"a\" .. \"b\"", "Custom script:   <local s = \"a\" .. \"b\">")]
    [InlineData("display hello to all players", "Display to <All players> the text: <hello>")]
    [InlineData("display hello world, player 1", "Display to <Player Group - Player 1 (Red)> the text: <hello world>")]
    [InlineData("display to all players this is it", "Display to <All players> the text: <this is it>")]
    [InlineData("display to all players the text: hello to you", "Display to <All players> the text: <hello to you>")]
    [InlineData("display hello there to player 1 for 5 seconds", "Display to <Player Group - Player 1 (Red)> for <5.00> seconds the text: <hello there>")]
    [InlineData("set txt to hello world", "Set <Txt> = <hello world>")]
    [InlineData("set txt to", "Set <Txt> = {Value}")]
    [InlineData(
        "damage boss 100",
        "Cause {Triggering unit} to damage <Boss>, dealing <100.00> damage of attack type {Spells} and damage type {Normal}")]
    [InlineData(
        "damage boss for 100",
        "Cause {Triggering unit} to damage <Boss>, dealing <100.00> damage of attack type {Spells} and damage type {Normal}")]
    [InlineData(
        "damage boss 50 by triggering unit",
        "Cause <Triggering unit> to damage <Boss>, dealing <50.00> damage of attack type {Spells} and damage type {Normal}")]
    [InlineData(
        "damage triggering unit from boss for 50",
        "Cause <Boss> to damage <Triggering unit>, dealing <50.00> damage of attack type {Spells} and damage type {Normal}")]
    [InlineData(
        "cause triggering unit to damage boss dealing 100",
        "Cause <Triggering unit> to damage <Boss>, dealing <100.00> damage of attack type {Spells} and damage type {Normal}")]
    [InlineData(
        "damage area 100",
        "Cause {Triggering unit} to damage circular area after {0.00} seconds of radius {500.00} at {Center of (Playable map area)}, "
        + "dealing <100.00> damage of attack type {Spells} and damage type {Normal}")]
    [InlineData(
        "damage boss 50 by the triggering unit",
        "Cause <Triggering unit> to damage <Boss>, dealing <50.00> damage of attack type {Spells} and damage type {Normal}")]
    [InlineData(
        "triggering unit damages boss 100",
        "Cause <Triggering unit> to damage <Boss>, dealing <100.00> damage of attack type {Spells} and damage type {Normal}")]
    [InlineData("give boss 50 experience", "Add <50> experience to <Boss>, {Hide} level-up graphics")]
    [InlineData("display to all players the end", "Display to <All players> the text: <the end>")]
    [InlineData("set txt to the end", "Set <Txt> = <the end>")]
    [InlineData("set txt = a < b", "Set <Txt> = <a < b>")]
    [InlineData("change quest description to kill them all", "Change the description of {Last created quest} to <kill them all>")]
    [InlineData("wait until boss is dead", "Wait until <(Boss is dead) Equal to True>, checking every {1.00} seconds")]
    [InlineData("wait until wave > 5, checking every 2 seconds", "Wait until <Wave Greater than 5>, checking every <2.00> seconds")]
    [InlineData("wait for condition boss is not dead", "Wait until <(Boss is dead) Equal to False>, checking every {1.00} seconds")]
    [InlineData("call DoIt()", "Custom script:   <call DoIt()>")]
    [InlineData("call BJDebugMsg(\"hi\")", "Custom script:   <call BJDebugMsg(\"hi\")>")]
    public void An_action_is_read_from_a_few_words(string line, string sentence) =>
        Assert.Equal(sentence, Sentence(Read(FunctionKind.Action, line)[0]));

    [InstallTheory]
    [InlineData("wave greater 5", "<Wave> <Greater than> <5>")]
    [InlineData("triggering hero", "<(Triggering unit) is A Hero> {Equal to} {True}")]
    [InlineData("type triggering footman", "<Unit-type of (Triggering unit)> {Equal to} <Footman>")]
    [InlineData("wave > 5", "<Wave> <Greater than> <5>")]
    [InlineData("wave>=5", "<Wave> <Greater than or equal to> <5>")]
    [InlineData("wave < 5", "<Wave> <Less than> <5>")]
    [InlineData("wave <= 5", "<Wave> <Less than or equal to> <5>")]
    [InlineData("wave = 5", "<Wave> <Equal to> <5>")]
    [InlineData("wave == 5", "<Wave> <Equal to> <5>")]
    [InlineData("wave != 5", "<Wave> <Not equal to> <5>")]
    [InlineData("wave is not 5", "<Wave> <Not equal to> <5>")]
    [InlineData("killing unit equal to boss", "<Killing unit> <Equal to> <Boss>")]
    [InlineData("triggering unit is not boss", "<Triggering unit> <Not equal to> <Boss>")]
    [InlineData("txt equal to \"abc\"", "<Txt> <Equal to> <abc>")]
    [InlineData("boss is dead", "<Boss is dead> {Equal to} {True}")]
    [InlineData("boss is not dead", "<Boss is dead> <Equal to> <False>")]
    [InlineData("boss isn't dead", "<Boss is dead> <Equal to> <False>")]
    [InlineData("triggering unit is not dead", "<(Triggering unit) is dead> <Equal to> <False>")]
    [InlineData("killing unit is not a hero", "<(Killing unit) is A Hero> <Equal to> <False>")]
    [InlineData("boss is a hero", "<Boss is A Hero> {Equal to} {True}")]
    [InlineData("wave greater than 1,000", "<Wave> <Greater than> <1000>")]
    [InlineData("txt equal to hello", "<Txt> <Equal to> <hello>")]
    [InlineData("this trigger is on", "<(This trigger) is on> {Equal to} {True}")]
    [InlineData("this trigger is off", "<(This trigger) is on> <Equal to> <False>")]
    [InlineData("flag is off", "<Flag> <Equal to> <False>")]
    public void A_condition_needs_no_word_for_the_comparison(string line, string sentence) =>
        Assert.Equal(sentence, Sentence(Read(FunctionKind.Condition, line)[0]));

    [InstallTheory]
    [InlineData("every 5", "Every <5.00> seconds of game time")]
    [InlineData("every 0,5 seconds", "Every <0.50> seconds of game time")]
    [InlineData("every .03", "Every <0.03> seconds of game time")]
    [InlineData("chat -go player 2", "<Player 2 (Blue)> types a chat message containing <-go> as {An exact match}")]
    [InlineData("player 2 types a fish", "<Player 2 (Blue)> types a chat message containing <a fish> as {An exact match}")]
    [InlineData(
        "player 1 types a chat message containing -save as an exact match",
        "<Player 1 (Red)> types a chat message containing <-save> as <An exact match>")]
    [InlineData("player 1 types -save as a substring", "<Player 1 (Red)> types a chat message containing <-save> as <A substring>")]
    [InlineData("unit enters arena", "A unit enters <Arena <gen>>")]
    [InlineData("dies", "A unit <Dies>")]
    [InlineData("init", "Map initialization")]
    [InlineData("chat -kill", "{Player 1 (Red)} types a chat message containing <-kill> as {An exact match}")]
    [InlineData("player 1 types a chat message containing -kill", "<Player 1 (Red)> types a chat message containing <-kill> as {An exact match}")]
    [InlineData("player 1 leaves the game", "<Player 1 (Red)> leaves the game")]
    [InlineData("boss leaves arena", "A unit leaves <Arena <gen>>")]
    [InlineData("player 1 selects a unit", "<Player 1 (Red)> <Selects> a unit")]
    [InlineData("boss's life becomes less than 50", "<Boss>'s life becomes <Less than> <50.00>")]
    [InlineData("boss's life <= 50", "<Boss>'s life becomes <Less than or equal to> <50.00>")]
    [InlineData("player 1 changes alliance settings", "<Player 1 (Red)> changes alliance settings")]
    [InlineData("player 1 changes shared vision settings", "<Player 1 (Red)> changes <Shared vision> settings")]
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
        foreach (var line in new[]
        {
            "create 3 footman killing owner graveyard facing 90", "set boss triggering", "wait 3", "order triggering attack graveyard", "wait until boss is dead",
        })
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
        Assert.Equal(["1,2s"], Read(FunctionKind.Action, "wait 1,2s")[0].Unused);
        Assert.Equal(["50,50"], Read(FunctionKind.Action, "set fog color to 50,50,50")[0].Unused);
        Assert.Equal(["boss"], Read(FunctionKind.Event, "boss leaves arena")[0].Unused);
        Assert.Equal(["1.5"], Read(FunctionKind.Action, "set wave 1.5")[0].Unused);
        Assert.Equal(["99999999999"], Read(FunctionKind.Action, "set wave 99999999999")[0].Unused);
        Assert.Empty(Read(FunctionKind.Action, "  "));
    }

    // There are no sums yet, so what is added is not taken for the value.
    [InstallTheory]
    [InlineData("set wave to wave + 1", "+", "1")]
    [InlineData("set wave to wave-1", "-", "1")]
    [InlineData("set wave to wave * 2", "*", "2")]
    public void The_sign_of_a_sum_means_nothing_and_is_told(string line, params string[] unused)
    {
        var meaning = Read(FunctionKind.Action, line)[0];
        Assert.Equal("Set <Wave> = <Wave>", Sentence(meaning));
        Assert.Equal(unused, meaning.Unused);
    }

    // It is told as what it cannot be, and never keeps the other readings away.
    [InstallTheory]
    [InlineData("add 99999999999 gold", FunctionKind.Action, "Add {1000} to {Player 1 (Red)}.<Current gold>")]
    [InlineData("add 99999999999 gold", null, "Add {1000} to {Player 1 (Red)}.<Current gold>")]
    [InlineData("wave greater 99999999999", FunctionKind.Condition, "<Wave> <Greater than> {0}")]
    public void A_number_that_is_too_large_is_no_whole_one(string line, FunctionKind? kind, string sentence)
    {
        var meaning = Assert.Single(Read(kind, line), meaning => Sentence(meaning) == sentence);
        Assert.Equal(["99999999999"], meaning.Unused);
    }

    // The value is of the type of the variable that all the words name, and one that does not go with any keeps no other reading away.
    [InstallTheory]
    [InlineData("set wave_unit killing unit", "Set <Wave_Unit> = <Killing unit>")]
    [InlineData("set wave_count 5", "Set <Wave_Count> = <5>")]
    [InlineData("set boss_life 500", "Set <Boss_Life> = <500.00>")]
    [InlineData("set boss killing unit", "Set <Boss> = <Killing unit>")]
    [InlineData("set hero[index] = boss", "Set <Hero[Index]> = <Boss>")]
    [InlineData("kill boss", "Kill <Boss>")]
    [InlineData(
        "damage boss 100",
        "Cause {Triggering unit} to damage <Boss>, dealing <100.00> damage of attack type {Spells} and damage type {Normal}")]
    public void A_variable_is_set_that_begins_like_others(string line, string sentence)
    {
        AddMoreVariables();

        Assert.Equal(sentence, Sentence(Read(FunctionKind.Action, line)[0]));
        Assert.Equal(sentence, Sentence(Read(null, line)[0]));
    }

    // "Set" can stay away only where the line begins with a variable's whole name.
    [InstallTheory]
    [InlineData("kill boss", null)]
    [InlineData("wav 5", null)]
    [InlineData("kills 5", "Set <Kills> = <5>")]
    [InlineData("boss_life = 500", "Set <Boss_Life> = <500.00>")]
    [InlineData("hero[2] = boss", "Set <Hero[2]> = <Boss>")]
    public void A_variable_is_set_without_the_word_only_by_its_whole_name(string line, string? sentence)
    {
        AddMoreVariables();

        var set = Read(FunctionKind.Action, line)
            .FirstOrDefault(meaning => meaning.Name == "SetVariable" && meaning.Values.Any(value => value != null));

        Assert.Equal(sentence, set == null ? null : Sentence(set));
    }

    // An article is never in front of these.
    [InstallTheory]
    [InlineData("set a 5", "Set <A> = <5>")]
    [InlineData("set a = 5", "Set <A> = <5>")]
    [InlineData("set a to 5", "Set <A> = <5>")]
    [InlineData("set wave to a", "Set <Wave> = <A>")]
    [InlineData("kill a boss", "Kill <Boss>")]
    public void A_variable_can_be_called_as_an_article(string line, string sentence)
    {
        _trial.AddVariable("A", "integer");
        Assert.Equal(sentence, Sentence(Read(FunctionKind.Action, line)[0]));
    }

    [InstallTheory]
    [InlineData("kill hero[1]", FunctionKind.Action, "Kill <Hero[1]>")]
    [InlineData("kill hero[index]", FunctionKind.Action, "Kill <Hero[Index]>")]
    [InlineData("kill hero[scores[2]]", FunctionKind.Action, "Kill <Hero[Scores[2]]>")]
    [InlineData("kill hero[1", FunctionKind.Action, "Kill <Hero[1]>")]
    [InlineData("kill hero", FunctionKind.Action, "Kill <Hero[0]>")]
    [InlineData("move hero[1] to spawnpoint", FunctionKind.Action, "Move <Hero[1]> instantly to <SpawnPoint>")]
    [InlineData("set hero[1] last created unit", FunctionKind.Action, "Set <Hero[1]> = <Last created unit>")]
    [InlineData("set scores[1] 0", FunctionKind.Action, "Set <Scores[1]> = <0>")]
    [InlineData("set scores[1] = scores[2]", FunctionKind.Action, "Set <Scores[1]> = <Scores[2]>")]
    [InlineData("show text hero[1] is dead", FunctionKind.Action, "Display to {All players} the text: <hero[1] is dead>")]
    [InlineData("scores[1] = 5", FunctionKind.Condition, "<Scores[1]> <Equal to> <5>")]
    [InlineData("hero[1] is dead", FunctionKind.Condition, "<Hero[1] is dead> {Equal to} {True}")]
    [InlineData("hero[index] is not a hero", FunctionKind.Condition, "<Hero[Index] is A Hero> <Equal to> <False>")]
    public void An_array_is_named_with_its_index(string line, FunctionKind kind, string sentence)
    {
        AddMoreVariables();

        var meaning = Read(kind, line)[0];

        Assert.Equal(sentence, Sentence(meaning));
        Assert.Empty(meaning.Unused);
    }

    [InstallTheory]
    [InlineData("kill hero[index + 1]", "Kill <Hero[0]>", "index", "+", "1")]
    [InlineData("kill hero[1.5]", "Kill <Hero[0]>", "1.5")]
    [InlineData("set wave[1] 5", "Set <Wave> = <5>", "1")]
    public void An_index_that_is_none_is_told(string line, string sentence, params string[] unused)
    {
        AddMoreVariables();

        var meaning = Read(FunctionKind.Action, line)[0];

        Assert.Equal(sentence, Sentence(meaning));
        Assert.Equal(unused, meaning.Unused);
    }

    [InstallFact]
    public void The_index_of_an_array_that_is_there_changes()
    {
        AddMoreVariables();
        var kill = Read(FunctionKind.Action, "kill hero[1]")[0];
        var path = _trial.AddFunction(_id, FunctionKind.Action, kill.Name);
        _trial.Edit(edits => edits.Fill(_id, path, kill.Values));

        var change = Read(FunctionKind.Action, "hero[2]", path)[0];
        _trial.Edit(edits => edits.Fill(_id, path, change.Values));

        Assert.True(change.Changes);
        Assert.Equal("Kill Hero[2]", Shown(_trial.View(_id).Actions[1]));
    }

    [InstallTheory]
    [InlineData("boss killing unit", "Set <Boss> = <Killing unit>")]
    [InlineData("wave_unit boss", "Set <Wave_Unit> = <Boss>")]
    [InlineData("boss_life 50", "Set <Boss_Life> = <50.00>")]
    [InlineData("7", "Set {Wave} = <7>")]
    [InlineData("kills", "Set <Kills> = {1}")]
    public void The_variable_that_is_set_changes_for_one_of_another_type(string line, string sentence)
    {
        AddMoreVariables();
        var set = Read(FunctionKind.Action, "set wave 1")[0];
        var path = _trial.AddFunction(_id, FunctionKind.Action, set.Name);
        _trial.Edit(edits => edits.Fill(_id, path, set.Values));

        var change = Read(FunctionKind.Action, line, path).First(meaning => meaning.Changes);

        Assert.Equal(sentence, Sentence(change));
        _trial.Edit(edits => edits.Fill(_id, path, change.Values));
    }

    [InstallFact]
    public void A_custom_script_that_is_there_becomes_all_that_is_typed()
    {
        var path = _trial.AddFunction(_id, FunctionKind.Action, "CustomScriptCode");

        Assert.Equal(
            ["Custom script:   <call BJDebugMsg(\"hi\")>", "Custom script:   <do>"],
            new[] { "call BJDebugMsg(\"hi\")", "custom script do" }.Select(line =>
                Sentence(Read(FunctionKind.Action, line, path).First(meaning => meaning.Changes))));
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
    public void A_condition_that_is_there_changes_to_what_is_not_so()
    {
        var path = _trial.AddFunction(_id, FunctionKind.Condition, "OperatorCompareBoolean");

        var change = Read(FunctionKind.Condition, "boss is not dead", path)[0];

        Assert.Equal((true, "<Boss is dead> <Equal to> <False>"), (change.Changes, Sentence(change)));
        _trial.Edit(edits => edits.Fill(_id, path, change.Values));
        Assert.Equal("Boss is dead Equal to False", Shown(Assert.Single(_trial.View(_id).Conditions)));
    }

    // What is typed changes, and the rest stays.
    [InstallTheory]
    [InlineData("wave = 5", "greater than 10", "{Wave} <Greater than> <10>")]
    [InlineData("wave = 5", "10", "{Wave} {Equal to} <10>")]
    [InlineData("wave = 5", "less than or equal to 3", "{Wave} <Less than or equal to> <3>")]
    [InlineData("wave = 5", "speed >", "<Integer(Speed)> <Greater than> {5}")]
    [InlineData("wave = 5", "speed > 7", "<Integer(Speed)> <Greater than> <7>")]
    [InlineData("flag", "false", "{Flag} {Equal to} <False>")]
    [InlineData("flag", "boss is dead", "<Boss is dead> {Equal to} {True}")]
    [InlineData("txt = \"a\"", "hello", "{Txt} {Equal to} <hello>")]
    [InlineData("boss = triggering unit", "killing unit", "{Boss} {Equal to} <Killing unit>")]
    public void The_right_side_of_a_comparison_changes_before_the_left(string was, string line, string sentence)
    {
        var path = AddCondition(was);

        var change = Read(FunctionKind.Condition, line, path)[0];

        Assert.Equal((true, sentence), (change.Changes, Sentence(change)));
    }

    [InstallFact]
    public void The_left_side_of_a_comparison_comes_first_while_it_holds_nothing()
    {
        var gone = _trial.AddVariable("Gone", "integer");
        var path = AddCondition("gone = 5");
        _trial.Edit(edits => edits.Delete(gone));

        Assert.Equal("<Wave> {Equal to} {5}", Sentence(Read(FunctionKind.Condition, "wave", path)[0]));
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
    [InlineData("this trigger is on", FunctionKind.Condition, "<(This trigger) is on> {Equal to} {True}")]
    [InlineData("if boss is dead", FunctionKind.Action, "<Boss is dead> {Equal to} {True}")]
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

    // Of the many called "Create" or "Kill" nobody can say which is meant.
    [InstallFact]
    public void A_whole_title_means_its_function()
    {
        var others = InstallCatalog.Catalog.Functions
            .Where(function => function.Offered && function.Kind != FunctionKind.Call)
            .GroupBy(function => (function.Kind, function.Title))
            .Where(same => same.Count() == 1 || Words.In(same.Key.Title).Length > 1)
            .AsParallel()
            .Select(same => (same.Key.Title, First: Read(same.Key.Kind, same.Key.Title)[0]))
            .Where(read => read.First.Title != read.Title || read.First.Unused.Count > 0)
            .Select(read => $"{read.Title}: {Sentence(read.First)}");
        Assert.Empty(others);
    }

    // "Unit Dies" is what the event of a single unit says before one is chosen, and is said of any.
    [InstallFact]
    public void The_whole_sentence_of_a_new_function_means_that_one()
    {
        var catalog = InstallCatalog.Catalog;
        var others = catalog.Functions
            .Where(function => function.Offered && function.Kind != FunctionKind.Call && function.Name != "TriggerRegisterUnitEvent")
            .AsParallel()
            .Select(function => (function.Kind, Sentence: string.Concat(new ViewMaker(catalog, _trial.Triggers.State, _trial)
                .Function(new FunctionMaker(catalog, _trial.Triggers.State).Function(function.Kind, function.Name, function.Kind == FunctionKind.Event), "")
                .Sentence.Select(part => part.Text))))
            .Distinct()
            .Select(typed => (typed.Sentence, First: string.Concat(Read(typed.Kind, typed.Sentence)[0].Sentence.Select(part => part.Text))))
            .Where(read => !Words.In(read.First).SequenceEqual(Words.In(read.Sentence)))
            .Select(read => $"{read.Sentence}: {read.First}");
        Assert.Empty(others);
    }

    [InstallTheory]
    [InlineData("destroy quest", "Destroy {Last created quest}")]
    [InlineData("Quest - Destroy Quest", "Destroy {Last created quest}")]
    [InlineData("Unit - Kill boss", "Kill <Boss>")]
    [InlineData("create a hashtable", "Create a hashtable")]
    [InlineData("Hashtable - Create a hashtable", "Create a hashtable")]
    [InlineData("destroy special effect", "Destroy <Last created special effect>")]
    [InlineData("kill", "Kill {Triggering unit}")]
    [InlineData("if / then / else", "If {Condition} then do {Do nothing} else do {Do nothing}")]
    [InlineData("if boss is dead", "<Boss is dead> {Equal to} {True}")]
    [InlineData("disable trigger", "Turn off <This trigger>")]
    [InlineData("set fog height-start 500", "Set fog height-start to <500.00>.")]
    [InlineData("set name to bob", "Set name of {Player 1 (Red)} to <bob>")]
    [InlineData("set life to 5", "Set life of {Triggering unit} to <5.00>%")]
    [InlineData("create item for hero boss", "Create {texp} and give it to <Boss>")]
    [InlineData("set quest title to hello", "Change the title of {Last created quest} to <hello>")]
    [InlineData("create timer", "Start {Timer} as a {One-shot} timer that will expire in {30.00} seconds")]
    [InlineData("create timer window", "Create a timer window for {Last started timer} with title {Title}")]
    [InlineData("end game", "Victory {Player 1 (Red)} ({Show} dialogs, {Show} scores)")]
    public void A_line_that_is_or_begins_with_a_title_means_its_function(string line, string sentence) =>
        Assert.Equal(sentence, Sentence(Read(FunctionKind.Action, line)[0]));

    [InstallTheory]
    [InlineData("set life 5", "Set <Life> = <5.00>")]
    [InlineData("set life to 5", "Set <Life> = <5.00>")]
    public void A_variable_that_is_called_as_a_title_ends_is_set(string line, string sentence)
    {
        _trial.AddVariable("Life", "real");
        Assert.Equal(sentence, Sentence(Read(FunctionKind.Action, line)[0]));
    }

    private IReadOnlyList<Meaning> Read(FunctionKind? kind, string line, string? changes = null) => _trial.Triggers.Meanings(
        _id, new FunctionPlace(), kind, line, changes, [new Choice("gg_unit_hfoo_0001", "Footman 0001")], _trial);

    private void AddMoreVariables()
    {
        foreach (var (name, type) in new[]
        {
            ("Wave_Count", "integer"), ("Wave_Unit", "unit"), ("Boss_Life", "real"), ("Kills", "integer"), ("Damage", "integer"), ("Index", "integer"),
        })
        {
            _trial.AddVariable(name, type);
        }

        _trial.Edit(edits =>
        {
            edits.AddVariable(new VariableInput("Hero", "unit", true, 8, ""), _trial.Category);
            edits.AddVariable(new VariableInput("Scores", "integer", true, 8, ""), _trial.Category);
        });
    }

    private string AddCondition(string line)
    {
        var condition = Read(FunctionKind.Condition, line)[0];
        var path = _trial.AddFunction(_id, FunctionKind.Condition, condition.Name);
        _trial.Edit(edits => edits.Fill(_id, path, condition.Values));
        return path;
    }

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
