using System.Globalization;
using System.Text.RegularExpressions;
using Moonwell.MapFiles;
using MoonwellEditor.Files;
using War3Net.Build.Audio;
using War3Net.Build.Environment;
using War3Net.Build.Info;
using War3Net.Build.Script;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.MapScript;

/// <summary>What a save does to a script.</summary>
/// <param name="Text">The script; null when it stays as it is.</param>
/// <param name="Notes">
/// For the user: why a part that should have changed was left as it is, and what the script uses that is gone.
/// </param>
/// <param name="Doodads">
/// The map's <c>war3map.doo</c> when it has to change for the script: with a mark on each destructable the script makes now
/// (<see cref="ScriptMade"/>). Null when it stays as it is saved.
/// </param>
public sealed record ScriptChange(string? Text, IReadOnlyList<string> Notes, byte[]? Doodads = null)
{
    /// <summary>
    /// The parts left as they were, by what a note calls them. A later save that is told what they were made from can still
    /// write them, and says again why when it cannot.
    /// </summary>
    public IReadOnlyList<string> Behind { get; init; } = [];

    /// <summary>Whether the triggers' code was left out.</summary>
    public bool TriggersBehind { get; init; }
}

/// <summary>
/// The parts of a map's script that World Editor makes from the map's files: placed units and items
/// (<c>war3mapUnits.doo</c>), destructables (<c>war3map.doo</c>), regions (<c>war3map.w3r</c>), cameras (<c>war3map.w3c</c>),
/// sounds (<c>war3map.w3s</c>) and, from <c>war3map.w3i</c>, the camera bounds, start locations, random groups, item tables and the tileset's light and
/// sounds. The game makes doodads from <c>war3map.doo</c> itself.
/// </summary>
/// <remarks>
/// Only these are written again, as World Editor writes them; the rest of the script stays as it is. A part is written only
/// when what would be written for the files as they were is what the script has, so one that was changed by hand, or that an
/// unknown World Editor wrote, is left alone.
/// </remarks>
public static partial class PlacedScript
{
    // How many names a note has.
    private const int Most = 3;

    /// <summary>
    /// The object files the parts take values from: units and their abilities, items and destructables. The script has a unit's
    /// team colour, for one, so it changes with that.
    /// </summary>
    public static IReadOnlyList<string> ObjectFiles { get; } =
    [
        "war3map.w3u", "war3mapSkin.w3u", "war3map.w3a", "war3mapSkin.w3a", "war3map.w3t", "war3mapSkin.w3t", "war3map.w3b", "war3mapSkin.w3b",
    ];

    /// <summary>
    /// The map's files the parts are made from, and the one with the user's own code, which is told from the parts by it.
    /// </summary>
    public static IReadOnlyList<string> SourceFiles { get; } =
    [
        MapUnits.FileName, MapDoodads.FileName, MapRegions.FileName, MapCameras.FileName, MapSounds.FileName, MapInfo.FileName, MapEnvironment.FileName,
        LightFile.FileName, MapCustomTextTriggers.FileName, .. ObjectFiles,
    ];

