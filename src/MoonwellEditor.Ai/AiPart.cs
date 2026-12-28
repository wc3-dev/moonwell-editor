using System.Text;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Objects;
using MoonwellEditor.Session;
using MoonwellEditor.Triggers;

namespace MoonwellEditor.Ai;

/// <summary>
/// The AIs that are edited with the open map: those in it, and those of files outside it, which a save of the map writes too. A file
/// outside is known by its path from when it is first opened, so undo reaches its edits also after it was closed.
/// </summary>
/// <param name="map">The open map.</param>
/// <param name="functions">The functions an AI's conditions can have.</param>
public sealed class AiPart(OpenMap map, GameFunctions functions) : IMapPart
{
    private readonly Dictionary<string, Outside> _outside = new(StringComparer.OrdinalIgnoreCase);
    private readonly MapAis _inside = new(map, functions);
    private MapAiScripts? _scripts;

    /// <inheritdoc/>
    public string Name => "ai";

    /// <summary>None: the list of them says what is wrong with each.</summary>
    public IReadOnlyList<string> Problems => [];

    /// <summary>The map's AIs, then those of the files that are open or not saved.</summary>
    internal IReadOnlyList<AiEntryView> List =>
    [
        .. _inside.All.Values.Select(Entry),
        .. _outside.Values.Where(ai => ai.Open || IsChanged(ai)).Select(Entry),
    ];

    /// <summary>The scripts in the map that are edited as a text, as no AI is beside them.</summary>
    internal MapAiScripts Scripts => _scripts ??= new MapAiScripts(map, _inside);

    /// <inheritdoc/>
    public int Changes() => _outside.Values.Count(IsChanged);

    /// <inheritdoc/>
    public void Write(SaveFiles save)
    {
        foreach (var ai in _outside.Values)
        {
            save.PutOutside(ai.Path, ai.Bytes);
        }
    }

    /// <summary>Nothing: what was saved is what <see cref="OutsideFiles"/> holds.</summary>
    public void Saved()
    {
    }

    /// <summary>
    /// The files that are open beside the other map are open beside this one, but for those that cannot be read any more and those that
    /// are in this one's own folder.
    /// </summary>
    /// <inheritdoc/>
    public void KeepOpen(IMapPart from)
    {
        if (from is not AiPart other)
        {
            return;
        }

        _inside.TakeOver(other._inside);
        foreach (var ai in other._outside.Values.Where(ai => ai.Open && InFolder(ai.Path) == null))
        {
            try
            {
                Open(ai.Path);
            }
            catch (RefusedException)
            {
                // As above.
            }
        }
    }

    /// <summary>An AI as the page shows it.</summary>
    /// <exception cref="RefusedException"><see cref="AiError.NoAi"/> or <see cref="AiError.AiUnreadable"/>.</exception>
    internal AiView View(string id)
    {
        var maker = new AiViewMaker(Data(id), functions.Need(), map.Part<ObjectsPart>());
        return _outside.TryGetValue(id, out var outside)
            ? maker.View(Entry(outside), null)
            : maker.View(Entry(InMap(id)), _inside.ScriptOf(InMap(id)));
    }

    /// <summary>What a parameter of an AI's condition can be set to.</summary>
    /// <exception cref="RefusedException"><see cref="AiError.NoAi"/>, or what <see cref="AiViewMaker.Choices"/> refuses.</exception>
    internal ParameterChoices Choices(string id, AiPlace place, int index, string path) =>
        new AiViewMaker(Data(id), functions.Need(), map.Part<ObjectsPart>()).Choices(place, index, path);

    /// <summary>An AI as it is now.</summary>
    /// <exception cref="RefusedException"><see cref="AiError.NoAi"/> or <see cref="AiError.AiUnreadable"/>.</exception>
    internal AiData Data(string id) => _outside.TryGetValue(id, out var outside) ? outside.Now : InMap(id).Need();

    /// <summary>The script made of an AI.</summary>
    /// <exception cref="RefusedException"><see cref="AiError.NoScript"/>: the message says why.</exception>
    internal static byte[] ScriptOf(AiData ai, GameFunctions functions)
    {
        try
        {
            return new UTF8Encoding(false).GetBytes(AiScript.Of(ai, functions.Need()));
        }
        catch (InvalidDataException exception)
        {
            throw new RefusedException(AiError.NoScript, Texts.Get("ai.noScript", ("reason", exception.Message)), exception);
        }
    }

