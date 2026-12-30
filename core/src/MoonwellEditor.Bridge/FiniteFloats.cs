using System.Text.Json;
using System.Text.Json.Serialization;

namespace MoonwellEditor.Bridge;

/// <summary>
/// Numbers as places and sizes have them. JSON has no infinity and no NaN: one that a map's file has crosses the bridge as 0, so
/// that the rest of the answer crosses too, and an argument that is too large to be held is refused.
/// </summary>
internal sealed class FiniteFloats : JsonConverter<float>
{
    /// <inheritdoc/>
    public override float Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.Number && reader.GetSingle() is var value && float.IsFinite(value)
            ? value
            : throw new JsonException("That is no number a place or a size can have.");

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, float value, JsonSerializerOptions options) =>
        writer.WriteNumberValue(float.IsFinite(value) ? value : 0f);
}
