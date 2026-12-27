using System.Text.RegularExpressions;

namespace MoonwellEditor.MapScript;

/// <summary>Some lines of a script, one after another.</summary>
/// <param name="From">The first.</param>
/// <param name="To">The one after the last.</param>
internal readonly record struct LineRange(int From, int To);

/// <summary>
/// A map's script by its lines, and where World Editor has each thing in it: the globals, its parts (<see cref="Section"/>)
/// and the calls of <c>main</c>.
/// </summary>
internal sealed partial class Script
{
    private const string Rule = "//***************************************************************************";
    private const string TitleStart = "//*  ";

    // The call every main has, and what main calls before it to make the map's things and after it to start the triggers, in
    // World Editor's order.
    private const string Always = "InitBlizzard";

    private static readonly string[] CallOrder =
    [
        "InitSounds", "CreateRegions", "CreateCameras", "InitUpgrades", "InitTechTree", "InitRandomGroups",
        "CreateAllDestructables", "CreateAllItems", "CreateAllUnits", Always, "InitGlobals", "InitCustomTriggers",
        "RunInitializationTriggers",
    ];

    private readonly LineEnds _ends;

    // The user's own texts that have a line like those World Editor's parts are told by, once for each, with where it is.
    private readonly IReadOnlyList<(IReadOnlyList<string> Text, int At)> _own;

    /// <summary>The script <paramref name="text"/>, in Lua or else in JASS.</summary>
    /// <param name="text">The script.</param>
    /// <param name="lua">Whether it is Lua.</param>
    /// <param name="own">
    /// The user's own code that is in it, text by text. World Editor writes that as it is, so it can have a function or a banner
    /// like one of World Editor's.
    /// </param>
    public Script(string text, bool lua, IEnumerable<string> own)
        : this(new LineEnds(text, out var lines), lua, lines, [.. own.SelectMany(each => InScript(LineEnds.LinesOf(each), lua)).SelectMany(code =>
        {
            var from = Math.Max(code.FindIndex(line => line.Length > 0), 0);
            var trimmed = code.GetRange(from, code.FindLastIndex(line => line.Length > 0) + 1 - from);
            return Enumerable.Range(0, trimmed.Count).Where(at => SectionOf(trimmed[at], lua) != null).Select(at => (trimmed, at));
        })])
    {
    }

    private Script(LineEnds ends, bool lua, List<string> lines, IReadOnlyList<(IReadOnlyList<string> Text, int At)> own)
    {
        _ends = ends;
        _own = own;
        Lua = lua;
        Lines = lines;
    }

    /// <summary>True for Lua, false for JASS.</summary>
    public bool Lua { get; }

    /// <summary>Its lines, without their ends.</summary>
    public List<string> Lines { get; }

    /// <summary>Whether it has a place for globals: in Lua, one that has no globals yet has it before its first function.</summary>
    public bool HasGlobals => Lua
        ? Lines.Exists(IsFunction)
        : Lines.Contains("globals") && Lines.Contains("endglobals");

    /// <summary>
    /// The line after the globals: JASS's <c>endglobals</c>, or a Lua script's first function, which is its first line when
    /// it has no globals. 0 too when the script has neither.
    /// </summary>
    public int GlobalsEnd => Math.Max(Lua ? Lines.FindIndex(IsFunction) : Lines.IndexOf("endglobals"), 0);

    /// <summary>A copy, to change without changing this one.</summary>
    public Script Copy() => new(_ends, Lua, [.. Lines], _own);

    /// <summary>The script's text, with the line ends it had.</summary>
    public override string ToString() => _ends.Join(Lines);

    /// <summary>
    /// A function of World Editor's without parameters, from its first line to its end; null when the script has none of the
    /// name, or it does not end.
    /// </summary>
    public LineRange? Function(string name)
    {
        var from = StartOf(name);
        return from >= 0 && EndOf(from) is var end and >= 0 ? new LineRange(from, end + 1) : null;
    }

