using System.Collections;
using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Json;

namespace MoonwellEditor.Bridge;

/// <summary>The arguments of a command that takes none, and what an event carries that has nothing more to say.</summary>
public sealed record NoArgs;

/// <summary>
/// One thing the page can ask of a subject: its name, the record its arguments are read into, the type of its answer and
/// what it does. The page's types are made from it.
/// </summary>
public sealed class Command
{
    private static readonly JsonElement NoArguments = JsonDocument.Parse("{}").RootElement.Clone();

    // Each record's lists whose items may not be null: the serializer checks a property's null, not an item's.
    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> ListsOf = new();

    private readonly Func<object, object?> _run;

    private Command(string name, Type args, Type? answer, Func<object, object?> run)
    {
        Name = name;
        Args = args;
        Answer = answer;
        _run = run;
    }

    /// <summary>The command's name within its subject (<c>tree</c>); the page sends <c>objects.tree</c>.</summary>
    public string Name { get; }

    /// <summary>The record its arguments are read into; <see cref="NoArgs"/> for none.</summary>
    public Type Args { get; }

    /// <summary>The type of its answer; null when it answers <c>null</c>.</summary>
    public Type? Answer { get; }

    /// <summary>True when the answer can be <c>null</c> as well: a nullable answer's type does not say so at run time.</summary>
    public bool AnswerNullable { get; private init; }

    /// <summary>True for a command the page tells without waiting for an answer.</summary>
    public bool Told { get; private init; }

    /// <summary>True for a command that no other one waits for (see <see cref="Beside{TAnswer}"/>).</summary>
    public bool RunsBeside { get; private init; }

    /// <summary>A command with arguments and an answer that is never null.</summary>
    public static Command Of<TArgs, TAnswer>(string name, Func<TArgs, TAnswer> run)
        where TArgs : notnull
        where TAnswer : notnull =>
        new(name, typeof(TArgs), typeof(TAnswer), args => run((TArgs)args));

    /// <summary>A command with no arguments and an answer that is never null.</summary>
    public static Command Of<TAnswer>(string name, Func<TAnswer> run)
        where TAnswer : notnull =>
        new(name, typeof(NoArgs), typeof(TAnswer), _ => run());

    /// <summary>
    /// A command with no arguments that only looks at something outside the program that can take its time, such as a server. It is in
    /// no line: no other message waits for it, nor does the end of the program. It runs at the same time as any other.
    /// </summary>
    public static Command Beside<TAnswer>(string name, Func<TAnswer> run)
        where TAnswer : notnull =>
        new(name, typeof(NoArgs), typeof(TAnswer), _ => run()) { RunsBeside = true };

    /// <summary>A command with arguments whose answer can be <c>null</c>.</summary>
    public static Command OfNullable<TArgs, TAnswer>(string name, Func<TArgs, TAnswer?> run)
        where TArgs : notnull
        where TAnswer : class =>
        new(name, typeof(TArgs), typeof(TAnswer), args => run((TArgs)args)) { AnswerNullable = true };

    /// <summary>A command with no arguments whose answer can be <c>null</c>.</summary>
    public static Command OfNullable<TAnswer>(string name, Func<TAnswer?> run)
        where TAnswer : class =>
        new(name, typeof(NoArgs), typeof(TAnswer), _ => run()) { AnswerNullable = true };

    /// <summary>A command with arguments that answers <c>null</c>.</summary>
    public static Command Do<TArgs>(string name, Action<TArgs> run)
        where TArgs : notnull =>
        new(name, typeof(TArgs), null, WithoutAnswer(run));

    /// <summary>A command with no arguments that answers <c>null</c>.</summary>
    public static Command Do(string name, Action run) => Do<NoArgs>(name, _ => run());

    /// <summary>
    /// A command the page tells without waiting, for what comes too often to answer (keys in a terminal). A failure has
    /// nowhere to go, so it must not be able to fail.
    /// </summary>
    public static Command Tell<TArgs>(string name, Action<TArgs> run)
        where TArgs : notnull =>
        new(name, typeof(TArgs), null, WithoutAnswer(run)) { Told = true };

    /// <summary>Reads the arguments into their record and runs the command.</summary>
    /// <exception cref="JsonException">The arguments are not what the record takes.</exception>
    internal object? Run(JsonElement args)
    {
        if (Args == typeof(NoArgs))
        {
            return _run(new NoArgs());
        }

        var json = args.ValueKind == JsonValueKind.Undefined ? NoArguments : args;
        var value = json.Deserialize(Args, BridgeJson.Arguments)
            ?? throw new JsonException($"The arguments of {Name} must be an object.");
        RefuseNullItems(value);
        return _run(value);
    }

    private static Func<object, object?> WithoutAnswer<TArgs>(Action<TArgs> run) => args =>
    {
        run((TArgs)args);
        return null;
    };

    private static void RefuseNullItems(object args)
    {
        foreach (var list in ListsOf.GetOrAdd(args.GetType(), ListsWithoutNulls))
        {
            if (list.GetValue(args) is IEnumerable items && items.Cast<object?>().Any(item => item == null))
            {
                throw new JsonException($"The argument {JsonNamingPolicy.CamelCase.ConvertName(list.Name)} holds a null.");
            }
        }
    }

    private static PropertyInfo[] ListsWithoutNulls(Type type)
    {
        var nullability = new NullabilityInfoContext();
        return
        [
            .. type.GetProperties().Where(property =>
                property.PropertyType.IsGenericType
                && property.PropertyType.GetGenericTypeDefinition() == typeof(IReadOnlyList<>)
                && nullability.Create(property).GenericTypeArguments[0].ReadState == NullabilityState.NotNull),
        ];
    }
}
