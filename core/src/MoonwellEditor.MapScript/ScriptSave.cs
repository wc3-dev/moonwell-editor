using System.Text.RegularExpressions;
using MoonwellEditor.Files;
using War3Net.Build.Widget;

namespace MoonwellEditor.MapScript;

/// <summary>What a save of a script goes by, as <see cref="PlacedScript.Write"/> takes it.</summary>
internal sealed record ScriptJob(
    string Script,
    ScriptSources Before,
    ScriptSources After,
    IReadOnlySet<string> Changed,
    TriggerCode? Triggers,
    bool Marks,
    IReadOnlyDictionary<string, ScriptSources>? Behind)
{
    /// <summary>
    /// The parts to leave as they are, with what the user hears of each: the save was tried with them, and one of them, or the triggers,
    /// could not go in. So what stays behind stays together.
    /// </summary>
    public IReadOnlyDictionary<PlacedPart, string> Left { get; init; } = new Dictionary<PlacedPart, string>();
}

/// <summary>
/// One save of a script: finds the parts that are other ones now, and puts them and the triggers' code into a copy of it. What cannot
/// go in is left out, with a note for the user, and the rest is saved without it.
/// </summary>
internal sealed partial class ScriptSave
{
    // How many names a note has.
    private const int Most = 3;

    private readonly ScriptJob _job;
    private readonly Script _old;
    private readonly FromScript _told;
    private readonly PlacedFiles _was;
    private readonly PlacedFiles _now;

    // The placed things that the script sets a variable for, and those that it is to have one for.
    private readonly HashSet<string> _set;
    private readonly HashSet<string> _wanted;

    // Those that the script's code names and that came onto the map since the script was made, for a save that leaves the triggers.
    private readonly List<string> _new = [];

    // Those that are in one of the two alone.
    private readonly List<string> _otherNames;

    // The map's war3map.doo with other marks; null when it stays as it is.
    private readonly byte[]? _doodads;

    private readonly List<Change> _changes = [];
    private readonly List<Note> _notes = [];

    private ScriptSave(ScriptJob job, Script old, FromScript told, FromScript toldNow)
    {
        _job = job;
        _old = old;
        _told = told;
        _was = new PlacedFiles(job.Before) { FromScript = told };
        _now = new PlacedFiles(job.After) { FromScript = toldNow };

        // A thing that the triggers do not name any longer loses its variable. One that those in the script name gets it once it is on
        // the map, as after an undo, whether or not the script has declared it since.
        _set = old.SetThings();
        if (job.Triggers is { } triggers)
        {
            _wanted = [.. triggers.Placed, .. triggers.InTexts, .. TriggerNames.PlacedIn(triggers.Uses(old.Lua))];
        }
        else
        {
            var used = old.UsedThings();
            _new = [.. PlacedPart.All.SelectMany(part => NewOf(part, used.Where(part.Makes).ToList()))];
            _wanted = [.. _set, .. old.DeclaredThings().Intersect(used), .. _new];
        }

        _otherNames = [.. _wanted.Except(_set), .. _set.Except(_wanted)];
        _doodads = !job.Marks ? null
            : job.Left.Keys.Any(part => part is DestructablesPart) ? _now.KeepMarks(_was)
            : job.Triggers != null || job.Changed.Contains(MapDoodads.FileName) ? _now.Mark(_was, _wanted, _set)
            : null;
    }

    /// <summary>Does it.</summary>
    public static ScriptChange Write(ScriptJob job)
    {
        ScriptSave save;
        try
        {
            var before = new PlacedFiles(job.Before);
            var old = new Script(job.Script, new PlacedFiles(job.After).Lua, before.UserCode, before.OlderCode);
            save = new ScriptSave(job, old, FromScript.In(old, before, []), FromScript.In(old, before, job.Changed));
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return new ScriptChange(
                null,
                [Texts.Get("script.failed", ("reason", exception.Message))],
                job.Marks ? new PlacedFiles(job.After).KeepMarks(new PlacedFiles(job.Before)) : null)
            {
                Behind = [.. PlacedScript.PartsFrom(job.Changed).Union(job.Behind?.Keys ?? [])], TriggersBehind = job.Triggers != null,
            };
        }

        return save.Write();
    }

