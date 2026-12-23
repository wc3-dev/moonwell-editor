using System.Text.RegularExpressions;

namespace MoonwellEditor.Triggers;

// Where each part is in the script, and putting a part's lines there. A part's content is its pieces by name: each
// banner's title (the functions under it), its variables' lines in the globals, the calls in main, and its own lines in
// main or config (SetCameraBounds, DefineStartLocation).
public sealed partial class PlacedScript
{
    private const string GlobalsPiece = "globals";
    private const string CallsPiece = "calls";
    private const string LinesPiece = "lines";

    // World Editor's banners from the custom script code to the triggers, in its order.
    private static readonly string[] Order =
    [
        "Custom Script Code", "Random Groups", "Map Item Tables", "Unit Item Tables", "Destructable Item Tables",
        "Sound Assets", "Sounds", "Destructable Objects", "Items", "Unit Creation", "Regions", "Cameras", "Triggers",
    ];

    // main's calls around the parts', in World Editor's order.
    private static readonly string[] CallOrder =
    [
        "InitSounds", "CreateRegions", "CreateCameras", "InitUpgrades", "InitTechTree", "CreateAllDestructables",
        "CreateAllItems", "InitRandomGroups", "CreateAllUnits", "InitBlizzard",
    ];

    // The order World Editor declares its generated variables in.
    private static readonly string[] VariableKinds =
        ["gg_rct_", "gg_cam_", "gg_snd_", "gg_trg_", "gg_unit_", "gg_item_", "gg_dest_", "gg_rg_"];

    /// <summary>
    /// World Editor's functions for the map's things, in a Lua map's script: the one list of them. A save of the
    /// triggers (<see cref="TriggerScript"/>) takes what is before the first and after the last of them for the map's
    /// own code and the triggers, and writes that again, so a function missing here can be lost.
    /// </summary>
    [GeneratedRegex(@"^function (InitRandomGroups|ItemTable\d+_DropItems|Unit\d+_DropItems|Doodad\d+_DropItems|Destructable\d+_DropItems|InitSounds|CreateAllDestructables|CreateAllItems|CreateRegions|CreateCameras|CreateBuildingsForPlayer\d+|CreateUnitsForPlayer\d+|CreateNeutralHostileBuildings|CreateNeutralHostile|CreateNeutralPassiveBuildings|CreateNeutralPassive|CreatePlayerBuildings|CreatePlayerUnits|CreateNeutralUnits|CreateAllUnits)\(\)$")]
    internal static partial Regex LuaFunction();

    [GeneratedRegex(@"\bgg_[a-z]+_")]
    private static partial Regex VariableKind();

    // A part's pieces; a piece with no lines is left out.
    private sealed class Content : Dictionary<string, List<string>>
    {
        public Content()
            : base(StringComparer.Ordinal)
        {
        }

        public void Set(string piece, IEnumerable<string> lines)
        {
            var list = lines.ToList();
            if (list.Count > 0)
            {
                this[piece] = list;
            }
        }
    }

    // The part as the script has it now.
    private static Content Cut(PartLayout layout, List<string> lines, bool lua)
    {
        var content = new Content();
        if (lua)
        {
            var functions = LuaFunctions(lines);
            foreach (var title in layout.Titles)
            {
                if (functions.Where(function => function.Title == title).ToList() is [_, ..] found)
                {
                    var from = found.Min(function => function.From);
                    content.Set(title, lines.GetRange(from, found.Max(function => function.To) - from));
                }
            }
        }
        else
        {
            var banners = Banners(lines);
            for (var i = 0; i < banners.Count; i++)
            {
                if (layout.Titles.Contains(banners[i].Title))
                {
                    // A part starts with its banner and a blank line.
                    var start = banners[i].At + 6;
                    var end = i + 1 < banners.Count ? banners[i + 1].At : lines.Count;
                    content.Set(banners[i].Title, lines.GetRange(start, end - start));
                }
            }
        }

        if (layout.Variables is { } prefix)
        {
            content.Set(GlobalsPiece, VariableLines(lines, prefix, lua).Select(at => lines[at]));
        }

        if (layout.Calls.Length > 0 && Body(lines, "main", lua) is var (main, close))
        {
            content.Set(CallsPiece, layout.Calls.Where(call => CallAt(lines, main, close, call, lua) >= 0));
        }

        content.Set(LinesPiece, LinePlaces(layout.Part, lines, lua).Select(at => lines[at]));
        return content;
    }

