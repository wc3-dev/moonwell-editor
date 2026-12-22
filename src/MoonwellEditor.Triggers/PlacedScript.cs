using System.Text.RegularExpressions;
using MoonwellEditor.Files;
using War3Net.Build;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Build.Widget;
using War3Net.CodeAnalysis;

namespace MoonwellEditor.Triggers;

/// <summary>A part of the script World Editor makes from the map's files, each written or left alone as a whole.</summary>
public enum PlacedPart
{
    /// <summary>The random groups of <c>war3map.w3i</c>: their arrays, <c>InitRandomGroups</c> and its call.</summary>
    RandomGroups,

    /// <summary>The item tables of <c>war3map.w3i</c>.</summary>
    ItemTables,

    /// <summary>The placed units and items: the Unit Item Tables, Items and Unit Creation parts and main's calls.</summary>
    Units,

    /// <summary>The destructables the script makes: their variables, item tables and <c>CreateAllDestructables</c>.</summary>
    Destructables,

    /// <summary>The regions: their variables, <c>CreateRegions</c> and its call.</summary>
    Regions,

    /// <summary>The cameras: their variables, <c>CreateCameras</c> and its call.</summary>
    Cameras,

    /// <summary>main's <c>SetCameraBounds</c>.</summary>
    CameraBounds,

    /// <summary>config's <c>DefineStartLocation</c> lines.</summary>
    StartLocations,

    /// <summary>main's lines for the light and the ambient sounds, which the map's tileset gives.</summary>
    Surroundings,
}

/// <summary>
/// A map's script with what World Editor makes from the map's files as they are now: placed units and items
/// (<c>war3mapUnits.doo</c>), destructables (<c>war3map.doo</c>), regions (<c>war3map.w3r</c>), cameras
/// (<c>war3map.w3c</c>) and, from <c>war3map.w3i</c>, the camera bounds, start locations, random groups, item tables and the
/// tileset's light and sounds.
/// Only those are written again, as World Editor writes them; the rest of the script stays as it is. Each
/// <see cref="PlacedPart"/> is written only when what would be written for the files as they were is what the script
/// has, and only when what would be written now differs.
/// </summary>
public sealed partial class PlacedScript : MapScriptBuilder
{
    private const string Line = "//===========================================================================";
    private const string Banner = "//***************************************************************************";

    private const string UnitsFile = "war3mapUnits.doo";
    private const string DoodadsFile = "war3map.doo";
    private const string RegionsFile = "war3map.w3r";
    private const string CamerasFile = "war3map.w3c";
    private const string InfoFile = "war3map.w3i";
    private const string TerrainFile = "war3map.w3e";

    // What each part is made from, and where it is in the script, in the order they are written.
    private static readonly PartLayout[] Layouts =
    [
        new(PlacedPart.RandomGroups, [InfoFile], ["Random Groups"], ["InitRandomGroups"], "gg_rg_"),
        new(PlacedPart.ItemTables, [InfoFile], ["Map Item Tables"], [], null),
        new(PlacedPart.Units, [UnitsFile, RegionsFile, InfoFile], ["Unit Item Tables", "Items", "Unit Creation"], ["CreateAllItems", "CreateAllUnits"], null),
        new(PlacedPart.Destructables, [DoodadsFile, InfoFile], ["Destructable Item Tables", "Destructable Objects"], ["CreateAllDestructables"], "gg_dest_"),
        new(PlacedPart.Regions, [RegionsFile, TerrainFile], ["Regions"], ["CreateRegions"], "gg_rct_"),
        new(PlacedPart.Cameras, [CamerasFile], ["Cameras"], ["CreateCameras"], "gg_cam_"),
        new(PlacedPart.CameraBounds, [InfoFile, TerrainFile], [], [], null),
        new(PlacedPart.StartLocations, [UnitsFile, InfoFile], [], [], null),
        new(PlacedPart.Surroundings, [InfoFile], [], [], null),
    ];

    [GeneratedRegex(@"^\s*(?:unit|item|destructable)\s+(gg_(?:unit|item|dest)_.{4}_\d{4,})\s*=\s*null\s*$")]
    private static partial Regex JassName();

    [GeneratedRegex(@"^(gg_(?:unit|item|dest)_.{4}_\d{4,}) = nil$")]
    private static partial Regex LuaName();