    private ScriptChange Write()
    {
        foreach (var part in PlacedPart.All)
        {
            if (_job.Left.TryGetValue(part, out var why))
            {
                _notes.Add(new Note(part, why));
            }
            else
            {
                Compare(part);
            }
        }

        var script = Apply();

        // The script makes the destructables it made, so those have to keep their marks.
        if (_job.Changed.Contains(MapDoodads.FileName) || _doodads != null)
        {
            if (_notes.Find(note => note.Part is DestructablesPart && !_job.Left.ContainsKey(note.Part)) is { } kept)
            {
                return Write(_job with { Left = new Dictionary<PlacedPart, string>(_job.Left) { [kept.Part] = kept.Text } });
            }
        }

        IReadOnlyList<string> undeclared = [];
        if (_job.Triggers is { } triggers)
        {
            var put = new TriggersPut(script, triggers, _now, _wanted, [.. _notes.Select(note => note.Part)]);
            if (Put(put) is { } reason)
            {
                return WithoutTriggers(reason);
            }

            undeclared = put.Undeclared;
        }
        else
        {
            // What the script does not make has a variable all the same, as JASS takes no name without.
            var things = new ThingsPut(script, _now);
            foreach (var name in things.Put(_new, _wanted).Except(script.DeclaredThings()))
            {
                things.Declare(name, _wanted);
            }
        }

        if (_now.Heading is { } heading && heading != _was.Heading)
        {
            script.PutHeading(heading);
        }

        return new ScriptChange(
            script.Lines.SequenceEqual(_old.Lines) ? null : script.ToString(),
            [
                .. _notes.Select(note => note.Text),
                .. Lost(script),
                .. undeclared.Count == 0 ? [] : new[] { Texts.Get("script.namesMissing", ("names", Listed(undeclared))) },
                .. _job.Triggers?.Notes ?? [],
            ],
            _doodads)
        {
            Behind = [.. _notes.Select(note => note.Part.Title)],
        };
    }

    private static string? Put(TriggersPut triggers)
    {
        try
        {
            return triggers.Put();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // As a function that somebody changed so that it does not end.
            return exception.Message;
        }
    }

    // The parts that were left out for the triggers' sake stay so: the script would lose what the code that waits still uses.
    private ScriptChange WithoutTriggers(string reason)
    {
        var without = Write(_job with
        {
            Triggers = null,
            Left = _notes.DistinctBy(note => note.Part).ToDictionary(note => note.Part, note => note.Text),
        });
        return without with
        {
            Notes = [.. without.Notes, Texts.Get("script.triggersKept", ("reason", reason))],
            TriggersBehind = true,
        };
    }

    // The files that the script has a part from: older ones for one that is behind.
    private PlacedFiles Made(PlacedPart part) =>
        _job.Behind?.GetValueOrDefault(part.Title) is { } late ? new PlacedFiles(late) { FromScript = _told } : _was;

    // Those of some things of a part that came onto the map since the script was made.
    private IEnumerable<string> NewOf(PlacedPart part, IReadOnlyList<string> names)
    {
        if (names.Count == 0)
        {
            return [];
        }

        var (now, before) = (new ThingsPut(_old, _now), new ThingsPut(_old, Made(part)));
        return names.Where(name => now.Has(name) == true && before.Has(name) == false);
    }

