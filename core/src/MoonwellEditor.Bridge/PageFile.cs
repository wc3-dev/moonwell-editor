using System.Collections.Specialized;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Web;

namespace MoonwellEditor.Bridge;

/// <summary>A file the page loads by its address, such as an icon.</summary>
/// <param name="Type">Its content type (<c>image/png</c>).</param>
/// <param name="Bytes">Its bytes.</param>
public sealed record PageFile(string Type, byte[] Bytes);

/// <summary>
/// Files the page loads by address rather than asks for with a command: <c>/assets/icon?path=...&amp;mode=de</c> is
/// <c>icon</c> of the subject <c>assets</c>. What follows the <c>?</c> is read into a record of texts, numbers and enums.
/// </summary>
public sealed class FileAddress
{
    // Everything in a query is text, a number too.
    private static readonly JsonSerializerOptions Query = new(BridgeJson.Arguments)
    {
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
        Converters = { new YesOrNo() },
    };

    private readonly Func<object, Task<PageFile?>> _find;

    private FileAddress(string name, Type args, Func<object, Task<PageFile?>> find)
    {
        Name = name;
        Args = args;
        _find = find;
    }

    /// <summary>The address's name within its subject.</summary>
    public string Name { get; }

    /// <summary>The record its query is read into.</summary>
    public Type Args { get; }

    /// <summary>
    /// Files found by <paramref name="find"/>, null for none. It is called outside the lines the commands run in, often
    /// several at once.
    /// </summary>
    public static FileAddress Of<TArgs>(string name, Func<TArgs, Task<PageFile?>> find)
        where TArgs : notnull =>
        new(name, typeof(TArgs), args => find((TArgs)args));

    /// <summary>The file a query names; null when there is none or the query is not one the address takes.</summary>
    internal Task<PageFile?> Find(string query)
    {
        object? args;
        try
        {
            args = Read(HttpUtility.ParseQueryString(query)).Deserialize(Args, Query);
        }
        catch (JsonException)
        {
            args = null;
        }

        return args == null ? Task.FromResult<PageFile?>(null) : _find(args);
    }

    private static JsonObject Read(NameValueCollection query)
    {
        var json = new JsonObject();
        foreach (var name in query.AllKeys)
        {
            if (name != null)
            {
                json[name] = query[name];
            }
        }

        return json;
    }

    // "true" or "false".
    private sealed class YesOrNo : JsonConverter<bool>
    {
        public override bool Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
            bool.TryParse(reader.GetString(), out var yes) ? yes : throw new JsonException();

        public override void Write(Utf8JsonWriter writer, bool value, JsonSerializerOptions options) => writer.WriteBooleanValue(value);
    }
}
