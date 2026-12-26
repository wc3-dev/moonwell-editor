using System.Globalization;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using War3Net.Build.Script;

namespace MoonwellEditor.Triggers;

/// <summary>Where a function goes in a trigger.</summary>
/// <param name="Parent">The path of the function whose block it goes in; null for the trigger's own list.</param>
/// <param name="Branch">The block's number; not looked at for the trigger's own list.</param>
/// <param name="Index">Its place among those of its kind there; null for the last.</param>
public sealed record FunctionPlace(string? Parent = null, int Branch = 0, int? Index = null);

/// <summary>The edits of what a trigger does.</summary>
public sealed partial class TriggerEdits
{
    /// <summary>Adds a function with the game's own values.</summary>
    /// <returns>Its path.</returns>
    public string AddFunction(int trigger, FunctionPlace place, FunctionKind kind, string name) =>
        Put(OwnTrigger(trigger), place, New(kind, name));

    /// <summary>
    /// Adds what <see cref="TriggerDocument.Copy"/> kept. Its parameters fit the variables and triggers as they are now: one that
    /// names what was renamed since follows, and one that names what has gone, or a variable of another type, holds nothing.
    /// </summary>
    /// <returns>Its path.</returns>
    public string Paste(int trigger, FunctionPlace place)
    {
        var (copied, from) = _copied ?? throw Found.Missing();
        var function = copied.Copy();
        var watched = Watched(function).ToHashSet();
        foreach (var parameter in function.AllParameters().Where(each => each.Type == TriggerFunctionParameterType.Variable).ToList())
        {
            var before = from.VariableOf(parameter.Value);
            parameter.Value = State.NameHere(parameter.Value, from);
            var now = State.VariableOf(parameter.Value);
            if (parameter.Value.Length == 0
                || before?.Type != now?.Type
                || (now is { IsArray: true } && watched.Contains(parameter))
                || (now == null && MapNames.TypeOf(parameter.Value) == "trigger" && !State.ScriptNames.Contains(parameter.Value)))
            {
                Clear(parameter);
            }
            else if (before?.IsArray != now?.IsArray)
            {
                SetArray(parameter, now!.IsArray);
            }
        }

        return Put(OwnTrigger(trigger), place, function);
    }

    /// <summary>
    /// Puts another function of its kind in the place of one, with the game's own values. What was in it goes, as the other may
    /// have no such blocks.
    /// </summary>
    public void ChangeFunction(int trigger, string path, string name)
    {
        var found = FunctionAt(trigger, path);
        var function = New(Kinds.Of(found.Function.Type), name);
        function.Branch = found.Function.Branch;
        found.List[found.Index] = function;
    }

    /// <summary>Deletes a function.</summary>
    public void DeleteFunction(int trigger, string path)
    {
        var found = FunctionAt(trigger, path);
        found.List.RemoveAt(found.Index);
    }

    /// <summary>Switches a function on or off.</summary>
    public void EnableFunction(int trigger, string path, bool enabled) =>
        FunctionAt(trigger, path).Function.IsEnabled = enabled;

    /// <summary>Moves a function to a place of the same or another trigger, which is counted once it is taken out.</summary>
    /// <returns>Its path there.</returns>
    public string MoveFunction(int trigger, string path, int target, FunctionPlace place)
    {
        var found = FunctionAt(trigger, path);
        if (trigger == target && (place.Parent == path || place.Parent?.StartsWith(path + "/", StringComparison.Ordinal) == true))
        {
            throw new RefusedException(TriggersError.BadPlace, Texts.Get("trigger.intoItself"));
        }

        // The path of the place is one from before the function is taken out, so its list is found first.
        var goal = OwnTrigger(target);
        var function = found.Function;
        var list = ListAt(goal, place, function);
        found.List.RemoveAt(found.Index);
        Put(list, place, function);
        return PathOf(goal.Functions, function) ?? throw Found.Missing();
    }