    /// <summary>Puts a new AI into the map, and gives its id.</summary>
    /// <exception cref="RefusedException">What <see cref="MapAis.Add"/> refuses.</exception>
    internal string Create(AiData ai) => _inside.Add(this, ai, _inside.FreePath("NewAI"), replace: false);

    /// <summary>Puts an AI as it is now into the map, and gives the id it has there.</summary>
    /// <param name="id">The AI.</param>
    /// <param name="path">Its path there; null for one named after its file.</param>
    /// <param name="replace">Whether it may take the place of files that are there.</param>
    /// <exception cref="RefusedException"><see cref="AiError.NoAi"/>, or what <see cref="MapAis.Add"/> refuses.</exception>
    internal string AddToMap(string id, string? path, bool replace) =>
        _inside.Add(this, Data(id), path ?? ImportList.Folder + Path.GetFileName(id), replace);

    /// <summary>Gives an AI in the map another path, and gives its id then.</summary>
    /// <exception cref="RefusedException"><see cref="AiError.NoAi"/>, or what <see cref="MapAis.Move"/> refuses.</exception>
    internal string Move(string id, string path) => _inside.Move(this, InMap(id), path);

    /// <summary>Takes an AI out of the map, and its script with it.</summary>
    /// <exception cref="RefusedException"><see cref="AiError.NoAi"/>, or what <see cref="MapAis.Remove"/> refuses.</exception>
    internal void Remove(string id) => _inside.Remove(this, InMap(id));

    /// <summary>Makes the script of an AI in the map anew.</summary>
    /// <exception cref="RefusedException"><see cref="AiError.NoAi"/>, or what <see cref="MapAis.WriteScript"/> refuses.</exception>
    internal void WriteScript(string id) => _inside.WriteScript(this, InMap(id));

    /// <summary>
    /// Opens a file outside the map, and gives the AI's id. One that is in the map's own folder is the map's. One that is open already and
    /// has no changes is read again.
    /// </summary>
    /// <exception cref="RefusedException">
    /// <see cref="AiError.AiUnreadable"/>, <see cref="MapError.OutsideFile"/>, or what <see cref="MapAis.Open"/> refuses.
    /// </exception>
    internal string Open(string path)
    {
        path = FullPath(path);
        if (InFolder(path) is { } name)
        {
            return _inside.Open(this, name, path);
        }

        // One without changes has nothing to lose: it is shown as it is on disk now.
        var known = _outside.GetValueOrDefault(path);
        if (known == null || !IsChanged(known))
        {
            var (ai, bytes) = map.Outside.ReadAgain(path, bytes => (Read(bytes, functions.Need()), bytes));

            // Another file than the one that was there: undo must not put that one's edits into this.
            if (known == null || !known.Bytes.AsSpan().SequenceEqual(bytes))
            {
                _outside[path] = known = new Outside(path, ai, bytes);
            }
        }

        known.Open = true;
        return known.Path;
    }

    /// <summary>
    /// Puts an AI into a new file outside the map, opens it, and gives its id. One for the map's own folder goes into the map, as an edit.
    /// </summary>
    /// <exception cref="RefusedException">
    /// <see cref="AiError.AiOpen"/>, <see cref="AiError.AiNotWritten"/>, or what <see cref="MapAis.Save"/> refuses.
    /// </exception>
    internal string Make(string path, AiData ai)
    {
        path = FullPath(path);
        if (InFolder(path) is { } name)
        {
            return _inside.Save(this, ai, name);
        }

        if (_outside.TryGetValue(path, out var known) && (known.Open || IsChanged(known)))
        {
            throw new RefusedException(AiError.AiOpen, Texts.Get("ai.open", ("path", path)));
        }

        WriteFile(path, AiFile.Write(ai));
        return Open(path);
    }

    /// <summary>Takes a file outside the map from the list.</summary>
    /// <param name="id">The AI's id.</param>
    /// <param name="discard">Whether edits that are not saved are undone first, as one edit.</param>
    /// <exception cref="RefusedException"><see cref="AiError.NoAi"/> or <see cref="AiError.AiUnsaved"/>.</exception>
    internal void Close(string id, bool discard)
    {
        var ai = Outer(id);
        if (IsChanged(ai))
        {
            if (!discard)
            {
                throw new RefusedException(AiError.AiUnsaved, Texts.Get("ai.unsaved", ("name", ai.Now.Name)));
            }

            var saved = map.Outside.Read(ai.Path);
            Change(ai, Read(saved, functions.Need()), saved, open: false);
            return;
        }

        ai.Open = false;
    }

