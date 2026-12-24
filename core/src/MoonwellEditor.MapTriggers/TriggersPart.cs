using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.MapScript;
using MoonwellEditor.Objects;
using MoonwellEditor.Session;
using MoonwellEditor.Triggers;
using War3Net.Build.Extensions;
using War3Net.Build.Import;
using War3Net.Build.Info;
using War3Net.Build.Widget;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.MapTriggers;

/// <summary>
/// The open map's triggers, and its script, which World Editor makes from them and from what is placed on the map. So a save
/// that changed either writes those parts of the script again. It comes after the parts that put what is placed.
/// </summary>
/// <param name="map">The open map, which has its objects.</param>
/// <param name="game">The game's standard data.</param>
/// <param name="functions">The game's trigger functions.</param>
public sealed class TriggersPart(OpenMap map, GameData game, GameFunctions functions) : IMapPart
{
    // The scripts that saves have written, each with what it was made from, until a save has written everything.
    private readonly List<Attempt> _attempts = [];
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
        map.Do(this, edit =>
        {
            var before = document.State;
            result = document.Edit(make);
            var after = document.State;
            if (after != before)
            {
                edit.Did(() => document.State = after, () => document.State = before);
            }
        });
        return result!;
    }

    /// <summary>Makes an edit that has no result.</summary>
    /// <inheritdoc cref="Edit{T}"/>
    public void Edit(Action<TriggerEdits> make) => Edit(edits =>
    {
        make(edits);
        return true;
    });

    /// <inheritdoc/>
    public int Changes() => _document == null ? 0 : _document.State.DifferencesFrom(_saved!);

    /// <inheritdoc/>
    public void Write(SaveFiles save)
    {
        // World Editor saves a map whose script has errors too: the files hold the triggers, whatever becomes of the script.
        foreach (var (name, bytes) in _document?.FilesFor(save.Read) ?? [])
        {
            // The map works without the places of the cards, so its list of imports can stay without their file.
            if (name != ImportedFiles.MapFileName || map.Store.WriteProblem(name) == null)
            {
                save.Put(name, bytes);
            }
        }

        // A save that failed may have written the script and not what it was made from.
        var last = _attempts.FindLast(attempt => Same(attempt.Script, save.Before(attempt.Name)));
        byte[]? Before(string name) =>
            last != null && last.Sources.TryGetValue(name, out var bytes) ? bytes : save.Before(name);

        var changed = PlacedScript.SourceFiles.Where(name => !Same(Before(name), save.Read(name))).ToHashSet(StringComparer.Ordinal);
        var edited = _document is { } document && (last != null || !document.State.SameTriggers(_saved!)) ? document : null;
        if (changed.Count > 0 || edited != null)
        {
            WriteScript(save, Before, changed, edited, last == null ? _saved?.ScriptNames : null);
        }
    }

    /// <inheritdoc/>
    public void Saved()
    {
        _attempts.Clear();
        _saved = _document?.State;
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

    // The names are those of the triggers as they were saved; null when the script was made from others.
    private void WriteScript(
        SaveFiles save, Func<string, byte[]?> before, IReadOnlySet<string> changed, TriggerDocument? triggers, IReadOnlySet<string>? names)
    {
        if (ScriptOf(save, triggers != null, out var problem) is not var (info, name, text))
        {
            if (problem != null)
            {
                save.Note(problem);
            }

            return;
        }

        var code = triggers?.Code(info, out problem) is { } made ? made with { Before = names } : null;
        var objects = new ScriptObjects(map.Part<ObjectsPart>());
        var objectsBefore = PlacedScript.ObjectFiles.Any(changed.Contains) ? ScriptObjects.Before(map, game, before) : objects;
        var change = PlacedScript.Write(
            text,
            objectsBefore.With(before),
            objects.With(save.Read),
            changed,
            code,
            map.Store.WriteProblem(MapDoodads.FileName) == null);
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

        if (change.Text is { } written)
        {
            var script = ScriptFile.BytesOf(written);
            save.PutAhead(name, script);
            _attempts.Add(new Attempt(name, script, PlacedScript.SourceFiles.ToDictionary(file => file, save.Read)));
        }
    }

    // The map's info and script as the save has them so far. Null when there is no script to write, with a problem when the
    // user should hear of it.
    private (MapInfo Info, string Name, string Text)? ScriptOf(SaveFiles save, bool triggers, out string? problem)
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

        var text = ScriptFile.TextOf(save.Read(name)!);
        problem = map.Store.WriteProblem(name) ?? (text == null ? Texts.Get("script.encoding", ("name", name)) : null);
        return problem == null ? (info, name, text!) : null;
    }

    // A script a save has put, and the files it was made from.
    private sealed record Attempt(string Name, byte[] Script, IReadOnlyDictionary<string, byte[]?> Sources);
}

/// <summary>What a map's scripts are in.</summary>
public enum MapLanguage
{
    /// <summary>JASS.</summary>
    Jass,

    /// <summary>Lua.</summary>
    Lua,
}

/// <summary>The trigger editor's tree, and what else there is one of in a map.</summary>
/// <param name="Items">The map, then every item, each with the category it is in, in their order.</param>
/// <param name="Problem">Why the triggers cannot be edited; null when they can.</param>
/// <param name="HeaderComment">The comment on the map's own script.</param>
/// <param name="HeaderCode">The map's own script.</param>
/// <param name="Language">What its scripts are in.</param>
public sealed record TriggerTree(
    IReadOnlyList<TreeItem> Items, string? Problem, string HeaderComment, string HeaderCode, MapLanguage Language);
