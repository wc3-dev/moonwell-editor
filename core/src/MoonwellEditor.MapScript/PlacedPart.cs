using System.Globalization;
using System.Text.RegularExpressions;
using War3Net.CodeAnalysis;

namespace MoonwellEditor.MapScript;

/// <summary>
/// What World Editor writes for one part, or what a script has of it: the lines under its banners (in Lua, its functions),
/// its variables' lines in the globals, <c>main</c>'s calls of its functions, and its own lines in <c>main</c> or
/// <c>config</c>. A piece without lines is not there.
/// </summary>
internal sealed partial class Content
{
    private readonly Dictionary<Section, IReadOnlyList<string>> _sections = [];

    public IReadOnlyDictionary<Section, IReadOnlyList<string>> Sections => _sections;

    public IReadOnlyList<string> Variables { get; set; } = [];

    public IReadOnlyList<string> Calls { get; init; } = [];

    public IReadOnlyList<string> Lines { get; init; } = [];

    /// <summary>Every line of it.</summary>
    public IEnumerable<string> All => _sections.Values.SelectMany(lines => lines).Concat(Variables).Concat(Calls).Concat(Lines);

    /// <summary>The lines that declare something: its variables, and its functions' first lines.</summary>
    public IEnumerable<string> Declarations => Variables.Concat(_sections.Values.SelectMany(lines => lines).Where(Script.IsFunction));

    /// <summary>Whether it has anything.</summary>
    public bool Any => All.Any();

    /// <summary>Adds a section's lines, when it has any.</summary>
    public Content With(Section section, IReadOnlyList<string> lines)
    {
        if (lines.Count > 0)
        {
            _sections[section] = lines;
        }

        return this;
    }

    /// <summary>Whether another content says the same, however its lines are spaced and set apart.</summary>
    public bool Same(Content other) => Difference(other) == null;

    /// <summary>Where another content first says something else, for a test to show; null when it says the same.</summary>
    public string? Difference(Content other)
    {
        foreach (var section in _sections.Keys.Union(other._sections.Keys))
        {
            if (Difference(section.ToString(), _sections.GetValueOrDefault(section) ?? [], other._sections.GetValueOrDefault(section) ?? []) is { } found)
            {
                return found;
            }
        }

        return Difference(nameof(Variables), Variables, other.Variables)
            ?? Difference(nameof(Calls), Calls, other.Calls)
            ?? Difference(nameof(Lines), Lines, other.Lines);
    }

    /// <summary>
    /// A line without the spaces outside its strings, which change nothing in it: World Editor's versions, and the JassHelper it
    /// can send a script through, each have their own.
    /// </summary>
    public static string Plain(string line) => Space().Replace(line, "${string}");

    private static string? Difference(string piece, IReadOnlyList<string> one, IReadOnlyList<string> other)
    {
        var left = Normal(one);
        var right = Normal(other);
        for (var i = 0; i < Math.Max(left.Count, right.Count); i++)
        {
            var (a, b) = (i < left.Count ? left[i] : "<none>", i < right.Count ? right[i] : "<none>");
            if (a != b && !SameButForAngles(a, b))
            {
                return $"{piece} line {i}: [{a}] [{b}]";
            }
        }

        return null;
    }

    private static List<string> Normal(IReadOnlyList<string> lines) => [.. lines.Select(Plain).Where(line => line.Length > 0)];

    // World Editor before 1.31 has another last digit in one angle of a hundred.
    private static bool SameButForAngles(string one, string other) =>
        Angle().Replace(one, "#") == Angle().Replace(other, "#")
        && Angle().Matches(one).Zip(Angle().Matches(other)).All(pair => Math.Abs(Number(pair.First) - Number(pair.Second)) <= 0.001m);

    private static decimal Number(Match match) => decimal.Parse(match.ValueSpan, CultureInfo.InvariantCulture);

    [GeneratedRegex(@"-?\d+\.\d{3}(?!\d)")]
    private static partial Regex Angle();

    [GeneratedRegex(@"(?<string>""(?:[^""\\]|\\.)*"")|\s+")]
    private static partial Regex Space();
}

/// <summary>
/// A part of the script World Editor makes from the map's files, each written or left alone as a whole. The functions follow
/// War3Net's <c>MapScriptBuilder</c> (MIT), with what World Editor does differently, checked against every map of the install.
/// </summary>
internal abstract class PlacedPart
{
    /// <summary>The parts, in the order they are written.</summary>
    public static IReadOnlyList<PlacedPart> All { get; } =
    [
        new RandomGroupsPart(), new ItemTablesPart(), new SoundsPart(), new UnitsPart(), new DestructablesPart(), new RegionsPart(),
        new CamerasPart(), new CameraBoundsPart(), new StartLocationsPart(), new SurroundingsPart(),
    ];

    /// <summary>What a note to the user calls it.</summary>
    public abstract string Title { get; }

    /// <summary>The map's files it is made from.</summary>
    public abstract IReadOnlyList<string> Files { get; }

    /// <summary>Its sections of the script.</summary>
    protected virtual IReadOnlyList<Section> Sections => [];

