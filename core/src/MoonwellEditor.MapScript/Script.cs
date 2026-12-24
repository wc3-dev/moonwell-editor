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
    private const string GroupsComment = "// Random Groups";
    private const string StartsTriggers = "function InitCustomTriggers takes nothing returns nothing";

    // World Editor's Lua declares the variables whose changes an event waits for in a call after its last function.
    private const string WatchedStart = "globals(function(_ENV)";
    private const string WatchedEnd = "end)";

    // A banner's five lines and the blank one after them.
    private const int BannerLines = 6;

    // The variables World Editor makes, by how their names start, in the order it declares them. In JASS those of the random
    // groups, the last, are under a comment of their own.
    private static readonly string[] VariableKinds =
        ["gg_rct_", "gg_cam_", "gg_snd_", "gg_trg_", "gg_unit_", "gg_item_", "gg_dest_", "gg_rg_"];

    // The call every main has, and what main calls before it to make the map's things and after it to start the triggers, in
    // World Editor's order.
    private const string Always = "InitBlizzard";

    private static readonly string[] CallOrder =
    [
        "InitSounds", "CreateRegions", "CreateCameras", "InitUpgrades", "InitTechTree", "InitRandomGroups",
        "CreateAllDestructables", "CreateAllItems", "CreateAllUnits", Always, "InitGlobals", "InitCustomTriggers",
        "RunInitializationTriggers",
    ];

    private readonly string _lineEnd;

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
        : this(text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n", lua, LinesOf(text), [.. own.SelectMany(each =>
        {
            var lines = LinesOf(each);
            var from = Math.Max(lines.FindIndex(line => line.Length > 0), 0);
            var trimmed = lines.GetRange(from, lines.FindLastIndex(line => line.Length > 0) + 1 - from);
            return Enumerable.Range(0, trimmed.Count).Where(at => SectionOf(trimmed[at], lua) != null).Select(at => (trimmed, at));
        })])
    {
    }

    private Script(string lineEnd, bool lua, List<string> lines, IReadOnlyList<(IReadOnlyList<string> Text, int At)> own)
    {
        _lineEnd = lineEnd;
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
    public Script Copy() => new(_lineEnd, Lua, [.. Lines], _own);

    /// <summary>The script's text, with the line ends it had.</summary>
    public override string ToString() => string.Join(_lineEnd, Lines);

    /// <summary>
    /// World Editor's parts, in the script's order. In JASS a part goes from its banner to the next one, starting with the
    /// first custom script banner; before 1.31 World Editor wrote none for a map without own code. That banner is there twice
    /// when the map has a script of its own: the first has the custom script items, and the second that script, with the parts
    /// that make things between them. In Lua a part goes from its first function to the end of its last, and only the parts
    /// that make things are found.
    /// </summary>
    public IReadOnlyList<(Section Section, LineRange At)> Parts()
    {
        if (Lua)
        {
            return [.. ThingFunctions().GroupBy(function => function.Section).Select(part =>
                (part.Key, new LineRange(part.Min(function => function.At.From), part.Max(function => function.At.To))))];
        }

        var banners = new List<(Section Section, int At)>();
        for (var i = 2; i + 2 < Lines.Count; i++)
        {
            if (Lines[i - 2] == Rule && Lines[i - 1] == "//*" && Lines[i + 1] == "//*" && Lines[i + 2] == Rule
                && SectionAt(i) is { } section)
            {
                banners.Add((section, i - 2));
            }
        }

        banners.RemoveRange(0, Math.Max(banners.FindIndex(banner => banner.Section == Section.CustomScript), 0));
        return [.. banners.Select((banner, i) =>
            (banner.Section, new LineRange(banner.At, i + 1 < banners.Count ? banners[i + 1].At : Lines.Count)))];
    }

    /// <summary>A part's lines, without its banner; none when the script does not have the part.</summary>
    public IReadOnlyList<string> Part(Section section)
    {
        foreach (var (each, at) in Parts())
        {
            if (each == section)
            {
                var from = Math.Min(Lua ? at.From : at.From + BannerLines, at.To);
                return Lines.GetRange(from, at.To - from);
            }
        }

        return [];
    }

    /// <summary>
    /// Puts <paramref name="written"/> in the place of a part that makes things: where the script has the part, else where
    /// World Editor would have it. With no lines the part goes. False when the script is not laid out as World Editor's.
    /// </summary>
    public bool PutPart(Section section, IReadOnlyList<string> written) =>
        Lua ? PutFunctions(section, written) : PutSection(section, written);

    /// <summary>
    /// The lines a save of the triggers writes again. The custom script items come right after <c>InitGlobals</c>, and the
    /// map's own script after the functions that make things, with the triggers right behind it: those two are one range. Null
    /// when the script is not laid out as World Editor's. On a Lua map with no functions that make things nothing tells the
    /// ranges apart: the first is then empty, and the second has both.
    /// </summary>
    public (LineRange Items, LineRange Triggers)? TriggerPlaces() => Lua ? LuaTriggerPlaces() : JassTriggerPlaces();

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

    /// <summary>
    /// Puts the triggers' code in the place of what the script has of it. False, with the script half changed, when it is not
    /// laid out as World Editor's.
    /// </summary>
    public bool PutTriggers(TriggerCode code)
    {
        // From the last place to the first, so that one found stays right.
        var variables = code.Variables.Count + code.Watched.Count > 0;
        if (!HasGlobals || TriggerPlaces() is not var (items, triggers)
            || !PutWatched(code.Watched)
            || !PutCall("InitGlobals", variables || MainCalls("InitGlobals"))
            || !PutCall("InitCustomTriggers", code.Starts)
            || !PutCall("RunInitializationTriggers", code.RunsAtStart))
        {
            return false;
        }

        if (Lua)
        {
            Replace(triggers, [.. code.Header, .. code.Functions]);
            Replace(items, [.. code.Scripts.SelectMany(item => item.Lines)]);
        }
        else
        {
            var header = code.Header.Count > 0 ? [.. Banner(Section.CustomScript), .. code.Header] : Array.Empty<string>();
            Replace(triggers, code.Functions.Count > 0 ? [.. header, .. Banner(Section.Triggers), "", .. code.Functions] : header);
            Replace(items, [.. code.Scripts.SelectMany(item => (IEnumerable<string>)[Rule, TitleStart + item.Name, .. item.Lines]), ""]);
        }

        if (Function("InitGlobals") is { } initGlobals)
        {
            Replace(initGlobals, code.InitGlobals);
        }
        else if (variables)
        {
            Lines.InsertRange(GlobalsEnd + 1, ["", .. code.InitGlobals]);
        }

        PutVariables("gg_trg_", code.TriggerVariables);
        PutUserVariables(code.Variables);
        return true;
    }

    /// <summary>The globals' lines that declare the variables World Editor makes of one kind, by how their names start.</summary>
    public IReadOnlyList<int> Variables(string kind)
    {
        var declaration = new Regex(Lua ? $@"^{kind}\w+ = " : $@"^\s*\w+(?:\s+array)?\s+{kind}\w+");
        return [.. Enumerable.Range(0, GlobalsEnd).Where(at => declaration.IsMatch(Lines[at]))];
    }

    /// <summary>
    /// Puts <paramref name="written"/>, declarations, in the place of the variables of one kind: where the script has them,
    /// else by World Editor's order of kinds. False when the script has no place for globals.
    /// </summary>
    public bool PutVariables(string kind, IReadOnlyList<string> written)
    {
        if (!HasGlobals)
        {
            return false;
        }

        var old = Variables(kind);
        if (written.Count == 0)
        {
            RemoveVariables(kind, _ => true);
            return true;
        }

        foreach (var at in old.Reverse())
        {
            Lines.RemoveAt(at);
        }

        InsertVariables(kind, old.Count > 0 ? old[0] : PlaceOf(kind), written);
        return true;
    }

    /// <summary>Takes away the variables of one kind whose names are not wanted.</summary>
    public void RemoveVariables(string kind, Predicate<string> unwanted)
    {
        var gone = Variables(kind).Where(at => unwanted(NameIn(Lines[at]))).ToList();
        foreach (var at in gone.AsEnumerable().Reverse())
        {
            Lines.RemoveAt(at);
        }

        var comment = CommentOf(Array.IndexOf(VariableKinds, kind));
        if (!Lua && !HasUnder(comment))
        {
            // Without variables the comment above them goes, and the blank line above that.
            var at = Lines.FindIndex(0, GlobalsEnd, line => line.Trim() == comment);
            if (at >= 0)
            {
                var blank = Lines[at - 1].Length == 0 ? 1 : 0;
                Lines.RemoveRange(at - blank, blank + 1);
            }
        }
    }

    /// <summary>
    /// Declares one more placed thing, after the last of <paramref name="before"/> the script has, else before the first of
    /// <paramref name="kinds"/>, else by World Editor's order of kinds. False when the script has no place for globals.
    /// </summary>
    public bool AddVariable(IReadOnlyList<string> kinds, string declaration, IReadOnlyCollection<string> before)
    {
        if (!HasGlobals)
        {
            return false;
        }

        var others = kinds.SelectMany(Variables).Order().ToList();
        var previous = others.FindLastIndex(at => before.Contains(NameIn(Lines[at])));
        InsertVariables(kinds[0], previous >= 0 ? others[previous] + 1 : others.Count > 0 ? others[0] : PlaceOf(kinds[0]), [declaration]);
        return true;
    }

    /// <summary>
    /// The placed things that have a variable the script sets, where it makes the thing or in the line after that. World
    /// Editor declares one too for a thing that only something switched off in the triggers names, and sets it nowhere.
    /// </summary>
    public HashSet<string> SetThings() => Lines.Skip(GlobalsEnd)
        .Select(line => SetThing().Match(line))
        .Where(match => match.Success)
        .Select(match => match.Groups[1].Value)
        .ToHashSet(StringComparer.Ordinal);

    /// <summary>The placed things that have a variable, whether or not the script sets it.</summary>
    public HashSet<string> DeclaredThings() => Lines.Take(GlobalsEnd).SelectMany(TriggerNames.PlacedIn).ToHashSet(StringComparer.Ordinal);

    /// <summary>The placed things that the code after the globals names.</summary>
    public HashSet<string> UsedThings() =>
        TriggerNames.PlacedIn(ScriptCode.Of(Lines.Skip(GlobalsEnd), Lua)).ToHashSet(StringComparer.Ordinal);

    /// <summary>The first name of World Editor's in a line; "" for none.</summary>
    public static string NameIn(string line) => GeneratedName().Match(line).Value;

    [GeneratedRegex(@"(?<!\w)(?:gg_(?:unit|item|dest)_.{4}_\d{4,}|gg_\w+)")]
    private static partial Regex GeneratedName();

    [GeneratedRegex(@"^\s*(?:set\s+)?(gg_(?:unit|item|dest)_.{4}_\d{4,})\s*=\s*(?:u|i|\w*Create\w*\(.*)$")]
    private static partial Regex SetThing();

    [GeneratedRegex(@"\bgg_[a-z]+_")]
    private static partial Regex VariableKind();

    [GeneratedRegex(@"^function (\w+)\(\)$")]
    private static partial Regex LuaFunction();

    private static List<string> LinesOf(string text) => [.. text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n')];

    // The part that a line like this one is World Editor's of: in JASS a banner's title, in Lua a function's first line.
    private static Section? SectionOf(string line, bool lua) =>
        !lua ? line.StartsWith(TitleStart, StringComparison.Ordinal) ? Sections.OfTitle(line[TitleStart.Length..]) : null
        : LuaFunction().Match(line) is { Success: true } match ? Sections.OfFunction(match.Groups[1].Value)
        : null;

    // The same for a line of the script; null for one in the user's own code.
    private Section? SectionAt(int line) => SectionOf(Lines[line], Lua) is { } section && !IsOwn(line) ? section : null;

    private bool IsOwn(int line) => _own.Any(own =>
        own.Text[own.At] == Lines[line] && line >= own.At && Lines.Skip(line - own.At).Take(own.Text.Count).SequenceEqual(own.Text));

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

    private void Replace(LineRange range, IReadOnlyList<string> written)
    {
        Lines.RemoveRange(range.From, range.To - range.From);
        Lines.InsertRange(range.From, written);
    }

    // False when the script has no end as World Editor's for the variables an event waits for.
    private bool PutWatched(IReadOnlyList<string> written)
    {
        if (!Lua || Function("config") is not { } config)
        {
            return written.Count == 0;
        }

        // It has a blank line before and after it.
        var from = Lines.IndexOf(WatchedStart, config.To);
        if (from >= 0 && Lines.IndexOf(WatchedEnd, from) is var to and >= 0)
        {
            var first = Lines[from - 1].Length == 0 ? from - 1 : from;
            var last = to + 1 < Lines.Count && Lines[to + 1].Length == 0 ? to + 1 : to;
            Lines.RemoveRange(first, last + 1 - first);
        }

        if (written.Count > 0)
        {
            Lines.InsertRange(After(config.From), ["", WatchedStart, .. written, WatchedEnd, ""]);
        }

        return true;
    }

    // The user's variables come first in the globals, in JASS under a comment of their own.
    private void PutUserVariables(IReadOnlyList<string> written)
    {
        if (Lua)
        {
            var old = Variables("udg_");
            foreach (var at in old.Reverse())
            {
                Lines.RemoveAt(at);
            }

            Lines.InsertRange(old.Count > 0 ? old[0] : 0, written);
            return;
        }

        var globals = Lines.IndexOf("globals") + 1;
        var user = Comment("// User-defined");
        var generated = Comment("// Generated");
        if (user >= 0)
        {
            var groups = Comment(GroupsComment);
            var end = generated > user ? generated : groups > user ? Lines.FindLastIndex(groups - 1, line => line.Length > 0) + 1 : GlobalsEnd;
            Lines.RemoveRange(user, end - user);
        }

        if (written.Count > 0)
        {
            Lines.InsertRange(user >= 0 ? user : globals, ["    // User-defined", .. written, .. generated >= 0 ? [""] : Array.Empty<string>()]);
        }

        int Comment(string text) => Lines.FindIndex(globals, GlobalsEnd - globals, line => line.Trim() == text);
    }

    private static int KindOf(string line) =>
        VariableKind().Match(line) is { Success: true } match ? Array.IndexOf(VariableKinds, match.Value) : -1;

    private int CallIn(LineRange body, string name) =>
        Lines.FindIndex(body.From, body.To - body.From, line => Content.Plain(line) == (Lua ? name + "()" : $"call{name}()"));

    // The comment that JASS has above the variables of a kind.
    private static string CommentOf(int kind) => kind == VariableKinds.Length - 1 ? GroupsComment : "// Generated";

    private bool HasUnder(string comment) =>
        Lines.Take(GlobalsEnd).Any(line => KindOf(line) is >= 0 and var kind && CommentOf(kind) == comment);

    private int PlaceOf(string kind)
    {
        var rank = Array.IndexOf(VariableKinds, kind);
        var generated = Enumerable.Range(0, GlobalsEnd).Where(at => KindOf(Lines[at]) >= 0).ToList();
        var later = generated.FindIndex(at => KindOf(Lines[at]) > rank);
        if (later < 0)
        {
            return generated.Count > 0 ? generated[^1] + 1 : GlobalsEnd;
        }

        // The random groups have a comment above them, and a blank line above that.
        var place = generated[later];
        return !Lua && Lines[place - 1].Trim() == GroupsComment ? Lines.FindLastIndex(place - 2, line => line.Length > 0) + 1 : place;
    }

    private void InsertVariables(string kind, int place, IReadOnlyList<string> written)
    {
        var comment = CommentOf(Array.IndexOf(VariableKinds, kind));
        var commented = Lua || HasUnder(comment) || Lines.Take(GlobalsEnd).Any(line => line.Trim() == comment);
        Lines.InsertRange(place, written);
        if (!commented)
        {
            var first = Lines[place - 1] == "globals" && comment != GroupsComment;
            Lines.InsertRange(place, first ? ["    " + comment] : ["", "    " + comment]);
        }
    }

    private bool PutSection(Section section, IReadOnlyList<string> written)
    {
        var parts = Parts();
        if (!parts.Any(part => part.Section >= Section.Triggers))
        {
            return false;
        }

        foreach (var (each, at) in parts)
        {
            if (each != section)
            {
                continue;
            }

            if (written.Count == 0)
            {
                Lines.RemoveRange(at.From, at.To - at.From);
            }
            else
            {
                var body = Math.Min(at.From + BannerLines, at.To);
                Lines.RemoveRange(body, at.To - body);
                Lines.InsertRange(body, written);
            }

            return true;
        }

        if (written.Count > 0)
        {
            // Before the first part after it. The map's own script ends the parts that make things.
            var next = parts.Where((part, i) => part.Section > section || (i > 0 && part.Section == Section.CustomScript)).First().At.From;
            Lines.InsertRange(next, [.. Banner(section), "", .. written]);
        }

        return true;
    }

    private static IReadOnlyList<string> Banner(Section section) => [Rule, "//*", TitleStart + Sections.Title(section), "//*", Rule];

    private (LineRange Items, LineRange Triggers)? JassTriggerPlaces()
    {
        // A map without triggers has no such part.
        var parts = Parts().ToList();
        var next = parts.FindIndex(part => part.Section >= Section.Triggers);
        if (next < 1 || parts[0].Section != Section.CustomScript)
        {
            return null;
        }

        // A trigger's own text may have a banner like World Editor's: the triggers end only after the function that starts them.
        var (from, to) = (parts[next].At.From, parts[next].At.From);
        var start = Lines.IndexOf(StartsTriggers, from);
        if (parts[next].Section == Section.Triggers)
        {
            to = parts.Select(part => part.At.From).FirstOrDefault(each => each > Math.Max(start, from));
        }
        else if (start >= 0)
        {
            return null;
        }

        var items = parts[0].At with { From = parts[0].At.From + BannerLines - 1 };
        var own = parts.FindLastIndex(next, part => part.Section == Section.CustomScript);
        return to == 0 ? null : (items, new LineRange(own > 0 ? parts[own].At.From : from, to));
    }

    private (LineRange Items, LineRange Triggers)? LuaTriggerPlaces()
    {
        var main = StartOf("main");
        if (Function("InitGlobals") is not { } initGlobals || initGlobals.To > main)
        {
            return null;
        }

        // World Editor has the functions that come after the triggers right before main. With all of them before the functions
        // that make things instead, as the editor before this one wrote a map's first thing for a while, they would be taken
        // for custom script items here, and lost.
        var after = AfterTriggers(main);
        var things = ThingFunctions().FindAll(function => function.At.From >= initGlobals.To);
        if (things.Count > 0 && after == main && Enumerable.Range(0, things[0].At.From).Any(IsAfterTriggers))
        {
            return null;
        }

        // The triggers end with the last function that starts them, or, with none, where the functions after them start.
        var items = After(initGlobals.From);
        var from = things.Count > 0 ? things[^1].At.To : items;
        var starts = Enumerable.Range(from, Math.Max(main - from, 0)).LastOrDefault(at => SectionAt(at) == Section.Triggers, -1);
        var end = starts >= 0 ? After(starts) : after;
        return end < from ? null : (new LineRange(items, things.Count > 0 ? things[0].At.From : from), new LineRange(from, end));
    }

    // The first of the functions World Editor has right before main, for upgrades, techs and players; main when it has none.
    private int AfterTriggers(int main)
    {
        var first = main;
        while (true)
        {
            var end = Lines.FindLastIndex(first - 1, line => line.Length > 0);
            var from = end < 0 ? -1 : Lines.FindLastIndex(end, IsFunction);
            if (from < 0 || !IsAfterTriggers(from) || EndOf(from) != end)
            {
                return first;
            }

            first = from;
        }
    }

    private bool IsAfterTriggers(int line) => SectionAt(line) is > Section.Triggers;

    // World Editor's functions that make things in a Lua map's script, each from its first line to the blank line after its
    // end.
    private List<(Section Section, LineRange At)> ThingFunctions()
    {
        var functions = new List<(Section Section, LineRange At)>();
        var main = StartOf("main");
        for (var i = 0; i < main; i++)
        {
            if (SectionAt(i) is { } section && Sections.MakesThings(section))
            {
                var to = After(i);
                functions.Add((section, new LineRange(i, to)));
                i = to - 1;
            }
        }

        return functions;
    }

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

    // A part where it is; a new one before the first function of a part after it, else after the last of a part before it.
    // The map's first goes right after InitGlobals, and nothing of World Editor's may come between: a save of the triggers
    // takes what stands there for custom script items, and writes only those again.
    private bool PutFunctions(Section section, IReadOnlyList<string> written)
    {
        var functions = ThingFunctions();
        var have = functions.FindAll(function => function.Section == section);
        if (have.Count > 0)
        {
            var (from, to) = (have.Min(function => function.At.From), have.Max(function => function.At.To));
            Lines.RemoveRange(from, to - from);
            Lines.InsertRange(from, written);
            return true;
        }

        if (written.Count == 0)
        {
            return true;
        }

        var main = StartOf("main");
        if (main < 0)
        {
            return false;
        }

        // A script with no InitGlobals has the first before main: a save of the triggers leaves such a script as it is.
        var next = functions.FindIndex(function => function.Section > section);
        var previous = functions.FindLastIndex(function => function.Section < section);
        var initGlobals = Lines.IndexOf("function InitGlobals()", 0, main);
        Lines.InsertRange(
            next >= 0 ? functions[next].At.From
            : previous >= 0 ? functions[previous].At.To
            : initGlobals >= 0 ? After(initGlobals)
            : main,
            written);
        return true;
    }
}