    /// <summary>
    /// The script <paramref name="script"/>, made from <paramref name="before"/>, with each part that
    /// <paramref name="after"/> changes written again, and with the triggers' code when a save writes that. Code that cannot
    /// go in leaves the triggers in the script as they were, and a note says why.
    /// </summary>
    /// <param name="script">The script; its line ends are kept.</param>
    /// <param name="before">What the script was made from.</param>
    /// <param name="after">The same as it is saved.</param>
    /// <param name="changed">The names of the files the save writes.</param>
    /// <param name="triggers">The triggers' code, when the save writes it again; null when the script's stays.</param>
    /// <param name="marks">Whether <c>war3map.doo</c> can be changed too.</param>
    /// <param name="behind">
    /// What each part that an earlier save left behind was made from, by what a note calls it (<see cref="ScriptChange.Behind"/>).
    /// </param>
    public static ScriptChange Write(
        string script,
        ScriptSources before,
        ScriptSources after,
        IReadOnlySet<string> changed,
        TriggerCode? triggers = null,
        bool marks = true,
        IReadOnlyDictionary<string, ScriptSources>? behind = null)
    {
        var (was, now) = (new PlacedFiles(before), new PlacedFiles(after));
        Script old;
        SoundLengths lengths;
        try
        {
            old = new Script(script, now.Lua, was.UserCode);
            lengths = SoundLengths.In(old, []);
            (was, now) = (new PlacedFiles(before) { SoundLengths = lengths }, new PlacedFiles(after) { SoundLengths = SoundLengths.In(old, changed) });
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            var left = PlacedPart.All.Where(part => part.IsMadeFrom(changed)).Select(part => part.Title);
            return new ScriptChange(null, [Texts.Get("script.failed", ("reason", exception.Message))])
            {
                Behind = [.. left.Union(behind?.Keys ?? [])], TriggersBehind = triggers != null,
            };
        }

        // A thing that the triggers do not name any longer loses its variable. One that those in the script name has it set
        // again once it is back on the map, as after an undo.
        var names = old.SetThings();
        HashSet<string> all = triggers == null
            ? [.. names, .. old.DeclaredThings().Intersect(old.UsedThings())]
            : [.. triggers.Placed, .. triggers.InTexts, .. TriggerNames.PlacedIn(triggers.Uses(now.Lua))];
        var otherNames = all.Except(names).Concat(names.Except(all)).ToList();
        var doodads = marks && (triggers != null || changed.Contains(MapDoodads.FileName))
            ? now.Mark(was, all, names)
            : null;
        var notes = new List<Note>();
        var changes = new List<Change>();
        foreach (var part in PlacedPart.All)
        {
            var late = behind?.GetValueOrDefault(part.Title);
            var newFiles = late != null || part.IsMadeFrom(changed) || (doodads != null && part is DestructablesPart);
            if (!newFiles && !otherNames.Exists(part.Makes))
            {
                continue;
            }

            try
            {
                var have = part.Cut(old);
                var made = part.Write(late == null ? was : new PlacedFiles(late) { SoundLengths = lengths }, part.NamesIn(old, names));
                var written = part.Write(now, all);
                if (have.Same(written) || (made.Same(written) && !part.AlwaysFollows(changed)))
                {
                    // The script has it already, or nothing in the script comes from what changed.
                }
                else if (have.Same(made))
                {
                    changes.Add(new Change(part, made, written));
                }
                else if (newFiles)
                {
                    notes.Add(NotOurs(part));
                }
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                notes.Add(new Note(part, Texts.Get("script.partFailed", ("part", part.Title), ("reason", exception.Message))));
            }
        }

        var result = Apply(old, changes, triggers, notes);
        if (doodads != null && notes.Find(note => note.Part is DestructablesPart) is { } kept)
        {
            // The script makes the ones it made, so the marks stay on those.
            var unmarked = Write(script, before, after, changed, triggers, marks: false, behind);
            return unmarked with
            {
                Notes = [.. new[] { kept.Text }.Union(unmarked.Notes)],
                Behind = [.. unmarked.Behind.Union([kept.Part.Title])],
            };
        }

        if (triggers != null && Put(result, triggers, now, all) is { } reason)
        {
            var without = Write(script, before, after, changed, null, marks, behind);
            return without with
            {
                Notes = [.. without.Notes, Texts.Get("script.triggersKept", ("reason", reason))],
                TriggersBehind = true,
            };
        }

        return new ScriptChange(
            result.Lines.SequenceEqual(old.Lines) ? null : result.ToString(),
            [.. notes.Select(note => note.Text), .. Lost(names.Intersect(all), result), .. triggers?.Notes ?? []],
            doodads)
        {
            Behind = [.. notes.Select(note => note.Part.Title)],
        };
    }

    /// <summary>
    /// For tests: a part written for the files although nothing changed. Whether the files or the script have anything of it,
    /// where the script first differs from what is written (null when it does not), and the script with the part put in, to
    /// compare byte for byte (null when it differs or cannot be put in).
    /// </summary>
    internal static (bool Any, string? Difference, string? Text) Rewrite(string text, ScriptSources sources, PlacedPart part)
    {
        var files = new PlacedFiles(sources);
        var script = new Script(text, files.Lua, files.UserCode);
        files = new PlacedFiles(sources) { SoundLengths = SoundLengths.In(script, []) };
        var have = part.Cut(script);
        var written = part.Write(files, part.NamesIn(script, script.SetThings()));
        var difference = have.Difference(written);
        return (have.Any || written.Any, difference, difference == null && part.Put(script, written) ? script.ToString() : null);
    }

    // What code uses that a script may not have: variables, and functions that drop items.
    [GeneratedRegex(@"(?<!\w)(?:gg_(?:rct|cam|snd|rg|dest)_\w+|(?:ItemTable|Doodad)\d+_DropItems)")]
    private static partial Regex Taken();

