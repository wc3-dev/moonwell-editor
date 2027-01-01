namespace MoonwellEditor.MapScript.Tests;

/// <summary>What of a script is World Editor's, and what is somebody else's.</summary>
public sealed class ScriptTests
{
    private const string Rule = "//***************************************************************************";

    [Theory]
    [InlineData("endfunction // InitGlobals")]
    [InlineData("endfunction ")]
    [InlineData("\tendfunction//")]
    public void A_function_ends_at_its_own_end_whatever_is_behind_it(string end)
    {
        var script = Jass($"function InitGlobals takes nothing returns nothing\n{end}\n\nfunction Mine takes nothing returns nothing\nendfunction\n");

        Assert.Equal(new LineRange(0, 2), script.Function("InitGlobals"));
    }

    [Fact]
    public void A_function_without_an_end_does_not_take_that_of_the_next_one()
    {
        var script = Jass("function InitGlobals takes nothing returns nothing\n\nconstant function Mine takes nothing returns nothing\nendfunction\n");

        Assert.Null(script.Function("InitGlobals"));
    }

    [Theory]
    [InlineData("do\nprint(1)\nend")]
    [InlineData("local show = function() return 1 end")]
    [InlineData("if DEBUG then -- only while testing\nprint(1)\nend")]
    [InlineData("if a then\nelseif b then\nelse\nend")]
    [InlineData("if a then print(1) elseif b then print(2) end")]
    [InlineData("for i = 1, 3 do print(i) end while (true) do break end")]
    [InlineData("repeat\nlocal i = 1\nuntil i == 1")]
    [InlineData("--[[ function\nend end\n]] do end")]
    [InlineData("print(\"end\", 'it\\'s the end', [[\nend\n]], [==[ ]] end ]==]) -- end")]
    [InlineData("backend, ending = 1, 2")]
    [InlineData("print(\"a\\\nend\\\nend\", 'b\\\n\\' end') do end")]
    [InlineData("print(\"a\\\\\") do\nend")]
    public void A_function_of_Lua_ends_where_Lua_ends_it(string code)
    {
        var script = new Script($"function main()\n{code}\nend; -- main\nfunction config()\nend\n", lua: true, []);

        Assert.Equal(new LineRange(0, code.Split('\n').Length + 2), script.Function("main"));
        Assert.Null(new Script($"function main()\n{code}\n", lua: true, []).Function("main"));
    }

    // JassHelper's optimizer writes a function of one line in the place of its call. Its own trigger is gone here.
    [Theory]
    [InlineData("    call InitBlizzard()\n    call ConditionalTriggerExecute(gg_trg_Start) // INLINED!!")]
    [InlineData("    call InitBlizzard()\n    call InitGlobals()\n    call InitTrig_Start() // INLINED!!\n    call RunInitializationTriggers()")]
    [InlineData("    call InitBlizzard()\n\n    set udg_Number=7 // INLINED!!\n    call InitTrig_Start() // INLINED!!")]
    public void What_JassHelper_wrote_into_main_does_not_stay_beside_other_triggers(string main)
    {
        var script = Jass(Triggered("", main));

        Assert.True(script.PutTriggers(First));

        var written = script.ToString();
        Assert.DoesNotContain("INLINED", written);
        Assert.DoesNotContain("Start", written);
        Assert.Single(written.Split('\n'), line => line.Trim() == "call RunInitializationTriggers()");
        Assert.Single(written.Split('\n'), line => line.Trim() == "call InitCustomTriggers()");
    }

    // The library was taken out of the triggers.
    [Fact]
    public void What_JassHelper_made_of_a_library_keeps_the_triggers_out()
    {
        const string Library = "//library Lib:\nfunction Lib___Init takes nothing returns nothing\nendfunction\n//library Lib ends\n";

        Assert.False(Jass(Triggered(Library, "    call InitBlizzard()\ncall ExecuteFunc(\"Lib___Init\")")).PutTriggers(First));
    }

