using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace MoonwellEditor.Bridge;

/// <summary>How the bridge writes and reads JSON. The page's types are read from the same options.</summary>
public static class BridgeJson
{
    /// <summary>For answers and events: names in camelCase, enums by name.</summary>
    public static JsonSerializerOptions Answers { get; } = new(JsonSerializerDefaults.Web)
    {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        Converters = { new CamelCaseEnums() },
    };

    /// <summary>
    /// For a message's arguments: as <see cref="Answers"/>, but strict. Names match exactly, numbers are JSON numbers, and
    /// an argument that is missing with no default, or <c>null</c> where the record takes none, is refused.
    /// </summary>
    public static JsonSerializerOptions Arguments { get; } = new(JsonSerializerDefaults.Web)
    {
        TypeInfoResolver = new DefaultJsonTypeInfoResolver(),
        Converters = { new CamelCaseEnums() },
        PropertyNameCaseInsensitive = false,
        NumberHandling = JsonNumberHandling.Strict,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };
}
