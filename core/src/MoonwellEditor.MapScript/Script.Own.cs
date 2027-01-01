namespace MoonwellEditor.MapScript;

/// <summary>Telling the user's own code in it from World Editor's parts.</summary>
internal sealed partial class Script
{
    private const string HeadingStart = "//*";

    // The functions that main calls to make the map's things: World Editor has none that it does not call.
    private static readonly string[] CalledByMain =
        ["InitSounds", "CreateRegions", "CreateCameras", "InitRandomGroups", "CreateAllDestructables", "CreateAllItems", "CreateAllUnits"];

    /// <summary>
    /// The functions that it has and some lines do not, and then the lines of the others that are not among those. What it declares in its
    /// globals is not code, nor are comments.
    /// </summary>
    public IReadOnlyList<string> NotIn(IEnumerable<string> lines)
    {
        var there = Content.Among([.. lines, WatchedStart, WatchedEnd, .. CallOrder.Select(name => Lua ? $"{name}()" : $"call {name}()")]);
        var code = ScriptCode.Of(Lines, Lua).Split('\n');
        var (functions, others) = (new List<string>(), new List<string>());
        for (var i = Lua ? 0 : GlobalsEnd + 1; i < Lines.Count; i++)
        {
            if (code[i].Trim().Length == 0 || there(Lines[i]) || (Lua && i < GlobalsEnd && NameIn(Lines[i]).Length > 0))
            {
                continue;
            }

            if (FunctionIn(code[i]) is { } function)
            {
                functions.Add(function);
                i = Math.Max(EndOf(i), i);
            }
            else
            {
                others.Add(Lines[i].Trim());
            }
        }

        return [.. functions, .. others];
    }

    // What of the user's own has a line like those that World Editor's parts are told by: the texts that are known, whole, and what
    // the script itself shows to be none of World Editor's.
    private static IReadOnlyList<(IReadOnlyList<string> Text, int At)> OwnIn(
        IReadOnlyList<string> lines, bool lua, IEnumerable<string> own, bool older)
    {
        var known = new List<(IReadOnlyList<string> Text, int At)>();
        var headings = new HashSet<Section>();
        foreach (var code in own.SelectMany(each => InScript(LineEnds.LinesOf(each), lua)))
        {
            var from = Math.Max(code.FindIndex(line => line.Length > 0), 0);
            var text = code.GetRange(from, code.FindLastIndex(line => line.Length > 0) + 1 - from);
            var places = Enumerable.Range(0, text.Count).Where(at => SectionOf(text[at], lua) != null).ToList();

            // One that is a heading and nothing else says the same as World Editor's own.
            if (!lua && text.TrueForAll(line => line.Trim() is "" || line.TrimStart().StartsWith(HeadingStart, StringComparison.Ordinal))
                && !places.Exists(at => SectionOf(text[at], lua) == Section.CustomScript))
            {
                headings.UnionWith(places.Select(at => SectionOf(text[at], lua)!.Value));
            }
            else
            {
                known.AddRange(places.Select(at => ((IReadOnlyList<string>)text, at)));
            }
        }

        return
        [
            .. known,
            .. lua ? older ? OlderLua(lines) : []
                : older || headings.Count > 0 ? OtherHeadings(lines, section => older || headings.Contains(section)) : [],
        ];
    }

    // The ways a script can have a text of the user's: as it is typed, and in JASS with its natives where the game wants them.
    private static IEnumerable<List<string>> InScript(List<string> code, bool lua) =>
        !lua && code.Exists(line => JassNatives.NameIn(line) != null) ? [code, [.. JassNatives.Without(code)]] : [code];

    // The headings of some parts that have none of World Editor's code below them, each with what is there instead.
    private static IEnumerable<(IReadOnlyList<string> Text, int At)> OtherHeadings(IReadOnlyList<string> lines, Predicate<Section> wanted)
    {
        for (var i = 0; i < lines.Count; i++)
        {
            // Nothing tells whose a heading of custom scripts is.
            if (SectionOf(lines[i], lua: false) is { } section && section != Section.CustomScript && wanted(section))
            {
                var next = i + 1;
                while (next < lines.Count && next <= i + 2 && lines[next].StartsWith(HeadingStart, StringComparison.Ordinal))
                {
                    next++;
                }

                while (next < lines.Count && (lines[next].Trim().Length == 0 || lines[next].StartsWith("//=", StringComparison.Ordinal)))
                {
                    next++;
                }

                if (next == lines.Count || !(section == Section.Triggers
                    ? lines[next].StartsWith("// Trigger: ", StringComparison.Ordinal)
                    : IsOf(FunctionBelow(next), section)))
                {
                    yield return ([.. lines.Skip(i).Take(next + 1 - i)], 0);
                }
            }
        }

        bool IsOf(string? function, Section section) => function != null && Sections.OfFunction(function) == section;

        // Above some functions there is a comment.
        string? FunctionBelow(int line)
        {
            while (line < lines.Count && !lines[line].StartsWith(HeadingStart, StringComparison.Ordinal)
                && (lines[line].Trim().Length == 0 || lines[line].StartsWith("//", StringComparison.Ordinal)))
            {
                line++;
            }

            return line < lines.Count ? FunctionIn(lines[line]) : null;
        }
    }

    // Whether a function that main calls is there twice: one of the two is the user's then.
    private static bool HasTwins(IReadOnlyList<string> lines)
    {
        var code = ScriptCode.Of(lines, lua: true).Split('\n').ToLookup(line => line.TrimEnd());
        return CalledByMain.Any(name => code[$"function {name}()"].Count() > 1);
    }

    // The functions that are called like World Editor's and are none: in a comment, before the last main or config, and those that main
    // would call, and does not.
    private static IEnumerable<(IReadOnlyList<string> Text, int At)> OlderLua(IReadOnlyList<string> lines)
    {
        var code = ScriptCode.Of(lines, lua: true).Split('\n');
        var main = Last("main");
        var called = main < 0 ? "" : string.Join('\n', code.Skip(main).Take(Math.Max(LuaBlocks.EndOf(lines, main) + 1 - main, 0)));
        for (var i = 0; i < lines.Count; i++)
        {
            if (LuaFunction().Match(lines[i]) is not { Success: true } match || SectionOf(lines[i], lua: true) == null)
            {
                continue;
            }

            var name = match.Groups[1].Value;
            if (code[i].Trim() != lines[i])
            {
                var from = Math.Max(i - 1, 0);
                yield return ([.. lines.Skip(from).Take(i + 2 - from)], i - from);
            }
            else if (name is "main" or "config" ? Last(name) != i
                : CalledByMain.Contains(name) && !called.Contains(name + "()", StringComparison.Ordinal))
            {
                yield return ([.. lines.Skip(i).Take(Math.Max(LuaBlocks.EndOf(lines, i) + 1 - i, 1))], 0);
            }
        }

        int Last(string name) => Array.FindLastIndex(code, line => line.TrimEnd() == $"function {name}()");
    }
}