    // Puts the part's content in the place of what the script has; false when the script is not laid out for it.
    private static bool Put(List<string> lines, PartLayout layout, Content content, bool lua)
    {
        if (layout.Part is PlacedPart.CameraBounds or PlacedPart.StartLocations or PlacedPart.Surroundings)
        {
            return PutLines(lines, layout.Part, content.GetValueOrDefault(LinesPiece) ?? [], lua);
        }

        if (layout.Calls.Length > 0 && !PutCalls(lines, layout.Calls, content.GetValueOrDefault(CallsPiece) ?? [], lua))
        {
            return false;
        }

        if (layout.Variables is { } prefix && !PutVariables(lines, prefix, content.GetValueOrDefault(GlobalsPiece) ?? [], lua))
        {
            return false;
        }

        return lua ? PutLuaFunctions(lines, layout.Titles, content) : PutSections(lines, layout.Titles, content);
    }

    // World Editor's versions space parentheses differently, which does not change the code; its columns of globals too.
    private static string Normal(string piece, List<string> lines)
    {
        // Some community maps' Lua has its functions indented; the parts written come out as World Editor's do now.
        var text = string.Join("\n", lines.Select(line => line.Trim()));
        if (piece == GlobalsPiece)
        {
            text = Regex.Replace(text, "[ ]+", " ");
        }

        return Regex.Replace(Regex.Replace(text, @"\([ ]+", "("), @"[ ]+\)", ")").Trim();
    }

    private static bool Same(Content script, Content written) =>
        script.Count == written.Count
        && script.All(piece => written.TryGetValue(piece.Key, out var other) && Normal(piece.Key, piece.Value) == Normal(piece.Key, other));

    // World Editor's banners from the custom script code to the triggers: the title and the line of the banner's first.
    private static List<(string Title, int At)> Banners(List<string> lines)
    {
        var banners = new List<(string Title, int At)>();
        for (var i = 2; i + 2 < lines.Count; i++)
        {
            if (lines[i].StartsWith("//*  ", StringComparison.Ordinal)
                && lines[i - 2] == Banner && lines[i - 1] == "//*" && lines[i + 1] == "//*" && lines[i + 2] == Banner
                && Order.Contains(lines[i]["//*  ".Length..]))
            {
                banners.Add((lines[i]["//*  ".Length..], i - 2));
            }
        }

        // Older World Editors wrote the custom script banner twice, the code under the second, with the parts between.
        var custom = banners.FindIndex(banner => banner.Title == "Custom Script Code");
        return custom < 0 ? [] : banners[custom..];
    }

    private static bool PutSections(List<string> lines, string[] titles, Content content)
    {
        var banners = Banners(lines);
        if (banners.Count == 0 || banners[^1].Title != "Triggers")
        {
            return false;
        }

        foreach (var title in titles)
        {
            banners = Banners(lines);
            var at = banners.FindIndex(banner => banner.Title == title);
            var part = content.GetValueOrDefault(title);
            if (at >= 0)
            {
                // Where it is: an older World Editor wrote parts before a second custom script banner.
                var (from, to) = (banners[at].At, banners[at + 1].At);
                if (part == null)
                {
                    lines.RemoveRange(from, to - from);
                }
                else
                {
                    lines.RemoveRange(from + 6, to - from - 6);
                    lines.InsertRange(from + 6, part);
                }

                continue;
            }

            if (part == null)
            {
                continue;
            }

            // Before the first part after it, which in such a script includes the second custom script banner.
            var after = Order[(Array.IndexOf(Order, title) + 1)..];
            var next = banners.Skip(1).First(banner => after.Contains(banner.Title) || banner.Title == "Custom Script Code").At;
            lines.InsertRange(next, [Banner, "//*", "//*  " + title, "//*", Banner, "", .. part]);
        }

        return true;
    }

