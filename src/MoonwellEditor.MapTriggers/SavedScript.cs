using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Files.Sounds;
using MoonwellEditor.MapScript;
using MoonwellEditor.Objects;
using MoonwellEditor.Session;
using MoonwellEditor.Triggers;
using War3Net.Build.Widget;
using FilesBefore = System.Collections.Generic.IReadOnlyDictionary<string, byte[]?>;
using MapCustomTextTriggers = War3Net.Build.Script.MapCustomTextTriggers;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.MapTriggers;

/// <summary>
/// The open map's script, as saves write it. What cannot go into it stays behind the map's files there, and the next save tries again.
/// </summary>
/// <param name="map">The open map, which has its objects.</param>
/// <param name="game">The game's standard data.</param>
/// <param name="sounds">The game's sounds, whose values the script goes by.</param>
internal sealed class SavedScript(OpenMap map, GameData game, GameSounds sounds)
{
    // The scripts that saves have put, until a save has written everything.
    private readonly List<Attempt> _attempts = [];

    // What the last save left behind, null before the first one; and what the save that is running leaves so.
    private Behind? _behind;
    private Behind? _left;

    /// <summary>
    /// Whether the script has kept other triggers than the map's. Each save tries again then, also the first one since the map was
    /// opened.
    /// </summary>
    public bool KeepsOthers => _behind?.Triggers != null;

    /// <summary>Begins a save.</summary>
    /// <param name="kept">The triggers the script has kept by what the map's files say, which counts for the first save.</param>
    public void Begin(KeptTriggers? kept) =>
        _behind ??= new Behind(new Dictionary<string, FilesBefore>(), kept == null ? null : new TriggersBefore(kept, new Dictionary<string, byte[]?>()));

    /// <summary>Puts the script a save makes: its parts whose files the save changed, and those that are behind.</summary>
    /// <param name="save">The save, with what the map's other parts put.</param>
    /// <param name="triggers">The triggers when the script is to have them; null when it has them already, or cannot.</param>
    /// <param name="saved">The triggers as the map's files had them before.</param>
    /// <returns>The triggers that the script has instead of the map's; null when it has those.</returns>
    public KeptTriggers? Write(SaveFiles save, TriggerDocument? triggers, TriggerState? saved)
    {
        var behind = _behind!;

        // A save that failed may have written the script and not what it was made from. The next one starts from the script
        // before it, as if none had failed: so it takes back what was undone since, and leaves alone what nobody edited.
        var failed = _attempts.FindLast(attempt => FileBytes.Same(attempt.Script, save.Before(attempt.Name)));
        byte[]? Before(string name) =>
            behind.Triggers?.Files.GetValueOrDefault(name) is { } made ? made
            : failed != null && failed.Before.TryGetValue(name, out var bytes) ? bytes
            : save.Before(name);

        _left = behind;
        var changed = PlacedScript.SourceFiles.Where(name => !FileBytes.Same(Before(name), save.Read(name)))
            .Concat(save.Written.Where(SoundFile.IsNamedSo))
            .ToHashSet(StringComparer.Ordinal);
        if (failed != null || changed.Count > 0 || triggers != null || behind.Parts.Count > 0)
        {
            var script = ScriptOf(save, Before, triggers != null, out var problem);
            if (script != null)
            {
                _left = Rewrite(script, save, Before, changed, triggers, saved);
            }
            else if (problem != null)
            {
                save.Note(problem);
            }
        }

        return _left.Triggers?.Known;
    }

    /// <summary>Notes that a save has written everything.</summary>
    public void Saved()
    {
        _attempts.Clear();
        _behind = _left;
    }

    // The script as it was before a save. Null when there is none to write, with a problem when the user should hear of it.
    private ScriptBefore? ScriptOf(SaveFiles save, Func<string, byte[]?> before, bool triggers, out string? problem)
    {
        MapInfo? info;
        try
        {
            info = TriggersPart.InfoIn(save.Read);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // War3Net throws whatever a broken file makes it throw.
            problem = Texts.Get("script.failed", ("reason", exception.Message));
            return null;
        }

        var name = info == null ? null : ScriptFile.Find(info.ScriptLanguage, map.Store.IsArchive, save.Read);
        if (info == null || name == null)
        {
            // A Moonwell project's map has none: its build makes one from the map's files, but not from its triggers.
            problem = triggers
                ? Texts.Get("script.none", ("name", info == null ? MapInfo.FileName : ScriptFile.NameOf(info.ScriptLanguage)))
                : null;
            return null;
        }

        var text = ScriptFile.TextOf(before(name)!);
        problem = map.Store.WriteProblem(name) ?? (text == null ? Texts.Get("script.encoding", ("name", name)) : null);
        return problem == null ? new ScriptBefore(info, name, text!) : null;
    }

