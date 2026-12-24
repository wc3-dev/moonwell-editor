using System.Text;
using System.Text.RegularExpressions;
using MoonwellEditor.Files.Game;
using War3Net.Build.Info;
using War3Net.Build.Script;
using War3Net.CodeAnalysis.Jass;

namespace MoonwellEditor.Triggers.Tests;

public sealed partial class TriggerScriptTests
{
    // A Lua map that names no placed thing.
    private const string Ferocity = "Maps/FrozenThrone/Community/2023Season2/(8)Ferocity_S2_v1.2.w3x";

    // A trigger with one action, some of whose parameters are set.
    private static int Trigger(Trial trial, string action, params (string Parameter, ParameterKind Kind, string Value)[] set)
    {
        var id = trial.Add(TriggerItemKind.Trigger);
        var path = trial.AddFunction(id, FunctionKind.Action, action);
        foreach (var (parameter, kind, value) in set)
        {
            trial.Set(id, $"{path}/{parameter}", kind, value);
        }

        return id;
    }

    private static string Written(Trial trial, string? script = null)
    {
        var (written, problem) = trial.WriteScript(script);
        Assert.Null(problem);
        return written.Replace("\r\n", "\n", StringComparison.Ordinal);
    }

    // The functions of a trigger that has nothing but one function with the game's values; null when the game leaves one out.
    private static IReadOnlyList<string>? Alone(Trial trial, CatalogFunction function, ScriptLanguage language)
    {
        var before = trial.Triggers.State;
        trial.AddFunction(trial.Add(TriggerItemKind.Trigger, trial.Root), function.Kind, function.Name);
        var code = trial.Triggers.Code(new MapInfo(MapInfoFormatVersion.v31) { ScriptLanguage = language }, out var problem);
        trial.Triggers.State = before;
        Assert.True(code != null || problem!.Contains("no value", StringComparison.Ordinal), $"{function.Name}: {problem}");
        return code?.Functions;
    }

    private static IEnumerable<string> WithoutStrings(IEnumerable<string> lines) =>
        lines.Select(line => Strings().Replace(line, "\"\""));

    [InstallFact]
    public void Every_function_with_its_defaults_writes_jass_that_calls_only_what_the_game_has()
    {
        var known = new[] { @"scripts\common.j", @"scripts\Blizzard.j" }
            .SelectMany(file => Natives().Matches(Encoding.UTF8.GetString(TestGame.Files.File(file, GraphicsMode.Sd)!)))
            .Select(match => match.Groups[1].Value)
            .Concat(["function", "if", "not", "and", "or"])
            .ToHashSet(StringComparer.Ordinal);
        var trial = new Trial(store: null);
        var written = 0;
        foreach (var function in InstallCatalog.Catalog.Functions.Where(each => each.Kind != FunctionKind.Call))
        {
            if (Alone(trial, function, ScriptLanguage.Jass) is not { } lines)
            {
                continue;
            }

            written++;
            Assert.True(JassSyntaxFactory.TryParseCompilationUnit(string.Join("\n", lines) + "\n", out _), function.Name);
            var called = WithoutStrings(lines).SelectMany(line => Calls().Matches(line)).Select(match => match.Groups[1].Value);
            Assert.DoesNotContain(called, name => !known.Contains(name) && !name.Contains("Trig_", StringComparison.Ordinal));
        }

        Assert.True(written > 400);
    }

    [InstallFact]
    public void Every_function_with_its_defaults_writes_lua_with_no_jass_left()
    {
        var trial = new Trial(store: null);
        var written = 0;
        foreach (var function in InstallCatalog.Catalog.Functions.Where(each => each.Kind != FunctionKind.Call))
        {
            if (Alone(trial, function, ScriptLanguage.Lua) is { } lines)
            {
                written++;
                Assert.DoesNotContain(WithoutStrings(lines), Jass().IsMatch);
            }
        }

        Assert.True(written > 400);
    }