    // A native that makes a unit or an item, with its type and place, in a line without spaces.
    [GeneratedRegex(@"\((?:p,)?(?:FourCC\(""|')(?<id>.{4})(?:""\)|'),(?<x>-?\d+(?:\.\d+)?),(?<y>-?\d+(?:\.\d+)?)")]
    private static partial Regex Made();

    // What the user hears of the units and items that a save took out of the script, when code in it still uses them: that then
    // does nothing. A destructable's part stays as it was.
    private static IEnumerable<string> Lost(IEnumerable<string> had, Script script)
    {
        var lost = had.Except(script.SetThings()).Intersect(script.UsedThings()).Order(StringComparer.Ordinal).ToList();
        return lost.Count == 0 ? [] :
        [
            Texts.Get("script.thingsLost", ("names", string.Join(", ", lost.Take(Most)) + (lost.Count > Most ? ", …" : ""))),
        ];
    }

    private static Note NotOurs(PlacedPart part) => new(part, Texts.Get("script.partCut", ("part", part.Title)));

    // The script with the changes in it. One that cannot be put in is left out, and so is one that would leave the script
    // using a name nothing declares.
    private static Script Apply(Script old, List<Change> changes, TriggerCode? triggers, List<Note> notes)
    {
        while (true)
        {
            var script = old.Copy();
            var failed = changes.FindIndex(change => !change.Part.Put(script, change.Written));
            if (failed >= 0)
            {
                notes.Add(NotOurs(changes[failed].Part));
                changes.RemoveAt(failed);
                continue;
            }

            var (blamed, name, taken) = Undeclared(script, changes, triggers);
            if (blamed < 0)
            {
                return script;
            }

            var part = changes[blamed].Part;
            var why = taken
                ? Texts.Get("script.partUsed", ("part", part.Title), ("name", name))
                : Texts.Get("script.partNeeds", ("part", part.Title), ("name", name));
            notes.Add(new Note(part, why));
            changes.RemoveAt(blamed);
        }
    }

    // A change to leave out, and the name it is for: one that takes a name the script still uses, or else uses a name that the
    // map does not have, or whose own part was not written.
    private static (int Change, string Name, bool Taken) Undeclared(Script script, List<Change> changes, TriggerCode? triggers)
    {
        if (changes.Count == 0)
        {
            return (-1, "", false);
        }

        // A save of the triggers writes them again, so what the ones in the script use counts for nothing.
        var again = triggers != null && script.TriggerPlaces() is var (items, code) ? new[] { items, code } : [];
        var used = TakenIn(triggers?.Uses(script.Lua) ?? "").ToHashSet(StringComparer.Ordinal);
        for (var i = script.GlobalsEnd; i < script.Lines.Count; i++)
        {
            if (!Script.IsFunction(script.Lines[i]) && !again.Any(range => i >= range.From && i < range.To))
            {
                used.UnionWith(TakenIn(script.Lines[i]));
            }
        }

        foreach (var name in used.Except(DeclaredIn(script)).Order(StringComparer.Ordinal))
        {
            var takes = changes.FindIndex(change => Has(change.Made.Declarations, name) && !Has(change.Written.Declarations, name));
            var blamed = takes >= 0 ? takes : changes.FindIndex(change => Has(change.Written.All, name));
            if (blamed >= 0)
            {
                return (blamed, name, takes >= 0);
            }
        }

        return (-1, "", false);
    }

    // Why the triggers' code cannot go in, when it uses something the script does not have: null when it has all. The map can
    // have that all the same, when a save left the part it is in behind before the map was opened: what the part was made from
    // is not known any more then. What only the user's own code names can be of its own making.
    private static string? Missing(Script script, TriggerCode triggers, PlacedFiles files, IReadOnlySet<string> names)
    {
        var missing = triggers.Needed.Concat(TakenIn(triggers.Uses(script.Lua))).Except(DeclaredIn(script)).ToList();
        foreach (var part in missing.Count > 0 ? PlacedPart.All : [])
        {
            Content written;
            try
            {
                written = part.Write(files, names);
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                // War3Net throws whatever a broken file makes it throw. Nobody edited this one.
                continue;
            }

            if (missing.Find(name => Has(written.Declarations, name)) is { } made)
            {
                return Texts.Get("script.missing", ("part", part.Title), ("name", made));
            }
        }

        return missing.Find(triggers.Needed.Contains) is { } needed ? Texts.Get("script.notMade", ("name", needed)) : null;
    }

    private static IEnumerable<string> DeclaredIn(Script script)
    {
        var globals = script.GlobalsEnd;
        return script.Lines.Where((line, i) => i < globals || Script.IsFunction(line)).SelectMany(TakenIn);
    }