    // Writes the parts of the script again that changed or are behind, and gives what is behind after that.
    private Behind Rewrite(
        ScriptBefore script,
        SaveFiles save,
        Func<string, byte[]?> before,
        IReadOnlySet<string> changed,
        TriggerDocument? triggers,
        TriggerState? saved)
    {
        var behind = _behind!;
        var had = behind.Triggers ?? (triggers == null
            ? null
            : new TriggersBefore(
                triggers.Kept(saved!, script.Info),
                new[] { War3Net.Build.Script.MapTriggers.FileName, MapCustomTextTriggers.FileName }.ToDictionary(name => name, before)));
        string? problem = null;
        var code = triggers?.Code(script.Info, out problem, had?.Known);

        // Triggers that make what the script has were changed back.
        code = code != null && code.Hash() == had?.Known.Code ? null : code;
        var objects = new ScriptObjects(
            map.Part<ObjectsPart>(), sounds, path => save.Changed(path) ? save.Read(path) : map.Store.ReadImport(path));
        var objectsBefore = PlacedScript.ObjectFiles.Any(changed.Contains) ? ScriptObjects.Before(map, game, sounds, before) : objects;
        var change = PlacedScript.Write(
            script.Text,
            objectsBefore.With(before),
            objects.With(save.Read),
            changed,
            code,
            map.Store.WriteProblem(MapDoodads.FileName) == null,
            behind.Parts.ToDictionary(part => part.Key, part => SourcesOf(part.Value, before)));
        foreach (var note in change.Notes)
        {
            save.Note(note);
        }

        if (problem != null)
        {
            save.Note(Texts.Get("script.triggersKept", ("reason", problem)));
        }

        if (change.Doodads is { } doodads)
        {
            save.PutAhead(MapDoodads.FileName, doodads);
        }

        // One that stays as it was is put too: a save that failed may have written another over it.
        var bytes = change.Text is { } written ? ScriptFile.BytesOf(written) : before(script.Name)!;
        FilesBefore files = PlacedScript.SourceFiles.Append(script.Name).ToDictionary(file => file, before);
        if (!FileBytes.Same(bytes, save.Before(script.Name)))
        {
            save.PutAhead(script.Name, bytes);
            _attempts.Add(new Attempt(script.Name, bytes, files));
        }

        var keeps = triggers == null || problem != null || change.TriggersBehind;
        return new Behind(
            change.Behind.ToDictionary(part => part, part => behind.Parts.GetValueOrDefault(part) ?? files),
            keeps && had != null ? had with { Known = had.Known with { Script = ScriptFile.HashOf(bytes) } } : null);
    }

    // What a part was made from that has been behind since an earlier save.
    private ScriptSources SourcesOf(FilesBefore made, Func<string, byte[]?> before)
    {
        byte[]? Read(string file) => made.TryGetValue(file, out var bytes) ? bytes : before(file);
        return ScriptObjects.Before(map, game, sounds, Read).With(Read);
    }

    // A script before a save, with the map's info as the save has it so far.
    private sealed record ScriptBefore(MapInfo Info, string Name, string Text);

    // A script a save has put, and the files as they were before that save and any that failed before it: the script and what it is
    // made from.
    private sealed record Attempt(string Name, byte[] Script, FilesBefore Before);

    // The triggers a script has, with their files, which are not known any more once the map was opened again.
    private sealed record TriggersBefore(KeptTriggers Known, FilesBefore Files);

    // What of a script is behind the map's files: parts, by what a note calls them, each with the files it was made from, and the
    // triggers it has; null when it has the map's.
    private sealed record Behind(IReadOnlyDictionary<string, FilesBefore> Parts, TriggersBefore? Triggers);
}
