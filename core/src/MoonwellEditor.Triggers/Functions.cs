using System.Runtime.CompilerServices;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using War3Net.Build.Script;

namespace MoonwellEditor.Triggers;

/// <summary>What a function of a trigger has in it, what it is told apart by, and copies of it.</summary>
internal static class Functions
{
    /// <summary>
    /// How many functions and indexes can be in one another. What reads, shows and writes them calls itself for each, and a stack that
    /// overflows ends the program. A page gets as many in an answer. Real maps have up to 22 (Undead07 of the Classic campaign).
    /// </summary>
    public const int MostInside = 240;

    private const string CustomScript = "CustomScriptCode";

    // The numbers are never given twice while the editor runs, so not to the functions of a file that is read again either.
    private static readonly ConditionalWeakTable<TriggerFunction, StrongBox<int>> Ids = [];
    private static int _lastId;

    /// <summary>The number of a function, which the copies an edit changes have too, and no other function.</summary>
    public static int Id(this TriggerFunction function) => IdOf(function).Value;

    /// <summary>Its path, by its number: that stays right wherever edits and undo put it.</summary>
    public static string Path(this TriggerFunction function) => $"#{function.Id()}";

    /// <summary>A copy that shares nothing with it, and is another function.</summary>
    public static TriggerFunction Copy(this TriggerFunction function) => Copy(function, same: false);

    /// <summary>A copy that shares nothing with it but its number, for an edit to change.</summary>
    public static TriggerFunction Own(this TriggerFunction function) => Copy(function, same: true);

    /// <summary>Every parameter in it: its own, those of the functions and indexes in them, and those of its blocks.</summary>
    public static IEnumerable<TriggerFunctionParameter> AllParameters(this TriggerFunction function) =>
        function.Parameters.SelectMany(All).Concat(function.ChildFunctions.SelectMany(AllParameters));

    /// <summary>It and every function in it: those in its parameters, and those of its blocks.</summary>
    public static IEnumerable<TriggerFunction> AllFunctions(this TriggerFunction function) => function.Parameters.SelectMany(All)
        .Select(parameter => parameter.Function).OfType<TriggerFunction>()
        .Prepend(function)
        .Concat(function.ChildFunctions.SelectMany(AllFunctions));

    /// <summary>
    /// The variables and things on the map that a trigger names in the functions that are enabled, those in a disabled one
    /// left out.
    /// </summary>
    public static IEnumerable<string> NamesUsed(IEnumerable<TriggerFunction> functions) => functions
        .Where(function => function.IsEnabled)
        .SelectMany(function => function.Parameters.SelectMany(All)
            .Where(parameter => parameter.Type == TriggerFunctionParameterType.Variable)
            .Select(parameter => parameter.Value)
            .Concat(NamesUsed(function.ChildFunctions)));

    /// <summary>How many parameters hold nothing in the functions that are enabled, those in a disabled one left out.</summary>
    public static int Empty(IEnumerable<TriggerFunction> functions) => functions
        .Where(function => function.IsEnabled)
        .Sum(function => Empty(function.ChildFunctions) + function.Parameters.SelectMany(All)
            .Count(parameter => Kinds.Of(parameter.Type) == ParameterKind.None));

    /// <summary>The variables whose changes an event waits for, also one that an action adds; not those in a disabled function.</summary>
    public static IEnumerable<string> Watched(IEnumerable<TriggerFunction> functions) =>
        FirstOf("TriggerRegisterVariableEvent", functions);

    /// <summary>The user's own code in custom script actions, each action's text; not that of a disabled one.</summary>
    public static IEnumerable<string> OwnCode(IEnumerable<TriggerFunction> functions) => FirstOf(CustomScript, functions);

    /// <summary>The same, also that of what is switched off.</summary>
    public static IEnumerable<string> AllCode(IEnumerable<TriggerFunction> functions) => functions
        .SelectMany(AllFunctions).Where(function => function.Name == CustomScript).Select(function => function.Parameters[0].Value);

    /// <summary>Whether the code of a custom script action is a comment of JASS and nothing else.</summary>
    public static bool IsComment(string code) => code.Trim().Length > 0
        && ScriptText.Lines(code).All(line => line.Trim() is "" or ['/', '/', ..]);

