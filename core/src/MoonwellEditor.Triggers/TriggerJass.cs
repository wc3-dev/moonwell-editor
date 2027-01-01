using System.Globalization;
using System.Text.RegularExpressions;
using MoonwellEditor.Files;
using MoonwellEditor.MapScript;
using War3Net.Build.Script;
using War3Net.CodeAnalysis.Jass;

namespace MoonwellEditor.Triggers;

/// <summary>
/// The JASS World Editor writes for a trigger made of functions; a Lua map's is made from it. It follows War3Net's
/// <c>TriggerRenderer</c> (MIT), with the game's own list deciding how a value is written, and is checked against World
/// Editor's script of every map of the install.
/// </summary>
/// <remarks>
/// What a function of a trigger needs in a JASS function of its own goes before the one that uses it. Its name is the way to it:
/// <c>Trig_Wave_Func002Func001C</c> is the condition of the first action in the second.
/// </remarks>
internal sealed partial class TriggerJass
{
    private const string Indent = "    ";

    // Starts what comes after the first line of a custom script's text: World Editor puts the text in as it is.
    private const string NextLine = JassToLua.UserCode + JassToLua.UserCode;

    private readonly TriggerCatalog _catalog;
    private readonly TriggerState _state;
    private readonly ScriptTypes _types;
    private readonly TriggerDefinition _trigger;
    private readonly List<string> _lines = [];

    private TriggerJass(TriggerCatalog catalog, TriggerState state, ScriptTypes types, TriggerDefinition trigger)
    {
        _catalog = catalog;
        _state = state;
        _types = types;
        _trigger = trigger;
    }

    /// <summary>
    /// A trigger's functions, each with a blank line after it. A custom script line in them starts with
    /// <see cref="JassToLua.UserCode"/>.
    /// </summary>
    /// <param name="catalog">The game's functions.</param>
    /// <param name="state">The triggers.</param>
    /// <param name="types">The types of the game's script, and of the map's variables.</param>
    /// <param name="trigger">The trigger.</param>
    /// <exception cref="InvalidDataException">
    /// The trigger cannot be written, as one with a parameter that has no value, or the game would not take what it does.
    /// </exception>
    public static List<string> Of(TriggerCatalog catalog, TriggerState state, ScriptTypes types, TriggerDefinition trigger)
    {
        var jass = new TriggerJass(catalog, state, types, trigger);
        jass.Write();
        return jass._lines;
    }

    /// <summary>
    /// A value that was typed in, by its type: text in double quotes, an object's id in single ones, an order by its name.
    /// </summary>
    /// <exception cref="InvalidDataException">It is none of the type: the game would take it for the name of a variable.</exception>
    public static string Literal(TriggerCatalog catalog, string type, string value) => ParameterTypes.InScript(catalog, type) switch
    {
        "string" => JassLiteral.String(value),
        "integer" when type != "integer" && (ParameterTypes.IsObject(type, value) || !ParameterTypes.IsWhole(value)) =>
            type == ParameterTypes.Order ? $"{ParameterTypes.OrderOfName}({JassLiteral.String(value)})"
            : ParameterTypes.IsId(value) ? JassLiteral.FourCC(value)
            : throw new InvalidDataException(Texts.Get("trigger.noPreset", ("name", value))),
        _ => value,
    };

    /// <summary>
    /// A named value as the script has it. The game's file has a path with one backslash where the script needs two (Light Gray, a
    /// texture of the cinematic filters).
    /// </summary>
    public static string Named(CatalogPreset preset) =>
        preset.Code is ['`', .. var text, '`'] ? $"\"{LoneBackslash().Replace(text, @"\\")}\"" : preset.Code;

    /// <summary>Lines one step further in, but for empty ones and those of a custom script's text after its first.</summary>
    public static IEnumerable<string> Indented(IEnumerable<string> lines) =>
        lines.Select(line => line.Length == 0 || line.StartsWith(NextLine, StringComparison.Ordinal) ? line : Indent + line);

    /// <summary>A line that calls a function.</summary>
    public static string Call(string function, params IEnumerable<string> arguments) =>
        $"call {function}( {string.Join(", ", arguments)} )";

