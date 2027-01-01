using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Files.Sounds;
using MoonwellEditor.MapScript;
using MoonwellEditor.Objects;
using MoonwellEditor.Session;
using MoonwellEditor.Triggers;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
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
/// <param name="functions">The game's functions, for the triggers of a script that starts anew.</param>
internal sealed class SavedScript(OpenMap map, GameData game, GameSounds sounds, GameFunctions functions)
{
    // The files with the user's own code. While one is damaged, nobody can tell what of the script is from it.
    private static readonly string[] OwnCode = [War3Net.Build.Script.MapTriggers.FileName, MapCustomTextTriggers.FileName];

    // The scripts that saves have left on the disk, until one has written everything.
    private readonly List<Attempt> _attempts = [];

    // What the last save left behind, null before the first one; and what the save that is running leaves so.
    private Behind? _behind;
    private Behind? _left;

    // The language that a save has just given the script, until one has written everything.
    private ScriptLanguage? _switched;

    /// <summary>
    /// Whether the script has kept other triggers than the map's. Each save tries again then, also the first one since the map was
    /// opened.
    /// </summary>
    public bool KeepsOthers =>
        _behind == null
            ? KeptTriggers.In(name => MissingFiles.OrNull(() => map.Store.Read(name)), map.Store.IsArchive) != null
            : _behind.Triggers != null;

    /// <summary>Begins a save.</summary>
    /// <param name="kept">The triggers the script has kept by what the map's files say, which counts for the first save.</param>
    public void Begin(KeptTriggers? kept) =>
        _behind ??= new Behind(
            new Dictionary<string, FilesBefore>(),
            kept == null ? null : new TriggersBefore(kept, new Dictionary<string, byte[]?>()),
            new HashSet<string>());

    /// <summary>
    /// Whether a save gives the script the other language: the map's info says that it has it, and the script there is does not. One that
    /// lies there in the new language when the info gets that is not the map's.
    /// </summary>
    public bool Switches(SaveFiles save)
    {
        try
        {
            return TriggersPart.InfoIn(name => Whole(save, name)) is { ScriptLanguage: var language }
                && (_switched == language || (Find(Other(language)) != null && (Find(language) == null || IsNew(language))));
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // What a broken info says of it, nobody knows.
            return false;
        }

        string? Find(ScriptLanguage language) => ScriptFile.Find(language, map.Store.IsArchive, save.Read);

        // A save that failed can have left the one of the language that was taken back.
        bool IsNew(ScriptLanguage language) =>
            _switched == null && TriggersPart.InfoIn(save.Before) is { } before && before.ScriptLanguage != language;
    }

    /// <summary>Goes on from what the save left behind that made the map's files from another map.</summary>
    public void TakeOver(SavedScript from) => _behind = from._left;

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
            behind.Triggers?.Files.TryGetValue(name, out var made) == true ? made
            : failed != null && failed.Before.TryGetValue(name, out var bytes) ? bytes
            : save.Before(name);

        // A sound's file that is another one now counts until the script has how long that plays.
        var replaced = SoundsIn(save).Concat(behind.Sounds).Concat(failed?.Sounds ?? new HashSet<string>()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var changed = PlacedScript.SourceFiles.Where(name => !FileBytes.Same(Before(name), save.Read(name))
                && (name != WtsFile.FileName || PlacedScript.OtherHeading(Before, save.Read)))
            .Concat(replaced)
            .ToHashSet(StringComparer.Ordinal);
        _left = behind;
        if (failed == null && changed.Count == 0 && triggers == null && behind.Parts.Count == 0)
        {
            return behind.Triggers?.Known;
        }

        if (ScriptOf(save, Before, triggers != null) is { } script)
        {
            FilesBefore files = PlacedScript.SourceFiles.Append(script.Name).ToDictionary(file => file, Before);
            var had = behind.Triggers ?? (triggers == null
                ? null
                : new TriggersBefore(
                    triggers.Kept(saved!, script.Info),
                    new[] { War3Net.Build.Script.MapTriggers.FileName, MapCustomTextTriggers.FileName }.ToDictionary(name => name, Before)));
            var (bytes, parts, keeps, unread) = script.Text == null
                ? Leave(script, save, Before, changed)
                : Rewrite(script, script.Text, save, Before, changed, triggers, had);
            _left = new Behind(
                parts.ToDictionary(part => part, part => behind.Parts.GetValueOrDefault(part) ?? files),
                keeps && had != null ? had with { Known = had.Known with { Script = ScriptFile.HashOf(bytes) } } : null,
                parts.Contains(Texts.Get("script.part.sounds")) ? replaced : unread);

            // A save that fails can have written some of the files without the script being another one.
            if (!save.Copies)
            {
                _attempts.RemoveAll(attempt => attempt.Name == script.Name && FileBytes.Same(attempt.Script, bytes));
                _attempts.Add(new Attempt(script.Name, bytes, files, replaced));
            }
        }

        return _left.Triggers?.Known;
    }