    /// <summary>Sets what a parameter holds.</summary>
    public void SetParameter(int trigger, string path, ParameterKind kind, string value)
    {
        var found = Found.In(OwnTrigger(trigger), path);
        if (found.Parameter is not { } parameter)
        {
            throw Found.Missing();
        }

        var index = found.Holder?.Parameters.IndexOf(parameter);
        var type = index is { } argument ? ParameterTypes.Of(_catalog, State, found.Holder!, argument) : ParameterTypes.Index;
        var before = State.TypeOf(parameter.Value);
        value = kind == ParameterKind.Value ? ScriptText.Text(value, parameter.Value) : value;
        var made = Made(type, kind, value, found.Function.Type == TriggerFunctionType.Event);
        parameter.Type = made.Type;
        parameter.Value = made.Value;
        parameter.Function = made.Function;
        parameter.ArrayIndexer = made.ArrayIndexer;

        // The value Set Variable gives is of the variable's type.
        if (found.Holder is { Name: "SetVariable" } set && index == 0 && State.TypeOf(value) != before)
        {
            set.Parameters[1] = Functions.Nothing();
        }
    }

    /// <summary>Sets a parameter to a point of the ground, by the function that makes one of its coordinates.</summary>
    public void SetPoint(int trigger, string path, double x, double y)
    {
        SetParameter(trigger, path, ParameterKind.Function, "Location");
        SetParameter(trigger, $"{path}/p0", ParameterKind.Value, x.ToString("0.0", CultureInfo.InvariantCulture));
        SetParameter(trigger, $"{path}/p1", ParameterKind.Value, y.ToString("0.0", CultureInfo.InvariantCulture));
    }

    private static string? PathOf(List<TriggerFunction> list, TriggerFunction function, string before = "")
    {
        for (var i = 0; i < list.Count; i++)
        {
            if (ReferenceEquals(list[i], function))
            {
                return $"{before}{i}";
            }

            if (PathOf(list[i].ChildFunctions, function, $"{before}{i}/c") is { } path)
            {
                return path;
            }
        }

        return null;
    }

    // The place is one among those of the same kind or block. The first of a kind goes before what World Editor lists after it,
    // though a file may have the kinds in any order.
    private static void Put(List<TriggerFunction> list, FunctionPlace place, TriggerFunction function)
    {
        var top = place.Parent == null;
        function.Branch = top ? null : place.Branch;
        var group = list.Where(each => top ? each.Type == function.Type : each.Branch == place.Branch).ToList();
        var next = list.FindIndex(each => top ? each.Type > function.Type : each.Branch > place.Branch);
        list.Insert(
            place.Index is { } index && Math.Max(index, 0) is var at && at < group.Count ? list.IndexOf(group[at])
                : group.Count > 0 ? list.IndexOf(group[^1]) + 1
                : next < 0 ? list.Count
                : next,
            function);
    }

    private static string Put(TriggerDefinition trigger, FunctionPlace place, TriggerFunction function)
    {
        Put(ListAt(trigger, place, function), place, function);
        return PathOf(trigger.Functions, function) ?? throw Found.Missing();
    }

    // The list a place is in. A block takes the functions of its kind only: an If's conditions, or its actions.
    private static List<TriggerFunction> ListAt(TriggerDefinition trigger, FunctionPlace place, TriggerFunction function)
    {
        var parent = place.Parent == null ? null : Found.In(trigger, place.Parent);
        var kind = Kinds.Of(function.Type);
        var fits = parent == null
            ? kind != FunctionKind.Call
            : parent.Parameter == null
                && Block.Of(parent.Function.Name).Any(block => block.Branch == place.Branch && block.Kind == kind);
        return fits
            ? parent?.Function.ChildFunctions ?? trigger.Functions
            : throw new RefusedException(TriggersError.BadPlace, Texts.Get("trigger.wrongBlock"));
    }

    private TriggerDefinition OwnTrigger(int id) =>
        Kinds.Of(Find<TriggerDefinition>(id)) == TriggerItemKind.Trigger ? Own<TriggerDefinition>(id) : throw Found.Missing();

