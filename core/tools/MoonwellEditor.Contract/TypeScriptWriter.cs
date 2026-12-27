using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using MoonwellEditor.Bridge;

namespace MoonwellEditor.Contract;

/// <summary>
/// Writes the page's TypeScript for what crosses the bridge. Each type is read from the serializer's own contract (the
/// names it writes, which properties can be null, the text of each enum value), so the page's types say what the bridge
/// really sends.
/// </summary>
/// <param name="subjects">The subjects.</param>
/// <param name="docs">The docs to copy.</param>
public sealed class TypeScriptWriter(IReadOnlyList<Subject> subjects, DocComments docs)
{
    private const string Header =
        "// Written by tools/MoonwellEditor.Contract of moonwell-editor-core from its C# types. Do not edit it.\n";

    private readonly Dictionary<string, Type> _names = new(StringComparer.Ordinal);

    // Each type's declaration as an answer and as arguments; null while it is being written (a type that holds itself).
    private readonly Dictionary<(Type Type, Side Side), string?> _declarations = [];

    private enum Side
    {
        Answer,
        Argument,
    }

    /// <summary>The types: <c>Bridge</c>, with every subject's messages, and every type they carry.</summary>
    /// <exception cref="ContractException">A type cannot be written, or two have the same name.</exception>
    public string Types()
    {
        var bridge = string.Concat(subjects.Select(Of));
        var any = Reference(typeof(MessageError), Side.Answer, "");
        var rules = subjects.SelectMany(subject => subject.Rules).Select(TypesOfRules).ToList();
        return string.Join("\n",
        [
            Header,
            "/** Each subject's messages. On the wire a message is named by both: `objects.tree`. */\n"
                + $"export type Bridge = {{\n{bridge}}};\n",
            $"/** Every code a message can be refused with. */\nexport type ErrorCode = {any} | Bridge[keyof Bridge][\"errors\"];\n",
            .. rules,
            .. Declarations(),
        ]);
    }

    /// <summary>The values of the rules, as a module the types above describe.</summary>
    public string Rules() => string.Join("\n",
    [
        Header,
        .. subjects.SelectMany(subject => subject.Rules).Select(type =>
        {
            var values = RulesOf(type).Select(rule =>
                $"  {Camel(rule.Name)}: {JsonSerializer.Serialize(rule.GetValue(null), rule.PropertyType, BridgeJson.Answers)},\n");
            return $"export const {Camel(type.Name)} = Object.freeze({{\n{string.Concat(values)}}});\n";
        }),
    ]);

    private static string Camel(string name) => JsonNamingPolicy.CamelCase.ConvertName(name);

    private static IEnumerable<PropertyInfo> RulesOf(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Static);

    private static string Doc(string? text, string indent = "") => text == null ? "" : $"{indent}/** {text} */\n";

    private string Of(Subject subject)
    {
        string At(string name) => $"{subject.Name}.{name}";
        var commands = subject.Commands.Where(command => !command.Told).Select(command =>
        {
            var answer = command.Answer == null ? "null" : Reference(command.Answer, Side.Answer, At(command.Name));
            var nullable = command.AnswerNullable ? " | null" : "";
            return $"{command.Name}: {{ args: {Args(command.Args, At(command.Name))}; answer: {answer}{nullable} }}";
        });
        var tells = subject.Commands.Where(command => command.Told)
            .Select(command => $"{command.Name}: {Args(command.Args, At(command.Name))}");
        var events = subject.Events.Select(each => $"{each.Name}: {Payload(each, At(each.Name))}");
        var files = subject.Files.Select(file => $"{file.Name}: {Args(file.Args, At(file.Name))}");
        var errors = subject.Errors.Select(type => Reference(type, Side.Answer, subject.Name)).ToList();
        return Doc(docs.OfType(subject.GetType()), "  ")
            + $"  {subject.Name}: {{\n"
            + Block("commands", commands)
            + Block("tells", tells)
            + Block("events", events)
            + Block("files", files)
            + $"    errors: {(errors.Count == 0 ? "never" : string.Join(" | ", errors))};\n"
            + "  };\n";
    }

    // Record<never, never> has no keys, where {} would take any.
    private static string Block(string name, IEnumerable<string> lines)
    {
        var all = string.Concat(lines.Order(StringComparer.Ordinal).Select(line => $"      {line};\n"));
        return all == "" ? $"    {name}: Record<never, never>;\n" : $"    {name}: {{\n{all}    }};\n";
    }

    private string Args(Type args, string path) =>
        args == typeof(NoArgs) ? "Record<string, never>" : Reference(args, Side.Argument, path);

    private string Payload(Event each, string path) =>
        each.Payload == typeof(NoArgs) ? "Record<string, never>" : Reference(each.Payload, Side.Answer, path);