    // World Editor's functions for the map's things in a Lua map's script, each with its part's title, from its first
    // line to the line after its end and the blank line after that.
    // shortcut: a function of the map's own Lua named as one of World Editor's, at a line's start, is taken for World
    // Editor's; tell them apart by the map's custom script code if a map ever does that.
    private static List<(string Title, int From, int To)> LuaFunctions(List<string> lines)
    {
        var functions = new List<(string Title, int From, int To)>();
        var main = lines.IndexOf("function main()");
        for (var i = 0; i < main; i++)
        {
            var match = LuaFunction().Match(lines[i]);
            if (!match.Success)
            {
                continue;
            }

            var name = match.Groups[1].Value;
            var title = name switch
            {
                "InitRandomGroups" => "Random Groups",
                "InitSounds" => "Sounds",
                "CreateAllDestructables" => "Destructable Objects",
                "CreateAllItems" => "Items",
                "CreateRegions" => "Regions",
                "CreateCameras" => "Cameras",
                _ when name.StartsWith("ItemTable", StringComparison.Ordinal) => "Map Item Tables",
                _ when name.StartsWith("Unit", StringComparison.Ordinal) => "Unit Item Tables",
                _ when name.StartsWith("Destructable", StringComparison.Ordinal) || name.StartsWith("Doodad", StringComparison.Ordinal) => "Destructable Item Tables",
                _ => "Unit Creation",
            };
            var to = After(lines, i);
            functions.Add((title, i, to));
            i = to - 1;
        }

        return functions;
    }

    // The line that ends the Lua function that starts at a line: World Editor's has no indent, so its blocks are counted.
    private static int EndOf(List<string> lines, int function)
    {
        var depth = 0;
        for (var i = function; i < lines.Count; i++)
        {
            var line = lines[i].Trim();
            if (line.StartsWith("function ", StringComparison.Ordinal)
                || (line.StartsWith("if ", StringComparison.Ordinal) && line.EndsWith(" then", StringComparison.Ordinal))
                || line.EndsWith(" do", StringComparison.Ordinal))
            {
                depth++;
            }
            else if (line == "end" && --depth == 0)
            {
                return i;
            }
        }

        throw new InvalidOperationException("A function of the script does not end.");
    }

    // The line after a function's end and the blank line after that.
    private static int After(List<string> lines, int function)
    {
        var to = EndOf(lines, function) + 1;
        return to < lines.Count && lines[to].Length == 0 ? to + 1 : to;
    }

    // Each part where it is; a new one before the first function of a part after it, else after the last of a part before
    // it. The map's first goes right after InitGlobals, and nothing of World Editor's may come between: a save of the
    // triggers (TriggerScript.SpliceLua) takes what stands there for custom script items, and writes only those again.
    private static bool PutLuaFunctions(List<string> lines, string[] titles, Content content)
    {
        foreach (var title in titles)
        {
            var part = content.GetValueOrDefault(title) ?? [];
            var found = LuaFunctions(lines).Where(function => function.Title == title).ToList();
            if (found.Count > 0)
            {
                var from = found.Min(function => function.From);
                lines.RemoveRange(from, found.Max(function => function.To) - from);
                lines.InsertRange(from, part);
                continue;
            }

            if (part.Count == 0)
            {
                continue;
            }

            var functions = LuaFunctions(lines);
            var place = Array.IndexOf(Order, title);
            var next = functions.FindIndex(function => Array.IndexOf(Order, function.Title) > place);
            var previous = functions.FindLastIndex(function => Array.IndexOf(Order, function.Title) < place);
            var main = lines.IndexOf("function main()");
            if (main < 0)
            {
                return false;
            }

            // A script with no InitGlobals has the first before main: a save of the triggers leaves such a script as it is.
            var initGlobals = lines.IndexOf("function InitGlobals()", 0, main);
            lines.InsertRange(
                next >= 0 ? functions[next].From
                : previous >= 0 ? functions[previous].To
                : initGlobals >= 0 ? After(lines, initGlobals)
                : main,
                part);
        }

        return true;
    }