    /// <summary>The line that ends the function that starts at a line; -1 when it does not end.</summary>
    public int EndOf(int function)
    {
        if (!Lua)
        {
            return Lines.IndexOf("endfunction", function);
        }

        // World Editor's Lua has no indent, so the blocks are counted.
        var depth = 0;
        for (var i = function; i < Lines.Count; i++)
        {
            var line = Lines[i].Trim();
            if (OpensBlock(line))
            {
                depth++;
            }
            else if (line == "end" && --depth == 0)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Whether a line of World Editor's Lua, without its indent, starts what an <c>end</c> of its own ends.</summary>
    public static bool OpensBlock(string line) =>
        IsFunction(line)
        || (line.StartsWith("if ", StringComparison.Ordinal) && line.EndsWith(" then", StringComparison.Ordinal))
        || line.EndsWith(" do", StringComparison.Ordinal);

    /// <summary>Whether a line starts a function.</summary>
    public static bool IsFunction(string line) => line.StartsWith("function ", StringComparison.Ordinal);

    /// <summary>The lines of a function that call one of some natives, whose names their calls start with.</summary>
    public IReadOnlyList<int> CallsIn(string function, IReadOnlyList<string> natives)
    {
        if (Function(function) is not { } body)
        {
            return [];
        }

        var starts = natives.Select(native => (Lua ? "" : "call") + native + "(").ToList();
        return [.. Enumerable.Range(body.From, body.To - body.From)
            .Where(at => starts.Exists(start => Content.Plain(Lines[at]).StartsWith(start, StringComparison.Ordinal)))];
    }

    /// <summary>Whether <c>main</c> calls a function of the script's.</summary>
    public bool MainCalls(string name) => Function("main") is { } main && CallIn(main, name) >= 0;

    /// <summary>
    /// Has <c>main</c> call one of World Editor's functions, or not, each call where World Editor has it among the others.
    /// False when the script has no <c>main</c> as World Editor writes it.
    /// </summary>
    public bool PutCall(string name, bool wanted)
    {
        if (Function("main") is not { } main || CallIn(main, Always) is var always && always < 0)
        {
            return false;
        }

        var at = CallIn(main, name);
        if (at >= 0 && !wanted)
        {
            Lines.RemoveAt(at);
        }
        else if (at < 0 && wanted)
        {
            // Of what main calls first, each goes before the next one there is; of the rest, after the one before it.
            var rank = Array.IndexOf(CallOrder, name);
            var place = rank < Array.IndexOf(CallOrder, Always)
                ? CallOrder[(rank + 1)..].Select(later => CallIn(main, later)).First(found => found >= 0)
                : CallOrder[..rank].Reverse().Select(earlier => CallIn(main, earlier)).First(found => found >= 0) + 1;
            Lines.Insert(place, Lines[always].Replace(Always, name, StringComparison.Ordinal));
        }

        return true;
    }

    [GeneratedRegex(@"^function (\w+)\(\)$")]
    private static partial Regex LuaFunction();

    // The part that a line like this one is World Editor's of: in JASS a banner's title, in Lua a function's first line.
    private static Section? SectionOf(string line, bool lua) =>
        !lua ? line.StartsWith(TitleStart, StringComparison.Ordinal) ? Sections.OfTitle(line[TitleStart.Length..]) : null
        : LuaFunction().Match(line) is { Success: true } match ? Sections.OfFunction(match.Groups[1].Value)
        : null;

    // The same for a line of the script; null for one in the user's own code.
    private Section? SectionAt(int line) => SectionOf(Lines[line], Lua) is { } section && !IsOwn(line) ? section : null;

    private bool IsOwn(int line) => _own.Any(own =>
        own.Text[own.At] == Lines[line] && line >= own.At && Lines.Skip(line - own.At).Take(own.Text.Count).SequenceEqual(own.Text));

    // The ways a script can have a text of the user's: as it is typed, and in JASS with its natives where the game wants them.
    private static IEnumerable<List<string>> InScript(List<string> code, bool lua) =>
        !lua && code.Exists(line => JassNatives.NameIn(line) != null) ? [code, [.. JassNatives.Without(code)]] : [code];

    // The first line of World Editor's function of a name; -1 when the script has none.
    private int StartOf(string function)
    {
        var first = Lua ? $"function {function}()" : $"function {function} takes nothing returns nothing";
        var at = Lines.IndexOf(first);
        while (at >= 0 && IsOwn(at))
        {
            at = Lines.IndexOf(first, at + 1);
        }

        return at;
    }

    private int CallIn(LineRange body, string name) =>
        Lines.FindIndex(body.From, body.To - body.From, line => Content.Plain(line) == (Lua ? name + "()" : $"call{name}()"));

    // The line after a function's end and the blank line after that.
    private int After(int function)
    {
        var end = EndOf(function);
        if (end < 0)
        {
            throw new InvalidDataException(Files.Texts.Get("script.noEnd", ("function", Lines[function])));
        }

        return end + 1 < Lines.Count && Lines[end + 1].Length == 0 ? end + 2 : end + 1;
    }

    private void Replace(LineRange range, IReadOnlyList<string> written)
    {
        Lines.RemoveRange(range.From, range.To - range.From);
        Lines.InsertRange(range.From, written);
    }
}
