using System.Text.Json;

namespace MoonwellEditor.Bridge.Tests;

public sealed class BridgeJsonTests
{
    private static string Write<T>(T value) => JsonSerializer.Serialize(value, BridgeJson.Answers);

    [Fact]
    public void An_enum_crosses_as_its_name_in_camel_case()
    {
        Assert.Equal("\"startLocation\"", Write(Thing.StartLocation));
        Assert.Equal("{\"startLocation\":1}", Write(new Dictionary<Thing, int> { [Thing.StartLocation] = 1 }));
        Assert.Equal(Thing.StartLocation, JsonSerializer.Deserialize<Thing>("\"startLocation\"", BridgeJson.Arguments));
        Assert.Equal("startLocation", CamelCaseEnums.NameOf(Thing.StartLocation));
    }

    [Theory]
    [InlineData("\"StartLocation\"")]
    [InlineData("1")]
    [InlineData("\"1\"")]
    [InlineData("\"nope\"")]
    [InlineData("null")]
    public void Any_other_text_or_a_number_is_no_enum(string json) =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Thing>(json, BridgeJson.Arguments));

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    [InlineData(float.NegativeInfinity)]
    public void What_is_no_number_crosses_as_0(float value) =>
        Assert.Equal("{\"x\":0,\"y\":0,\"others\":[1.5,0]}", Write(new { X = value, Y = (float?)value, Others = new[] { 1.5f, value } }));

    [Theory]
    [InlineData("1e39")]
    [InlineData("-1e39")]
    [InlineData("\"1\"")]
    [InlineData("\"NaN\"")]
    [InlineData("null")]
    public void A_number_that_cannot_be_held_or_is_none_is_refused(string json) =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<float>(json, BridgeJson.Arguments));

    [Fact]
    public void Numbers_cross_as_they_are()
    {
        Assert.Equal("[0.1,-2.5,1E+30]", Write(new[] { 0.1f, -2.5f, 1e30f }));
        Assert.Equal([0.1f, 3f, null], JsonSerializer.Deserialize<float?[]>("[0.1,3,null]", BridgeJson.Arguments));
    }

    private enum Thing
    {
        Unit,
        StartLocation,
    }
}
