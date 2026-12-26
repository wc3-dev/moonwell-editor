using System.Text.RegularExpressions;
using MoonwellEditor.Files;
using MoonwellEditor.MapScript;
using War3Net.Build.Info;
using War3Net.Build.Script;

namespace MoonwellEditor.Triggers;

/// <summary>
/// The code World Editor writes for a map's triggers: the variables and what they start with, the user's own code, the
/// triggers' functions and those that start them. A Lua map's is made as JASS first, then as World Editor's Lua of that.
/// </summary>
internal sealed partial class TriggerScript
{
    /// <summary>The comment line World Editor has above a function.</summary>
    public const string Rule = "//===========================================================================";

    /// <summary>The event of a trigger that runs when the map starts. It has no line in the script.</summary>
    public const string AtStart = "MapInitializationEvent";

    private readonly TriggerCatalog _catalog;
    private readonly TriggerState _state;
    private readonly bool _lua;
    private readonly List<TriggerDefinition> _triggers;
    private readonly ScriptTypes _types;

    // In Lua, the variables whose changes an event waits for are declared and used in a way of their own.
    private readonly HashSet<string> _watched;

    private TriggerScript(TriggerCatalog catalog, TriggerState state, bool lua)
    {
        _catalog = catalog;
        _state = state;
        _lua = lua;
        _triggers = [.. state.Live.OfType<TriggerDefinition>().Where(trigger => trigger.Type == TriggerItemType.Gui)];
        _watched = !lua ? [] : Functions.Watched(_triggers.Where(IsWritten).SelectMany(trigger => trigger.Functions))
            .Select(name => "udg_" + name)
            .ToHashSet(StringComparer.Ordinal);
        _types = catalog.ScriptTypes.Copy();
        foreach (var variable in state.Variables)
        {
            _types.AddGlobal(NameOf(variable), ScriptTypeOf(variable));
        }
    }

    /// <summary>The code for a map's triggers.</summary>
    /// <param name="catalog">The game's functions.</param>
    /// <param name="state">The triggers.</param>
    /// <param name="language">The map's language.</param>
    /// <exception cref="InvalidDataException">It cannot be written: the message says why, and which trigger it is.</exception>
    public static TriggerCode Of(TriggerCatalog catalog, TriggerState state, ScriptLanguage language)
    {
        var script = new TriggerScript(catalog, state, language == ScriptLanguage.Lua);
        var items = state.Live.OfType<TriggerDefinition>().Where(item => item.IsEnabled).ToList();
        var header = ScriptText.Shown(state.HeaderCode);

        // JassHelper turns vJass into JASS when World Editor saves, and only what it makes is in the script.
        if (!script._lua && items.Select(item => state.CodeOf(item.Id)).Prepend(header).Any(VJass().IsMatch))
        {
            throw new InvalidDataException(Texts.Get("trigger.vJass"));
        }

        // A script that was emptied can have its end alone in the file, and is then written as an empty line.
        var own = items.Where(item => item.Type == TriggerItemType.Script && state.Code.GetValueOrDefault(item.Id, "").Length > 0);
        var on = script._triggers.FindAll(IsWritten);
        var atStart = on.FindAll(RunsAtStart);
        var used = Functions.NamesUsed(on.SelectMany(trigger => trigger.Functions)).ToList();
        var watched = state.Variables.ToLookup(variable => script._watched.Contains(NameOf(variable)));
        return new TriggerCode(
            [.. watched[false].Select(script.Declaration)],

            // A comment from before World Editor 1.32 has a variable too, and several may have one name.
            [
                .. script._triggers.Select(trigger => TriggerNames.Trigger(trigger.Name)).Distinct(StringComparer.Ordinal)
                    .Select(name => script.Global("trigger", name, "null")),
            ],
            script.InitGlobals(),
            header.Length == 0 ? [] : ScriptText.Lines(header),
            [.. own.Select(item => new ScriptItem(item.Name, ScriptText.Lines(state.CodeOf(item.Id))))],
            [
                .. on.SelectMany(script.Trigger),
                .. script.Starter("InitCustomTriggers", on.Select(trigger =>
                    TriggerJass.Call("InitTrig_" + TriggerNames.Identifier(trigger.Name)))),
                .. script.Starter("RunInitializationTriggers", atStart.Select(trigger =>
                    TriggerJass.Call("ConditionalTriggerExecute", TriggerNames.Trigger(trigger.Name)))),
            ],
            on.Count > 0,
            atStart.Count > 0,
            Things(used),
            Things(script._triggers.SelectMany(trigger => trigger.Functions).SelectMany(function => function.AllParameters())
                .Select(parameter => parameter.Value).Concat(InTexts(script._triggers))))
        {
            Needed = used.Where(name => MapNames.TypeOf(name) is "rect" or "camerasetup" or "sound").ToHashSet(StringComparer.Ordinal),
            Watched = [.. watched[true].Select(script.Declaration)],
            InTexts = InTexts(on),
            Notes = script._lua ? OwnNames.Notes(state, script._watched) : [],
        };

        HashSet<string> InTexts(IEnumerable<TriggerDefinition> triggers) => triggers.Where(trigger => trigger.IsCustomTextTrigger)
            .SelectMany(trigger => TriggerNames.PlacedIn(state.CodeOf(trigger.Id)))
            .ToHashSet(StringComparer.Ordinal);
    }

    // The placed things among some names.
    private static HashSet<string> Things(IEnumerable<string> names) => names
        .Where(name => MapNames.TypeOf(name) is "unit" or "item" or "destructable")
        .ToHashSet(StringComparer.Ordinal);

