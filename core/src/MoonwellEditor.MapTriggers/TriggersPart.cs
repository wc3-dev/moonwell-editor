using System.Buffers;
using System.Globalization;
using System.Text;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Files.Sounds;
using MoonwellEditor.MapScript;
using MoonwellEditor.Objects;
using MoonwellEditor.Session;
using MoonwellEditor.Triggers;
using War3Net.Build.Audio;
using War3Net.Build.Extensions;
using War3Net.Build.Import;
using War3Net.Build.Info;
using War3Net.Build.Widget;
using MapCustomTextTriggers = War3Net.Build.Script.MapCustomTextTriggers;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.MapTriggers;

/// <summary>
/// The open map's triggers, and its script, which World Editor makes from them and from what is placed on the map. So a save
/// that changed either writes those parts of the script again. It comes after the parts that put what is placed.
/// </summary>
/// <param name="map">The open map, which has its objects.</param>
/// <param name="game">The game's standard data.</param>
/// <param name="sounds">The game's sounds, whose values the script goes by.</param>
/// <param name="functions">The game's trigger functions.</param>
public sealed class TriggersPart(OpenMap map, GameData game, GameSounds sounds, GameFunctions functions) : IMapPart
{
    // The scripts that saves have put, until a save has written everything.
    private readonly List<Attempt> _attempts = [];

    // What of the script a save left behind the map's files, null before the first one; and what the save that is running leaves so.
    private Behind? _behind;
    private Behind? _left;
    private TriggerDocument? _document;
    private TriggerState? _saved;

    /// <inheritdoc/>
    public string Name => "triggers";

    /// <summary>None: the tree says why the triggers cannot be edited (<see cref="TriggerTree.Problem"/>).</summary>
    public IReadOnlyList<string> Problems => [];

    /// <summary>The triggers. Their files are read when they are first asked for, so a map opens without them.</summary>
    /// <exception cref="Bridge.RefusedException"><see cref="TriggersError.NoCatalog"/>.</exception>
    public TriggerDocument Document
    {
        get
        {
            if (_document == null)
            {
                IEnumerable<string> written = [.. TriggerDocument.SourceFiles, .. ScriptFile.Names];
                _document = TriggerDocument.Read(
                    map.Read, functions.Need(), written.Select(map.Store.WriteProblem).FirstOrDefault(problem => problem != null));
                _saved = _document.State;
            }

            return _document;
        }
    }

    /// <summary>What is on the map, looked up anew for each answer: it can have changed since the last one.</summary>
    public IMapNames Names => new OpenMapNames(map);

    /// <summary>What the page shows beside the cards.</summary>
    public TriggerTree Tree => new(Document.Tree, Document.Problem, Document.HeaderComment, Document.HeaderCode, Language);

    // Only the colours of the scripts depend on it, so a map whose info cannot be read still shows its triggers.
    private MapLanguage Language
    {
        get
        {
            try
            {
                return InfoIn(map.Now)?.ScriptLanguage == ScriptLanguage.Lua ? MapLanguage.Lua : MapLanguage.Jass;
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                return MapLanguage.Jass;
            }
        }
    }

    /// <summary>Makes an edit of the triggers, one step to undo, and gives its result.</summary>
    /// <exception cref="Bridge.RefusedException">A <see cref="TriggersError"/>; nothing is changed then.</exception>
    public T Edit<T>(Func<TriggerEdits, T> make)
    {
        var document = Document;
        var result = default(T);
        map.Do(this, edit => result = Make(edit, document, make));
        return result!;
    }

    /// <summary>Makes an edit that has no result.</summary>
    /// <inheritdoc cref="Edit{T}"/>
    public void Edit(Action<TriggerEdits> make) => Edit(edits =>
    {
        make(edits);
        return true;
    });

    /// <summary>
    /// Has the triggers that name such things follow, unless they cannot be read or edited: then they stay as they are, and a save
    /// says what of the script is behind.
    /// </summary>
    /// <inheritdoc/>
    public void Follow(Edit edit, IReadOnlyDictionary<string, string> names) =>
        Join(edit, names.Keys, edits => edits.Follow(names));

