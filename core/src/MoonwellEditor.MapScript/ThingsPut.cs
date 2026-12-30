using System.Globalization;
using System.Text.RegularExpressions;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.MapScript;

/// <summary>
/// Gives placed things their variables in a script. The part for the units and items has set theirs where they are made; where the
/// script's is not World Editor's, each is set in the line that makes it, or in one after that.
/// </summary>
/// <param name="script">The script, which is changed.</param>
/// <param name="files">The map's files.</param>
internal sealed partial class ThingsPut(Script script, PlacedFiles files)
{
    private readonly Lazy<Dictionary<string, (UnitData Thing, int Place)>?> _units = new(() => ByName(() => files.Units, UnitsPart.NameOf));

    private readonly Lazy<Dictionary<string, (DoodadData Thing, int Place)>?> _doodads =
        new(() => ByName(() => files.Doodads?.Doodads ?? [], ScriptMade.NameOf));

    /// <summary>Whether a thing is on the map; null when the file with it cannot be read.</summary>
    public bool? Has(string name) => UnitsPart.KindOf(name) == null ? _doodads.Value?.ContainsKey(name) : _units.Value?.ContainsKey(name);

    /// <summary>
    /// Has the script set and declare a variable for each of some things, where it does not. Gives those for which it cannot: ones that
    /// are not on the map, or that the script does not make.
    /// </summary>
    /// <param name="names">The things' names.</param>
    /// <param name="named">The names of all that are to have a variable.</param>
    public IReadOnlyList<string> Put(IEnumerable<string> names, IReadOnlySet<string> named)
    {
        var (set, declared) = (script.SetThings(), script.DeclaredThings());
        return
        [
            .. names.Order(StringComparer.Ordinal)
                .Where(name => !((set.Contains(name) || SetWhereMade(name)) && (declared.Contains(name) || Declare(name, named)))),
        ];
    }

    /// <summary>
    /// Puts a thing's variable among the globals, in the order of its file, where units and items are mixed. False for one that is not
    /// on the map.
    /// </summary>
    /// <param name="name">The thing's name.</param>
    /// <param name="named">The names of all that are to have a variable.</param>
    public bool Declare(string name, IReadOnlySet<string> named) => UnitsPart.KindOf(name) is { } kind
        ? Declare(name, named, _units.Value, [UnitsPart.UnitKind, UnitsPart.ItemKind], kind == UnitsPart.UnitKind ? "unit" : "item")
        : Declare(name, named, _doodads.Value, [DestructablesPart.DestructableKind], "destructable");

    private bool Declare<T>(
        string name, IReadOnlySet<string> named, Dictionary<string, (T Thing, int Place)>? all, IReadOnlyList<string> kinds, string type) =>
        all != null && all.TryGetValue(name, out var placed) && script.AddVariable(
            kinds,
            ScriptLines.Variables(files, type, [name])[0],
            named.Where(each => all.TryGetValue(each, out var other) && other.Place < placed.Place).ToHashSet(StringComparer.Ordinal));

    // Finds the line that makes a placed unit or item, by its type and place, and sets the thing's variable there. Two can stand on
    // one spot: the line of one that has its variable already is not this one's.
    private bool SetWhereMade(string name)
    {
        if (_units.Value is not { } units || !units.TryGetValue(name, out var placed))
        {
            return false;
        }

        var type = script.Lua ? RawCodes.OfLua(placed.Thing.TypeId) : RawCodes.Of(placed.Thing.TypeId);
        var isUnit = UnitsPart.KindOf(name) == UnitsPart.UnitKind;
        foreach (var (section, at) in script.Parts().Where(part => part.Section == (isUnit ? Section.Units : Section.Items)))
        {
            for (var line = at.From; line < at.To; line++)
            {
                if (Makes(script.Lines[line], type, placed.Thing) && !script.SetsMade(line + 1)
                    && (isUnit ? SetAfter(line, "u", name) : SetItemAt(line, name)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    // By their names; the first of several with one. Null when their file cannot be read: nobody edited that one.
    private static Dictionary<string, (T Thing, int Place)>? ByName<T>(Func<IReadOnlyList<T>> read, Func<T, string> nameOf)
    {
        try
        {
            var named = new Dictionary<string, (T Thing, int Place)>(StringComparer.Ordinal);
            foreach (var (place, thing) in read().Index())
            {
                named.TryAdd(nameOf(thing), (thing, place));
            }

            return named;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // War3Net throws whatever a broken file makes it throw.
            return null;
        }
    }

    private static bool Makes(string line, string type, UnitData placed) =>
        line.Contains(type, StringComparison.Ordinal)
        && Made().Match(Content.Plain(line)) is { Success: true } match
        && match.Groups["id"].Value == type
        && Near(match.Groups["x"], placed.Position.X)
        && Near(match.Groups["y"], placed.Position.Y);

    private static bool Near(Group text, float value) =>
        double.TryParse(text.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && Math.Abs(number - value) < 0.06;

    // An item is made into nothing, or by World Editor 3.0 and later into i, which gets its colour in the next line.
    private bool SetItemAt(int line, string name)
    {
        if (SetAfter(line, "i", name))
        {
            return true;
        }

        var text = script.Lines[line].TrimStart();
        if (script.Lua ? Content.Plain(text).Contains('=') : !text.StartsWith("call ", StringComparison.Ordinal))
        {
            return false;
        }

        script.Lines[line] = Set(script.Lines[line], name, script.Lua ? text : text["call ".Length..]);
        return true;
    }

    // Sets the variable in the line after one that makes the thing into a local. False when that line does not.
    private bool SetAfter(int line, string local, string name)
    {
        if (!Content.Plain(script.Lines[line]).StartsWith((script.Lua ? "" : "set") + local + "=", StringComparison.Ordinal))
        {
            return false;
        }

        script.Lines.Insert(line + 1, Set(script.Lines[line], name, local));
        return true;
    }

    // A line that sets a variable, as far in as another one.
    private string Set(string like, string name, string value) =>
        $"{like[..^like.TrimStart().Length]}{(script.Lua ? "" : "set ")}{name} = {value}";

    // A native that makes a unit or an item, with its type and place, in a line without spaces.
    [GeneratedRegex(@"\((?:p,)?(?<id>FourCC\(""(?:[^""\\]|\\.)+""\)|'.{4}'|(?:\$|0x)[0-9A-F]{8}),(?<x>-?\d+(?:\.\d+)?),(?<y>-?\d+(?:\.\d+)?)")]
    private static partial Regex Made();
}