    /// <summary>Changes an AI, one step to undo.</summary>
    /// <exception cref="RefusedException">
    /// <see cref="AiError.NoAi"/>, what <see cref="MapAis.Edit"/> refuses, or what <paramref name="make"/> does; nothing is changed then.
    /// </exception>
    internal void Edit(string id, Func<AiData, AiData> make)
    {
        if (!_outside.TryGetValue(id, out var ai))
        {
            _inside.Edit(this, InMap(id), make);
            return;
        }

        var after = make(ai.Now);
        var bytes = AiFile.Write(after);
        if (!bytes.AsSpan().SequenceEqual(ai.Bytes))
        {
            Change(ai, after, bytes, open: true);
        }
    }

    /// <summary>
    /// Writes a script to a file, and gives its path. One for the map's own folder goes into the map, as an edit, and has its path there.
    /// </summary>
    /// <exception cref="RefusedException"><see cref="AiError.AiNotWritten"/>, or what <c>MapAis.Put</c> refuses.</exception>
    internal string Export(string path, byte[] script)
    {
        path = FullPath(path);
        return InFolder(path) is { } name ? _inside.Put(this, name, script) : WriteFile(path, script);
    }

    /// <summary>An AI of a file.</summary>
    /// <exception cref="RefusedException"><see cref="AiError.AiUnreadable"/>.</exception>
    internal static AiData Read(byte[] bytes, TriggerCatalog catalog)
    {
        try
        {
            return AiFile.Read(bytes, catalog);
        }
        catch (InvalidDataException exception)
        {
            throw new RefusedException(AiError.AiUnreadable, exception.Message, exception);
        }
    }

    private static string WriteFile(string path, byte[] bytes)
    {
        try
        {
            File.WriteAllBytes(path, bytes);
            return path;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            throw new RefusedException(
                AiError.AiNotWritten, Texts.Get("ai.notWritten", ("path", path), ("error", exception.Message)), exception);
        }
    }

    private static RefusedException NoAi(string id) => new(AiError.NoAi, Texts.Get("ai.none", ("path", id)));

    private static string FullPath(string path)
    {
        try
        {
            return Path.GetFullPath(path);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException or IOException)
        {
            throw new RefusedException(
                MapError.OutsideFile, Texts.Get("save.outside", ("path", path), ("error", exception.Message)), exception);
        }
    }

    // The path in the map of a file in its folder; null for one elsewhere, and for a map that is an archive.
    private string? InFolder(string path)
    {
        if (map.Store.IsArchive)
        {
            return null;
        }

        var name = Path.GetRelativePath(map.Store.Path, path);
        return Path.IsPathRooted(name) || name == "." || name.Split(Path.DirectorySeparatorChar)[0] == ".." ? null : name;
    }

    private AiEntryView Entry(MapAi ai) =>
        new(ai.Path, ai.Now?.Name ?? "", ai.Now?.Race ?? AiRace.Custom, true, false, ai.Unreadable ?? _inside.Problem);

    private AiEntryView Entry(Outside ai) => new(ai.Path, ai.Now.Name, ai.Now.Race, false, IsChanged(ai), null);

    private bool IsChanged(Outside ai) => !map.Outside.Read(ai.Path).AsSpan().SequenceEqual(ai.Bytes);

    private Outside Outer(string id) => _outside.GetValueOrDefault(id) ?? throw NoAi(id);

    private MapAi InMap(string id) => _inside.All.GetValueOrDefault(id) ?? throw NoAi(id);

    // Undo and redo open and close it too, so one that they change does not leave the list with the next save.
    private void Change(Outside ai, AiData after, byte[] bytes, bool open)
    {
        var before = (ai.Now, ai.Bytes, true);
        map.Do(this, edit =>
        {
            (ai.Now, ai.Bytes, ai.Open) = (after, bytes, open);
            edit.Did(() => (ai.Now, ai.Bytes, ai.Open) = (after, bytes, open), () => (ai.Now, ai.Bytes, ai.Open) = before);
        });
    }

    // A file outside the map: how it is now, and the bytes that makes.
    private sealed class Outside(string path, AiData now, byte[] bytes)
    {
        public string Path { get; } = path;

        public AiData Now { get; set; } = now;

        public byte[] Bytes { get; set; } = bytes;

        public bool Open { get; set; }
    }
}