    /// <summary>
    /// Has the triggers that name such things name nothing there. Those that cannot be read or edited stay as they are, as in
    /// <see cref="Follow"/>.
    /// </summary>
    /// <inheritdoc/>
    public void Forget(Edit edit, IReadOnlySet<string> names) => Join(edit, names, edits => edits.Forget(names));

    /// <summary>Which triggers use things that are on the map, and in which it would be missed.</summary>
    /// <param name="names">The names in the script.</param>
    internal TriggerUses Uses(IReadOnlySet<string> names) => DocumentIf(() => IsNamed(names, TriggerDocument.SourceFiles)) is { } document
        ? new TriggerUses(document.Users(names), document.Emptied(edits => edits.Forget(names)))
        : new TriggerUses([], []);

    /// <summary>
    /// What of the triggers names a file: values, and the texts the user wrote, which do not follow it. Of a map whose triggers are
    /// not to be had, as a protected one or a Moonwell project's, what its script names.
    /// </summary>
    /// <inheritdoc/>
    public IEnumerable<FileUse> FileUses()
    {
        var document = _document;
        if (document == null)
        {
            try
            {
                // Not kept: a save would then hold the triggers' files, though nobody looked at them.
                document = TriggerDocument.Read(map.Store.Read, functions.Need());
            }
            catch (RefusedException)
            {
                // The game has not been read.
            }
        }

        return document is not { Problem: null } || !document.AllTexts().Any(text => text.Id != null)
            ? from name in ScriptFile.Names
              where map.Store.IsArchive || !name.Contains('\\')
              let script = map.Store.Read(name)
              where script != null
              from file in FileNamesIn.Text(string.Join('\n', Encoding.Latin1.GetString(script).Split('\n').Where(IsNotOfOthers)))
              select new FileUse(FileUser.File, file, name) { Follows = false }
            : from text in document.AllTexts()
              from file in FileNamesIn.Text(text.Text)
              select new FileUse(
                  text.Of switch { TriggerTextOf.Variable => FileUser.Variable, TriggerTextOf.Header => FileUser.Script, _ => FileUser.Trigger },
                  file,
                  text.Name,
                  text.Of == TriggerTextOf.Code ? Texts.Get("trigger.inCode") : "",
                  Id: text.Id?.ToString(CultureInfo.InvariantCulture))
              {
                  Follows = file == text.Text,
              };

        // The map's sounds and lights say themselves what they name, and a save writes these lines for them.
        static bool IsNotOfOthers(string line) =>
            !line.Contains("SetDayNightModels(", StringComparison.Ordinal) && !line.Contains("gg_snd_", StringComparison.Ordinal);
    }

    /// <inheritdoc/>
    public void FollowFiles(Edit edit, FileChanges files)
    {
        if (!files.Moved || DocumentIf(IsMoved) is not { Problem: null } document)
        {
            return;
        }

        var before = document.State;
        Make(edit, document, edits =>
        {
            edits.FollowFiles(path => files.Renamed(path));
            return true;
        });
        if (!document.State.SameTriggers(before))
        {
            edit.Touch(this);
        }

        bool IsMoved() => map.Store.Read(War3Net.Build.Script.MapTriggers.FileName) is { } bytes
            && FileNamesIn.Bytes(bytes).Any(name => files.Renamed(name) != null);
    }

    /// <inheritdoc/>
    public int Changes() => _document == null ? 0 : _document.State.DifferencesFrom(_saved!);

