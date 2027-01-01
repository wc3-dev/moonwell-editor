using System.Globalization;
using System.Text.RegularExpressions;
using MoonwellEditor.Files;
using MoonwellEditor.MapScript;
using War3Net.Build.Info;
using War3Net.Build.Script;
using War3Net.CodeAnalysis.Jass;
using War3Net.CodeAnalysis.Jass.Syntax;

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
        var header = ScriptText.Written(ScriptText.Shown(state.HeaderCode));

        var on = script._triggers.FindAll(IsWritten);

        // World Editor refuses only the very same name. JASS takes no two functions of one, and in Lua the second would be there for both.
        if (on.Where(script.HasStarter).GroupBy(trigger => TriggerNames.Identifier(trigger.Name)).FirstOrDefault(same => same.Skip(1).Any()) is { } twins)
        {
            throw new InvalidDataException(Texts.Get("trigger.twins", ("one", twins.First().Name), ("other", twins.ElementAt(1).Name)));
        }

        // JassHelper turns vJass into JASS when World Editor saves, and only what it makes is in the script.
        var actions = on.SelectMany(trigger => Functions.OwnCode(trigger.Functions));
        if (!script._lua && items.Select(item => state.CodeOf(item.Id)).Prepend(header).Concat(actions).Any(VJass().IsMatch))
        {
            throw new InvalidDataException(Texts.Get("trigger.vJass"));
        }

        // A script that was emptied can have its end alone in the file, and is then written as an empty line.
        var own = items.FindAll(item => item.Type == TriggerItemType.Script && state.Code.GetValueOrDefault(item.Id, "").Length > 0);
        if (!script._lua)
        {
            Check(Texts.Get("trigger.mapScript"), header);
            own.ForEach(item => Check(item.Name, state.CodeOf(item.Id)));
        }

        // All that the user wrote, in the script's order.
        var ownLines = own.Select(item => state.CodeOf(item.Id)).Append(header)
            .Concat(on.Where(trigger => trigger.IsCustomTextTrigger).Select(trigger => state.CodeOf(trigger.Id)))
            .SelectMany(ScriptText.Lines)
            .ToList();
        var atStart = on.FindAll(RunsAtStart);
        var used = Functions.NamesUsed(on.SelectMany(trigger => trigger.Functions)).Distinct(StringComparer.Ordinal).Where(state.IsThing).ToList();
        var watched = state.Variables.ToLookup(variable => script._watched.Contains(NameOf(variable)));
        return new TriggerCode(
            [.. watched[false].Select(script.Declaration)],

            // A comment from before World Editor 1.32 has a variable too, and several may have one name.
            [
                .. script._triggers.Select(trigger => TriggerNames.Trigger(trigger.Name)).Distinct(StringComparer.Ordinal)
                    .Select(name => script.Global("trigger", name, "null")),
            ],
            script.InitGlobals(),
            header.Length == 0 ? [] : script.OwnLines(header),
            [.. own.Select(item => new ScriptItem(item.Name, script.OwnLines(state.CodeOf(item.Id))))],
            [
                .. on.SelectMany(script.Trigger),
                .. on.Count == 0 ? [] : script.Starter("InitCustomTriggers", script.Starters(on, ownLines).Select(name => TriggerJass.Call(name))),
                .. atStart.Count == 0 ? [] : script.Starter("RunInitializationTriggers", atStart.Select(trigger =>
                    TriggerJass.Call("ConditionalTriggerExecute", TriggerNames.Trigger(trigger.Name)))),
            ],
            on.Count > 0,
            atStart.Count > 0,
            Things(used),
            Things(script._triggers.SelectMany(trigger => trigger.Functions).SelectMany(function => function.AllParameters())
                .Select(parameter => parameter.Value).Distinct(StringComparer.Ordinal).Where(state.IsThing).Concat(InTexts(script._triggers))))
        {
            Natives = script._lua ? [] : JassNatives.In(ownLines),
            Needed = used.Where(name => MapNames.TypeOf(name) is "rect" or "camerasetup" or "sound").ToHashSet(StringComparer.Ordinal),
            Watched = [.. watched[true].Select(script.Declaration)],
            InTexts = InTexts(on),
            Calls = script._lua || !script._types.IsWhole ? new HashSet<string>()
                : ScriptCode.CallsIn(ownLines.Concat(actions)).Where(name => script._types.Function(name) == null).ToHashSet(StringComparer.Ordinal),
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

    // Without a space or a tab after it, //! starts a comment as any other.
    [GeneratedRegex(@"^[^\S\n]*(?:(?:library|library_once|scope|struct|module|interface|globals)\b|//![ \t])", RegexOptions.Multiline)]
    private static partial Regex VJass();

    [GeneratedRegex(@"^[^\S\n]*(?:constant\s+)?function\s+(InitTrig_\w+)", RegexOptions.Multiline)]
    private static partial Regex StartsTrigger();

    // Where War3Net's parser stopped.
    [GeneratedRegex(@"at line (\d+)")]
    private static partial Regex AtLine();

    /// <summary>A variable's name in the script.</summary>
    public static string NameOf(VariableDefinition variable) => "udg_" + variable.Name;

    /// <summary>Whether the script has a trigger's functions: not those of one that is off.</summary>
    public static bool IsWritten(TriggerDefinition trigger) => trigger is { IsEnabled: true, IsComment: false };

    private static bool RunsAtStart(TriggerDefinition trigger) => trigger.IsInitiallyOn
        && (trigger.IsCustomTextTrigger
            ? trigger.RunOnMapInit
            : trigger.Functions.Exists(function => function is { Type: TriggerFunctionType.Event, IsEnabled: true, Name: AtStart }));

    private static List<string> Comment(TriggerDefinition trigger)
    {
        var title = "// Trigger: " + ScriptCode.OneLine(trigger.Name);
        if (string.IsNullOrEmpty(trigger.Description))
        {
            return [Rule, title, Rule];
        }

        // World Editor leaves its empty lines out, but for one that it starts with.
        var lines = ScriptText.Lines(trigger.Description).Where((line, at) => at == 0 || line.Length > 0);
        return [Rule, title, "//", .. lines.Select(line => "// " + line), Rule];
    }

    private string ScriptTypeOf(VariableDefinition variable) => _catalog.Type(variable.Type)?.Script ?? variable.Type;

    // The functions in the map's language. The user's own lines are marked in them.
    private List<string> Written(List<string> jass) => _lua
        ? new JassToLua(_types) { Watched = _watched }.Lines(jass)
        : [.. jass.SelectMany(line => line.Replace(JassToLua.UserCode, "", StringComparison.Ordinal).Split('\n'))];

    // A function that starts triggers.
    private List<string> Starter(string name, IEnumerable<string> calls) =>
        Written([Rule, $"function {name} takes nothing returns nothing", .. TriggerJass.Indented(calls), "endfunction", ""]);

    // The functions that make the triggers. One that is text may have none, as one with functions for others alone. JASS does not compile
    // with a call of a function that is not there: World Editor's JassHelper takes such a call out.
    private IEnumerable<string> Starters(IEnumerable<TriggerDefinition> triggers, IReadOnlyList<string> own)
    {
        var there = StartersIn(own);
        return
            from trigger in triggers
            let name = StarterOf(trigger)
            where _lua || !trigger.IsCustomTextTrigger || there.Contains(name)
            select name;
    }

    private static string StarterOf(TriggerDefinition trigger) => "InitTrig_" + TriggerNames.Identifier(trigger.Name);

    private HashSet<string> StartersIn(IEnumerable<string> own) =>
        StartsTrigger().Matches(ScriptCode.Of(own, _lua)).Select(match => match.Groups[1].Value).ToHashSet(StringComparer.Ordinal);

    // Whether the function that makes a trigger comes with it: one that is text may have none.
    private bool HasStarter(TriggerDefinition trigger) =>
        !trigger.IsCustomTextTrigger || StartersIn(ScriptText.Lines(_state.CodeOf(trigger.Id))).Contains(StarterOf(trigger));

    // The user's own code as its place in the script has it.
    private IReadOnlyList<string> OwnLines(string code) =>
        _lua ? ScriptText.Lines(code) : JassNatives.Without(ScriptText.Lines(code));

    // Refuses code of the user's that the game cannot read, as its whole script would not run then.
    private static void Check(string name, string code)
    {
        if (Unread(name, ScriptText.Lines(code)) is var (line, text))
        {
            throw NotWritten(name, Texts.Get("trigger.notJass", ("line", line), ("code", text)));
        }
    }

    // The first line, by its number from 1, where some JASS stops being any; null when all of it is.
    private static (int Number, string Text)? Unread(string name, IReadOnlyList<string> lines)
    {
        var code = string.Join('\n', lines);
        if (ScriptCode.IsTooDeep(code))
        {
            throw NotWritten(name, Texts.Get("script.tooDeep"));
        }

        int line;
        try
        {
            var unit = JassSyntaxFactory.ParseCompilationUnit(ScriptCode.ForWar3Net(code));
            if (unit.Declarations.OfType<JassFunctionDeclarationSyntax>().Select(Misplaced).FirstOrDefault(found => found != null) is not { } wrong)
            {
                return null;
            }

            var first = wrong.GetFirstToken();
            line = 1 + unit.GetDescendantTokens().TakeWhile(token => token != first).Sum(token => token.ToFullString().Count(each => each == '\n'))
                + first.LeadingTrivia.ToString().Count(each => each == '\n');
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            line = AtLine().Match(exception.Message) is { Success: true } match
                ? int.Parse(match.Groups[1].ValueSpan, CultureInfo.InvariantCulture)
                : 1;
        }

        line = Math.Clamp(line, 1, lines.Count);
        return (line, lines[line - 1].Trim());
    }

    // The first statement of a function that the game does not take where it stands, though War3Net's parser does: a local behind
    // anything else, and a value from a function that returns nothing.
    private static JassSyntaxNode? Misplaced(JassFunctionDeclarationSyntax function)
    {
        var locals = function.Statements.TakeWhile(statement => statement is JassLocalVariableDeclarationStatementSyntax).ToHashSet<JassSyntaxNode>();
        var returnsNothing = function.FunctionDeclarator.ReturnClause.ReturnType.ToString() == "nothing";
        return Inside(function).FirstOrDefault(node => node is JassLocalVariableDeclarationStatementSyntax
            ? !locals.Contains(node)
            : returnsNothing && node is JassReturnStatementSyntax { Value: not null });

        // War3Net's own list of these leaves the statements out.
        static IEnumerable<JassSyntaxNode> Inside(JassSyntaxNode node) => node.GetChildNodes().SelectMany(child => Inside(child).Prepend(child));
    }

    private static InvalidDataException NotWritten(string name, string reason, Exception? why = null) =>
        new(Texts.Get("trigger.notWritten", ("trigger", name), ("reason", reason)), why);

    private List<string> Trigger(TriggerDefinition trigger)
    {
        if (!_lua && trigger.IsCustomTextTrigger)
        {
            Check(trigger.Name, _state.CodeOf(trigger.Id));
        }

        List<string> written;
        try
        {
            written = Written(
            [
                .. Comment(trigger),
                .. trigger.IsCustomTextTrigger ? OwnCode(trigger) : TriggerJass.Of(_catalog, _state, _types, trigger),
            ]);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            throw NotWritten(trigger.Name, exception.Message, exception);
        }

        // What several actions have together can be right where each alone is not, such as an if and its endif.
        return !_lua && Functions.OwnCode(trigger.Functions).Any() && Unread(trigger.Name, written) is var (_, text)
            ? throw NotWritten(trigger.Name, Texts.Get("trigger.actionNotJass", ("code", text)))
            : written;
    }

    // In Lua, World Editor puts an empty function before a trigger's own code, for when the code has none that starts it.
    private IEnumerable<string> OwnCode(TriggerDefinition trigger)
    {
        string[] stub = _lua ? [$"function InitTrig_{TriggerNames.Identifier(trigger.Name)}()", "end", ""] : [];
        return stub.Concat(OwnLines(_state.CodeOf(trigger.Id))).Select(line => JassToLua.UserCode + line);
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