    [GeneratedRegex(@"^\s*(?:library|library_once|scope|struct|module|interface|globals)\b|^\s*//!", RegexOptions.Multiline)]
    private static partial Regex VJass();

    private static string NameOf(VariableDefinition variable) => "udg_" + variable.Name;

    /// <summary>Whether the script has a trigger's functions: not those of one that is off.</summary>
    public static bool IsWritten(TriggerDefinition trigger) => trigger is { IsEnabled: true, IsComment: false };

    private static bool RunsAtStart(TriggerDefinition trigger) => trigger.IsInitiallyOn
        && (trigger.IsCustomTextTrigger
            ? trigger.RunOnMapInit
            : trigger.Functions.Exists(function => function is { Type: TriggerFunctionType.Event, IsEnabled: true, Name: AtStart }));

    private static List<string> Comment(TriggerDefinition trigger)
    {
        if (string.IsNullOrEmpty(trigger.Description))
        {
            return [Rule, "// Trigger: " + trigger.Name, Rule];
        }

        // World Editor leaves its empty lines out, but for one that it starts with.
        var lines = ScriptText.Lines(trigger.Description).Where((line, at) => at == 0 || line.Length > 0);
        return [Rule, "// Trigger: " + trigger.Name, "//", .. lines.Select(line => "// " + line), Rule];
    }

    private string ScriptTypeOf(VariableDefinition variable) => _catalog.Type(variable.Type)?.Script ?? variable.Type;

    // The functions in the map's language. The user's own lines are marked in them.
    private List<string> Written(List<string> jass) => _lua
        ? new JassToLua(_types) { Watched = _watched }.Lines(jass)
        : [.. jass.Select(line => line.Replace(JassToLua.UserCode, "", StringComparison.Ordinal))];

    // A function that starts triggers; nothing when there are none to start.
    private List<string> Starter(string name, IEnumerable<string> calls) => calls.ToList() is { Count: > 0 } body
        ? Written([Rule, $"function {name} takes nothing returns nothing", .. TriggerJass.Indented(body), "endfunction", ""])
        : [];

    private List<string> Trigger(TriggerDefinition trigger)
    {
        try
        {
            return Written(
            [
                .. Comment(trigger),
                .. trigger.IsCustomTextTrigger ? OwnCode(trigger) : TriggerJass.Of(_catalog, _state, _types, trigger),
            ]);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            throw new InvalidDataException(
                Texts.Get("trigger.notWritten", ("trigger", trigger.Name), ("reason", exception.Message)), exception);
        }
    }

    // In Lua, World Editor puts an empty function before a trigger's own code, for when the code has none that starts it.
    private IEnumerable<string> OwnCode(TriggerDefinition trigger)
    {
        string[] stub = _lua ? [$"function InitTrig_{TriggerNames.Identifier(trigger.Name)}()", "end", ""] : [];
        return stub.Concat(ScriptText.Lines(_state.CodeOf(trigger.Id))).Select(line => JassToLua.UserCode + line);
    }

    private string Declaration(VariableDefinition variable)
    {
        var type = ScriptTypeOf(variable);
        return variable.IsArray ? Array(type, NameOf(variable)) : Global(type, NameOf(variable), type switch
        {
            "integer" => "0",
            "real" => _lua ? "0.0" : "0",
            "boolean" => "false",
            "string" => _lua ? "\"\"" : null,
            _ => "null",
        });
    }

    private string Array(string type, string name) =>
        _lua ? $"{name} = {JassToLua.NewArray(type)}" : $"    {type + " array",-23} {name}";

    private string Global(string type, string name, string? value) =>
        _lua ? $"{name} = {(value == "null" ? "nil" : value)}"
        : value == null ? $"    {type,-23} {name}"
        : $"    {type,-23} {name,-26} = {value}";

    // World Editor's JASS has the loops' local for any array, also one that starts with nothing and needs no loop. Its Lua has it
    // only for a loop, and then a blank line.
    private List<string> InitGlobals()
    {
        var started = _state.Variables
            .Select(variable => (Variable: variable, Value: StartsWith(variable)))
            .Where(each => each.Value != null)
            .ToList();
        var local = _lua ? started.Exists(each => each.Variable.IsArray) : _state.Variables.Any(variable => variable.IsArray);
        List<string> body =
        [
            .. local ? ["local integer i = 0", .. _lua ? [""] : System.Array.Empty<string>()] : System.Array.Empty<string>(),
            .. started.SelectMany(each => each.Variable.IsArray
                ? [
                    "set i = 0",
                    "loop",
                    .. TriggerJass.Indented(
                    [
                        $"exitwhen (i > {each.Variable.ArraySize})",
                        $"set {NameOf(each.Variable)}[i] = {each.Value}",
                        "set i = i + 1",
                    ]),
                    "endloop",
                    .. _lua ? System.Array.Empty<string>() : [""],
                ]
                : new[] { $"set {NameOf(each.Variable)} = {each.Value}" }),
        ];
        return Written(["function InitGlobals takes nothing returns nothing", .. TriggerJass.Indented(body), "endfunction"]);
    }

    // What a variable starts with: its own value, or its type's; null for neither.
    private string? StartsWith(VariableDefinition variable)
    {
        if (!variable.IsInitialized)
        {
            return _catalog.Type(variable.Type)?.Default is { } value
                ? _lua && variable.Type == "real" ? "0.0" : value
                : variable.Type == "string" ? "\"\"" : null;
        }

        return _catalog.Preset(variable.InitialValue) is { } preset && preset.Type == variable.Type
            ? TriggerJass.Named(preset)
            : TriggerJass.Literal(_catalog, variable.Type, variable.InitialValue);
    }
}