    /// <inheritdoc/>
    public void Write(SaveFiles save)
    {
        // When the script has kept other triggers, each save tries again, also the first one since the map was opened.
        var kept = KeptTriggers.In(save.Before, map.Store.IsArchive);
        var behind = _behind ??= Behind.Nothing with { Triggers = kept == null ? null : (kept, null) };
        var triggers = DocumentIf(() => behind.Triggers != null);

        // World Editor saves a map whose script has errors too: the files hold the triggers, whatever becomes of the script.
        foreach (var (name, bytes) in triggers?.FilesFor(save.Read) ?? [])
        {
            save.Put(name, bytes);
        }

        // A save that failed may have written the script and not what it was made from. The next one starts from the script
        // before it, as if none had failed: so it takes back what was undone since, and leaves alone what nobody edited.
        var failed = _attempts.FindLast(attempt => Same(attempt.Script, save.Before(attempt.Name)));
        byte[]? Before(string name) =>
            name == MapCustomTextTriggers.FileName && behind.Triggers?.Texts is { } texts ? texts
            : failed != null && failed.Before.TryGetValue(name, out var bytes) ? bytes
            : save.Before(name);

        _left = behind;
        var changed = PlacedScript.SourceFiles.Where(name => !Same(Before(name), save.Read(name)))
            .Concat(save.Written.Where(SoundFile.IsNamedSo))
            .ToHashSet(StringComparer.Ordinal);
        var edited = triggers is { Problem: null } && (behind.Triggers != null || !triggers.State.SameTriggers(_saved!)) ? triggers : null;
        if (failed != null || changed.Count > 0 || edited != null || behind.Parts.Count > 0)
        {
            WriteScript(save, Before, changed, edited, behind);
        }

        foreach (var (name, bytes) in triggers?.LayoutFor(save.Read, kept, _left.Triggers?.Known) ?? [])
        {
            // The map works without this file, so its list of imports can stay without it.
            if (name != ImportedFiles.MapFileName || map.Store.WriteProblem(name) == null)
            {
                save.Put(name, bytes);
            }
        }
    }

    /// <inheritdoc/>
    public void Saved()
    {
        _attempts.Clear();
        _saved = _document?.State;
        _behind = _left;
    }

    private static T Make<T>(Edit edit, TriggerDocument document, Func<TriggerEdits, T> make)
    {
        var before = document.State;
        var result = document.Edit(make);
        var after = document.State;
        if (after != before)
        {
            edit.Did(() => document.State = after, () => document.State = before);
        }

        return result;
    }

    // The triggers, when they were read already or are needed: to read them takes a while in a large map. Null when not, and when
    // they cannot be read.
    private TriggerDocument? DocumentIf(Func<bool> needed)
    {
        try
        {
            return _document != null || needed() ? Document : null;
        }
        catch (RefusedException)
        {
            return null;
        }
    }

    // Makes an edit of the triggers a part of another part's, when they have one of the names and can be edited.
    private void Join(Edit edit, IEnumerable<string> names, Action<TriggerEdits> make)
    {
        if (DocumentIf(() => IsNamed(names, [War3Net.Build.Script.MapTriggers.FileName])) is not { Problem: null } document)
        {
            return;
        }

        var before = document.State;
        Make(edit, document, edits =>
        {
            make(edits);
            return true;
        });
        if (!document.State.SameTriggers(before))
        {
            edit.Touch(this);
        }
    }

    // Whether one of the files has one of these names.
    private bool IsNamed(IEnumerable<string> names, IEnumerable<string> files)
    {
        var sought = SearchValues.Create([.. names], StringComparison.Ordinal);
        return files.Any(file => map.Now(file) is { } bytes && Encoding.Latin1.GetString(bytes).AsSpan().ContainsAny(sought));
    }

    private static bool Same(byte[]? one, byte[]? other) =>
        one == null || other == null ? one == other : one.AsSpan().SequenceEqual(other);

    private static MapInfo? InfoIn(Func<string, byte[]?> read)
    {
        if (read(MapInfo.FileName) is not { } bytes)
        {
            return null;
        }

        using var reader = new BinaryReader(new MemoryStream(bytes));
        return reader.ReadMapInfo();
    }