    /// <summary>The first trigger that has more than <see cref="MostInside"/> functions and indexes in one another; null when none has.</summary>
    public static TriggerDefinition? TooDeep(IEnumerable<TriggerItem> items) => items.OfType<TriggerDefinition>()
        .FirstOrDefault(trigger => trigger.Functions.Exists(function => IsDeeper(function, MostInside)));

    /// <summary>A parameter that holds nothing yet.</summary>
    public static TriggerFunctionParameter Nothing() => new() { Type = TriggerFunctionParameterType.Undefined, Value = "" };

    /// <summary>A parameter that holds a value that was typed in.</summary>
    public static TriggerFunctionParameter Typed(string value) =>
        new() { Type = TriggerFunctionParameterType.String, Value = value };

    // The first parameter of each function of a name that is enabled, also of one in a parameter.
    private static IEnumerable<string> FirstOf(string name, IEnumerable<TriggerFunction> functions) => functions
        .Where(function => function.IsEnabled)
        .SelectMany(function => function.Parameters.SelectMany(All)
            .SelectMany(parameter => parameter.Function == null ? [] : new[] { parameter.Function })
            .Prepend(function)
            .Where(each => each.Name == name)
            .Select(each => each.Parameters[0].Value)
            .Concat(FirstOf(name, function.ChildFunctions)));

    private static bool IsDeeper(TriggerFunction function, int most) => most == 0
        || function.Parameters.Exists(parameter => IsDeeper(parameter, most)) || function.ChildFunctions.Exists(child => IsDeeper(child, most - 1));

    private static bool IsDeeper(TriggerFunctionParameter parameter, int most) => most == 0
        || (parameter.Function != null && IsDeeper(parameter.Function, most - 1))
        || (parameter.ArrayIndexer != null && IsDeeper(parameter.ArrayIndexer, most - 1));

    private static IEnumerable<TriggerFunctionParameter> All(TriggerFunctionParameter parameter)
    {
        yield return parameter;
        foreach (var inner in (parameter.Function?.AllParameters() ?? [])
            .Concat(parameter.ArrayIndexer == null ? [] : All(parameter.ArrayIndexer)))
        {
            yield return inner;
        }
    }

    private static StrongBox<int> IdOf(TriggerFunction function) =>
        Ids.GetValue(function, _ => new StrongBox<int>(Interlocked.Increment(ref _lastId)));

    private static TriggerFunction Copy(TriggerFunction function, bool same)
    {
        var copy = new TriggerFunction
        {
            Type = function.Type,
            Branch = function.Branch,
            Name = function.Name,
            IsEnabled = function.IsEnabled,
        };
        copy.Parameters.AddRange(function.Parameters.Select(parameter => Copy(parameter, same)));
        copy.ChildFunctions.AddRange(function.ChildFunctions.Select(child => Copy(child, same)));
        if (same)
        {
            Ids.Add(copy, IdOf(function));
        }

        return copy;
    }

    private static TriggerFunctionParameter Copy(TriggerFunctionParameter parameter, bool same) => new()
    {
        Type = parameter.Type,
        Value = parameter.Value,
        Function = parameter.Function == null ? null : Copy(parameter.Function, same),
        ArrayIndexer = parameter.ArrayIndexer == null ? null : Copy(parameter.ArrayIndexer, same),
    };
}

/// <summary>A block of a function that holds others, such as the actions an If does.</summary>
/// <param name="Branch">Its number in the file.</param>
/// <param name="Kind">What it holds: conditions or actions.</param>
/// <param name="Title">World Editor's text for it, by its key.</param>
internal sealed record Block(int Branch, FunctionKind Kind, string Title)
{
    /// <summary>The blocks a function has.</summary>
    public static IReadOnlyList<Block> Of(string function) => function switch
    {
        "IfThenElseMultiple" =>
        [
            new Block(0, FunctionKind.Condition, "WESTRING_TRIGSUBFUNC_IFCONDITIONS"),
            new Block(1, FunctionKind.Action, "WESTRING_TRIGSUBFUNC_IFTHENACTIONS"),
            new Block(2, FunctionKind.Action, "WESTRING_TRIGSUBFUNC_IFELSEACTIONS"),
        ],
        "AndMultiple" or "OrMultiple" => [new Block(0, FunctionKind.Condition, "WESTRING_TRIGSUBFUNC_ANDORCONDITIONS")],
        _ when function.EndsWith("Multiple", StringComparison.Ordinal) =>
            [new Block(0, FunctionKind.Action, "WESTRING_TRIGSUBFUNC_FORLOOPACTIONS")],
        _ => [],
    };
}