    // A line that somebody put there themselves stays, but not one that would call nothing.
    [Theory]
    [InlineData("call DoNothing()", true)]
    [InlineData("call InitTrig_Start()", false)]
    [InlineData("call ExecuteFunc(\"InitTrig_Start\")", false)]
    public void A_line_of_main_that_calls_what_the_triggers_had_keeps_them(string line, bool put)
    {
        var script = Jass(Triggered("", $"    call InitBlizzard()\n    {line}"));

        Assert.Equal(put, script.PutTriggers(First));
        Assert.Contains(line, script.ToString());
    }

    [Fact]
    public void A_native_that_only_the_script_has_stays_there()
    {
        var script = Jass(Triggered("native Theirs takes nothing returns nothing\nnative Mine takes nothing returns nothing\n\n", "    call InitBlizzard()"));

        Assert.True(script.PutTriggers(First with
        {
            Known = new KnownCode(["native Mine takes nothing returns nothing"], new HashSet<string>()),
            Natives = ["native Other takes nothing returns nothing"],
        }));

        Assert.Equal(["Other", "Theirs"], script.Lines.Select(JassNatives.NameIn).OfType<string>());
    }

    // World Editor takes none, but a map of another tool can have one.
    [Theory]
    [InlineData("One\nTwo")]
    [InlineData("One\rTwo")]
    [InlineData("One\r\nTwo")]
    public void The_name_of_a_script_with_a_line_break_is_one_line(string name)
    {
        var script = Jass(Triggered("", "    call InitBlizzard()"));

        Assert.True(script.PutTriggers(First with { Scripts = [new ScriptItem(name, ["// mine"])] }));

        Assert.Contains("//*  One Two\n// mine\n", script.ToString());
    }

    // The second is what counts of a comment of three lines in a custom script action, whose first line has an indent.
    [Theory]
    [InlineData($"{Rule}\n//*\n//*  Players\n//*\n{Rule}")]
    [InlineData("//*  Players\n//*")]
    [InlineData($"{Rule}\n//*\n//*  Items\n//*\n{Rule}")]
    [InlineData($"{Rule}\n//*\n//*  Triggers\n//*\n{Rule}")]
    public void A_text_that_is_nothing_but_a_heading_is_told_from_World_Editors(string own)
    {
        var text = Banner("Custom Script Code") + own + "\n\n"
            + Banner("Triggers") + "//===\n// Trigger: Start\n//===\nfunction InitTrig_Start takes nothing returns nothing\nendfunction\n\n"
            + Banner("Players") + "function InitCustomPlayerSlots takes nothing returns nothing\nendfunction\n\n"
            + Banner("Main Initialization") + "//===\nfunction main takes nothing returns nothing\nendfunction\n";

        var script = new Script(text, lua: false, [own]);

        Assert.Equal([Section.CustomScript, Section.Triggers, Section.Players, Section.Main], script.Parts().Select(part => part.Section));
        Assert.Contains("InitCustomPlayerSlots", string.Join('\n', script.Part(Section.Players)));
    }

    [Fact]
    public void The_upgrades_go_after_the_maps_own_script_and_its_triggers()
    {
        const string Function = "function InitUpgrades takes nothing returns nothing\nendfunction\n\n";
        var start = Banner("Custom Script Code") + Banner("Regions") + "function CreateRegions takes nothing returns nothing\nendfunction\n\n"
            + Banner("Custom Script Code") + "function Mine takes nothing returns nothing\nendfunction\n\n"
            + Banner("Triggers") + "//===\n// Trigger: Start\n//===\nfunction InitTrig_Start takes nothing returns nothing\nendfunction\n\n";
        var end = Banner("Players") + "function InitCustomPlayerSlots takes nothing returns nothing\nendfunction\n\n"
            + Banner("Main Initialization") + "//===\nfunction main takes nothing returns nothing\nendfunction\n";
        var script = Jass(start + end);

        Assert.True(script.PutPart(Section.Upgrades, Function.Split('\n')[..^1]));

        Assert.Equal(start + Banner("Upgrades") + Function + end, script.ToString());
    }

