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
    private FunctionMaker Maker => new(_catalog, State);

    /// <summary>Adds a function with the game's own values, but for those that are given.</summary>
    /// <param name="trigger">The trigger's id.</param>
    /// <param name="place">Where it goes.</param>
    /// <param name="kind">What it is.</param>
    /// <param name="name">Its name.</param>
    /// <param name="values">What its parameters hold, in their order; null for one that has the game's own value.</param>
    /// <param name="test">The first condition of an If; null for none.</param>
    /// <returns>Its path.</returns>
    public string AddFunction(
        int trigger,
        FunctionPlace place,
        FunctionKind kind,
        string name,
        IReadOnlyList<GivenValue?>? values = null,
        GivenFunction? test = null)
    {
        var path = Put(OwnTrigger(trigger), place, Maker.Function(kind, name, values ?? []));
        if (test != null)
        {
            AddFunction(trigger, new FunctionPlace(path), FunctionKind.Condition, test.Name, test.Values);
        }

        return path;
    }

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
    /// Puts another function of its kind in the place of one, with the game's own values but for those that are given. What was in it
    /// goes, as the other may have no such blocks.
    /// </summary>
    public void ChangeFunction(
        int trigger, string path, string name, IReadOnlyList<GivenValue?>? values = null, GivenFunction? test = null)
    {
        var found = FunctionAt(trigger, path);
        var function = Maker.Function(Kinds.Of(found.Function.Type), name, values ?? []);
        function.Branch = found.Function.Branch;
        found.List[found.Index] = function;
        if (test != null)
        {
            AddFunction(trigger, new FunctionPlace(path), FunctionKind.Condition, test.Name, test.Values);
        }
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
    public void SetParameter(int trigger, string path, ParameterKind kind, string value) =>
        SetParameter(trigger, path, new GivenValue(kind, value, null));

    /// <summary>Sets what a parameter holds, with what is in it.</summary>
    public void SetParameter(int trigger, string path, GivenValue value)
    {
        var found = Found.In(OwnTrigger(trigger), path);
        if (found.Parameter is not { } parameter)
        {
            throw Found.Missing();
        }

        var index = found.Holder?.Parameters.IndexOf(parameter);
        var type = index is { } argument ? ParameterTypes.Of(_catalog, State, found.Holder!, argument) : ParameterTypes.Index;
        var before = State.TypeOf(parameter.Value);
        var made = Maker.Parameter(type, value, found.Function.Type == TriggerFunctionType.Event, parameter.Value);
        parameter.Type = made.Type;
        parameter.Value = made.Value;
        parameter.Function = made.Function;
        parameter.ArrayIndexer = made.ArrayIndexer;
        if (index is { } at)
        {
            Maker.ForgetValue(found.Holder!, at, before);
        }
    }

    /// <summary>Sets what some parameters of a function hold, as one edit.</summary>
    /// <param name="trigger">The trigger's id.</param>
    /// <param name="path">The function.</param>
    /// <param name="values">What its parameters hold, in their order; null for one that stays as it is.</param>
    public void Fill(int trigger, string path, IReadOnlyList<GivenValue?> values)
    {
        var function = FunctionAt(trigger, path).Function;
        Maker.Fill(function, values, function.Type == TriggerFunctionType.Event);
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
}