    // Writes a part as the files had it and as they have it now, and notes it as a change when those differ and the first is what the
    // script has.
    private void Compare(PlacedPart part)
    {
        var late = _job.Behind?.GetValueOrDefault(part.Title);
        var newFiles = late != null || part.IsMadeFrom(_job.Changed) || (_doodads != null && part is DestructablesPart);
        if (!newFiles && !_otherNames.Exists(part.Makes))
        {
            return;
        }

        try
        {
            var have = part.Cut(_old);
            var made = part.Write(Made(part), part.NamesIn(_old, _set));
            var written = part.Write(_now, _wanted);
            if (have.Same(written) || (made.Same(written) && !part.AlwaysFollows(_job.Changed)))
            {
                // The script has it already, or nothing in the script comes from what changed.
            }
            else if (have.Same(made))
            {
                // It can have been written without a file that is damaged, as that of an object's own values: this throws then.
                part.Files.ToList().ForEach(file => _ = _job.After.Read(file));
                _changes.Add(new Change(part, made, written));
            }
            else if (newFiles)
            {
                _notes.Add(IsAlone(part, late ?? _job.Before, have, made)
                    ? new Note(part, Texts.Get("script.partAlone", ("part", part.Title)))
                    : NotOurs(part));
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            _notes.Add(Failed(part, exception));
        }
    }

    // The script with the changes in it. One that cannot be put in is left out, and so is one that would leave the script
    // using a name nothing declares.
    private Script Apply()
    {
        while (true)
        {
            var script = _old.Copy();
            if (_changes.Select(change => (Change: change, Why: CannotPut(change, script))).FirstOrDefault(each => each.Why != null) is
                { Why: { } why } cut)
            {
                LeaveOut(cut.Change, why);
            }
            else if (Undeclared(script) is var (blamed, name, taken))
            {
                (string, object?)[] of = [("part", blamed.Part.Title), ("name", name)];
                LeaveOut(blamed, new Note(blamed.Part, taken ? Texts.Get("script.partUsed", of) : Texts.Get("script.partNeeds", of)));
            }
            else
            {
                return script;
            }
        }
    }

    // Puts a change into a script; why not when it cannot go in.
    private static Note? CannotPut(Change change, Script script)
    {
        try
        {
            return change.Part.Put(script, change.Written) ? null : NotOurs(change.Part);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // As a function that somebody changed so that it does not end.
            return Failed(change.Part, exception);
        }
    }

    private void LeaveOut(Change change, Note why)
    {
        _notes.Add(why);
        _changes.Remove(change);
    }

    // A change to leave out, and the name it is for: one that takes a name the script still uses, or else uses a name that the
    // map does not have, or whose own part was not written.
    private (Change Change, string Name, bool Taken)? Undeclared(Script script)
    {
        if (_changes.Count == 0)
        {
            return null;
        }

        foreach (var name in UsedIn(script).Except(TakenNames.DeclaredIn(script)).Order(StringComparer.Ordinal))
        {
            if (_changes.Find(change =>
                TakenNames.Has(change.Made.Declarations, name) && !TakenNames.Has(change.Written.Declarations, name)) is { } takes)
            {
                return (takes, name, true);
            }

            if (_changes.Find(change => TakenNames.Has(change.Written.All, name)) is { } needs)
            {
                return (needs, name, false);
            }
        }

        return null;
    }

    // The names that the script's functions use. A save of the triggers writes them again, so what the ones in the script use counts for
    // nothing.
    private HashSet<string> UsedIn(Script script)
    {
        var again = _job.Triggers != null && script.TriggerPlaces() is var (items, code) ? new[] { items, code } : [];
        var lines = Enumerable.Range(script.GlobalsEnd, script.Lines.Count - script.GlobalsEnd)
            .Where(at => !again.Any(range => at >= range.From && at < range.To))
            .Select(at => script.Lines[at]);
        var used = ScriptCode.Of(lines, script.Lua).Split('\n').SelectMany(line => TakenNames.In(Uses(line)));
        return used.Concat(TakenNames.In(_job.Triggers?.Uses(script.Lua) ?? "")).ToHashSet(StringComparer.Ordinal);

        // A line that starts a function only names it, but in Lua the whole of one can stand there.
        string Uses(string line) => Script.FunctionIn(line) == null ? line : script.Lua ? line[(line.IndexOf(')', StringComparison.Ordinal) + 1)..] : "";
    }

    // What the user hears of the units and items that a save took out of the script, when code in it still uses them: that then
    // does nothing. A destructable's part stays as it was.
    private IEnumerable<string> Lost(Script script)
    {
        var lost = _set.Intersect(_wanted).Except(script.SetThings()).Intersect(script.UsedThings()).Order(StringComparer.Ordinal).ToList();
        return lost.Count == 0 ? [] :
        [
            Texts.Get("script.thingsLost", ("names", Listed(lost))),
        ];
    }

    /// <summary>Names for a note, the first ones of many.</summary>
    public static string Listed(IReadOnlyList<string> names) => string.Join(", ", names.Take(Most)) + (names.Count > Most ? ", …" : "");

    // Whether most of what a script makes is in none of the map's files, as an optimised map's: World Editor would take it out.
    private static bool IsAlone(PlacedPart part, ScriptSources files, Content have, Content made)
    {
        return (have.Any && files.Read(part.Files[0]) == null) || Count(made) * 2 < Count(have);

        static int Count(Content content) => content.All.Count(line => MakesThing().IsMatch(line));
    }

    [GeneratedRegex(@"\b(?:\w*Create\w*(?:Unit|Item|Destructable|Goldmine|Sound|CameraSetup)|Rect)\w*\s*\(")]
    private static partial Regex MakesThing();

    private static Note NotOurs(PlacedPart part) => new(part, Texts.Get("script.partCut", ("part", part.Title)));

    private static Note Failed(PlacedPart part, Exception why) =>
        new(part, Texts.Get("script.partFailed", ("part", part.Title), ("reason", why.Message)));

    // A part to write: as the script has it, and as it is to be.
    private sealed record Change(PlacedPart Part, Content Made, Content Written);

    // Why a part is not written.
    private sealed record Note(PlacedPart Part, string Text);
}
