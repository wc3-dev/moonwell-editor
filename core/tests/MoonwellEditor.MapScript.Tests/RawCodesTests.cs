using War3Net.Common.Extensions;

namespace MoonwellEditor.MapScript.Tests;

/// <summary>The id of an object in a script, which can have any sign.</summary>
public sealed class RawCodesTests
{
    [Theory]
    [InlineData("hfoo", "'hfoo'", "FourCC(\"hfoo\")")]
    [InlineData("h-\"0", "'h-\"0'", "FourCC(\"h-\\\"0\")")]
    [InlineData("h'01", "$68273031", "0x68273031")]
    [InlineData(@"\001", "$5C303031", "0x5C303031")]
    public void An_id_is_one_that_both_languages_take(string id, string jass, string lua)
    {
        Assert.Equal(jass, RawCodes.Of(id.FromRawcode()));
        Assert.Equal(lua, RawCodes.OfLua(id.FromRawcode()));
        Assert.Equal(["KillUnit(" + lua + ")"], new JassToLua(ScriptTypes.Read()).Lines([$"call KillUnit( {jass} )"]));
    }
}