    // As World Editor writes them (3.0.1, 2026-12-24).
    [InstallFact]
    public void Custom_scripts_come_first_under_their_names_and_the_maps_own_script_right_before_the_triggers()
    {
        var trial = new Trial(InstallMaps.WarChasers);
        foreach (var (name, code) in new[] { ("Hello", "function Hello takes nothing returns nothing\nendfunction\n\n"), ("Nothing", ""), ("Short", "// short") })
        {
            var script = trial.Add(TriggerItemKind.Script);
            trial.Edit(edits => edits.Rename(script, name));
            trial.Edit(edits => edits.SetCode(script, code));
        }

        var off = trial.Add(TriggerItemKind.Script);
        trial.Edit(edits => edits.SetCode(off, "// off"));
        trial.Edit(edits => edits.SetOptions(off, new TriggerOptions(Enabled: false)));
        trial.Edit(edits => edits.SetHeader("", "function Top takes nothing returns nothing\nendfunction\n"));

        var written = Written(trial);

        Assert.Contains(
            """
            endfunction

            //***************************************************************************
            //*
            //*  Custom Script Code
            //*
            //***************************************************************************
            //***************************************************************************
            //*  Hello
            function Hello takes nothing returns nothing
            endfunction


            //***************************************************************************
            //*  Short
            // short

            //***************************************************************************
            //*
            //*  Unit Item Tables
            //*
            """.ReplaceLineEndings("\n"),
            written);
        Assert.Contains(
            """
            endfunction

            //***************************************************************************
            //*
            //*  Custom Script Code
            //*
            //***************************************************************************
            function Top takes nothing returns nothing
            endfunction

            //***************************************************************************
            //*
            //*  Triggers
            //*
            //***************************************************************************

            //===========================================================================
            """.ReplaceLineEndings("\n"),
            written);
        Assert.DoesNotContain("_Untitled_Script", written);
        Assert.DoesNotContain("// off", written);

        trial.Edit(edits => edits.SetHeader("", ""));

        Assert.Single(Regex.Matches(Written(trial), @"(?m)^//\*  Custom Script Code$"));
    }

    [InstallFact]
    public void Only_what_the_triggers_that_are_on_name_needs_a_variable()
    {
        var trial = new Trial();
        Trigger(trial, "KillUnit", ("p0", ParameterKind.Variable, "gg_unit_hfoo_0001"));
        var without = Trigger(trial, "KillUnit", ("p0", ParameterKind.Variable, "gg_unit_hfoo_0002"));
        trial.Edit(edits => edits.EnableFunction(without, "0", false));
        var off = Trigger(trial, "RemoveItem", ("p0", ParameterKind.Variable, "gg_item_ratf_0003"));
        trial.Edit(edits => edits.SetOptions(off, new TriggerOptions(Enabled: false)));
        Trigger(trial, "RemoveItem", ("p0", ParameterKind.Variable, "gg_item_ratf_0004"));
        Trigger(trial, "RemoveRect", ("p0", ParameterKind.Variable, "gg_rct_Gate"));

        var code = trial.Triggers.Code(trial.Info, out var problem);

        Assert.Null(problem);
        Assert.Equal(["gg_item_ratf_0004", "gg_unit_hfoo_0001"], code!.Placed.Order());
        Assert.Equal(["gg_item_ratf_0003", "gg_item_ratf_0004", "gg_unit_hfoo_0001", "gg_unit_hfoo_0002"], code.Named.Order());
    }

    // The game's campaigns have some 1,400 of these.
    [InstallFact]
    public void A_comment_from_before_World_Editor_1_32_has_a_variable_and_no_functions()
    {
        var trial = new Trial();
        var (first, second) = (Comment(), Comment());
        var trigger = Trigger(trial, "DisableTrigger");

        var written = Written(trial);

        Assert.Equal(TriggerItemKind.Comment, trial.View(first).Kind);
        Assert.Equal(TriggerItemKind.Comment, trial.Triggers.Tree.Single(item => item.Id == second).Kind);
        Assert.Single(Regex.Matches(written, @"(?m)^\s*trigger\s+gg_trg______Intro_____u\s*= null$"));
        Assert.DoesNotContain("Trig______Intro", written);
        Assert.DoesNotContain(trial.Choices(trigger, "0/p0").Variables, choice => choice.Value.Contains("Intro", StringComparison.Ordinal));

        // A trigger may have the name too, and what uses that is no use of the comment.
        trial.Edit(edits => edits.Rename(trigger, "---- Intro ----"));
        trial.Set(trigger, "0/p0", ParameterKind.Variable, "gg_trg______Intro_____u");
        trial.Edit(edits => edits.Delete(first));
        trial.Edit(edits => edits.Rename(second, "Other"));
        Assert.Equal("gg_trg______Intro_____u", trial.Parameters(trigger)[0].Value);

        int Comment()
        {
            var id = trial.Add(TriggerItemKind.Trigger);
            var state = trial.Triggers.State;
            trial.Triggers.State = state with
            {
                Items =
                [
                    .. state.Items.Select(item => item.Id != id ? item : new TriggerDefinition
                    {
                        Id = id, ParentId = item.ParentId, Name = "---- Intro ----", Description = "",
                        IsComment = true, IsEnabled = true, IsInitiallyOn = true,
                    }),
                ],
            };
            return id;
        }
    }