    private void Write()
    {
        var name = TriggerNames.Identifier(_trigger.Name);
        var variable = TriggerNames.Trigger(_trigger.Name);
        var functions = _trigger.Functions;
        var conditions = Enabled(functions, FunctionKind.Condition, "").Any();
        if (conditions)
        {
            Conditions($"Trig_{name}_Conditions", all: true, functions, $"Trig_{name}_");
        }

        Actions($"Trig_{name}_Actions", functions, $"Trig_{name}_");
        _lines.Add(TriggerScript.Rule);
        Function($"InitTrig_{name}", "nothing",
        [
            $"set {variable} = CreateTrigger(  )",
            .. _trigger.IsInitiallyOn ? [] : new[] { Call("DisableTrigger", variable) },
            .. Enabled(functions, FunctionKind.Event, $"{name}_")
                .Where(each => each.Function.Name != TriggerScript.AtStart)
                .Select(each => Event(each.Function, variable, each.Path)),
            .. conditions ? new[] { Call("TriggerAddCondition", variable, $"Condition( function Trig_{name}_Conditions )") } : [],
            Call("TriggerAddAction", variable, $"function Trig_{name}_Actions"),
        ]);
    }

    // What of a list is on, of one kind, with the start of its helpers' names.
    private static IEnumerable<(TriggerFunction Function, string Path)> Enabled(
        IReadOnlyList<TriggerFunction> functions, FunctionKind kind, string path) => functions.Index()
        .Where(each => each.Item.IsEnabled && Kinds.Of(each.Item.Type) == kind)
        .Select(each => (each.Item, $"{path}Func{Number(each.Index)}"));

    private static string Number(int index) => (index + 1).ToString("D3", CultureInfo.InvariantCulture);

    // Its body is made before it, and what the body needs with that, so helpers come first.
    private void Function(string name, string returns, IEnumerable<string> body)
    {
        _lines.AddRange([$"function {name} takes nothing returns {returns}", .. Indented(body), "endfunction", ""]);
    }

    private void Actions(string name, IReadOnlyList<TriggerFunction> functions, string path) => Function(
        name, "nothing", [.. Enabled(functions, FunctionKind.Action, path).SelectMany(each => Action(each.Function, each.Path))]);

    // Whether all of some conditions hold, or any.
    private void Conditions(string name, bool all, IReadOnlyList<TriggerFunction> functions, string path) => Function(name, "boolean",
    [
        .. Enabled(functions, FunctionKind.Condition, path)
            .SelectMany(each => Returns(all, Condition(each.Function, each.Path))),
        all ? "return true" : "return false",
    ]);

    // Ends a function that asks for all conditions at one that does not hold, or one that asks for any at one that does.
    private static string[] Returns(bool all, string condition) =>
        [all ? $"if ( not {condition} ) then" : $"if ( {condition} ) then", Indent + (all ? "return false" : "return true"), "endif"];

    // A function that asks one condition; gives its name.
    private string ConditionFunction(TriggerFunction? condition, string path)
    {
        Function(path, "boolean", ["return " + Condition(Required(condition), path)]);
        return path;
    }

    private string Condition(TriggerFunction function, string path)
    {
        switch (function.Name)
        {
            case "AndMultiple" or "OrMultiple":
                Conditions(path + "C", function.Name == "AndMultiple", function.ChildFunctions, path);
                return path + "C()";
            case "GetBooleanAnd" or "GetBooleanOr":
                var first = ConditionFunction(function.Parameters[0].Function, path + Number(0));
                var second = ConditionFunction(function.Parameters[1].Function, path + Number(1));
                return $"{function.Name}( {first}(), {second}() )";
            default:
                var (known, arguments) = (Known(function), Arguments(function, path));
                string? TypeOf(int index) => ScriptType(function.Parameters[index], known.Arguments[index]);
                return _types.Takes(TypeOf(0), TypeOf(2)) || _types.Takes(TypeOf(2), TypeOf(0))
                    ? Comparison(arguments)
                    : throw NotTaken(known.FullTitle, arguments[2]);
        }
    }

    private static string Comparison(List<string> arguments) => $"( {arguments[0]} {arguments[1].Trim('"')} {arguments[2]} )";