    private void WriteScript(
        SaveFiles save, Func<string, byte[]?> before, IReadOnlySet<string> changed, TriggerDocument? triggers, Behind behind)
    {
        if (ScriptOf(save, before, triggers != null, out var problem) is not var (info, name, text))
        {
            if (problem != null)
            {
                save.Note(problem);
            }

            return;
        }

        // Triggers that make what the script has were changed back.
        var had = behind.Triggers ?? (triggers == null ? null : (triggers.Kept(_saved!, info), before(MapCustomTextTriggers.FileName)));
        var code = triggers?.Code(info, out problem, had?.Known);
        code = code != null && code.Hash() == had?.Known.Code ? null : code;
        var objects = new ScriptObjects(
            map.Part<ObjectsPart>(), sounds, path => save.Changed(path) ? save.Read(path) : map.Store.ReadImport(path));
        var objectsBefore = PlacedScript.ObjectFiles.Any(changed.Contains) ? ScriptObjects.Before(map, game, sounds, before) : objects;
        var change = PlacedScript.Write(
            text,
            objectsBefore.With(before),
            objects.With(save.Read),
            changed,
            code,
            map.Store.WriteProblem(MapDoodads.FileName) == null,
            behind.Parts.ToDictionary(part => part.Key, part => SourcesOf(part.Value)));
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
        var script = change.Text is { } written ? ScriptFile.BytesOf(written) : before(name)!;
        var files = PlacedScript.SourceFiles.Append(name).ToDictionary(file => file, before);
        var stay = triggers == null || problem != null || change.TriggersBehind;
        _left = new Behind(
            change.Behind.ToDictionary(part => part, part => behind.Parts.GetValueOrDefault(part) ?? files),
            stay && had is var (known, texts) ? (known with { Script = ScriptFile.HashOf(script) }, texts) : null);
        if (!Same(script, save.Before(name)))
        {
            save.PutAhead(name, script);
            _attempts.Add(new Attempt(name, script, files));
        }

        ScriptSources SourcesOf(IReadOnlyDictionary<string, byte[]?> made)
        {
            byte[]? Read(string file) => made.TryGetValue(file, out var bytes) ? bytes : before(file);
            return ScriptObjects.Before(map, game, sounds, Read).With(Read);
        }
    }

    // The map's info as the save has it so far, and its script as it was. Null when there is no script to write, with a problem
    // when the user should hear of it.
    private (MapInfo Info, string Name, string Text)? ScriptOf(
        SaveFiles save, Func<string, byte[]?> before, bool triggers, out string? problem)
    {
        MapInfo? info;
        try
        {
            info = InfoIn(save.Read);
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
        return problem == null ? (info, name, text!) : null;
    }

    // A script a save has put, and the files as they were before that save and any that failed before it: the script and what it
    // is made from.
    private sealed record Attempt(string Name, byte[] Script, IReadOnlyDictionary<string, byte[]?> Before);

    // What of a script is behind the map's files: parts, by what a note calls them, each with the files it was made from, and the
    // triggers it has with the file of their texts; null when it has the map's. That file is not known any more once the map was
    // opened again.
    private sealed record Behind(
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, byte[]?>> Parts, (KeptTriggers Known, byte[]? Texts)? Triggers)
    {
        public static Behind Nothing { get; } = new(new Dictionary<string, IReadOnlyDictionary<string, byte[]?>>(), null);
    }
}

/// <summary>What a map's scripts are in.</summary>
public enum MapLanguage
{
    /// <summary>JASS.</summary>
    Jass,

    /// <summary>Lua.</summary>
    Lua,
}

/// <summary>What uses some things on the map.</summary>
/// <param name="Users">The triggers and scripts that name one, in the tree's order.</param>
/// <param name="Emptied">
/// The names of the triggers that would miss a value without them. Until each has another, the script keeps the triggers it has.
/// </param>
public sealed record TriggerUses(IReadOnlyList<TriggerUser> Users, IReadOnlyList<string> Emptied);

/// <summary>The trigger editor's tree, and what else there is one of in a map.</summary>
/// <param name="Items">The map, then every item, each with the category it is in, in their order.</param>
/// <param name="Problem">Why the triggers cannot be edited; null when they can.</param>
/// <param name="HeaderComment">The comment on the map's own script.</param>
/// <param name="HeaderCode">The map's own script.</param>
/// <param name="Language">What its scripts are in.</param>
public sealed record TriggerTree(
    IReadOnlyList<TreeItem> Items, string? Problem, string HeaderComment, string HeaderCode, MapLanguage Language);
