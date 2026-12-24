using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.MapScript;
using War3Net.Build.Import;
using War3Net.Build.Info;
using War3Net.Build.Script;

namespace MoonwellEditor.Triggers;

/// <summary>
/// A map's triggers: its trigger files, the edits made to what they hold, and where its cards are. Files that War3Net cannot
/// read, or would not write back to the same bytes, are shown as far as they could be read, and never edited or written.
/// </summary>
public sealed class TriggerDocument
{
    /// <summary>The files it is read from.</summary>
    public static IReadOnlyList<string> SourceFiles { get; } =
        [MapTriggers.FileName, MapCustomTextTriggers.FileName, CardLayout.FileName];

    private readonly TriggerCatalog _catalog;
    private readonly TriggerFiles _files;
    private readonly TriggerState _opened;
    private TriggerFunction? _copied;

    private TriggerDocument(TriggerCatalog catalog, TriggerFiles files, TriggerState state, string? problem)
    {
        _catalog = catalog;
        _files = files;
        _opened = State = state;
        Problem = problem;
    }

    /// <summary>Why the triggers cannot be edited; null when they can.</summary>
    public string? Problem { get; }

    /// <summary>What they are now. An edit's undo puts the state before it back.</summary>
    public TriggerState State { get; set; }

    /// <summary>The comment on the map's own script.</summary>
    public string HeaderComment => State.HeaderComment;

    /// <summary>The map's own script.</summary>
    public string HeaderCode => ScriptText.Shown(State.HeaderCode);

    /// <summary>The tree: the map, then every item in the file's order.</summary>
    public IReadOnlyList<TreeItem> Tree => ViewMaker.Tree(State);

    /// <summary>Reads a map's triggers. A map may have none of the files.</summary>
    /// <param name="read">Gives a file of the map; null when it has none.</param>
    /// <param name="catalog">The game's functions.</param>
    /// <param name="writeProblem">Why the map's files cannot be written; null when they can.</param>
    public static TriggerDocument Read(Func<string, byte[]?> read, TriggerCatalog catalog, string? writeProblem = null)
    {
        var (triggers, customText) = (read(MapTriggers.FileName), read(MapCustomTextTriggers.FileName));
        TriggerFiles files;
        try
        {
            files = TriggerFiles.Read(triggers, customText, catalog.ForWar3Net);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // War3Net throws whatever it runs into in a file that is broken, or has functions the game does not.
            var none = TriggerFiles.New();
            return new TriggerDocument(
                catalog, none, none.State(), Texts.Get("trigger.unreadable", ("reason", exception.Message)));
        }

        var state = files.State() with { Places = CardLayout.Read(read(CardLayout.FileName)) };
        var scripts = state.WithCode.Count();
        var problem = files.OldFormat ? Texts.Get("trigger.oldFormat")
            : customText != null && files.Scripts != scripts
                ? Texts.Get("trigger.unpaired", ("triggers", scripts), ("texts", files.Scripts))
            : !Same(triggers, files.Triggers(state)) || !Same(customText, files.CustomText(state)) ? Texts.Get("trigger.notExact")
            : writeProblem;
        return new TriggerDocument(catalog, files, state, problem);

        static bool Same(byte[]? file, byte[] written) => file == null || file.AsSpan().SequenceEqual(written);
    }

    /// <summary>Makes an edit, and gives its result. One that throws, or changes nothing, leaves the state as it was.</summary>
    /// <exception cref="RefusedException">A <see cref="TriggersError"/>.</exception>
    public T Edit<T>(Func<TriggerEdits, T> make)
    {
        if (Problem != null)
        {
            throw new RefusedException(TriggersError.TriggersReadOnly, Problem);
        }

        var edits = new TriggerEdits(State, _catalog, _copied);
        var result = make(edits);
        if (edits.State.DifferencesFrom(State) > 0)
        {
            State = edits.State;
        }

        return result;
    }

    /// <summary>Makes an edit that has no result.</summary>
    /// <exception cref="RefusedException">A <see cref="TriggersError"/>.</exception>
    public void Edit(Action<TriggerEdits> make) => Edit(edits =>
    {
        make(edits);
        return true;
    });

    /// <summary>
    /// Keeps a copy of a function for <see cref="TriggerEdits.Paste"/>. What happens to the trigger afterwards does not change
    /// it.
    /// </summary>
    /// <exception cref="RefusedException"><see cref="TriggersError.NotThere"/>.</exception>
    public void Copy(int trigger, string path) => _copied = Found.In(TriggerOf(trigger), path).Function.Copy();

    /// <summary>A card for everything right in a category, in the tree's order.</summary>
    public IReadOnlyList<CardView> Cards(int category, IMapNames names) => new ViewMaker(_catalog, State, names).Cards(category);

    /// <summary>A trigger, a script or a comment.</summary>
    /// <exception cref="RefusedException"><see cref="TriggersError.NotThere"/>.</exception>
    public TriggerView Trigger(int id, IMapNames names) => new ViewMaker(_catalog, State, names).Trigger(TriggerOf(id));

    /// <summary>A variable.</summary>
    /// <exception cref="RefusedException"><see cref="TriggersError.NotThere"/>.</exception>
    public VariableView Variable(int id, IMapNames names) =>
        new ViewMaker(_catalog, State, names).Variable(id) ?? throw Found.Missing();

    /// <summary>What a parameter of a trigger can be set to.</summary>
    /// <exception cref="RefusedException"><see cref="TriggersError.NotThere"/>.</exception>
    public ParameterChoices Choices(int trigger, string path, IMapNames names) =>
        new ViewMaker(_catalog, State, names).Choices(TriggerOf(trigger), path);

    /// <summary>
    /// What the triggers put in the map's script; null when they cannot be written there, with why in
    /// <paramref name="problem"/>.
    /// </summary>
    /// <param name="info">The map's own info, for its language and the World Editor that saved it.</param>
    /// <param name="problem">Why there is none.</param>
    public TriggerCode? Code(MapInfo info, out string? problem)
    {
        try
        {
            problem = null;
            return TriggerScript.Of(_catalog, State, info.ScriptLanguage);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // What a file can hold is not always what World Editor would have written, and is met only here.
            problem = exception.Message;
            return null;
        }
    }

    /// <summary>
    /// The files the map has to have for what the triggers are now. None for a file the map can do without: one it does not
    /// have, while nothing was edited.
    /// </summary>
    /// <param name="now">Gives a file as the map has it now.</param>
    public IEnumerable<(string Name, byte[] Bytes)> FilesFor(Func<string, byte[]?> now)
    {
        if (Problem != null)
        {
            yield break;
        }

        var edited = !State.SameTriggers(_opened);
        if (edited || now(MapTriggers.FileName) != null)
        {
            yield return (MapTriggers.FileName, _files.Triggers(State));
        }

        if (edited || now(MapCustomTextTriggers.FileName) != null)
        {
            yield return (MapCustomTextTriggers.FileName, _files.CustomText(State));
        }

        if (!TriggerState.SamePlaces(State.Places, CardLayout.Read(now(CardLayout.FileName))))
        {
            yield return (CardLayout.FileName, CardLayout.Write(State.Places));
            if (CardLayout.ImportsWith(now(ImportedFiles.MapFileName)) is { } imports)
            {
                yield return (ImportedFiles.MapFileName, imports);
            }
        }
    }

    private TriggerDefinition TriggerOf(int id) =>
        State.Live.OfType<TriggerDefinition>().FirstOrDefault(trigger => trigger.Id == id) ?? throw Found.Missing();
}
