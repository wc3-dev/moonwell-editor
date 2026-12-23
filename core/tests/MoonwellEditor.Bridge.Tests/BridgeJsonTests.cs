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

    private enum Thing
    {
        Unit,
        StartLocation,
    }
}
