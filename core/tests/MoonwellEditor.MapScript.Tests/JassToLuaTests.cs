namespace MoonwellEditor.MapScript.Tests;

public sealed class JassToLuaTests
{
    [Fact]
    public void Text_joined_with_a_plus_is_joined_with_two_dots_and_whole_numbers_divide_whole()
    {
        Assert.Equal(
            [
                "function Trig_T_Actions()",
                "local n = 7",
                "bj_lastPlayedMusic = (\"Wave \" .. I2S((n // 2)))",
                "bj_lastPlayedMusic = (bj_lastPlayedMusic .. \"!\")",
                "bj_forLoopAIndex = (bj_forLoopAIndex + 1)",
                "end",
            ],
            Lua(
                "function Trig_T_Actions takes nothing returns nothing",
                "    local integer n = 7",
                "    set bj_lastPlayedMusic = ( \"Wave \" + I2S(( n / 2 )) )",
                "    set bj_lastPlayedMusic = ( bj_lastPlayedMusic + \"!\" )",
                "    set bj_forLoopAIndex = ( bj_forLoopAIndex + 1 )",
                "endfunction"));
    }

    [Fact]
    public void Null_given_for_text_is_empty_text_and_for_anything_else_nil()
    {
        Assert.Equal(
            ["SetSkyModel(\"\")", "DisplayTextToForce(nil, \"\")"],
            Lua("call SetSkyModel( null )", "call DisplayTextToForce( null, null )"));
    }

    [Fact]
    public void A_loop_an_exit_and_a_comparison_are_written_as_World_Editor_writes_them_in_Lua()
    {
        Assert.Equal(
            [
                "while (true) do",
                "if (bj_forLoopAIndex > 3) then break end",
                "if (not (GetUnitLoc(nil) ~= nil)) then",
                "return ",
                "end",
                "end",
            ],
            Lua(
                "loop",
                "    exitwhen bj_forLoopAIndex > 3",
                "    if ( not ( GetUnitLoc(null) != null ) ) then",
                "        return",
                "    endif",
                "endloop"));
    }

    [Fact]
    public void An_id_is_a_text()
    {
        Assert.Equal(["G(FourCC(\"hfoo\"), FourCC(\"a\\\"b\\\\\"))"], Lua("call G( 'hfoo', 'a\"b\\' )"));
    }

    [Fact]
    public void A_custom_script_line_is_the_maps_own_lua_with_the_jass_lines_indent()
    {
        Assert.Equal(["Foo()", "    local t = {}  ", "-- a comment"], Lua(
            "    call Foo(  )",
            "    " + JassToLua.UserCode + "local t = {}  ",
            JassToLua.UserCode + "-- a comment",
            "    // a GUI comment"));
    }

    // As World Editor's Lua has it (3.0.1, 2026-12-24): nothing can come after a return in its block.
    [Fact]
    public void A_return_with_something_after_it_gets_a_block_of_its_own()
    {
        Assert.Equal(
            [
                "function F()",
                "if (true) then",
                "return ",
                "else",
                "do return  end",
                "G()",
                "end",
                "do return  end",
                "-- the map's own",
                "return ",
                "end",
            ],
            Lua(
                "function F takes nothing returns nothing",
                "    if ( true ) then",
                "        return",
                "        // a GUI comment",
                "    else",
                "        return",
                "        call G(  )",
                "    endif",
                "    return",
                JassToLua.UserCode + "-- the map's own",
                "    return",
                "endfunction"));
    }

    // As World Editor's Lua has it (3.0.1, 2026-12-24): the game sees no change of a plain global of Lua's.
    [Fact]
    public void A_variable_that_an_event_waits_for_is_a_field_of_the_games_table()
    {
        Assert.Equal(
            ["globals.udg_Life = (globals.udg_Life + udg_Plain)", "udg_Life = 5", "G(udg_List[1], globals.udg_Life, \"udg_Life\")"],
            Lua(
                new HashSet<string> { "udg_Life" },
                "set udg_Life = ( udg_Life + udg_Plain )",
                JassToLua.UserCode + "udg_Life = 5",
                "call G( udg_List[1], udg_Life, \"udg_Life\" )"));
    }

    // As World Editor's Lua has them (3.0.1, 2026-12-24).
    [Fact]
    public void Numbers_are_written_as_lua_reads_them_and_a_real_variable_gets_real_ones()
    {
        Assert.Equal(
            ["r = 5.0", "r = -5", "r = 5.0", "r = 0.5", "r = -0.5", "r = 5.0", "r = 8.0", "r = 5.00", "list[1] = 7.0", "n = 5", "G(5, 0.5)"],
            Lua(
                "local real r",
                "local real array list",
                "local integer n",
                "set r = 5",
                "set r = -5",
                "set r = +5",
                "set r = .5",
                "set r = -.5",
                "set r = 5.",
                "set r = 010",
                "set r = 5.00",
                "set list[1] = 7",
                "set n = 5",
                "call G( 5, .5 )").Skip(3));
    }

    [Fact]
    public void A_line_of_the_users_own_lua_is_not_read()
    {
        string[] own = ["function Pick()", "return ", "{ 1, 2 }", "end"];

        Assert.Equal(own, Lua([.. own.Select(line => JassToLua.UserCode + line)]));
    }

    private static List<string> Lua(params string[] jass) => Lua(new HashSet<string>(), jass);

    private static List<string> Lua(IReadOnlySet<string> watched, params string[] jass) =>
        new JassToLua(ScriptTypes.Read(
            """
            globals
                string bj_lastPlayedMusic = ""
                integer bj_forLoopAIndex = 0
            endglobals
            native I2S takes integer i returns string
            native SetSkyModel takes string skyModelFile returns nothing
            native GetUnitLoc takes unit whichUnit returns location
            native DisplayTextToForce takes force toForce, string message returns nothing
            """)) { Watched = watched }.Lines(jass);
}
