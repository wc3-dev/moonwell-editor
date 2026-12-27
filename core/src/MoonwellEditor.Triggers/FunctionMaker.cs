using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using War3Net.Build.Script;

namespace MoonwellEditor.Triggers;

/// <summary>Makes functions of a trigger, and what their parameters hold, by what the game and the map's variables allow.</summary>
/// <param name="catalog">The game's functions.</param>
/// <param name="state">The triggers they are for.</param>
internal sealed class FunctionMaker(TriggerCatalog catalog, TriggerState state)
{
    /// <summary>A new function: its parameters hold what the game's file says.</summary>
    /// <param name="kind">What it is.</param>
    /// <param name="name">Its name.</param>
    /// <param name="inEvent">Whether it is an event or in one, where the game allows fewer functions.</param>
    /// <exception cref="RefusedException"><see cref="TriggersError.NotThere"/>.</exception>
    public TriggerFunction Function(FunctionKind kind, string name, bool inEvent)
    {
        var known = catalog.Function(kind, name) ?? throw Found.Missing();
        var function = new TriggerFunction { Type = Kinds.Of(kind), Name = name, IsEnabled = true };
        function.Parameters.AddRange(known.Arguments.Select((type, index) =>
            Default(type, known.Defaults.ElementAtOrDefault(index) ?? "", inEvent)));
        return function;
    }

    /// <summary>A new function whose parameters hold what is given, and what the game's file says where nothing is.</summary>
    /// <exception cref="RefusedException">A <see cref="TriggersError"/>.</exception>
    public TriggerFunction Function(FunctionKind kind, string name, IReadOnlyList<GivenValue?> values)
    {
        var inEvent = kind == FunctionKind.Event;
        var function = Function(kind, name, inEvent);
        Fill(function, values, inEvent);
        return function;
    }

    /// <summary>Has the parameters of a function hold what is given; the others stay as they are.</summary>
    /// <param name="function">The function, which is changed.</param>
    /// <param name="values">What each parameter is to hold, in their order; null for one that stays.</param>
    /// <param name="inEvent">Whether it is in an event, where the game allows fewer functions.</param>
    /// <exception cref="RefusedException">A <see cref="TriggersError"/>.</exception>
    public void Fill(TriggerFunction function, IReadOnlyList<GivenValue?> values, bool inEvent)
    {
        if (values.Count > function.Parameters.Count)
        {
            throw Found.Missing();
        }

        foreach (var (index, value) in values.Index())
        {
            if (value != null && !Holds(function.Parameters[index], value))
            {
                var before = state.TypeOf(function.Parameters[index].Value);
                var type = ParameterTypes.Of(catalog, state, function, index);
                function.Parameters[index] = Parameter(type, value, inEvent, function.Parameters[index].Value);
                ForgetValue(function, index, before);
            }
        }
    }

    /// <summary>
    /// Whether a parameter holds what is given already, with nothing said of what is in it: then that stays, and is not the game's own
    /// again.
    /// </summary>
    public static bool Holds(TriggerFunctionParameter parameter, GivenValue given) =>
        given.Inside is null or { Count: 0 } && given.Kind switch
        {
            // The file leaves out the name of a condition.
            ParameterKind.Function => parameter.Function?.Name == given.Value,
            ParameterKind.Variable => parameter.Type == TriggerFunctionParameterType.Variable && parameter.Value == given.Value,
            _ => false,
        };

    /// <summary>The value Set Variable gives is of the variable's type: it holds nothing once that is another one.</summary>
    public void ForgetValue(TriggerFunction function, int index, string? before)
    {
        if (function.Name == "SetVariable" && index == 0 && state.TypeOf(function.Parameters[0].Value) != before)
        {
            function.Parameters[1] = Functions.Nothing();
        }
    }