    private Found FunctionAt(int trigger, string path) =>
        Found.In(OwnTrigger(trigger), path) is { Parameter: null } found ? found : throw Found.Missing();

    // A new function: its parameters hold what the game's file says.
    private TriggerFunction New(FunctionKind kind, string name)
    {
        var known = _catalog.Function(kind, name) ?? throw Found.Missing();
        var function = new TriggerFunction { Type = Kinds.Of(kind), Name = name, IsEnabled = true };
        function.Parameters.AddRange(known.Arguments.Select((type, index) =>
            Default(type, known.Defaults.ElementAtOrDefault(index) ?? "")));
        return function;
    }

    // What the game's file says a parameter of a new function holds. In a few places that does not fit, and is left out.
    private TriggerFunctionParameter Default(string type, string value)
    {
        var kind = ParameterTypes.KindFor(type);
        if (_catalog.Function(kind, value) is { } function)
        {
            // In place of one that is not offered, World Editor has the first value of the type.
            return !function.Offered ? Functions.Typed(_catalog.Named(type).FirstOrDefault()?.Value ?? "0")
                : ParameterTypes.Takes(_catalog, type, function, inEvent: false) ? Call(kind, value)
                : Functions.Nothing();
        }

        return _catalog.Preset(value) != null
                ? new TriggerFunctionParameter { Type = TriggerFunctionParameterType.Preset, Value = value }
            : value.Length > 0 && (type == "boolean" || ParameterTypes.TakesValue(_catalog, type))
                ? Functions.Typed(_catalog.Label(value))
            : Functions.Nothing();
    }

    // World Editor leaves out the name of a condition or an event here.
    private TriggerFunctionParameter Call(FunctionKind kind, string name) => new()
    {
        Type = TriggerFunctionParameterType.Function,
        Value = kind is FunctionKind.Condition or FunctionKind.Event ? "" : name,
        Function = New(kind, name),
    };

    // World Editor has no other way to name an order.
    private TriggerFunctionParameter OrderOfName(string name)
    {
        var order = Call(FunctionKind.Call, ParameterTypes.OrderOfName);
        order.Function!.Parameters[0] = Functions.Typed(name);
        return order;
    }

    private static string NoValue(string type, string value) => type is "integer" or "real" or ParameterTypes.Order
        ? Texts.Get("trigger.notNumber", ("value", value))
        : Texts.Get("trigger.notId", ("value", value));

    private TriggerFunctionParameter Made(string type, ParameterKind kind, string value, bool inEvent)
    {
        var array = kind == ParameterKind.Variable && _variables.Exists(variable => variable.Name == value && variable.IsArray);
        switch (kind)
        {
            case ParameterKind.None:
                return Functions.Nothing();
            case ParameterKind.Preset when _catalog.Preset(value)?.Type == type:
                return new TriggerFunctionParameter { Type = TriggerFunctionParameterType.Preset, Value = value };
            case ParameterKind.Preset when _catalog.Named(type).Any(choice => choice.Value == value):
                return Functions.Typed(value);
            case ParameterKind.Function
                when _catalog.Function(ParameterTypes.KindFor(type), value) is { } function
                    && ParameterTypes.Takes(_catalog, type, function, inEvent):
                return Call(function.Kind, value);
            case ParameterKind.Variable
                when MapNames.Takes(type, value)
                    || (State.TypeOf(value) is { } variable && ParameterTypes.TakesVariable(_catalog, type, variable, array)):
                return new TriggerFunctionParameter
                {
                    Type = TriggerFunctionParameterType.Variable,
                    Value = value,
                    ArrayIndexer = array ? Functions.Typed("0") : null,
                };
            case ParameterKind.Value when ParameterTypes.TakesValue(_catalog, type):
                return ParameterTypes.IsValue(_catalog, type, value) ? Functions.Typed(ParameterTypes.Stored(_catalog, type, value))
                    : type == ParameterTypes.Order && value.Length > 0 ? OrderOfName(value)
                    : throw new RefusedException(TriggersError.BadTriggerValue, NoValue(type, value));
            default:
                throw Found.Missing();
        }
    }
}