    // The function's first and last lines; null when the script has none.
    private static (int From, int To)? Body(List<string> lines, string name, bool lua)
    {
        var from = lines.IndexOf(lua ? $"function {name}()" : $"function {name} takes nothing returns nothing");
        var to = from < 0 ? -1 : lines.FindIndex(from, line => line == (lua ? "end" : "endfunction"));
        return to < 0 ? null : (from, to);
    }

    // World Editor's versions space a call's parentheses differently.
    private static string Spaceless(string line) => string.Concat(line.Where(each => !char.IsWhiteSpace(each)));

    private static int CallAt(List<string> lines, int main, int close, string name, bool lua) =>
        lines.FindIndex(main, close - main, line => Spaceless(line) == (lua ? name + "()" : $"call{name}()"));

    // main's calls of the part's functions, there only when wanted, each before the calls that come after it.
    private static bool PutCalls(List<string> lines, string[] calls, List<string> wanted, bool lua)
    {
        if (Body(lines, "main", lua) is not var (main, close) || CallAt(lines, main, close, "InitBlizzard", lua) < 0)
        {
            return false;
        }

        foreach (var name in calls.OrderByDescending(call => Array.IndexOf(CallOrder, call)))
        {
            var at = CallAt(lines, main, close, name, lua);
            if (at >= 0 && !wanted.Contains(name))
            {
                lines.RemoveAt(at);
                close--;
            }
            else if (at < 0 && wanted.Contains(name))
            {
                var next = CallOrder[(Array.IndexOf(CallOrder, name) + 1)..]
                    .Select(later => CallAt(lines, main, close, later, lua))
                    .First(found => found >= 0);
                var blizzard = lines[CallAt(lines, main, close, "InitBlizzard", lua)];
                lines.Insert(next, blizzard.Replace("InitBlizzard", name, StringComparison.Ordinal));
                close++;
            }
        }

        return true;
    }

    // Where the part's lines of main or config are.
    private static List<int> LinePlaces(PlacedPart part, List<string> lines, bool lua)
    {
        (string Function, string[] Natives) places = part switch
        {
            PlacedPart.CameraBounds => ("main", ["SetCameraBounds"]),
            PlacedPart.StartLocations => ("config", ["DefineStartLocation"]),
            PlacedPart.Surroundings => ("main", ["SetDayNightModels", "SetAmbientDaySound", "SetAmbientNightSound"]),
            _ => ("", []),
        };
        if (places.Function.Length == 0 || Body(lines, places.Function, lua) is not var (from, to))
        {
            return [];
        }

        var starts = places.Natives.Select(native => (lua ? "" : "call") + native + "(").ToList();
        return Enumerable.Range(from, to - from)
            .Where(at => starts.Exists(start => Spaceless(lines[at]).StartsWith(start, StringComparison.Ordinal)))
            .ToList();
    }

    // Line for line: a change in their number would need more of main or config than these lines.
    private static bool PutLines(List<string> lines, PlacedPart part, List<string> written, bool lua)
    {
        var places = LinePlaces(part, lines, lua);
        if (places.Count != written.Count)
        {
            return false;
        }

        for (var i = 0; i < places.Count; i++)
        {
            var old = lines[places[i]];
            if (Normal(LinesPiece, [old]) != Normal(LinesPiece, [written[i]]))
            {
                lines[places[i]] = old[..(old.Length - old.TrimStart().Length)] + written[i].TrimStart();
            }
        }

        return true;
    }

