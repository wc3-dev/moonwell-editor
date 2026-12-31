using War3Net.Build.Script;

namespace MoonwellEditor.Triggers;

/// <summary>A function that gives something where it stands, such as <c>GetKillingUnitBJ</c> after a unit dies.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Type">The type of what it gives.</param>
/// <param name="From">Where that comes from.</param>
/// <param name="Also">Whether it is another name for the triggering unit, such as <c>GetDyingUnit</c>.</param>
internal sealed record Hand(string Name, string Type, ReadyFrom From, bool Also = false);

/// <summary>What there is at a place of a trigger: of its events, of the actions before, and of the loops it is in.</summary>
internal static class AtHand
{
    /// <summary>What there is for a parameter, or for the place before a function, by its path. Nothing for one in an event.</summary>
    public static IReadOnlyList<Hand> For(TriggerCatalog catalog, TriggerDefinition trigger, string path)
    {
        var found = Found.In(trigger, path);
        if (found.Function.Type == TriggerFunctionType.Event)
        {
            return [];
        }

        var steps = Found.AtPlaces(trigger, path).Split('/');
        var own = steps.TakeWhile((step, at) => at == 0 || step[0] == 'c').Count();
        var names = InParameters(catalog, trigger, steps, own)
            .Concat(Around(trigger, string.Join('/', steps[..own]), found.Index));
        return Known(catalog, trigger, names, EventValues.AlsoTold(catalog, trigger));
    }

    /// <summary>What there is for a new function at a place, each thing by one name.</summary>
    public static IReadOnlyList<Hand> For(TriggerCatalog catalog, TriggerDefinition trigger, FunctionPlace place, FunctionKind kind)
    {
        if (kind == FunctionKind.Event)
        {
            return [];
        }

        var parent = place.Parent == null ? null : Found.In(trigger, place.Parent).Function;
        var type = Kinds.Of(kind);
        var list = parent?.ChildFunctions ?? trigger.Functions;
        var beside = list.Where(each => parent == null ? each.Type == type : each.Branch == place.Branch).ToList();
        var next = place.Before == null ? null : Found.In(trigger, place.Before).Function;
        var before = beside.TakeWhile(each => each != next).Reverse().SelectMany(Left);
        return Known(catalog, trigger, parent == null ? before : before.Concat(In(trigger, Found.AtPlaces(trigger, place.Parent!))), []);
    }

    // A condition such as "Units in region matching ..." goes over the units it is asked for, and "... and do Action" too.
    private static IEnumerable<(string, ReadyFrom)> InParameters(
        TriggerCatalog catalog, TriggerDefinition trigger, string[] steps, int own)
    {
        for (var end = steps.Length - 1; end >= own; end--)
        {
            var holder = Found.In(trigger, string.Join('/', steps[..end])) is var found && found.Parameter == null
                ? found.Function
                : found.Parameter!.Function;
            if (holder == null || !steps[end].StartsWith('p'))
            {
                continue;
            }

            var type = catalog.Function(Kinds.Of(holder.Type), holder.Name)?.Arguments[int.Parse(steps[end][1..])];
            var over = type switch
            {
                "code" => EventValues.OverIn(holder),
                "boolexpr" => catalog.Function(FunctionKind.Call, holder.Name)?.Returns switch
                {
                    "group" => "GetFilterUnit",
                    "force" => "GetFilterPlayer",
                    _ => null,
                },
                _ => null,
            };
            if (over != null)
            {
                yield return (over, ReadyFrom.Loop);
            }
        }
    }

    // What is before a function in the list or block it is in, then what is around that.
    private static IEnumerable<(string, ReadyFrom)> Around(TriggerDefinition trigger, string path, int index)
    {
        var parent = Outer(path);
        var list = parent == null ? trigger.Functions : Found.In(trigger, parent).Function.ChildFunctions;
        var function = list[index];
        var before = list.Take(index)
            .Where(each => parent == null ? each.Type == function.Type : each.Branch == function.Branch)
            .Reverse().SelectMany(Left);
        return parent == null ? before : before.Concat(In(trigger, parent));
    }

    // What there is in the block of a function: what that goes over, and what there is around it.
    private static IEnumerable<(string, ReadyFrom)> In(TriggerDefinition trigger, string path)
    {
        var found = Found.In(trigger, path);
        var over = EventValues.OverIn(found.Function);
        return (over == null ? [] : new[] { (over, ReadyFrom.Loop) }).Concat(Around(trigger, path, found.Index));
    }

    // What an action leaves, with those in its blocks, the last of them first.
    private static IEnumerable<(string, ReadyFrom)> Left(TriggerFunction action) => !action.IsEnabled ? [] :
        Enumerable.Reverse(action.ChildFunctions).SelectMany(Left)
            .Concat(EventValues.LeftBy(action).Select(name => (name, ReadyFrom.Action)));

    private static string? Outer(string path) => path.LastIndexOf('/') is >= 0 and var end ? path[..end] : null;

    // A loop is nearer than the event, and that is known better than what an action made.
    private static IReadOnlyList<Hand> Known(
        TriggerCatalog catalog, TriggerDefinition trigger, IEnumerable<(string Name, ReadyFrom From)> names, IEnumerable<string> also)
    {
        var all = names.Select(each => (each.Name, each.From, Also: false)).ToList();
        return
        [
            .. all.Where(each => each.From == ReadyFrom.Loop)
                .Concat(EventValues.Told(catalog, trigger).Select(name => (Name: name, From: ReadyFrom.Event, Also: false)))
                .Concat(also.Select(name => (Name: name, From: ReadyFrom.Event, Also: true)))
                .Concat(all.Where(each => each.From == ReadyFrom.Action))
                .DistinctBy(each => each.Name)
                .Select(each => (each, Function: catalog.Function(FunctionKind.Call, each.Name)))
                .Where(each => each.Function != null)
                .Select(each => new Hand(each.each.Name, each.Function!.Returns, each.each.From, each.each.Also)),
        ];
    }
}