    private string TypesOfRules(Type type)
    {
        var rules = RulesOf(type).Select(rule =>
            Doc(docs.OfProperty(type, rule.Name), "  ")
            + $"  readonly {Camel(rule.Name)}: {ReadOnly(Reference(rule.PropertyType, Side.Answer, $"{type.Name}.{rule.Name}"))};\n");
        return Doc(docs.OfType(type)) + $"export declare const {Camel(type.Name)}: {{\n{string.Concat(rules)}}};\n";
    }

    private static string ReadOnly(string type) => type.EndsWith("[]", StringComparison.Ordinal) ? "readonly " + type : type;

    private IEnumerable<string> Declarations()
    {
        foreach (var (_, type) in _names.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            _declarations.TryGetValue((type, Side.Answer), out var asAnswer);
            _declarations.TryGetValue((type, Side.Argument), out var asArgument);
            if (asAnswer != null && asArgument != null && asAnswer != asArgument)
            {
                throw new ContractException(
                    $"{type.FullName} is both an answer and arguments, and reads differently as each: give the arguments a "
                    + "record of their own.");
            }

            yield return Doc(docs.OfType(type)) + (asAnswer ?? asArgument);
        }
    }

    // The TypeScript for a type where it is used, declaring it first when it is a record or an enum.
    private string Reference(Type type, Side side, string path)
    {
        if (Nullable.GetUnderlyingType(type) is { } inner)
        {
            return Reference(inner, side, path);
        }

        // Bytes are in base 64.
        if (type == typeof(string) || type == typeof(byte[]))
        {
            return "string";
        }

        if (type == typeof(bool))
        {
            return "boolean";
        }

        if (!type.IsEnum && Type.GetTypeCode(type) is >= TypeCode.SByte and <= TypeCode.Decimal)
        {
            return "number";
        }

        if (type.IsEnum)
        {
            return Declare(type, side, path);
        }

        // Any JSON.
        if (type == typeof(JsonElement))
        {
            return "unknown";
        }

        var info = Options(side).GetTypeInfo(type);
        switch (info.Kind)
        {
            case JsonTypeInfoKind.Enumerable:
                return $"{Reference(info.ElementType!, side, path)}[]";
            case JsonTypeInfoKind.Dictionary when info.KeyType == typeof(string):
                return $"Record<string, {Reference(info.ElementType!, side, path)}>";
            case JsonTypeInfoKind.Dictionary when info.KeyType!.IsEnum:
                return $"Partial<Record<{Reference(info.KeyType, side, path)}, {Reference(info.ElementType!, side, path)}>>";
            case JsonTypeInfoKind.Object when !type.IsInterface && !type.IsGenericType && type != typeof(object):
                return Declare(type, side, path);
            default:
                throw new ContractException($"{path} is a {type.FullName}, which the page has no type for.");
        }
    }

    private string Declare(Type type, Side side, string path)
    {
        if (_names.TryGetValue(type.Name, out var known) && known != type)
        {
            throw new ContractException(
                $"{known.FullName} and {type.FullName} would both be {type.Name} on the page (reached at {path}).");
        }

        _names[type.Name] = type;
        if (!_declarations.ContainsKey((type, side)))
        {
            _declarations[(type, side)] = null;
            _declarations[(type, side)] = type.IsEnum
                ? $"export type {type.Name} = {Union(type)};\n"
                : Record(type, side);
        }

        return type.Name;
    }

    private string Record(Type type, Side side)
    {
        var text = new StringBuilder($"export type {type.Name} = {{\n");
        var properties = Options(side).GetTypeInfo(type).Properties
            .Where(property => side == Side.Answer
                ? property.Get != null
                : property.Set != null || property.AssociatedParameter != null);
        foreach (var property in properties)
        {
            var clrName = (property.AttributeProvider as MemberInfo)?.Name ?? property.Name;
            var optional = side == Side.Argument && property.AssociatedParameter?.HasDefaultValue == true;
            var nullable = side == Side.Answer
                ? property.IsGetNullable
                : property.AssociatedParameter?.IsNullable ?? property.IsSetNullable;
            var reference = Reference(property.PropertyType, side, $"{type.Name}.{property.Name}");
            if (reference.EndsWith("[]", StringComparison.Ordinal) && HoldsNull(property))
            {
                reference = $"({reference[..^2]} | null)[]";
            }

            text.Append(Doc(docs.OfProperty(type, clrName), "  "))
                .Append($"  {property.Name}{(optional ? "?" : "")}: {reference}{(nullable ? " | null" : "")};\n");
        }

        return text.Append("};\n").ToString();
    }

    // Whether a list can have null in it.
    private static bool HoldsNull(JsonPropertyInfo property) =>
        property.AttributeProvider is PropertyInfo info
        && new NullabilityInfoContext().Create(info).GenericTypeArguments is [{ ReadState: NullabilityState.Nullable }];

    private static string Union(Type type) => string.Join(
        " | ", Enum.GetValues(type).Cast<Enum>().Select(value => $"\"{CamelCaseEnums.NameOf(value)}\""));

    private static JsonSerializerOptions Options(Side side) => side == Side.Answer ? BridgeJson.Answers : BridgeJson.Arguments;
}