    // The line after the globals: JASS's endglobals, or a Lua script's first function, which is the script's first line
    // when it has no globals. 0 too when the script has neither.
    private static int GlobalsEnd(List<string> lines, bool lua)
    {
        var end = lua
            ? lines.FindIndex(line => line.StartsWith("function ", StringComparison.Ordinal))
            : lines.IndexOf("endglobals");
        return Math.Max(end, 0);
    }

    // The globals' lines that declare the variables whose names start with a prefix.
    private static List<int> VariableLines(List<string> lines, string prefix, bool lua)
    {
        var declaration = new Regex(lua
            ? $@"^{prefix}\w+ = "
            : $@"^\s*(?:rect|camerasetup|destructable|integer\s+array)\s+{prefix}\w+");
        return Enumerable.Range(0, GlobalsEnd(lines, lua)).Where(at => declaration.IsMatch(lines[at])).ToList();
    }

    // The variables where the script declares their kind; new ones by World Editor's order of kinds.
    private static bool PutVariables(List<string> lines, string prefix, List<string> written, bool lua)
    {
        if (lua
            ? !lines.Exists(line => line.StartsWith("function ", StringComparison.Ordinal))
            : lines.IndexOf("globals") < 0 || lines.IndexOf("endglobals") < 0)
        {
            return false;
        }

        var old = VariableLines(lines, prefix, lua);
        var place = old.Count > 0 ? old[0] : -1;
        foreach (var at in Enumerable.Reverse(old))
        {
            lines.RemoveAt(at);
        }

        var end = GlobalsEnd(lines, lua);
        if (written.Count > 0)
        {
            var rank = Array.IndexOf(VariableKinds, prefix);
            int Rank(int at) => VariableKind().Match(lines[at]) is { Success: true } match
                ? Array.IndexOf(VariableKinds, match.Value)
                : -1;
            var generated = Enumerable.Range(0, end).Where(at => Rank(at) >= 0).ToList();
            if (place < 0)
            {
                var later = generated.FindIndex(at => Rank(at) > rank);
                place = later >= 0 ? generated[later] : generated.Count > 0 ? generated[^1] + 1 : end;
            }

            lines.InsertRange(place, written);
            if (!lua && generated.Count == 0 && !lines.Take(end).Any(line => line.Trim() == "// Generated"))
            {
                var user = lines.Take(end).Any(line => line.Trim() == "// User-defined");
                lines.InsertRange(place, user ? ["", "    // Generated"] : ["    // Generated"]);
            }
        }
        else if (!lua && !lines.Take(end).Any(line => VariableKind().IsMatch(line)))
        {
            var comment = lines.FindIndex(0, end, line => line.Trim() == "// Generated");
            if (comment >= 0)
            {
                var blank = comment > 0 && lines[comment - 1].Length == 0 ? 1 : 0;
                lines.RemoveRange(comment - blank, blank + 1);
            }
        }

        return true;
    }

    // The lines of the custom script code and the triggers, which a save that writes the triggers replaces.
    private static HashSet<int> TriggerLines(List<string> lines, bool lua)
    {
        var skipped = new HashSet<int>();
        if (lua)
        {
            for (var i = 0; i < lines.Count; i++)
            {
                if (lines[i].StartsWith("function Trig_", StringComparison.Ordinal)
                    || lines[i].StartsWith("function InitTrig_", StringComparison.Ordinal))
                {
                    var to = EndOf(lines, i);
                    skipped.UnionWith(Enumerable.Range(i, to - i + 1));
                    i = to;
                }
            }

            return skipped;
        }

        var banners = Banners(lines);
        for (var i = 0; i < banners.Count; i++)
        {
            var to = banners[i].Title switch
            {
                "Custom Script Code" => i + 1 < banners.Count ? banners[i + 1].At : lines.Count,
                "Triggers" => Body(lines, "main", lua: false)?.From ?? lines.Count,
                _ => 0,
            };
            if (to > banners[i].At)
            {
                skipped.UnionWith(Enumerable.Range(banners[i].At, to - banners[i].At));
            }
        }

        return skipped;
    }
}