    // The names a part's change can leave the script without: variables and item tables' functions.
    [GeneratedRegex(@"(?<!\w)(?:gg_(?:rct|cam|rg|dest)_\w+|(?:ItemTable|Doodad)\d+_DropItems)")]
    private static partial Regex Defined();

    private readonly Sources _files;
    private readonly Lazy<MapInfo?> _info;
    private readonly Lazy<MapUnits?> _units;
    private readonly Lazy<MapRegions?> _regions;
    private readonly Lazy<MapCameras?> _cameras;
    private readonly Lazy<MapDoodads?> _doodads;
    private readonly Lazy<MapEnvironment?> _terrain;
    private readonly Func<string, string, string?> _field;
    private readonly Func<string, bool> _custom;

    // The map the part being written is made from.
    private Map _map = new();

    // True while the parts are written for a Lua map.
    private bool _lua;

    private PlacedScript(Sources files)
    {
        _files = files;
        _field = files.Field;
        _custom = files.Custom;
        _info = Parsed(InfoFile, reader => reader.ReadMapInfo());
        _units = Parsed(UnitsFile, reader => reader.ReadMapUnits());
        // A region's and a camera's variable is its name as World Editor makes one, which War3Net's writer does not do.
        _regions = Parsed(RegionsFile, reader =>
        {
            var regions = reader.ReadMapRegions();
            regions.Regions.ForEach(each => each.Name = TriggerJass.Identifier(each.Name));
            return regions;
        });
        _cameras = Parsed(CamerasFile, reader =>
        {
            var cameras = reader.ReadMapCameras();
            cameras.Cameras.ForEach(each => each.Name = TriggerJass.Identifier(each.Name));
            return cameras;
        });
        _doodads = Parsed(DoodadsFile, reader => reader.ReadMapDoodads());
        _terrain = Parsed(TerrainFile, reader => reader.ReadMapEnvironment());
    }

    /// <summary>The map's files the script's parts are made from, and what of the game's data they take.</summary>
    /// <param name="Read">A map file's bytes by its name (<c>war3map.w3r</c>); null when the map has none.</param>
    /// <param name="Field">
    /// An object's value of a field, with the map's changes, by the object's id and the field's: a unit's building flag
    /// and team colour, an ability's orders, an item's team colour and a destructable's tint. Null for none.
    /// </param>
    /// <param name="Custom">Whether an id is one of the map's custom items.</param>
    public sealed record Sources(Func<string, byte[]?> Read, Func<string, string, string?> Field, Func<string, bool> Custom);

    private sealed record PartLayout(PlacedPart Part, string[] Files, string[] Titles, string[] Calls, string? Variables);

    /// <summary>
    /// The script <paramref name="script"/>, made from <paramref name="before"/>, with each part that
    /// <paramref name="after"/> changes written again. Null when the script stays as it is.
    /// </summary>
    /// <param name="script">The script; its line ends are kept.</param>
    /// <param name="before">The map's files the script was made from.</param>
    /// <param name="after">The files as they are saved.</param>
    /// <param name="changed">The names of the files the save writes.</param>
    /// <param name="named">Placed things the triggers name, to set beside those the globals declare.</param>
    /// <param name="triggers">
    /// When the save writes the triggers again, every <c>gg_</c> name they use; the script's own custom code and trigger
    /// parts are then not looked in. Null when the script's triggers stay.
    /// </param>
    /// <param name="problem">Why each part that should have changed and was left is as it was; null when none.</param>
    public static string? Write(
        string script,
        Sources before,
        Sources after,
        IReadOnlySet<string> changed,
        IEnumerable<string> named,
        IReadOnlyCollection<string>? triggers,
        out string? problem)
    {
        var was = new PlacedScript(before);
        var now = new PlacedScript(after);
        var problems = new List<string>();
        var lineEnd = script.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = script.Replace("\r\n", "\n").Split('\n').ToList();
        bool lua;
        try
        {
            lua = now._info.Value!.ScriptLanguage == ScriptLanguage.Lua;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            problem = Failed(PlacedPart.Units, exception.Message);
            return null;
        }

        var names = Names(lines, lua);
        var all = names.Union(named).ToHashSet(StringComparer.Ordinal);
        var changes = new List<(PartLayout Layout, Content Old, Content New)>();
        foreach (var layout in Layouts.Where(layout => layout.Files.Any(changed.Contains)))
        {
            try
            {
                var old = was.Generate(layout, names, lua);
                var written = now.Generate(layout, all, lua);
                var equal = Same(old, written);
                // The units' own file changing is checked even when their lines come out the same, so the note tells that
                // the script does not follow them.
                var check = !equal || (layout.Part == PlacedPart.Units && changed.Contains(UnitsFile));
                if (!check)
                {
                    continue;
                }

                if (!Same(Cut(layout, lines, lua), old))
                {
                    problems.Add(CutOff(layout.Part));
                }
                else if (!equal)
                {
                    changes.Add((layout, old, written));
                }
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                problems.Add(Failed(layout.Part, exception.Message));
            }
        }

        var result = Apply(lines, changes, lua, triggers, problems);
        problem = problems.Count == 0 ? null : string.Join(" ", problems);
        return result == null ? null : string.Join(lineEnd, result);
    }