    [InstallTheory]
    [InlineData("KillUnit", "gg_unit_hfoo_9999")]
    [InlineData("KillDestructable", "gg_dest_LTlt_9999")]
    public void A_placed_thing_the_script_does_not_make_keeps_the_triggers_it_had(string action, string name)
    {
        var trial = new Trial();
        Trigger(trial, action, ("p0", ParameterKind.Variable, name));

        var (written, problem) = trial.WriteScript();

        Assert.Equal(trial.Script, written);
        Assert.Contains(name, problem);
    }

    [InstallFact]
    public void Trigger_variables_are_kept_when_only_a_user_variable_of_a_unit_type_was_there()
    {
        const string Script = """
            globals
                // User-defined
                unit                    udg_Hero                   = null
            endglobals

            function InitGlobals takes nothing returns nothing
            endfunction

            //***************************************************************************
            //*
            //*  Custom Script Code
            //*
            //***************************************************************************

            //***************************************************************************
            //*
            //*  Triggers
            //*
            //***************************************************************************

            //***************************************************************************
            //*
            //*  Main Initialization
            //*
            //***************************************************************************
            function main takes nothing returns nothing
                call InitBlizzard(  )
                call InitGlobals(  )
            endfunction
            """;
        var trial = new Trial();
        trial.AddVariable("Hero", "unit");
        trial.Add(TriggerItemKind.Trigger);

        var written = Written(trial, Script.ReplaceLineEndings("\n"));

        Assert.StartsWith(
            """
            globals
                // User-defined
                unit                    udg_Hero                   = null

                // Generated
                trigger                 gg_trg_Melee_Initialization = null
                trigger                 gg_trg_Untitled_Trigger_001 = null
            endglobals

            """.ReplaceLineEndings("\n"),
            written);
        Assert.EndsWith(
            """
                call InitBlizzard(  )
                call InitGlobals(  )
                call InitCustomTriggers(  )
                call RunInitializationTriggers(  )
            endfunction
            """.ReplaceLineEndings("\n"),
            written);
    }

    [InstallFact]
    public void A_trigger_turned_into_text_has_its_comment_and_its_own_lines()
    {
        var trial = new Trial("Maps/FrozenThrone/Scenario/(6)BomberCommand.w3x");
        var custom = trial.Triggers.Tree.First(item => item.Kind == TriggerItemKind.Custom);
        trial.Edit(edits => edits.SetOptions(custom.Id, new TriggerOptions(Description: "First\n\nSecond")));
        trial.Edit(edits => edits.SetCode(custom.Id, trial.View(custom.Id).Code + "\n//   my own\n\n\n"));

        var written = Written(trial);

        Assert.Contains($"\n// Trigger: {custom.Name}\n//\n// First\n// Second\n//====", written);
        Assert.Contains("\n//   my own\n\n\n\n//====", written);
    }

    [InstallFact]
    public void Writing_again_gives_the_same_script_with_banners_in_the_custom_code()
    {
        var trial = new Trial(InstallMaps.WarChasers);
        trial.Edit(edits => edits.SetHeader("", """
            //***************************************************************************
            //*
            //*  Pasted From Blizzard.j
            //*
            //***************************************************************************
            function Top takes nothing returns nothing
            endfunction
            """));

        var (once, problem) = trial.WriteScript();

        Assert.Null(problem);
        Assert.Equal((once, null), trial.WriteScript(once));
        Assert.Single(Regex.Matches(once, "function Top "));
    }

    [InstallFact]
    public void A_main_not_as_World_Editor_writes_it_keeps_its_script()
    {
        var trial = new Trial();
        var script = trial.Script.Replace("    call InitBlizzard(  )", "    call MyStart(  )", StringComparison.Ordinal);
        Assert.NotEqual(trial.Script, script);

        var (written, problem) = trial.WriteScript(script);

        Assert.Equal(script, written);
        Assert.NotNull(problem);
    }

