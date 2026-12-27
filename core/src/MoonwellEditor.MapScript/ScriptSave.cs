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
    IReadOnlyDictionary<string, ScriptSources>? Behind);

/// <summary>
/// One save of a script: finds the parts that are other ones now, and puts them and the triggers' code into a copy of it. What cannot
/// go in is left out, with a note for the user, and the rest is saved without it.
/// </summary>
internal sealed class ScriptSave
{
    // How many names a note has.
    private const int Most = 3;

    private readonly ScriptJob _job;
    private readonly Script _old;
    private readonly SoundLengths _lengths;
    private readonly PlacedFiles _was;
    private readonly PlacedFiles _now;

    // The placed things that the script sets a variable for, and those that it is to have one for.
    private readonly HashSet<string> _set;
    private readonly HashSet<string> _wanted;

    // Those that are in one of the two alone.
    private readonly List<string> _otherNames;

    // The map's war3map.doo with other marks; null when it stays as it is.
    private readonly byte[]? _doodads;

    private readonly List<Change> _changes = [];
    private readonly List<Note> _notes = [];

    private ScriptSave(ScriptJob job, Script old, SoundLengths lengths, SoundLengths lengthsNow)
    {
        _job = job;
        _old = old;
        _lengths = lengths;
        _was = new PlacedFiles(job.Before) { SoundLengths = lengths };
        _now = new PlacedFiles(job.After) { SoundLengths = lengthsNow };

        // A thing that the triggers do not name any longer loses its variable. One that those in the script name has it set
        // again once it is back on the map, as after an undo.
        _set = old.SetThings();
        _wanted = job.Triggers is { } triggers
            ? [.. triggers.Placed, .. triggers.InTexts, .. TriggerNames.PlacedIn(triggers.Uses(old.Lua))]
            : [.. _set, .. old.DeclaredThings().Intersect(old.UsedThings())];
        _otherNames = [.. _wanted.Except(_set), .. _set.Except(_wanted)];
        _doodads = job.Marks && (job.Triggers != null || job.Changed.Contains(MapDoodads.FileName))
            ? _now.Mark(_was, _wanted, _set)
            : null;
    }

    /// <summary>Does it.</summary>
    public static ScriptChange Write(ScriptJob job)
    {
        ScriptSave save;
        try
        {
            var old = new Script(job.Script, new PlacedFiles(job.After).Lua, new PlacedFiles(job.Before).UserCode);
            save = new ScriptSave(job, old, SoundLengths.In(old, []), SoundLengths.In(old, job.Changed));
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            var left = PlacedPart.All.Where(part => part.IsMadeFrom(job.Changed)).Select(part => part.Title);
            return new ScriptChange(null, [Texts.Get("script.failed", ("reason", exception.Message))])
            {
                Behind = [.. left.Union(job.Behind?.Keys ?? [])], TriggersBehind = job.Triggers != null,
            };
        }

        return save.Write();
    }

    private ScriptChange Write()
    {
        foreach (var part in PlacedPart.All)
        {
            Compare(part);
        }

        var script = Apply();
        if (_doodads != null && _notes.Find(note => note.Part is DestructablesPart) is { } kept)
        {
            return WithoutMarks(kept);
        }

        if (_job.Triggers is { } triggers && new TriggersPut(script, triggers, _now, _wanted).Put() is { } reason)
        {
            return WithoutTriggers(reason);
        }

        return new ScriptChange(
            script.Lines.SequenceEqual(_old.Lines) ? null : script.ToString(),
            [.. _notes.Select(note => note.Text), .. Lost(script), .. _job.Triggers?.Notes ?? []],
            _doodads)
        {
            Behind = [.. _notes.Select(note => note.Part.Title)],
        };
    }

    // The script makes the destructables it made, so the marks stay on those.
    private ScriptChange WithoutMarks(Note kept)
    {
        var unmarked = Write(_job with { Marks = false });
        return unmarked with
        {
            Notes = [.. new[] { kept.Text }.Union(unmarked.Notes)],
            Behind = [.. unmarked.Behind.Union([kept.Part.Title])],
        };
    }

    private ScriptChange WithoutTriggers(string reason)
    {
        var without = Write(_job with { Triggers = null });
        return without with
        {
            Notes = [.. without.Notes, Texts.Get("script.triggersKept", ("reason", reason))],
            TriggersBehind = true,
        };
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
            var made = part.Write(late == null ? _was : new PlacedFiles(late) { SoundLengths = _lengths }, part.NamesIn(_old, _set));
            var written = part.Write(_now, _wanted);
            if (have.Same(written) || (made.Same(written) && !part.AlwaysFollows(_job.Changed)))
            {
                // The script has it already, or nothing in the script comes from what changed.
            }
            else if (have.Same(made))
            {
                _changes.Add(new Change(part, made, written));
            }
            else if (newFiles)
            {
                _notes.Add(NotOurs(part));
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            _notes.Add(new Note(part, Texts.Get("script.partFailed", ("part", part.Title), ("reason", exception.Message))));
        }
    }

    // The script with the changes in it. One that cannot be put in is left out, and so is one that would leave the script
    // using a name nothing declares.
    private Script Apply()
    {
        while (true)
        {
            var script = _old.Copy();
            if (_changes.Find(change => !change.Part.Put(script, change.Written)) is { } cut)
            {
                LeaveOut(cut, NotOurs(cut.Part));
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
        var used = TakenNames.In(_job.Triggers?.Uses(script.Lua) ?? "").ToHashSet(StringComparer.Ordinal);
        for (var i = script.GlobalsEnd; i < script.Lines.Count; i++)
        {
            if (!Script.IsFunction(script.Lines[i]) && !again.Any(range => i >= range.From && i < range.To))
            {
                used.UnionWith(TakenNames.In(script.Lines[i]));
            }
        }

        return used;
    }

    // What the user hears of the units and items that a save took out of the script, when code in it still uses them: that then
    // does nothing. A destructable's part stays as it was.
    private IEnumerable<string> Lost(Script script)
    {
        var lost = _set.Intersect(_wanted).Except(script.SetThings()).Intersect(script.UsedThings()).Order(StringComparer.Ordinal).ToList();
        return lost.Count == 0 ? [] :
        [
            Texts.Get("script.thingsLost", ("names", string.Join(", ", lost.Take(Most)) + (lost.Count > Most ? ", …" : ""))),
        ];
    }

    private static Note NotOurs(PlacedPart part) => new(part, Texts.Get("script.partCut", ("part", part.Title)));

    // A part to write: as the script has it, and as it is to be.
    private sealed record Change(PlacedPart Part, Content Made, Content Written);

    // Why a part is not written.
    private sealed record Note(PlacedPart Part, string Text);
}