    private static IEnumerable<string> TakenIn(string text) => Taken().Matches(text).Select(match => match.Value);

    private static bool Has(IEnumerable<string> lines, string name) => lines.Any(line => TakenIn(line).Contains(name));

    // Puts the triggers' code in, with a variable for each placed thing they name: World Editor makes one only for those. The
    // part for the units and items has set theirs where they are made; where the script's is not World Editor's, each is set
    // in the line that makes it, or in one after that. Gives why the code cannot go in; null when it is in. The user's text may
    // name what the map does not have, as in a comment.
    private static string? Put(Script script, TriggerCode triggers, PlacedFiles files, IReadOnlySet<string> all)
    {
        // A protected map has its triggers in its script alone, where they would all be lost. The editor before this one wrote
        // no u behind a name that ends in a _. When the script has the triggers from before those in the files, as those could
        // not be written, only their number tells: names change, and a protected map has far fewer in its files.
        if (triggers.Before is { } known)
        {
            var has = script.Variables("gg_trg_").Select(at => Script.NameIn(script.Lines[at])).ToList();
            var ours = triggers.BeforeUnwritten ? known.Count : has.Count(name => known.Contains(name) || known.Contains(name + "u"));
            if (ours * 2 < has.Count)
            {
                return Texts.Get("script.triggersLost");
            }
        }

        var (set, declared) = (script.SetThings(), script.DeclaredThings());
        var named = all.Union(triggers.Named).ToHashSet(StringComparer.Ordinal);
        foreach (var name in all.Order(StringComparer.Ordinal))
        {
            var made = (set.Contains(name) || SetWhereMade(script, name, files))
                && (declared.Contains(name) || Declare(script, name, files, named));
            if (!made && triggers.Placed.Contains(name))
            {
                return Texts.Get("script.notMade", ("name", name));
            }
        }

        // World Editor declares what only something switched off names, too, and sets it nowhere.
        foreach (var name in named.Except(all).Except(declared).Order(StringComparer.Ordinal))
        {
            Declare(script, name, files, named);
        }

        if (Missing(script, triggers, files, all) is { } missing)
        {
            return missing;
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

    // Puts a placed thing's variable among the globals, in the order of its file, where units and items are mixed. False for
    // one that is not on the map.
    private static bool Declare(Script script, string name, PlacedFiles files, IReadOnlySet<string> named)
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
    private static bool SetWhereMade(Script script, string name, PlacedFiles files)
    {
        if (files.Units.FirstOrDefault(each => UnitsPart.NameOf(each) == name) is not { } placed)
        {
            return false;
        }

        var (type, set) = (placed.TypeId.ToRawcode(), script.Lua ? "" : "set ");
        for (var i = 0; i < script.Lines.Count; i++)
        {
            var line = script.Lines[i];
            if (!line.Contains(type, StringComparison.Ordinal))
            {
                continue;
            }

            var plain = Content.Plain(line);
            var match = Made().Match(plain);
            if (!match.Success || match.Groups["id"].Value != type
                || !Near(match.Groups["x"], placed.Position.X) || !Near(match.Groups["y"], placed.Position.Y))
            {
                continue;
            }

            var text = line.TrimStart();
            var indent = line[..^text.Length];
            if (UnitsPart.KindOf(name) == UnitsPart.UnitKind)
            {
                if (!plain.StartsWith(script.Lua ? "u=" : "setu=", StringComparison.Ordinal))
                {
                    continue;
                }

                script.Lines.Insert(i + 1, $"{indent}{set}{name} = u");
                return true;
            }

            // An item is made into nothing, or by World Editor 3.0 and later into i, which gets its colour in the next line.
            if (plain.StartsWith(script.Lua ? "i=" : "seti=", StringComparison.Ordinal))
            {
                script.Lines.Insert(i + 1, $"{indent}{set}{name} = i");
                return true;
            }

            if (script.Lua ? !plain.Contains('=') : text.StartsWith("call ", StringComparison.Ordinal))
            {
                script.Lines[i] = $"{indent}{set}{name} = {(script.Lua ? text : text["call ".Length..])}";
                return true;
            }
        }

        return false;
    }

    private static bool Near(Group text, float value) =>
        double.TryParse(text.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && Math.Abs(number - value) < 0.06;

    // A part to write: as the script has it, and as it is to be.
    private sealed record Change(PlacedPart Part, Content Made, Content Written);

    // Why a part is not written.
    private sealed record Note(PlacedPart Part, string Text);
}
