namespace MoonwellEditor.MapScript;

/// <summary>Its parts, and putting others in their place.</summary>
internal sealed partial class Script
{
    // A banner's five lines and the blank one after them.
    private const int BannerLines = 6;

    /// <summary>
    /// World Editor's parts, in the script's order. In JASS a part goes from its banner to the next one, starting with the
    /// first custom script banner; before 1.31 World Editor wrote none for a map without own code. That banner is there twice
    /// when the map has a script of its own: the first has the custom script items, and the second that script, with the parts
    /// that make things between them. In Lua a part goes from its first function to the end of its last, and only the parts
    /// that make things and those between the triggers and <c>main</c> are found. Before 1.31 World Editor had no custom script
    /// items, and the banner of the map's own script came after the parts that make things: those are kept when none comes after it.
    /// </summary>
    public IReadOnlyList<(Section Section, LineRange At)> Parts()
    {
        if (Lua)
        {
            return [.. ThingFunctions().Concat(LaterFunctions()).GroupBy(function => function.Section).Select(part =>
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

        var own = Math.Max(banners.FindIndex(banner => banner.Section == Section.CustomScript), 0);
        if (!banners.Take(own).All(IsThing) || banners.Skip(own).Any(IsThing))
        {
            banners.RemoveRange(0, own);
        }

        return [.. banners.Select((banner, i) =>
            (banner.Section, new LineRange(banner.At, i + 1 < banners.Count ? banners[i + 1].At : Lines.Count)))];

        static bool IsThing((Section Section, int At) banner) => Sections.MakesThings(banner.Section);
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
    /// Puts <paramref name="written"/> in the place of a part: where the script has the part, else where World Editor would have it.
    /// With no lines the part goes. False when the script is not laid out as World Editor's.
    /// </summary>
    public bool PutPart(Section section, IReadOnlyList<string> written) =>
        Lua ? PutFunctions(section, written) : PutSection(section, written);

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

    // The functions between the triggers and main: those of the upgrades, the techtree and the players.
    private List<(Section Section, LineRange At)> LaterFunctions()
    {
        var functions = new List<(Section Section, LineRange At)>();
        if (StartOf("main") is >= 0 and var main)
        {
            for (var i = AfterTriggers(main); i < main; i++)
            {
                if (SectionAt(i) is { } section)
                {
                    var to = After(i);
                    functions.Add((section, new LineRange(i, to)));
                    i = to - 1;
                }
            }
        }

        return functions;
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
            var isThing = Sections.MakesThings(section);
            var next = parts.Where((part, i) => part.Section > section || (isThing && i > 0 && part.Section == Section.CustomScript)).First().At.From;
            Lines.InsertRange(next, [.. Banner(section), "", .. written]);
        }

        return true;
    }

    // A part where it is; a new one before the first function of a part after it, else after the last of a part before it.
    // The map's first goes right after InitGlobals, and nothing of World Editor's may come between: a save of the triggers
    // takes what stands there for custom script items, and writes only those again.
    private bool PutFunctions(Section section, IReadOnlyList<string> written)
    {
        var isThing = Sections.MakesThings(section);
        var functions = isThing ? ThingFunctions() : LaterFunctions();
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
        var initGlobals = isThing ? Lines.IndexOf("function InitGlobals()", 0, main) : -1;
        Lines.InsertRange(
            next >= 0 ? functions[next].At.From
            : previous >= 0 ? functions[previous].At.To
            : initGlobals >= 0 ? After(initGlobals)
            : main,
            written);
        return true;
    }

    private static IReadOnlyList<string> Banner(Section section) => [Rule, "//*", TitleStart + Sections.Title(section), "//*", Rule];
}