    private List<string> Action(TriggerFunction function, string path)
    {
        var parameters = function.Parameters;
        string Integer(int index) => Value(parameters[index], "integer", path + Number(index));
        List<string> Single(int index) => Action(Required(parameters[index].Function), path + Number(index));
        List<string> Children() =>
            [.. Enabled(function.ChildFunctions, FunctionKind.Action, path).SelectMany(each => Action(each.Function, each.Path))];

        switch (function.Name)
        {
            case "SetVariable":
                return [Set(function, path)];
            case "WaitForCondition":
                return
                [
                    "loop",
                    .. Indented(
                    [
                        $"exitwhen ( {ConditionFunction(parameters[0].Function, path + Number(0))}() )",
                        $"call TriggerSleepAction(RMaxBJ(bj_WAIT_FOR_COND_MIN_INTERVAL, {Value(parameters[1], "real", path + Number(1))}))",
                    ]),
                    "endloop",
                ];
            case "ForLoopA":
                return Loop("bj_forLoopAIndex", Integer(0), "bj_forLoopAIndexEnd", Integer(1), Single(2));
            case "ForLoopB":
                return Loop("bj_forLoopBIndex", Integer(0), "bj_forLoopBIndexEnd", Integer(1), Single(2));
            case "ForLoopAMultiple":
                return Loop("bj_forLoopAIndex", Integer(0), "bj_forLoopAIndexEnd", Integer(1), Children());
            case "ForLoopBMultiple":
                return Loop("bj_forLoopBIndex", Integer(0), "bj_forLoopBIndexEnd", Integer(1), Children());
            case "ForLoopVar":
                return Loop(Integer(0), Integer(1), null, Integer(2), Single(3));
            case "ForLoopVarMultiple":
                return Loop(Integer(0), Integer(1), null, Integer(2), Children());
            case "IfThenElse":
                return If(ConditionFunction(parameters[0].Function, path + Number(0)), Single(1), Single(2));
            case "IfThenElseMultiple":
                return IfMultiple(function, path);
            case "CommentString":
                return [.. ScriptText.Lines(parameters[0].Value).Select(line => "// " + line)];
            case "CustomScriptCode" when Functions.IsComment(parameters[0].Value):
                // One text, whose later lines get no indent either. In Lua, where // is no comment, it goes as the others do.
                return [string.Join('\n', ScriptText.Lines(parameters[0].Value))];
            case "CustomScriptCode":
                return [.. ScriptText.Lines(parameters[0].Value).Select((line, at) => (at == 0 ? JassToLua.UserCode : NextLine) + line)];
            case "ReturnAction":
                return ["return"];
            case "AddTriggerEvent":
                // An event that is added to a trigger is the event's own call.
                var trigger = Value(parameters[0], "trigger", path + Number(0));
                return [Event(Required(parameters[1].Function), trigger, path + Number(1))];
            default:
                return [Each(function, path)];
        }
    }

    // An event's call has the trigger first.
    private string Event(TriggerFunction function, string trigger, string path) =>
        Call(ScriptName(function), [trigger, .. Arguments(function, path)]);

    // An action that calls its function. One that does something with each of several gives it a function that does that.
    private string Each(TriggerFunction function, string path)
    {
        var known = Known(function);
        var takesActions = known.Arguments is [.., "code"];
        var arguments = Arguments(function, path, takesActions ? known.Arguments.Count - 1 : known.Arguments.Count);
        if (takesActions)
        {
            var name = path + Number(known.Arguments.Count - 1);
            Function(name, "nothing", Action(Required(function.Parameters[^1].Function), name));
            arguments.Add("function " + name);
        }
        else if (Block.Of(function.Name).Count > 0)
        {
            Actions(path + "A", function.ChildFunctions, path);
            arguments.Add($"function {path}A");
        }

        return Call(ScriptName(function), arguments);
    }

    private string Set(TriggerFunction function, string path)
    {
        var (variable, value) = (function.Parameters[0], function.Parameters[1]);
        var type = Kinds.Of(variable.Type) != ParameterKind.Variable
            ? throw NoValue()
            : _state.TypeOf(variable.Value) ?? throw new InvalidDataException(Texts.Get("trigger.noVariable", ("name", variable.Value)));
        var index = variable.ArrayIndexer == null ? "" : $"[{Value(variable.ArrayIndexer, ParameterTypes.Index, path + Number(0))}]";
        var name = VariableName(variable.Value);
        return $"set {name}{index} = {Value(value, type, path + Number(1), variable.Value, _types.Global(name))}";
    }

    // A loop from one number to another, which is kept in a variable of its own or read each time.
    private static List<string> Loop(string index, string first, string? end, string last, List<string> body) =>
    [
        $"set {index} = {first}",
        .. end == null ? [] : new[] { $"set {end} = {last}" },
        "loop",
        .. Indented([$"exitwhen {index} > {end ?? last}", .. body, $"set {index} = {index} + 1"]),
        "endloop",
    ];

    private static List<string> If(string condition, List<string> then, List<string> otherwise) =>
        [$"if ( {condition}() ) then", .. Indented(then), "else", .. Indented(otherwise), "endif"];

    // World Editor goes through what is inside in its order, conditions and actions alike, each one's helpers as it comes, and
    // writes the function of the conditions last.
    private List<string> IfMultiple(TriggerFunction function, string path)
    {
        List<string> conditions = [], then = [], otherwise = [];
        foreach (var (index, child) in function.ChildFunctions.Index().Where(each => each.Item.IsEnabled))
        {
            var name = $"{path}Func{Number(index)}";
            switch (Kinds.Of(child.Type), child.Branch)
            {
                case (FunctionKind.Condition, _):
                    conditions.AddRange(Returns(true, Condition(child, name)));
                    break;
                case (FunctionKind.Action, 1):
                    then.AddRange(Action(child, name));
                    break;
                case (FunctionKind.Action, 2):
                    otherwise.AddRange(Action(child, name));
                    break;
            }
        }

        Function(path + "C", "boolean", [.. conditions, "return true"]);
        return If(path + "C", then, otherwise);
    }