    private static string PartName(PlacedPart part) => part switch
    {
        PlacedPart.RandomGroups => Texts.Get("app.triggers.part.randomGroups"),
        PlacedPart.ItemTables => Texts.Get("app.triggers.part.itemTables"),
        PlacedPart.Units => Texts.Get("app.triggers.part.units"),
        PlacedPart.Destructables => Texts.Get("app.triggers.part.destructables"),
        PlacedPart.Regions => Texts.Get("app.triggers.part.regions"),
        PlacedPart.Cameras => Texts.Get("app.triggers.part.cameras"),
        PlacedPart.CameraBounds => Texts.Get("app.triggers.part.cameraBounds"),
        PlacedPart.Surroundings => Texts.Get("app.triggers.part.surroundings"),
        _ => Texts.Get("app.triggers.part.startLocations"),
    };

    private static string CutOff(PlacedPart part) => part == PlacedPart.Units
        ? Texts.Get("app.triggers.unitsCut")
        : Texts.Get("app.triggers.partCut", ("part", PartName(part)));

    private static string Failed(PlacedPart part, string reason) => part == PlacedPart.Units
        ? Texts.Get("app.triggers.unitsFailed", ("reason", reason))
        : Texts.Get("app.triggers.partFailed", ("part", PartName(part)), ("reason", reason));

    private Lazy<T?> Parsed<T>(string name, Func<BinaryReader, T> read)
        where T : class => new(() =>
    {
        if (_files.Read(name) is not { } bytes)
        {
            return null;
        }

        using var reader = new BinaryReader(new MemoryStream(bytes));
        return read(reader);
    });

    // World Editor's Lua keeps one blank line in a function, after its locals, and one after each function.
    private static List<string> LuaBlanks(List<string> lines)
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
            if (text.StartsWith("function ", StringComparison.Ordinal))
            {
                (depth, blank) = (1, false);
            }
            else if ((text.StartsWith("if ", StringComparison.Ordinal) && text.EndsWith(" then", StringComparison.Ordinal))
                || text.EndsWith(" do", StringComparison.Ordinal))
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

