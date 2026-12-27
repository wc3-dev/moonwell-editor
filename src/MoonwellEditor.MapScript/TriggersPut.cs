using System.Globalization;
using System.Text.RegularExpressions;
using MoonwellEditor.Files;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.MapScript;

/// <summary>
/// Puts the triggers' code into a script, with a variable for each placed thing they name: World Editor makes one only for those. The
/// part for the units and items has set theirs where they are made; where the script's is not World Editor's, each is set
/// in the line that makes it, or in one after that.
/// </summary>
/// <param name="script">The script, which is changed.</param>
/// <param name="triggers">The code.</param>
/// <param name="files">The map's files.</param>
/// <param name="wanted">The names of the placed things that need a variable.</param>
internal sealed partial class TriggersPut(Script script, TriggerCode triggers, PlacedFiles files, IReadOnlySet<string> wanted)
{
    /// <summary>Does it.</summary>
    /// <returns>Why the code cannot go in, with the script changed in part; null when it is in.</returns>
    public string? Put()
    {
        if (WouldLoseOthers())
        {
            return Texts.Get("script.triggersLost");
        }

        if ((NotMade() ?? Missing()) is { } reason)
        {
            return reason;
        }

        if (!script.PutTriggers(triggers))
        {
            return Texts.Get("script.triggersCut");
        }

        var used = script.UsedThings();
        foreach (var kind in new[] { UnitsPart.UnitKind, UnitsPart.ItemKind, DestructablesPart.DestructableKind })
        {
            script.RemoveVariables(kind, name => !triggers.Named.Contains(name) && !used.Contains(name));
        }

        return null;
    }

    // A protected map has its triggers in its script alone, where they would all be lost. The editor before this one wrote
    // no u behind a name that ends in a _. When the script has the triggers from before those in the files, as those could
    // not be written, only their number tells: names change, and a protected map has far fewer in its files.
    private bool WouldLoseOthers()
    {
        if (triggers.Before is not { } known)
        {
            return false;
        }

        var has = script.Variables("gg_trg_").Select(at => Script.NameIn(script.Lines[at])).ToList();
        var ours = triggers.BeforeUnwritten ? known.Count : has.Count(name => known.Contains(name) || known.Contains(name + "u"));
        return ours * 2 < has.Count;
    }

    // Has the script set and declare a variable for each thing wanted, and gives why it cannot. The user's text may name what the map does
    // not have, as in a comment.
    private string? NotMade()
    {
        var (set, declared) = (script.SetThings(), script.DeclaredThings());
        var named = wanted.Union(triggers.Named).ToHashSet(StringComparer.Ordinal);
        foreach (var name in wanted.Order(StringComparer.Ordinal))
        {
            var made = (set.Contains(name) || SetWhereMade(name)) && (declared.Contains(name) || Declare(name, named));
            if (!made && triggers.Placed.Contains(name))
            {
                return Texts.Get("script.notMade", ("name", name));
            }
        }

        // World Editor declares what only something switched off names, too, and sets it nowhere.
        foreach (var name in named.Except(wanted).Except(declared).Order(StringComparer.Ordinal))
        {
            Declare(name, named);
        }

        return null;
    }

    // Why the triggers' code cannot go in, when it uses something the script does not have: null when it has all. The map can
    // have that all the same, when a save left the part it is in behind before the map was opened: what the part was made from
    // is not known any more then. What only the user's own code names can be of its own making.
    private string? Missing()
    {
        var missing = triggers.Needed.Concat(TakenNames.In(triggers.Uses(script.Lua))).Except(TakenNames.DeclaredIn(script)).ToList();
        foreach (var part in missing.Count > 0 ? PlacedPart.All : [])
        {
            Content written;
            try
            {
                written = part.Write(files, wanted);
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                // War3Net throws whatever a broken file makes it throw. Nobody edited this one.
                continue;
            }

            if (missing.Find(name => TakenNames.Has(written.Declarations, name)) is { } made)
            {
                return Texts.Get("script.missing", ("part", part.Title), ("name", made));
            }
        }

        return missing.Find(triggers.Needed.Contains) is { } needed ? Texts.Get("script.notMade", ("name", needed)) : null;
    }

    // Puts a placed thing's variable among the globals, in the order of its file, where units and items are mixed. False for
    // one that is not on the map.
    private bool Declare(string name, IReadOnlySet<string> named)
    {
        var kind = UnitsPart.KindOf(name);
        var things = (kind == null ? (files.Doodads?.Doodads ?? []).Select(ScriptMade.NameOf) : files.Units.Select(UnitsPart.NameOf)).ToList();
        var place = things.IndexOf(name);
        return place >= 0 && script.AddVariable(
            kind == null ? [DestructablesPart.DestructableKind] : [UnitsPart.UnitKind, UnitsPart.ItemKind],
            ScriptLines.Variables(files, kind == null ? "destructable" : kind == UnitsPart.UnitKind ? "unit" : "item", [name])[0],
            things.Take(place).Where(named.Contains).ToHashSet(StringComparer.Ordinal));
    }

    // Finds the line that makes a placed unit or item, by its type and place, and sets the thing's variable there.
    private bool SetWhereMade(string name)
    {
        if (files.Units.FirstOrDefault(each => UnitsPart.NameOf(each) == name) is not { } placed)
        {
            return false;
        }

        var type = script.Lua ? RawCodes.OfLua(placed.TypeId) : RawCodes.Of(placed.TypeId);
        var isUnit = UnitsPart.KindOf(name) == UnitsPart.UnitKind;
        for (var line = 0; line < script.Lines.Count; line++)
        {
            if (Makes(script.Lines[line], type, placed) && (isUnit ? SetAfter(line, "u", name) : SetItemAt(line, name)))
            {
                return true;
            }
        }

        return false;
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