    // After a save that left the triggers out, their code changes and the map is opened again: the texts that the script has are not known.
    [Fact]
    public void Older_code_of_the_users_is_told_from_World_Editors_functions_by_what_main_calls()
    {
        const string Text = """
            function InitGlobals()
            end

            function CreateRegions()
            local we
            end

            function InitSounds()
            print(1)
            end

            --[[
            function main()
            ]]
            function InitCustomTriggers()
            end

            function InitCustomPlayerSlots()
            end

            function main()
            CreateRegions()
            InitBlizzard()
            InitGlobals()
            InitCustomTriggers()
            end

            function config()
            end

            """;
        var text = Text.ReplaceLineEndings("\n");

        var script = new Script(text, lua: true, [], older: true);

        Assert.Equal([Section.Regions, Section.Players], script.Parts().Select(part => part.Section));
        Assert.Equal(text.Split('\n').ToList().LastIndexOf("function main()"), script.Function("main")!.Value.From);
        var (_, triggers) = script.TriggerPlaces()!.Value;
        Assert.Equal("function InitSounds()", script.Lines[triggers.From]);
        Assert.Equal("function InitCustomPlayerSlots()", script.Lines[triggers.To]);

        // Nothing tells the two apart then.
        Assert.Null(new Script(text.Replace("CreateRegions", "InitSounds", StringComparison.Ordinal), lua: true, [], older: true).TriggerPlaces());
    }

    [Fact]
    public void An_older_heading_of_the_users_is_told_from_World_Editors_by_what_is_below_it()
    {
        var text = Banner("Custom Script Code") + Banner("Regions") + "function CreateRegions takes nothing returns nothing\nendfunction\n\n"
            + Banner("Custom Script Code") + Banner("Items") + "function Mine takes nothing returns nothing\nendfunction\n\n"
            + Banner("Triggers") + "//===\n// Trigger: Start\n//===\nfunction InitTrig_Start takes nothing returns nothing\nendfunction\n\n"
            + Banner("Main Initialization") + "//===\nfunction main takes nothing returns nothing\nendfunction\n";

        Assert.Equal(
            [Section.CustomScript, Section.Regions, Section.CustomScript, Section.Triggers, Section.Main],
            new Script(text, lua: false, [], older: true).Parts().Select(part => part.Section));
    }

    [Fact]
    public void A_Lua_script_with_config_before_InitGlobals_keeps_its_triggers_with_watched_variables()
    {
        const string text =
            "udg_X = 0\n\n"
            + "function config()\nend\n\n"
            + "function InitGlobals()\nend\n\n"
            + "function InitTrig_Old()\n    print('old')\nend\n\n"
            + "function InitCustomTriggers()\n    InitTrig_Old()\nend\n\n"
            + "function main()\n    InitBlizzard()\n    InitGlobals()\nend\n";
        var script = new Script(text, lua: true, []);
        var watched = First with
        {
            Variables = ["udg_X = 0"],
            TriggerVariables = [],
            InitGlobals = ["function InitGlobals()", "    udg_X = 0", "end"],
            Watched = ["    if (name == \"udg_X\") then return true end"],
            Functions = ["function InitTrig_New()", "    print('new')", "end", "", "function InitCustomTriggers()", "    InitTrig_New()", "end", ""],
            Starts = true,
            RunsAtStart = false,
        };

        Assert.True(script.PutTriggers(watched));
        var written = script.ToString().ReplaceLineEndings("\n");
        Assert.Contains("if (name == \"udg_X\") then return true end\n", written);
        Assert.Contains("function InitTrig_New()\n    print('new')\nend\n", written);
        Assert.DoesNotContain("InitTrig_Old", written);
        Assert.Contains("function InitCustomTriggers()\n    InitTrig_New()\nend\n", written);
        Assert.Contains("function main()\n    InitBlizzard()\n    InitGlobals()\n    InitCustomTriggers()\nend\n", written);
    }