    /// <summary>The functions <c>main</c> calls when it has them.</summary>
    protected virtual IReadOnlyList<string> Calls => [];

    /// <summary>How its variables' names start; null when it declares none.</summary>
    protected virtual string? Kind => null;

    /// <summary>The function its own lines are in, <c>main</c> or <c>config</c>, and the natives they call; null for none.</summary>
    protected virtual (string Function, IReadOnlyList<string> Natives)? Natives => null;

    /// <summary>What World Editor writes for the files; nothing when they make nothing.</summary>
    /// <param name="files">The files.</param>
    /// <param name="names">The placed things that have a variable.</param>
    public abstract Content Write(PlacedFiles files, IReadOnlySet<string> names);

    /// <summary>Whether it can be another one once a save has changed some files, by their names.</summary>
    public virtual bool IsMadeFrom(IReadOnlySet<string> changed) => Files.Any(changed.Contains);

    /// <summary>Whether it makes a placed thing, by the thing's name, and so changes once a trigger names that.</summary>
    public virtual bool Makes(string name) => false;

    /// <summary>The placed things a script's own lines of it make into variables, out of all that the script sets one for.</summary>
    public virtual IReadOnlySet<string> NamesIn(Script script, IReadOnlySet<string> set) => set;

    /// <summary>
    /// Whether the user hears that a script does not have it as World Editor writes it, even when nothing in the script would
    /// change for these files.
    /// </summary>
    public virtual bool AlwaysFollows(IReadOnlySet<string> changed) => false;

    /// <summary>What a script has of it.</summary>
    public virtual Content Cut(Script script)
    {
        var content = new Content
        {
            Variables = Kind is { } kind ? [.. script.Variables(kind).Select(at => script.Lines[at])] : [],
            Calls = [.. Calls.Where(script.MainCalls)],
            Lines = Natives is var (function, natives) ? [.. script.CallsIn(function, natives).Select(at => script.Lines[at])] : [],
        };
        foreach (var section in Sections)
        {
            content.With(section, script.Part(section));
        }

        return content;
    }

    /// <summary>
    /// Puts a content in the place of what a script has of it. False when the script is not laid out for it; it may then be
    /// changed in part.
    /// </summary>
    public bool Put(Script script, Content content) =>
        PutLines(script, content.Lines)
        && Calls.All(call => script.PutCall(call, content.Calls.Contains(call)))
        && (Kind is not { } kind || script.PutVariables(kind, content.Variables))
        && Sections.All(section => script.PutPart(section, content.Sections.GetValueOrDefault(section) ?? []));

    // Line for line: another number of them would need more of main or config than these lines.
    private bool PutLines(Script script, IReadOnlyList<string> written)
    {
        if (Natives is not var (function, natives))
        {
            return true;
        }

        var places = script.CallsIn(function, natives);
        if (places.Count != written.Count)
        {
            return false;
        }

        foreach (var (at, line) in places.Zip(written))
        {
            var old = script.Lines[at];
            if (Content.Plain(old) != Content.Plain(line))
            {
                script.Lines[at] = old[..(old.Length - old.TrimStart().Length)] + line.TrimStart();
            }
        }

        return true;
    }
}

/// <summary>Writes the script's lines, in JASS first and for a Lua map as World Editor's Lua of that.</summary>
internal static class ScriptLines
{
    /// <summary>The lines a writer is given.</summary>
    public static List<string> Of(Action<IndentedTextWriter> write)
    {
        using var text = new StringWriter { NewLine = "\n" };
        using var writer = new IndentedTextWriter(text);
        write(writer);
        writer.Flush();
        var lines = text.ToString().Split('\n').ToList();
        if (lines[^1].Length == 0)
        {
            lines.RemoveAt(lines.Count - 1);
        }

        return lines;
    }

    /// <summary>A section's functions, each with a blank line after it, in the map's language.</summary>
    public static List<string> Functions(PlacedFiles files, Action<IndentedTextWriter> write)
    {
        var lines = Of(write);
        return files.Lua ? Blanks(new JassToLua(ScriptTypes.Read()).Lines(lines)) : lines;
    }

    /// <summary>The declarations of variables without a value, in the map's language.</summary>
    public static List<string> Variables(PlacedFiles files, string type, IEnumerable<string> names) =>
        [.. names.Select(name => files.Lua ? $"{name} = nil" : $"    {type,-23} {name,-26} = null")];

    // World Editor's Lua keeps one blank line in a function, after its locals, and one after each function.
    private static List<string> Blanks(List<string> lines)
    {
        var kept = new List<string>();
        var depth = 0;
        var blank = false;
        foreach (var line in lines)
        {
            var text = line.Trim();
            if (text.Length == 0)
            {
                if (depth > 0 && !blank)
                {
                    kept.Add("");
                    blank = true;
                }

                continue;
            }

            kept.Add(line);
            if (Script.IsFunction(text))
            {
                (depth, blank) = (1, false);
            }
            else if (Script.OpensBlock(text))
            {
                depth++;
            }
            else if (text == "end" && --depth == 0)
            {
                kept.Add("");
            }
        }

        return kept;
    }
}
