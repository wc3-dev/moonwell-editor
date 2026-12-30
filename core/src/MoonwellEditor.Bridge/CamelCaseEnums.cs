using System.Text.Json;
using System.Text.Json.Serialization;

namespace MoonwellEditor.Bridge;

/// <summary>
/// Every enum crosses the bridge as its value's name in camelCase (<c>changedOnDisk</c>), as a value and as a
/// dictionary's key. Only that exact text is read: not another case, not a number.
/// </summary>
public sealed class CamelCaseEnums : JsonConverterFactory
{
    /// <summary>A value as it crosses the bridge.</summary>
    public static string NameOf(Enum value) => JsonNamingPolicy.CamelCase.ConvertName(value.ToString());

    /// <inheritdoc/>
    public override bool CanConvert(Type typeToConvert) => typeToConvert.IsEnum;

    /// <inheritdoc/>
    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
        (JsonConverter)Activator.CreateInstance(typeof(Converter<>).MakeGenericType(typeToConvert))!;

    private sealed class Converter<T> : JsonConverter<T>
        where T : struct, Enum
    {
        private static readonly Dictionary<T, string> Names =
            Enum.GetValues<T>().Distinct().ToDictionary(value => value, value => NameOf(value));

        private static readonly Dictionary<string, T> Values =
            Names.ToDictionary(pair => pair.Value, pair => pair.Key, StringComparer.Ordinal);

        public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            reader.TokenType == JsonTokenType.String
                ? ValueOf(reader.GetString())
                : throw new JsonException($"A {typeof(T).Name} is written as text, not as {reader.TokenType}.");

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
            writer.WriteStringValue(Names[value]);

        public override T ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            ValueOf(reader.GetString());

        public override void WriteAsPropertyName(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
            writer.WritePropertyName(Names[value]);

        private static T ValueOf(string? text) =>
            text != null && Values.TryGetValue(text, out var value)
                ? value
                : throw new JsonException($"\"{text}\" is not a {typeof(T).Name}.");
    }
}