    [Theory]
    [InlineData("\"", "\\\"", false)]
    [InlineData("\"", "\\\"", true)]
    [InlineData("'", "\\'", true)]
    public void A_string_that_never_ends_is_looked_through_in_a_time_that_grows_with_the_script(string start, string rest, bool lua)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();

        var code = ScriptCode.Of([start + string.Concat(Enumerable.Repeat(rest, 40_000))], lua);

        Assert.InRange(clock.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(2));
        Assert.Equal("", code.Trim());
    }

    [Theory]
    [InlineData("(", 300, false)]
    [InlineData("(", 301, true)]
    [InlineData("a[", 301, true)]
    [InlineData("if a then\n", 301, true)]
    [InlineData("not ", 1001, true)]
    [InlineData("1 + ", 1001, true)]
    [InlineData("1 +\n", 1001, false)]
    [InlineData("()", 1001, false)]
    [InlineData("if a then\nelseif b then\nendif\n", 1001, false)]
    [InlineData("\"(\\\"(\"", 1001, false)]
    [InlineData("// \"(\n", 1001, false)]
    [InlineData("'(\"(('", 1001, false)]
    [InlineData("'\\''(", 301, true)]
    [InlineData("endifloop if1 ", 1001, false)]
    public void Only_brackets_blocks_and_operators_inside_each_other_make_code_too_deep(string jass, int count, bool tooDeep) =>
        Assert.Equal(tooDeep, ScriptCode.IsTooDeep(string.Concat(Enumerable.Repeat(jass, count))));

    [Theory]
    [InlineData("  call Say( \"a  \\\"b\" , 1 )", "callSay(\"a  \\\"b\",1)")]
    [InlineData("  call Say( \"a  \\\"b , 1 )", "callSay(\"a\\\"b,1)")]
    public void A_line_is_compared_without_the_spaces_outside_the_strings_that_end_in_it(string line, string plain) =>
        Assert.Equal(plain, Content.Plain(line));

    [Fact]
    public void A_line_with_a_string_that_never_ends_is_compared_in_a_time_that_grows_with_it()
    {
        var line = "\"" + string.Concat(Enumerable.Repeat("\\\"", 40_000));
        var clock = System.Diagnostics.Stopwatch.StartNew();

        Assert.Equal(line, Content.Plain(line));
        Assert.InRange(clock.Elapsed, TimeSpan.Zero, TimeSpan.FromSeconds(2));
    }

    private static readonly TriggerCode First = new(
        ["    integer udg_Count= 0"],
        ["    trigger gg_trg_First = null"],
        ["function InitGlobals takes nothing returns nothing", "    set udg_Count=0", "endfunction"],
        [],
        [],
        [
            "function InitCustomTriggers takes nothing returns nothing", "endfunction", "",
            "function RunInitializationTriggers takes nothing returns nothing", "    call ConditionalTriggerExecute( gg_trg_First )", "endfunction", "",
        ],
        Starts: true,
        RunsAtStart: true,
        new HashSet<string>(),
        new HashSet<string>());

    private static Script Jass(string text) => new(text, lua: false, []);

    private static string Banner(string title) => $"{Rule}\n//*\n//*  {title}\n//*\n{Rule}\n\n";

    // A script with a trigger Start that runs at the start, and with these lines of main.
    private static string Triggered(string library, string main) =>
        "globals\ntrigger gg_trg_Start= null\nendglobals\n\n" + library
        + "function InitGlobals takes nothing returns nothing\nendfunction\n\n" + Banner("Custom Script Code") + Banner("Triggers")
        + "function InitTrig_Start takes nothing returns nothing\n    set gg_trg_Start=CreateTrigger()\nendfunction\n\n"
        + "function InitCustomTriggers takes nothing returns nothing\n    call InitTrig_Start()\nendfunction\n\n"
        + "function RunInitializationTriggers takes nothing returns nothing\n    call ConditionalTriggerExecute(gg_trg_Start)\nendfunction\n\n"
        + Banner("Main Initialization") + $"function main takes nothing returns nothing\n{main}\n\nendfunction\n";
}