/// <summary>
/// A function or a parameter of a trigger, found by its path. A path is steps with a / between them: <c>#N</c> is the function with
/// that number (<see cref="Functions.Path"/>), in the trigger's own list or in a block, <c>N</c> the one at that place of the trigger's
/// own list, <c>cN</c> one in the blocks of the function before it, <c>pN</c> a parameter of that function or of the one in the
/// parameter before it, and <c>i</c> the index of the array in the parameter before it.
/// </summary>
/// <param name="List">The list the function is in.</param>
/// <param name="Index">Its place in it.</param>
/// <param name="Parameter">The parameter; null when the path ends at a function.</param>
/// <param name="Holder">The function whose parameter it is; null for the index of an array.</param>
internal sealed record Found(
    List<TriggerFunction> List, int Index, TriggerFunctionParameter? Parameter, TriggerFunction? Holder)
{
    /// <summary>The function, or the one that has the parameter in it.</summary>
    public TriggerFunction Function => List[Index];

    /// <summary>Finds what a path names.</summary>
    /// <exception cref="RefusedException"><see cref="TriggersError.NotThere"/>.</exception>
    public static Found In(TriggerDefinition trigger, string path)
    {
        var steps = path.Split('/');
        var found = steps[0] is ['#', .. var id]
            ? WithId(trigger.Functions, id) ?? throw Missing()
            : new Found(trigger.Functions, Number(trigger.Functions, steps[0]), null, null);
        foreach (var step in steps.Skip(1))
        {
            // What the last step came to: a function, that in a parameter, or none.
            var function = found.Parameter == null ? found.Function : found.Parameter.Function;
            found = step switch
            {
                ['c', .. var number] when found.Parameter == null =>
                    new Found(function!.ChildFunctions, Number(function.ChildFunctions, number), null, null),
                ['p', .. var number] when function != null =>
                    found with { Parameter = function.Parameters[Number(function.Parameters, number)], Holder = function },
                "i" when found.Parameter?.ArrayIndexer is { } index => found with { Parameter = index, Holder = null },
                _ => throw Missing(),
            };
        }

        return found;
    }

    /// <summary>What is thrown for something the triggers do not have.</summary>
    public static RefusedException Missing() => new(TriggersError.NotThere, Texts.Get("trigger.notThere"));

    /// <summary>A path with the places of its functions in place of the number of one: <c>3/c0/p1</c> for <c>#12/p1</c>.</summary>
    /// <exception cref="RefusedException"><see cref="TriggersError.NotThere"/>.</exception>
    public static string AtPlaces(TriggerDefinition trigger, string path)
    {
        var steps = path.Split('/');
        return steps[0].StartsWith('#')
            ? string.Join('/', steps.Skip(1).Prepend(PlaceOf(trigger.Functions, In(trigger, steps[0]).Function) ?? throw Missing()))
            : path;
    }

    private static string? PlaceOf(List<TriggerFunction> list, TriggerFunction function, string before = "") =>
        list.IndexOf(function) is >= 0 and var at ? $"{before}{at}"
        : list.Select((each, index) => PlaceOf(each.ChildFunctions, function, $"{before}{index}/c")).FirstOrDefault(path => path != null);

    private static Found? WithId(List<TriggerFunction> list, string id)
    {
        var index = int.TryParse(id, out var number) ? list.FindIndex(each => each.Id() == number) : -1;
        return index >= 0
            ? new Found(list, index, null, null)
            : list.Select(each => WithId(each.ChildFunctions, id)).FirstOrDefault(found => found != null);
    }

    private static int Number<T>(List<T> list, string step) =>
        int.TryParse(step, out var number) && number >= 0 && number < list.Count ? number : throw Missing();
}
