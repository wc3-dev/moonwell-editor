using System.Text.RegularExpressions;

namespace MoonwellEditor.MapScript;

/// <summary>The triggers' code in it, and putting other code in its place.</summary>
internal sealed partial class Script
{
    private const string StartsTriggers = "function InitCustomTriggers takes nothing returns nothing";

    // World Editor's Lua declares the variables whose changes an event waits for in a call after its last function.
    private const string WatchedStart = "globals(function(_ENV)";
    private const string WatchedEnd = "end)";

    /// <summary>
    /// The lines a save of the triggers writes again. The custom script items come right after <c>InitGlobals</c>, and the
    /// map's own script after the functions that make things, with the triggers right behind it: those two are one range. Null
    /// when the script is not laid out as World Editor's. On a Lua map with no functions that make things nothing tells the
    /// ranges apart: the first is then empty, and the second has both.
    /// </summary>
    public (LineRange Items, LineRange Triggers)? TriggerPlaces() => _unclear ? null : Lua ? LuaTriggerPlaces() : JassTriggerPlaces();

    /// <summary>
    /// Puts the triggers' code in the place of what the script has of it. False, with the script half changed, when it is not
    /// laid out as World Editor's, or would keep something that JassHelper made of the triggers it had.
    /// </summary>
    public bool PutTriggers(TriggerCode code)
    {
        var functions = Functions();
        if (!Lua && !PutBackCalls())
        {
            return false;
        }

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

        Replace(triggers, TriggerLines(code));
        Replace(items, ItemLines(code));
        if (Function("InitGlobals") is { } initGlobals)
        {
            Replace(initGlobals, code.InitGlobals);
        }
        else if (variables)
        {
            Lines.InsertRange(GlobalsEnd + 1, ["", .. code.InitGlobals]);
        }

        if (!Lua)
        {
            PutNatives(code);
        }

        PutVariables("gg_trg_", code.TriggerVariables);
        if (Lua)
        {
            PutLuaUserVariables(code.Variables);
        }
        else
        {
            PutJassUserVariables(code.Variables);
        }

        // A line of main can call what was among the triggers, such as a library's function.
        return !functions.Except(Functions()).Intersect(Words(CodeAfterStart())).Any();
    }

    /// <summary>
    /// What stands where the triggers' code goes and is not of the triggers that the script has, as what was put there by hand: names of
    /// functions and variables, and lines of Lua outside functions. Code that goes there would take it away, unless it has the same itself.
    /// </summary>
    /// <param name="code">The code, with what is known of the triggers that the script has.</param>
    public IReadOnlyList<string> LostTo(TriggerCode code)
    {
        if (code.Known is not { } known || TriggerPlaces() is not var (items, triggers))
        {
            return [];
        }

        // World Editor calls the functions of a trigger by its name. The editor before this one wrote no u behind one that ends in a _.
        var names = (code.Before ?? new HashSet<string>()).Concat(Variables("gg_trg_").Select(at => NameIn(Lines[at])))
            .Select(name => name["gg_trg_".Length..])
            .SelectMany(name => name.EndsWith("_u", StringComparison.Ordinal) ? [name, name[..^1]] : new[] { name })
            .ToHashSet(StringComparer.Ordinal);
        List<string> typed =
            [.. known.Texts.SelectMany(LineEnds.LinesOf), .. code.Header, .. code.Scripts.SelectMany(item => item.Lines), .. code.Functions];
        var own = ScriptCode.FunctionsIn(typed, Lua);
        own.UnionWith(known.Functions);
        var plain = typed.Select(Content.Plain).ToHashSet(StringComparer.Ordinal);
        var variables = code.Variables.Concat(code.Watched).Select(line => UserVariable().Match(line).Value).Concat(known.Variables)
            .ToHashSet(StringComparer.Ordinal);
        var others = known.Whole
            ? Variables("udg_").Select(at => UserVariable().Match(Lines[at]).Value).Where(name => !variables.Contains(name)).ToList()
            : [];
        foreach (var range in new[] { items, triggers })
        {
            var inCode = ScriptCode.Of(Lines.GetRange(range.From, range.To - range.From), Lua).Split('\n');
            for (var i = range.From; i < range.To; i++)
            {
                if (FunctionIn(inCode[i - range.From]) is { } function)
                {
                    if (!own.Contains(function) && !IsMade(function))
                    {
                        others.Add(function);
                    }

                    i = Math.Max(EndOf(i), i);
                }
                else if (Lua && known.Whole && inCode[i - range.From].Trim().Length > 0 && !plain.Contains(Content.Plain(Lines[i])))
                {
                    others.Add(Lines[i].Trim());
                }
            }
        }

        return others;

        bool IsMade(string function)
        {
            if (function is "InitCustomTriggers" or "RunInitializationTriggers")
            {
                return true;
            }

            if (function.StartsWith("InitTrig_", StringComparison.Ordinal))
            {
                return names.Contains(function["InitTrig_".Length..]);
            }

            // Trig_Start_Func001C: a trigger's name can have a _ in it.
            const string Of = "Trig_";
            return function.StartsWith(Of, StringComparison.Ordinal)
                && Enumerable.Range(Of.Length, function.Length - Of.Length).Any(at => function[at] == '_' && names.Contains(function[Of.Length..at]));
        }
    }

