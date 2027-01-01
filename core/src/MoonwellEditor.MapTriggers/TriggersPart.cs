using System.Buffers;
using System.Globalization;
using System.Text;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Files.Sounds;
using MoonwellEditor.MapScript;
using MoonwellEditor.Session;
using MoonwellEditor.Triggers;
using War3Net.Build.Audio;
using War3Net.Build.Extensions;
using War3Net.Build.Import;
using War3Net.Build.Info;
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
    // The file whose names say whether a map's triggers have a name at all.
    private static readonly string[] InTriggers = [War3Net.Build.Script.MapTriggers.FileName];

    // The files that can name things on the map.
    private static readonly string[] WithThings = [.. TriggerDocument.SourceFiles.Except([TriggerDocument.LayoutFile])];

    // The files with the map's sounds and lights.
    private static readonly string[] OfOthers = [MapSounds.FileName, "war3map.w3l"];

    private readonly SavedScript _script = new(map, game, sounds, functions);

    private TriggerDocument? _document;
    private TriggerState? _saved;
    private int _saves;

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
                    name => name != TriggerDocument.LayoutFile ? map.Read(name) : map.TryRead(name, out var layout) ? layout : null,
                    functions.Need(),
                    written.Select(map.Store.WriteProblem).FirstOrDefault(problem => problem != null));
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
        Join(edit, () => IsNamed(names.Keys, InTriggers), edits => edits.Follow(names));

    /// <summary>
    /// Has the triggers that name such things name nothing there. Those that cannot be read or edited stay as they are, as in
    /// <see cref="Follow"/>.
    /// </summary>
    /// <inheritdoc/>
    public void Forget(Edit edit, IReadOnlySet<string> names) =>
        Join(edit, () => IsNamed(names, InTriggers), edits => edits.Forget(names));

    /// <summary>
    /// Why the map cannot have its script in the other language: it has code of its own, be it in its script alone, or its triggers cannot be
    /// written again. Null when it can. World Editor (3.0.1) goes by the former too.
    /// </summary>
    public string? AgainstOtherLanguage() =>
        Document is { Problem: { } problem } ? problem
        : Document.State.HasOwnCode ? Texts.Get("trigger.ownScript")
        : Document.CodeFrom(Document.State) is { } reason ? reason
        : InfoIn(map.Now) is { } info && Document.Code(InOther(info), out reason) == null ? reason
        : _script.AgainstAnew(name => MissingFiles.OrNull(() => map.Store.Read(name)), Document, _saved!);

    /// <summary>Which triggers use things that are on the map, and in which it would be missed.</summary>
    /// <param name="names">The names in the script.</param>
    internal TriggerUses Uses(IReadOnlySet<string> names) => DocumentIf(() => IsNamed(names, WithThings)) is { } document
        // Triggers that are read only stay as they are.
        ? new TriggerUses(document.Users(names), document.Problem != null ? [] : document.Emptied(edits => edits.Forget(names)))
        : new TriggerUses([], []);

    /// <summary>
    /// What of the triggers names a file: values, and the texts the user wrote, which do not follow it. Then what else the map's script
    /// names: that of a protected map has triggers which are in no other file.
    /// </summary>
    /// <inheritdoc/>
    public IEnumerable<FileUse> FileUses()
    {
        MissedUses = false;
        if (AnyDocument() is not { Problem: null } document)
        {
            return UsesInScript([]);
        }

        var saved = _script.KeepsOthers ? [] : UsesIn(TriggerDocument.TextsIn(_document == null ? document.State : _saved!));
        return UsesIn(TriggerDocument.TextsIn(document.State)).Concat(UsesInScript(saved.Select(use => use.File)));
    }

    /// <inheritdoc/>
    public bool MissedUses { get; private set; }

    /// <summary>A save writes the script, which names other files then.</summary>
    /// <inheritdoc/>
    public int FileUsesVersion => _saves;

    /// <inheritdoc/>
    public void FollowFiles(Edit edit, FileChanges files)
    {
        if (files.Moved)
        {
            Join(edit, IsMoved, edits => edits.FollowFiles(path => files.Renamed(path)));
        }

        // Each text in the file ends with a zero, and what follows is a whole one, which can name a file without its extension.
        bool IsMoved() => OnDisk(War3Net.Build.Script.MapTriggers.FileName) is { } bytes
            && Encoding.UTF8.GetString(bytes).Split('\0').Distinct(StringComparer.Ordinal).Any(text => files.Renamed(text) != null);
    }

    /// <inheritdoc/>
    public int Changes() => _document == null ? 0 : _document.State.DifferencesFrom(_saved!);

    /// <inheritdoc/>
    public void Write(SaveFiles save)
    {
        var kept = KeptTriggers.In(save.Before, map.Store.IsArchive);
        _script.Begin(kept);
        var switches = _script.Switches(save);
        var triggers = DocumentIf(() => _script.KeepsOthers || switches);

        // World Editor saves a map whose script has errors too: the files hold the triggers, whatever becomes of the script.
        foreach (var (name, bytes) in triggers?.FilesFor(save.Read) ?? [])
        {
            save.Put(name, bytes);
        }

        map.Mark(save);
        var edited = triggers is { Problem: null } && (_script.KeepsOthers || !triggers.State.SameTriggers(_saved!));
        var left = switches ? _script.Switch(save, triggers, _saved) : _script.Write(save, edited ? triggers : null, _saved);
        foreach (var (name, bytes) in triggers?.LayoutFor(save.Read, kept, left) ?? [])
        {
            // The map works without this file, so its list of imports can stay without it, also a damaged one.
            if (name != ImportedFiles.MapFileName || (map.Store.WriteProblem(name) == null && !save.IsDamaged(name)))
            {
                // It is written all the same: without what the script has kept, nobody could tell later whose its triggers are.
                if (name == TriggerDocument.LayoutFile
                    && (save.IsDamaged(name) || (save.Before(name) is { } before && !TriggerDocument.IsLayoutWhole(before))))
                {
                    save.Note(Texts.Get("trigger.layoutLost", ("name", name)));
                }

                save.Put(name, bytes);
            }
        }
    }

    /// <summary>Any trigger, variable or folder but the ones of a new map; nobody knows what a map without a file of them has.</summary>
    /// <inheritdoc/>
    public IReadOnlyList<string>? AgainstMelee() =>
        AnyDocument() is not { IsUnread: false } document || map.Now(War3Net.Build.Script.MapTriggers.FileName) == null ? null
        : document.State.IsMelee ? []
        : [Texts.Get("melee.triggers")];

    /// <inheritdoc/>
    public void Saved()
    {
        _script.Saved();
        _saved = _document?.State;
        _saves++;
    }

    /// <inheritdoc/>
    public void TakeOver(IMapPart from)
    {
        if (from is TriggersPart triggers)
        {
            _script.TakeOver(triggers._script);
        }
    }

    // A file as it is on disk, for what can do without one that cannot be read. A damaged one of an archive stays so.
    private byte[]? OnDisk(string name)
    {
        MissedUses |= !MissingFiles.TryRead(() => map.Store.Read(name), out var bytes) && !map.Store.IsArchive;
        return bytes;
    }

    private static MapInfo InOther(MapInfo info)
    {
        info.ScriptLanguage = info.ScriptLanguage == ScriptLanguage.Lua ? ScriptLanguage.Jass : ScriptLanguage.Lua;
        return info;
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

    // The triggers, read for now alone when nobody has looked at them: a save would hold their files if they were kept. Null while the
    // game has not been read, and when they or its list of functions cannot be read.
    private TriggerDocument? AnyDocument()
    {
        try
        {
            return _document ?? TriggerDocument.Read(
                name => name == TriggerDocument.LayoutFile ? MissingFiles.OrNull(() => map.Store.Read(name)) : map.Store.Read(name),
                functions.Need());
        }
        catch (Exception exception) when (exception
            is RefusedException or IOException or InvalidDataException or UnauthorizedAccessException or MapArchiveException)
        {
            return null;
        }
    }

    private static IEnumerable<FileUse> UsesIn(IEnumerable<TriggerText> texts) =>
        from text in texts
        from file in (IsPath(text) ? [text.Text] : Array.Empty<string>()).Concat(FileNamesIn.Text(text.Text))
            .DistinctBy(file => FilePaths.Key(file, null))
        select new FileUse(
            text.Of switch { TriggerTextOf.Variable => FileUser.Variable, TriggerTextOf.Header => FileUser.Script, _ => FileUser.Trigger },
            file,
            text.Name,
            text.Of == TriggerTextOf.Code ? Texts.Get("trigger.inCode") : "",
            Id: text.Id?.ToString(CultureInfo.InvariantCulture))
        {
            Follows = file == text.Text,
        };

    // A value can be a path as a whole: it can have signs in it that end a name in other texts, and lack its extension.
    private static bool IsPath(TriggerText text) =>
        text.Of is TriggerTextOf.Value or TriggerTextOf.Variable && FileNamesIn.IsPath(text.Text);

    // What the script on disk names, but for what it has from the triggers, or from the map's sounds and lights as they were saved: those
    // say so themselves, and a save writes them into it.
    private IEnumerable<FileUse> UsesInScript(IEnumerable<string> ofTriggers)
    {
        var told = OfOthers.SelectMany(name => FileNamesIn.Bytes(OnDisk(name))).Concat(ofTriggers)
            .Select(file => FilePaths.Key(file, null))
            .ToHashSet(StringComparer.Ordinal);
        return from name in ScriptFile.Names
               where map.Store.IsArchive || !name.Contains('\\')
               from file in FileNamesIn.Bytes(OnDisk(name))
               where !told.Contains(FilePaths.Key(file, null))
               select new FileUse(FileUser.File, file, name) { Follows = false };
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

    // Makes an edit of the triggers a part of another part's, when it needs them and they can be edited.
    private void Join(Edit edit, Func<bool> needed, Action<TriggerEdits> make)
    {
        if (DocumentIf(needed) is not { Problem: null } document)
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

    /// <summary>The map's info in a file that <paramref name="read"/> gives; null for a map without it.</summary>
    internal static MapInfo? InfoIn(Func<string, byte[]?> read)
    {
        if (read(MapInfo.FileName) is not { } bytes)
        {
            return null;
        }

        using var reader = new BinaryReader(new MemoryStream(bytes));
        return reader.ReadMapInfo();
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
