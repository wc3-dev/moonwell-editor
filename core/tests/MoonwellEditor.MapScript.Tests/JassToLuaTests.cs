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
    public void A_custom_script_line_is_the_maps_own_lua_with_the_jass_lines_indent()
    {
        Assert.Equal(["Foo()", "    local t = {}  ", "-- a comment"], Lua(
            "    call Foo(  )",
            "    " + JassToLua.UserCode + "local t = {}  ",
            JassToLua.UserCode + "-- a comment",
            "    // a GUI comment"));
    }

    private static List<string> Lua(params string[] jass) =>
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
            """)).Lines(jass);
}