    [GeneratedRegex(@"(?<!\w)udg_\w+")]
    private static partial Regex UserVariable();

    // What JassHelper's optimizer wrote in the place of a call of a function with one line.
    [GeneratedRegex(@"//\s*INLINED!!\s*$")]
    private static partial Regex Inlined();

    [GeneratedRegex(@"\w+")]
    private static partial Regex Word();

    private static HashSet<string> Words(string text) => Word().Matches(text).Select(match => match.Value).ToHashSet(StringComparer.Ordinal);

    // The names of the functions it has.
    private HashSet<string> Functions() => Lines.Select(FunctionIn).OfType<string>().ToHashSet(StringComparer.Ordinal);

    // The lines of main after the call that every script has: World Editor starts the triggers there.
    private LineRange? AfterStart() =>
        Function("main") is { } main && CallIn(main, Always) is var always and >= 0 ? new LineRange(always + 1, main.To) : null;

    private string CodeAfterStart() => AfterStart() is var (from, to) ? string.Join('\n', Lines.GetRange(from, to - from)) : "";

    // Takes what JassHelper wrote in the place of World Editor's calls out of main, so that those can be put there again. False when the
    // script has code before its first part: that is what JassHelper made of a library, and it is called from everywhere.
    private bool PutBackCalls()
    {
        var first = Parts() is [var (_, part), ..] ? part.From : Lines.Count;
        if (Enumerable.Range(GlobalsEnd, Math.Max(first - GlobalsEnd, 0)).Any(at => FunctionIn(Lines[at]) is { } name && name != "InitGlobals"))
        {
            return false;
        }

        if (AfterStart() is var (from, to))
        {
            for (var at = to - 1; at >= from; at--)
            {
                if (Inlined().IsMatch(Lines[at]))
                {
                    Lines.RemoveAt(at);
                }
            }
        }

        return true;
    }

    // The map's own script, with the triggers right behind it.
    private IReadOnlyList<string> TriggerLines(TriggerCode code)
    {
        if (Lua)
        {
            return [.. code.Header, .. code.Functions];
        }

        IReadOnlyList<string> header = code.Header.Count > 0 ? [.. Banner(Section.CustomScript), .. code.Header] : [];
        return code.Functions.Count > 0 ? [.. header, .. Banner(Section.Triggers), "", .. code.Functions] : header;
    }

    // The custom script items.
    private IReadOnlyList<string> ItemLines(TriggerCode code) => Lua
        ? [.. code.Scripts.SelectMany(item => item.Lines)]
        : [.. code.Scripts.SelectMany(item => (IEnumerable<string>)[Rule, TitleStart + item.Name, .. item.Lines]), ""];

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
        var main = StartOf("main");
        return to == 0 || main < to ? null : (items, new LineRange(own > 0 ? parts[own].At.From : from, to));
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
        return end < from || (Function("config") is { } config && config.From < end)
            ? null
            : (new LineRange(items, things.Count > 0 ? things[0].At.From : from), new LineRange(from, end));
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

    // JASS has natives before its functions. Those of the user's code are written again; one that only the script has stays.
    private void PutNatives(TriggerCode code)
    {
        var names = code.Natives.Concat(code.Known?.Texts.SelectMany(LineEnds.LinesOf) ?? []).Select(JassNatives.NameIn).ToHashSet(StringComparer.Ordinal);
        var from = GlobalsEnd + 1;
        for (var at = Lines.FindIndex(from, IsFunction) - 1; at >= from; at--)
        {
            if (JassNatives.NameIn(Lines[at]) is { } name && names.Contains(name))
            {
                Lines.RemoveAt(at);
            }
        }

        Lines.InsertRange(from, code.Natives);
    }

    // The user's variables come first in the globals.
    private void PutLuaUserVariables(IReadOnlyList<string> written)
    {
        var old = Variables("udg_");
        foreach (var at in old.Reverse())
        {
            Lines.RemoveAt(at);
        }

        Lines.InsertRange(old.Count > 0 ? old[0] : 0, written);
    }

    // In JASS they have a comment of their own.
    private void PutJassUserVariables(IReadOnlyList<string> written)
    {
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
}
