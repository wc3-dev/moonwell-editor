namespace MoonwellEditor.MapScript.Tests;

public sealed class ScriptTypesTests
{
    private const string Script = """
        type agent              extends     handle
        type widget             extends     agent  // an interactive game object with life
        type unit               extends     widget
        type sound              extends     agent
        """;

    [Theory]
    [InlineData("unit", "unit", true)]
    [InlineData("widget", "unit", true)]
    [InlineData("handle", "unit", true)]
    [InlineData("unit", "widget", false)]
    [InlineData("string", "sound", false)]
    [InlineData("sound", "integer", false)]
    [InlineData("real", "integer", true)]
    [InlineData("integer", "real", false)]
    public void What_takes_a_type_takes_what_extends_it_and_a_real_a_whole_number(string type, string value, bool takes)
    {
        Assert.Equal(takes, ScriptTypes.Read(Script).Takes(type, value));
        Assert.Equal(takes, ScriptTypes.Read(Script).Copy().Takes(type, value));
    }

    [Theory]
    [InlineData("player", "integer")]
    [InlineData("integer", "player")]
    [InlineData(null, "integer")]
    [InlineData("integer", null)]
    public void What_is_not_known_fits_everywhere(string? type, string? value) =>
        Assert.True(ScriptTypes.Read(Script).Takes(type, value));
}