    private static List<string> Text(Action<IndentedTextWriter> write)
    {
        using var text = new StringWriter();
        text.NewLine = "\n";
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

    /// <summary>For tests: where a part of the script first differs from what is written for the files; null when it does not.</summary>
    internal static string? FirstDifference(string script, Sources files, PlacedPart part)
    {
        var builder = new PlacedScript(files);
        var lua = builder._info.Value!.ScriptLanguage == ScriptLanguage.Lua;
        var lines = script.Replace("\r\n", "\n").Split('\n').ToList();
        var layout = Layouts.First(each => each.Part == part);
        var have = Cut(layout, lines, lua);
        var written = builder.Generate(layout, Names(lines, lua), lua);
        foreach (var key in have.Keys.Union(written.Keys))
        {
            var left = Normal(key, have.GetValueOrDefault(key) ?? []).Split('\n');
            var right = Normal(key, written.GetValueOrDefault(key) ?? []).Split('\n');
            for (var i = 0; i < Math.Max(left.Length, right.Length); i++)
            {
                var a = i < left.Length ? left[i] : "<none>";
                var b = i < right.Length ? right[i] : "<none>";
                if (a != b)
                {
                    return $"{key} line {i}: [{a}] [{b}]";
                }
            }
        }

        return null;
    }

    /// <summary>
    /// For tests: the script with a part written for the files whether or not it changed, so what a write leaves in the
    /// script can be compared with it byte for byte; null when the part is not as written for them or cannot be put in.
    /// </summary>
    internal static string? Rewrite(string script, Sources files, PlacedPart part)
    {
        var builder = new PlacedScript(files);
        var lua = builder._info.Value!.ScriptLanguage == ScriptLanguage.Lua;
        var lineEnd = script.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = script.Replace("\r\n", "\n").Split('\n').ToList();
        var layout = Layouts.First(each => each.Part == part);
        var written = builder.Generate(layout, Names(lines, lua), lua);
        return Same(Cut(layout, lines, lua), written) && Put(lines, layout, written, lua) ? string.Join(lineEnd, lines) : null;
    }

    /// <summary>For tests: whether the files or the script have anything of the part.</summary>
    internal static bool Makes(string script, Sources files, PlacedPart part)
    {
        var builder = new PlacedScript(files);
        var lua = builder._info.Value!.ScriptLanguage == ScriptLanguage.Lua;
        var lines = script.Replace("\r\n", "\n").Split('\n').ToList();
        var layout = Layouts.First(each => each.Part == part);
        return builder.Generate(layout, Names(lines, lua), lua).Count > 0 || Cut(layout, lines, lua).Count > 0;
    }

    // The placed things the globals name.
    private static HashSet<string> Names(List<string> lines, bool lua) => lines
        .Take(GlobalsEnd(lines, lua))
        .Select(line => (lua ? LuaName() : JassName()).Match(line))
        .Where(match => match.Success)
        .Select(match => match.Groups[1].Value)
        .ToHashSet(StringComparer.Ordinal);

    // The script with the changes in. A change that would leave the script using a name nothing declares is taken back,
    // with the reason, as is one that cannot be put in; null when none are left.
    private static List<string>? Apply(
        List<string> script,
        List<(PartLayout Layout, Content Old, Content New)> changes,
        bool lua,
        IReadOnlyCollection<string>? triggers,
        List<string> problems)
    {
        while (changes.Count > 0)
        {
            var lines = script.ToList();
            var failed = changes.FindIndex(change => !Put(lines, change.Layout, change.New, lua));
            if (failed >= 0)
            {
                problems.Add(CutOff(changes[failed].Layout.Part));
                changes.RemoveAt(failed);
                continue;
            }

            var (blamed, name) = Broken(lines, changes, lua, triggers);
            if (blamed < 0)
            {
                return lines;
            }

            problems.Add(Texts.Get("app.triggers.partUsed", ("part", PartName(changes[blamed].Layout.Part)), ("name", name)));
            changes.RemoveAt(blamed);
        }

        return null;
    }

    // A change to take back, and the name it is for: one that removes a name the script still uses, or uses a name whose
    // own part was not written.
    private static (int Change, string Name) Broken(
        List<string> lines,
        List<(PartLayout Layout, Content Old, Content New)> changes,
        bool lua,
        IReadOnlyCollection<string>? triggers)
    {
        var declared = new HashSet<string>(StringComparer.Ordinal);
        var used = new HashSet<string>(StringComparer.Ordinal);
        var globals = GlobalsEnd(lines, lua);
        var skipped = triggers == null ? [] : TriggerLines(lines, lua);
        for (var i = 0; i < lines.Count; i++)
        {
            var declares = i < globals || lines[i].StartsWith("function ", StringComparison.Ordinal);
            if (!declares && skipped.Contains(i))
            {
                continue;
            }

            foreach (Match match in Defined().Matches(lines[i]))
            {
                (declares ? declared : used).Add(match.Value);
            }
        }

        used.UnionWith((triggers ?? []).Where(name => Defined().IsMatch(name)));
        foreach (var name in used.Where(name => !declared.Contains(name)).Order(StringComparer.Ordinal))
        {
            var removes = changes.FindIndex(change => Declares(change.Old, name) && !Declares(change.New, name));
            if (removes >= 0)
            {
                return (removes, name);
            }

            var uses = changes.FindIndex(change => change.New.Any(piece => piece.Value.Any(line => Uses(line, name))));
            if (uses >= 0)
            {
                return (uses, name);
            }
        }

        return (-1, "");
    }

    private static bool Uses(string line, string name) => Defined().Matches(line).Any(match => match.Value == name);

    private static bool Declares(Content content, string name) => content.Any(piece => piece.Value.Any(line =>
        (piece.Key == GlobalsPiece || line.StartsWith("function ", StringComparison.Ordinal)) && Uses(line, name)));
}