    [InstallFact]
    public void Variables_added_to_a_script_with_no_InitGlobals_get_it()
    {
        var trial = new Trial();
        var script = Regex.Replace(
            trial.Script.Replace("\r\n", "\n", StringComparison.Ordinal), @"function InitGlobals (.|\n)*?endfunction\n\n|    call InitGlobals\(  \)\n", "");
        Assert.DoesNotContain("InitGlobals", script);
        trial.AddVariable("Timer", "timer");
        trial.AddVariable("Kind", "unitcode", "hfoo");
        trial.AddVariable("Owner", "player", "Player01");
        trial.AddVariable("Text", "string");
        trial.Edit(edits => edits.AddVariable(new VariableInput("Count", "integer", true, 5, ""), trial.Category));
        trial.AddVariable("Hero", "unit");

        var written = Written(trial, script);

        Assert.Contains(
            """
            endglobals

            function InitGlobals takes nothing returns nothing
                local integer i = 0
                set udg_Timer = CreateTimer()
                set udg_Kind = 'hfoo'
                set udg_Owner = Player(1)
                set udg_Text = ""
                set i = 0
                loop
                    exitwhen (i > 5)
                    set udg_Count[i] = 0
                    set i = i + 1
                endloop

            endfunction
            """.ReplaceLineEndings("\n"),
            written);
        Assert.Contains("\n    call InitBlizzard(  )\n    call InitGlobals(  )\n    call InitCustomTriggers(  )\n", written);
    }

    [InstallFact]
    public void An_event_of_a_variable_has_its_name()
    {
        var trial = new Trial();
        trial.AddVariable("Damage", "real");
        trial.Edit(edits => edits.AddVariable(new VariableInput("Damages", "real", true, 4, ""), trial.Category));
        var id = trial.Add(TriggerItemKind.Trigger);
        var path = trial.AddFunction(id, FunctionKind.Event, "TriggerRegisterVariableEvent");
        Assert.Equal(["Damage"], trial.Choices(id, path + "/p0").Variables.Select(choice => choice.Value));
        trial.Set(id, path + "/p0", ParameterKind.Variable, "Damage");

        Assert.Contains("call TriggerRegisterVariableEvent( gg_trg_Untitled_Trigger_001, \"udg_Damage\", EQUAL, 0 )", Written(trial));
    }

    [InstallFact]
    public void A_custom_script_action_of_several_lines_has_each_in_one_of_its_own()
    {
        var trial = new Trial(Ferocity);
        Trigger(trial, "CustomScriptCode", ("p0", ParameterKind.Value, "local t = {}\nt[1] = \"call\""));

        Assert.Contains("\n    local t = {}\n    t[1] = \"call\"\nend\n", Written(trial));
    }

    [InstallFact]
    public void A_map_with_vjass_keeps_its_script()
    {
        var trial = new Trial();
        trial.Edit(edits => edits.SetHeader("", "library Hello\nendlibrary"));

        var (written, problem) = trial.WriteScript();

        Assert.Equal(trial.Script, written);
        Assert.Contains("vJass", problem);
    }

    [InstallFact]
    public void A_parameter_with_no_value_keeps_the_script_and_names_its_trigger_but_not_in_one_that_is_off()
    {
        var trial = new Trial(InstallMaps.WarChasers);
        var id = Trigger(trial, "SetVariable");

        var (written, problem) = trial.WriteScript();

        Assert.Equal(trial.Script, written);
        Assert.Contains("Untitled Trigger 001", problem);

        trial.Edit(edits => edits.EnableFunction(id, "0", false));
        Assert.Contains("\nfunction Trig_Untitled_Trigger_001_Actions takes nothing returns nothing\nendfunction\n", Written(trial));

        trial.Edit(edits => edits.EnableFunction(id, "0", true));
        trial.Edit(edits => edits.SetOptions(id, new TriggerOptions(Enabled: false)));
        Assert.DoesNotContain("Trig_Untitled_Trigger_001", Written(trial));
        Assert.Contains("gg_trg_Untitled_Trigger_001", Written(trial));
    }

    [GeneratedRegex(@"(?:native|function)\s+(\w+)\s+takes")]
    private static partial Regex Natives();

    [GeneratedRegex(@"\b([A-Za-z]\w*)\s*\(")]
    private static partial Regex Calls();

    [GeneratedRegex("""
        "(?:[^"\\]|\\.)*"
        """)]
    private static partial Regex Strings();

    [GeneratedRegex(@"^\s*(?:call|set|local \w+ \w+|endif|endloop|endfunction|exitwhen)\b|\btakes\b|!=|\bnull\b|'[^']{4}'|\(\s+\)")]
    private static partial Regex Jass();
}