    private static TriggerFunction Required(TriggerFunction? function) => function ?? throw NoValue();

    private static InvalidDataException NoValue() => new(Texts.Get("trigger.noValue"));

    private static InvalidDataException NotTaken(string name, string value) =>
        new(Texts.Get("trigger.notTaken", ("name", name), ("value", value)));

    private CatalogFunction Known(TriggerFunction function) =>
        _catalog.Function(Kinds.Of(function.Type), function.Name)
        ?? throw new InvalidDataException(Texts.Get("trigger.noFunction", ("name", function.Name)));

    // World Editor's list has a few functions that the game's script has not.
    private string ScriptName(TriggerFunction function) => Known(function).ScriptName is var name && _types.Function(name) != null
        ? name
        : throw new InvalidDataException(Texts.Get("trigger.noFunction", ("name", name)));

    private List<string> Arguments(TriggerFunction function, string path, int count = int.MaxValue)
    {
        var known = Known(function);
        var first = known.Kind == FunctionKind.Event ? 1 : 0;
        return
        [
            .. known.Arguments.Take(count).Select((type, index) => Value(
                function.Parameters[index],
                type,
                path + Number(index),
                known.FullTitle,
                _types.Parameter(known.ScriptName, first + index))),
        ];
    }

    // A value for something that takes one of a type of the script. World Editor's list says of a few functions that they take
    // something they do not, and a JASS map with one such call does not start.
    private string Value(TriggerFunctionParameter parameter, string type, string path, string taker, string? takes)
    {
        var value = Value(parameter, type, path);
        return _types.Takes(takes, ScriptType(parameter, type)) ? value : throw NotTaken(taker, value);
    }

    // The type a value has in the script; null when it is not known.
    private string? ScriptType(TriggerFunctionParameter parameter, string type) => Kinds.Of(parameter.Type) switch
    {
        ParameterKind.Preset => _types.Global(_catalog.Preset(parameter.Value)!.Code),
        ParameterKind.Function when ParameterTypes.KindFor(type) == FunctionKind.Call =>
            _types.Function(Known(parameter.Function!).ScriptName),
        ParameterKind.Value => ParameterTypes.InScript(_catalog, type),

        // A sound of the map can be music, which is a text.
        ParameterKind.Variable when type != ParameterTypes.VariableName => _types.Global(VariableName(parameter.Value))
            ?? (MapNames.TypeOf(parameter.Value) is var thing and not "sound" ? thing : null),
        _ => null,
    };

    private string Value(TriggerFunctionParameter parameter, string type, string path) => Kinds.Of(parameter.Type) switch
    {
        ParameterKind.Preset => _catalog.Preset(parameter.Value) is { } preset
            ? Named(preset)
            : throw new InvalidDataException(Texts.Get("trigger.noPreset", ("name", parameter.Value))),

        // An event of a variable is given its name.
        ParameterKind.Variable when type == ParameterTypes.VariableName => $"\"{VariableName(parameter.Value)}\"",
        ParameterKind.Variable when parameter.ArrayIndexer != null =>
            $"{VariableName(parameter.Value)}[{Value(parameter.ArrayIndexer, ParameterTypes.Index, path + Number(0))}]",
        ParameterKind.Variable => VariableName(parameter.Value),
        ParameterKind.Function when type == "boolexpr" => $"Condition(function {ConditionFunction(parameter.Function, path)})",
        ParameterKind.Function => Call(Required(parameter.Function), path),
        ParameterKind.Value => Literal(_catalog, type, parameter.Value),
        _ => throw NoValue(),
    };

    private string Call(TriggerFunction function, string path)
    {
        var arguments = Arguments(function, path);
        return function.Name switch
        {
            "OperatorInt" or "OperatorReal" => Comparison(arguments),
            "OperatorString" => $"( {arguments[0]} + {arguments[1]} )",

            // The game has no such function: World Editor writes the name.
            "GetTriggerName" => JassLiteral.String(_trigger.Name),
            _ => $"{ScriptName(function)}({string.Join(", ", arguments)})",
        };
    }

    private string VariableName(string name) => _state.IsThing(name) ? name : "udg_" + name;

    [GeneratedRegex(@"(?<!\\)\\(?!\\)")]
    private static partial Regex LoneBackslash();
}