    /// <summary>
    /// Why no other script, made from the map's files, can take the place of the one there is: that has code which is in none of them, such
    /// as the triggers of a protected map. Null when one can, and when the map has no script.
    /// </summary>
    /// <param name="read">Gives a file as it is on disk.</param>
    /// <param name="triggers">The triggers.</param>
    /// <param name="saved">What they are on disk.</param>
    public string? AgainstAnew(Func<string, byte[]?> read, TriggerDocument triggers, TriggerState saved)
    {
        try
        {
            if (ScriptIn(read) is not var (info, name))
            {
                return null;
            }

            var reason = Texts.Get("script.notText", ("name", name));
            if (ScriptFile.TextOf(read(name)!) is not { } text || triggers.Code(Then(saved), info, out reason) is not { } code)
            {
                return Texts.Get("script.notCompared", ("reason", reason));
            }

            byte[]? Before(string file) => file == MapInfo.FileName ? Bytes(info)
                : _behind?.Triggers?.Files.TryGetValue(file, out var made) == true ? made
                : read(file);
            var behind = _behind?.Parts.ToDictionary(part => part.Key, part => SourcesOf(part.Value, Before));
            return PlacedScript.Alone(text, ScriptObjects.Before(map, game, sounds, read).With(Before), code, behind) is { } alone
                ? Texts.Get("script.alone", ("names", alone))
                : null;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // War3Net throws whatever a broken file makes it throw.
            return Texts.Get("script.notCompared", ("reason", exception.Message));
        }

        static byte[] Bytes(MapInfo info)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write(info);
            writer.Flush();
            return stream.ToArray();
        }
    }

    /// <summary>
    /// Puts a script in the other language in the place of the one there is: that of a map with nothing in it, with all that is made from
    /// this map's files and its triggers. One with code that is in none of them stays as it is (<see cref="AgainstAnew"/>).
    /// </summary>
    /// <inheritdoc cref="Write"/>
    public KeptTriggers? Switch(SaveFiles save, TriggerDocument? triggers, TriggerState? saved)
    {
        var info = TriggersPart.InfoIn(name => Whole(save, name))!;
        var name = ScriptFile.NameOf(info.ScriptLanguage);

        // A save that failed can have put a script there already, and that one is made from the map's files. JASS would be in the Lua as it is:
        // code that was switched off when the map got the other language, or that of a map whose info says another one than its script has.
        var problem = map.Store.WriteProblem(name)
            ?? (triggers != null && _switched == null ? AgainstAnew(save.Before, triggers, saved!) : null)
            ?? (info.ScriptLanguage == ScriptLanguage.Lua ? triggers?.CodeFrom(Then(saved!)) : null);
        IReadOnlyDictionary<string, byte[]?>? blank = null;
        KeptTriggers? had = null;
        TriggerCode? code = null;
        if (problem == null)
        {
            try
            {
                var catalog = functions.Need();
                if (triggers != null)
                {
                    blank = BlankMap.Files(info.ScriptLanguage == ScriptLanguage.Lua, [.. PlacedScript.SourceFiles, name]);
                    byte[]? BlankFile(string file) => blank.GetValueOrDefault(file);
                    var none = TriggerDocument.Read(BlankFile, catalog);
                    had = none.Kept(none.State, TriggersPart.InfoIn(BlankFile));
                    code = triggers.Code(info, out problem, had);
                }
            }
            catch (Bridge.RefusedException refused)
            {
                problem = refused.Message;
            }
        }

        if (code == null)
        {
            save.Note(Texts.Get("script.notSwitched", ("reason", problem ?? "")));
            _left = Stays(save, triggers, saved);
            return _left.Triggers?.Known;
        }

        byte[]? Blank(string file) => blank!.GetValueOrDefault(file);

        var objects = ObjectsIn(save);
        var change = PlacedScript.Write(
            ScriptFile.TextOf(Blank(name)!)!,
            ScriptObjects.Before(map, game, sounds, Blank).With(Blank),
            objects.With(file => Whole(save, file)),
            PlacedScript.SourceFiles.ToHashSet(StringComparer.Ordinal),
            code,
            map.Store.WriteProblem(MapDoodads.FileName) == null);
        foreach (var note in change.Notes)
        {
            save.Note(note);
        }

        if (_switched == null && save.Read(name) != null)
        {
            save.Note(Texts.Get("script.replaced", ("name", name)));
        }

        var unread = NoteUnread(save, objects, change);
        PutMarks(save, change.Doodads);
        var bytes = change.Text is { } text ? PutScript(save, name, ScriptFile.BytesOf(text)) : PutScript(save, name, Blank(name)!);
        foreach (var old in ScriptFile.Names.Where(old => ScriptFile.IsIn(old, Other(info.ScriptLanguage)) && IsRead(old) && save.Read(old) != null).ToList())
        {
            save.Remove(old);
        }

        var files = PlacedScript.SourceFiles.ToDictionary(file => file, Blank);
        _left = new Behind(
            change.Behind.ToDictionary(part => part, _ => (FilesBefore)files),
            change.TriggersBehind ? new TriggersBefore(had! with { Script = ScriptFile.HashOf(bytes) }, files) : null,
            unread);
        if (!save.Copies)
        {
            _switched = info.ScriptLanguage;
        }

        return _left.Triggers?.Known;
    }

    /// <summary>Notes that a save has written everything.</summary>
    public void Saved()
    {
        _attempts.Clear();
        _switched = null;
        _behind = _left;
    }

    // What is behind once a save has left the script in the language that it had.
    private Behind Stays(SaveFiles save, TriggerDocument? triggers, TriggerState? saved)
    {
        var (behind, files) = (_behind!, PlacedScript.SourceFiles.ToDictionary(file => file, save.Before));
        var changed = files.Keys.Where(name => !FileBytes.Same(files[name], save.Read(name))).ToHashSet(StringComparer.Ordinal);
        var had = behind.Triggers;
        if (had == null && triggers?.State.SameTriggers(saved!) == false && ScriptIn(save.Before) is var (info, script))
        {
            had = new TriggersBefore(
                triggers.Kept(saved!, info) with { Script = ScriptFile.HashOf(save.Read(script)!) }, OwnCode.ToDictionary(name => name, save.Before));
        }

        return new Behind(
            PlacedScript.PartsFrom(changed).Union(behind.Parts.Keys).ToDictionary(part => part, part => behind.Parts.GetValueOrDefault(part) ?? files),
            had,
            behind.Sounds.Union(SoundsIn(save)).ToHashSet(StringComparer.OrdinalIgnoreCase));
    }

    // The triggers that the script was made with: older ones than those on disk while it has kept them.
    private TriggerState Then(TriggerState saved) => _behind?.Triggers is { Files: { Count: > 0 } files }
        ? TriggerDocument.Read(files.GetValueOrDefault, functions.Need()).State
        : saved;

    // The map's script, by its name, with the map's info, which has the language of it here though it can say the other one. Null for none.
    private (MapInfo Info, string Name)? ScriptIn(Func<string, byte[]?> read)
    {
        if (TriggersPart.InfoIn(read) is not { } info)
        {
            return null;
        }

        foreach (var language in new[] { info.ScriptLanguage, Other(info.ScriptLanguage) })
        {
            if (ScriptFile.Find(language, map.Store.IsArchive, read) is { } name)
            {
                info.ScriptLanguage = language;
                return (info, name);
            }
        }

        return null;
    }

    // Whether the game reads a script from there: from a folder map only the one at the top.
    private bool IsRead(string script) => map.Store.IsArchive || !script.Contains('\\');

    private static ScriptLanguage Other(ScriptLanguage language) => language == ScriptLanguage.Lua ? ScriptLanguage.Jass : ScriptLanguage.Lua;

    // The map's objects and sounds, as a save leaves them.
    private ScriptObjects ObjectsIn(SaveFiles save) => new(
        ScriptObjects.After(map, game, name => Whole(save, name)),
        sounds,
        new MapSoundFiles(path => save.Changed(path) ? save.Read(path) : map.Store.ReadImport(path), map.ImportsWith));

    // The files of the map's sounds that a save puts, by whatever names: each by the one that a sound has for it, though it may be for one
    // graphics mode or language.
    private static IEnumerable<string> SoundsIn(SaveFiles save)
    {
        var others = save.Written.Except(PlacedScript.SourceFiles).Select(path => ImportPath.Of(path).Name).ToList();
        var named = others.TrueForAll(SoundFile.IsNamedSo) ? null : PlacedScript.SoundFiles(save.Read);
        return others.Where(name => SoundFile.IsNamedSo(name) || named!.Contains(name));
    }

    // The script as it was before a save. Null when the map has none. One that cannot be read or written has no text, and the user hears
    // why.
    private ScriptBefore? ScriptOf(SaveFiles save, Func<string, byte[]?> before, bool triggers)
    {
        MapInfo? info;
        string? name;
        try
        {
            info = TriggersPart.InfoIn(name => Whole(save, name));
            name = info == null ? null : ScriptFile.Find(info.ScriptLanguage, map.Store.IsArchive, file => Whole(save, file));
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // War3Net throws whatever a broken file makes it throw. A script that is damaged itself has nothing to be made from.
            save.Note(Texts.Get("script.failed", ("reason", exception.Message)));
            return ScriptFile.Names.FirstOrDefault(file => IsRead(file) && save.Read(file) != null) is { } there
                ? new ScriptBefore(null, there, null)
                : null;
        }

        if (info == null || name == null)
        {
            // A Moonwell project's map has none: its build makes one from the map's files, but not from its triggers.
            if (triggers)
            {
                save.Note(Texts.Get("script.none", ("name", info == null ? MapInfo.FileName : ScriptFile.NameOf(info.ScriptLanguage))));
            }

            return null;
        }

        var text = ScriptFile.TextOf(before(name)!);
        if ((map.Store.WriteProblem(name) ?? (text == null ? Texts.Get("script.encoding", ("name", name)) : null)) is { } problem)
        {
            save.Note(problem);
            text = null;
        }

        return new ScriptBefore(info, name, text);
    }

    // Leaves a script that cannot be read or written as it was: all that the save changes is behind then.
    private (byte[] Script, IReadOnlyList<string> Parts, bool KeepsTriggers, IReadOnlySet<string> Unread) Leave(
        ScriptBefore script, SaveFiles save, Func<string, byte[]?> before, IReadOnlySet<string> changed)
    {
        PutMarks(save, PlacedScript.KeepMarks(before, save.Read));
        return (
            PutScript(save, script.Name, before(script.Name)!),
            [.. PlacedScript.PartsFrom(changed).Union(_behind!.Parts.Keys)],
            true,
            new HashSet<string>());
    }

    // Writes the parts of the script again that changed or are behind, and gives what is behind after that, and the sounds' files that could
    // not be read for it.
    private (byte[] Script, IReadOnlyList<string> Parts, bool KeepsTriggers, IReadOnlySet<string> Unread) Rewrite(
        ScriptBefore script,
        string text,
        SaveFiles save,
        Func<string, byte[]?> before,
        IReadOnlySet<string> changed,
        TriggerDocument? triggers,
        TriggersBefore? had)
    {
        string? problem = null;
        var code = triggers?.Code(script.Info!, out problem, had?.Known);

        // Triggers that make what the script has were changed back.
        code = code != null && code.Hash() == had?.Known.Code ? null : code;
        var objects = ObjectsIn(save);

        // Their standard values go by the map's info, which says the data version.
        var objectsBefore = PlacedScript.ObjectFiles.Append(MapInfo.FileName).Any(changed.Contains) ? ScriptObjects.Before(map, game, sounds, before) : objects;
        var change = PlacedScript.Write(
            text,
            objectsBefore.With(before) with { OlderCode = had?.Files.Count == 0 || OwnCode.Any(save.IsDamaged) },
            objects.With(name => Whole(save, name)),
            changed,
            code,
            map.Store.WriteProblem(MapDoodads.FileName) == null,
            _behind!.Parts.ToDictionary(part => part.Key, part => SourcesOf(part.Value, before)));
        foreach (var note in change.Notes)
        {
            save.Note(note);
        }

        var unread = NoteUnread(save, objects, change);
        if (problem != null)
        {
            save.Note(Texts.Get("script.triggersKept", ("reason", problem)));
        }

        PutMarks(save, change.Doodads);

        // One that stays as it was is put too: a save that failed may have written another over it.
        var bytes = PutScript(save, script.Name, change.Text is { } written ? ScriptFile.BytesOf(written) : before(script.Name)!);
        return (bytes, change.Behind, triggers == null || problem != null || change.TriggersBehind, unread);
    }

    // Gives the files of the sounds that the script has without having their lengths.
    private static IReadOnlySet<string> NoteUnread(SaveFiles save, ScriptObjects objects, ScriptChange change)
    {
        if (change.Behind.Contains(Texts.Get("script.part.sounds")))
        {
            return new HashSet<string>();
        }

        foreach (var name in objects.Unread)
        {
            save.Note(Texts.Get("script.soundUnread", ("name", name)));
        }

        return objects.Unread;
    }

    // A file as the save has it, for the script to be made from. A damaged one is not the same as none: what the script has from it has to
    // stay.
    private byte[]? Whole(SaveFiles save, string name) => save.IsDamaged(name) && !save.Changed(name)
        ? throw MapArchiveException.Damaged(map.Store.Path, name, Texts.Get("archive.cannotDecompress"))
        : save.Read(name);

    private static byte[] PutScript(SaveFiles save, string name, byte[] bytes)
    {
        if (!FileBytes.Same(bytes, save.Read(name)))
        {
            save.PutAhead(name, bytes);
        }

        return bytes;
    }

    private void PutMarks(SaveFiles save, byte[]? doodads)
    {
        if (doodads != null && map.Store.WriteProblem(MapDoodads.FileName) == null)
        {
            save.PutAhead(MapDoodads.FileName, doodads);
        }
    }

    // What a part was made from that has been behind since an earlier save.
    private ScriptSources SourcesOf(FilesBefore made, Func<string, byte[]?> before)
    {
        byte[]? Read(string file) => made.TryGetValue(file, out var bytes) ? bytes : before(file);
        return ScriptObjects.Before(map, game, sounds, Read).With(Read);
    }

    // A script before a save, with the map's info as the save has it so far. It has its info always when it has its text.
    private sealed record ScriptBefore(MapInfo? Info, string Name, string? Text);

    // A script as a save leaves it, and the files as they were before that save and any that failed before it: the script and what it is
    // made from; and the sounds' files that they have replaced.
    private sealed record Attempt(string Name, byte[] Script, FilesBefore Before, IReadOnlySet<string> Sounds);

    // The triggers a script has, with their files, which are not known any more once the map was opened again.
    private sealed record TriggersBefore(KeptTriggers Known, FilesBefore Files);

    // What of a script is behind the map's files: parts, by what a note calls them, each with the files it was made from; the triggers it
    // has, null when it has the map's; and the sounds' files that are other ones than those it has the lengths of, or that could not be read
    // for them.
    private sealed record Behind(IReadOnlyDictionary<string, FilesBefore> Parts, TriggersBefore? Triggers, IReadOnlySet<string> Sounds);
}