    /// <summary>What a parameter holds, with what is in it.</summary>
    /// <param name="type">The parameter's type.</param>
    /// <param name="given">What it is to hold.</param>
    /// <param name="inEvent">Whether it is in an event.</param>
    /// <param name="before">What it held, whose line ends a typed text keeps.</param>
    /// <exception cref="RefusedException">A <see cref="TriggersError"/>.</exception>
    public TriggerFunctionParameter Parameter(string type, GivenValue given, bool inEvent, string before = "")
    {
        var value = given.Kind == ParameterKind.Value ? ScriptText.Text(given.Value, before) : given.Value;
        var parameter = Parameter(type, given.Kind, value, inEvent);
        if (given.Inside is { Count: > 0 } inside)
        {
            if (parameter.Function is { } function)
            {
                Fill(function, inside, inEvent);
            }
            else if (parameter.ArrayIndexer != null && inside is [{ } index])
            {
                parameter.ArrayIndexer = Parameter(ParameterTypes.Index, index, inEvent);
            }
            else
            {
                throw Found.Missing();
            }
        }

        return parameter;
    }

    // What the game's file says a parameter of a new function holds. In a few places that does not fit, and is left out.
    private TriggerFunctionParameter Default(string type, string value, bool inEvent)
    {
        var kind = ParameterTypes.KindFor(type);
        if (catalog.Function(kind, value) is { } function)
        {
            // In place of one that is not offered, World Editor has the first value of the type.
            return !function.Offered ? Functions.Typed(catalog.Named(type).FirstOrDefault()?.Value ?? "0")
                : ParameterTypes.Takes(catalog, type, function, inEvent) ? Call(kind, value, inEvent)
                : Functions.Nothing();
        }

        return catalog.Preset(value) != null
                ? new TriggerFunctionParameter { Type = TriggerFunctionParameterType.Preset, Value = value }
            : value.Length > 0 && (type == "boolean" || ParameterTypes.TakesValue(catalog, type))
                ? Functions.Typed(catalog.Label(value))
            : Functions.Nothing();
    }

    // World Editor leaves out the name of a condition or an event here.
    private TriggerFunctionParameter Call(FunctionKind kind, string name, bool inEvent) => new()
    {
        Type = TriggerFunctionParameterType.Function,
        Value = kind is FunctionKind.Condition or FunctionKind.Event ? "" : name,
        Function = Function(kind, name, inEvent),
    };

    // World Editor has no other way to name an order.
    private TriggerFunctionParameter OrderOfName(string name, bool inEvent)
    {
        var order = Call(FunctionKind.Call, ParameterTypes.OrderOfName, inEvent);
        order.Function!.Parameters[0] = Functions.Typed(name);
        return order;
    }

    private static string NoValue(string type, string value) => type switch
    {
        "integer" => Texts.Get("trigger.notWhole", ("value", value)),
        "real" or ParameterTypes.Order => Texts.Get("trigger.notNumber", ("value", value)),
        _ => Texts.Get("trigger.notId", ("value", value)),
    };

    private TriggerFunctionParameter Parameter(string type, ParameterKind kind, string value, bool inEvent)
    {
        var array = kind == ParameterKind.Variable && state.VariableOf(value) is { IsArray: true };
        switch (kind)
        {
            case ParameterKind.None:
                return Functions.Nothing();
            case ParameterKind.Preset when catalog.Preset(value)?.Type == type:
                return new TriggerFunctionParameter { Type = TriggerFunctionParameterType.Preset, Value = value };
            case ParameterKind.Preset when catalog.Named(type).Any(choice => choice.Value == value):
                return Functions.Typed(value);
            case ParameterKind.Function
                when catalog.Function(ParameterTypes.KindFor(type), value) is { } function
                    && ParameterTypes.Takes(catalog, type, function, inEvent):
                return Call(function.Kind, value, inEvent);
            case ParameterKind.Variable
                when MapNames.Takes(type, value)
                    || (state.TypeOf(value) is { } variable && ParameterTypes.TakesVariable(catalog, type, variable, array)):
                return new TriggerFunctionParameter
                {
                    Type = TriggerFunctionParameterType.Variable,
                    Value = value,
                    ArrayIndexer = array ? Functions.Typed("0") : null,
                };
            case ParameterKind.Value when ParameterTypes.TakesValue(catalog, type):
                return ParameterTypes.IsValue(catalog, type, value) ? Functions.Typed(ParameterTypes.Stored(catalog, type, value))
                    : type == ParameterTypes.Order && value.Length > 0 ? OrderOfName(value, inEvent)
                    : throw new RefusedException(TriggersError.BadTriggerValue, NoValue(type, value));
            default:
                throw Found.Missing();
        }
    }
}
