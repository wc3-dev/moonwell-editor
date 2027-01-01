using System.Text.RegularExpressions;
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

    /// <summary>The one of them with the cards' places and what the script has kept. All else can be read without it.</summary>
    public static string LayoutFile => CardLayout.FileName;

    private readonly TriggerCatalog _catalog;
    private readonly TriggerFiles _files;
    private readonly TriggerState _opened;
    private CopiedFunction? _copied;

    private TriggerDocument(TriggerCatalog catalog, TriggerFiles files, TriggerState state, string? problem)
    {
        _catalog = catalog;
        _files = files;
        _opened = State = state;
        Problem = problem;
    }

    /// <summary>Why the triggers cannot be edited; null when they can.</summary>
    public string? Problem { get; }

    /// <summary>Whether what is shown is not what the map has, as its files could not be read at all.</summary>
    public bool IsUnread { get; private init; }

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
                catalog, none, none.State(), Texts.Get("trigger.unreadable", ("reason", exception.Message))) { IsUnread = true };
        }

        // Before the state gives an item another id, which a damaged file can need.
        var isExact = files.OldFormat || IsExact(triggers, files.Triggers);
        var state = files.State() with { Places = CardLayout.Read(read(CardLayout.FileName)) };

        // The file with the texts has one for each of them, though it is empty for a trigger made of functions. Without that file those
        // are whole, and what the others had is in the map's script alone: a save would take it from there.
        var scripts = customText != null ? state.WithCode.Count()
            : state.WithCode.Count(trigger => Kinds.Of(trigger) is TriggerItemKind.Custom or TriggerItemKind.Script);
        var problem = files.OldFormat ? Texts.Get("trigger.oldFormat")
            : files.Scripts != scripts ? Texts.Get("trigger.unpaired", ("triggers", scripts), ("texts", files.Scripts))
            : !isExact || !IsExact(customText, () => files.CustomText(state)) ? Texts.Get("trigger.notExact")
            : writeProblem;
        return new TriggerDocument(catalog, files, state, problem);

        // Whether a file is written back to the same bytes. War3Net does not write all that it reads, such as a text with a NUL in
        // it.
        static bool IsExact(byte[]? file, Func<byte[]> written)
        {
            try
            {
                return file == null || file.AsSpan().SequenceEqual(written());
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                return false;
            }
        }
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
        if (Functions.TooDeep(edits.State.Items.Except(State.Items)) is { } deep)
        {
            throw new RefusedException(
                TriggersError.BadPlace, Texts.Get("trigger.tooDeep", ("trigger", deep.Name), ("most", Functions.MostInside)));
        }

        if (edits.State.Renamed != State.Renamed || edits.State.Moved != State.Moved || edits.State.DifferencesFrom(State) > 0)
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
    /// The names of the triggers in which an edit would take a value away that the script needs. Until each has another, the
    /// script keeps the triggers it has. The edit is not made.
    /// </summary>
    /// <exception cref="RefusedException">The edit would be refused: a <see cref="TriggersError"/>.</exception>
    public IReadOnlyList<string> Emptied(Action<TriggerEdits> make)
    {
        var edits = new TriggerEdits(State, _catalog, _copied);
        make(edits);
        var before = State.Live.OfType<TriggerDefinition>().ToLookup(trigger => trigger.Id);
        return
        [
            .. edits.State.Live.OfType<TriggerDefinition>()
                .Where(trigger => TriggerScript.IsWritten(trigger) && !before[trigger.Id].Contains(trigger)
                    && Functions.Empty(trigger.Functions) > before[trigger.Id].Sum(each => Functions.Empty(each.Functions)))
                .Select(trigger => trigger.Name),
        ];
    }

    /// <summary>The triggers and scripts that name things on the map, in the tree's order, also where they are switched off.</summary>
    /// <param name="names">The names in the script.</param>
    public IReadOnlyList<TriggerUser> Users(IReadOnlySet<string> names)
    {
        var inText = new Regex($@"(?<!\w)(?:{string.Join('|', names.Select(Regex.Escape))})(?!\w)", RegexOptions.CultureInvariant);
        var inFunctions =
            from trigger in State.Live.OfType<TriggerDefinition>()
            let inCode = names.Count > 0 && Functions.AllCode(trigger.Functions).Any(code => inText.IsMatch(code))
            where inCode || trigger.Functions.SelectMany(Functions.AllParameters)
                .Any(parameter => parameter.Type == TriggerFunctionParameterType.Variable && names.Contains(parameter.Value))
            select new TriggerUser(trigger.Id, trigger.Name, inCode);
        var inTexts = State.WithCode.Where(trigger => names.Count > 0 && inText.IsMatch(State.CodeOf(trigger.Id)))
            .Select(trigger => new TriggerUser(trigger.Id, trigger.Name, InText: true));
        return
        [
            .. inFunctions.Concat(inTexts).DistinctBy(user => user.Id),
            .. State.Root is { } root && names.Count > 0 && inText.IsMatch(ScriptText.Shown(State.HeaderCode))
                ? [new TriggerUser(root.Id, root.Name, InText: true)]
                : Array.Empty<TriggerUser>(),
        ];
    }

    /// <summary>
    /// Keeps a copy of a function for <see cref="TriggerEdits.Paste"/>. What happens to the trigger afterwards does not change
    /// it.
    /// </summary>
    /// <exception cref="RefusedException"><see cref="TriggersError.NotThere"/>.</exception>
    public void Copy(int trigger, string path) =>
        _copied = new CopiedFunction(Found.In(TriggerOf(trigger), path).Function.Copy(), State);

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

    /// <summary>What a line that the user types for a trigger can mean, the likeliest first.</summary>
    /// <param name="trigger">The trigger's id.</param>
    /// <param name="place">Where a new function goes.</param>
    /// <param name="kind">What it is; null for an event, a condition or an action, which goes last in the trigger's list of its kind.</param>
    /// <param name="line">The line.</param>
    /// <param name="changes">The path of the function that the line changes; null for a new one.</param>
    /// <param name="pointed">Things on the map that the line names, by their names in the script.</param>
    /// <param name="names">What is on the map.</param>
    /// <exception cref="RefusedException"><see cref="TriggersError.NotThere"/>.</exception>
    public IReadOnlyList<Meaning> Meanings(
        int trigger, FunctionPlace place, FunctionKind? kind, string line, string? changes, IReadOnlyList<Choice> pointed, IMapNames names) =>
        kind is { } one
            ? new Shorthand(_catalog, State, names).Read(TriggerOf(trigger), place, one, line, changes, pointed)
            : Shorthand.ReadAny(_catalog, State, names, TriggerOf(trigger), line, pointed);

    /// <summary>
    /// What the triggers put in the map's script; null when they cannot be written there, with why in
    /// <paramref name="problem"/>.
    /// </summary>
    /// <param name="info">The map's own info, for its language and the World Editor that saved it.</param>
    /// <param name="problem">Why there is none.</param>
    /// <param name="before">The triggers the script has, when these are to take their place in it.</param>
    public TriggerCode? Code(MapInfo info, out string? problem, KeptTriggers? before = null) =>
        Code(State, info, out problem) is not { } code ? null
        : before == null ? code
        : code with
        {
            Before = before.Names,
            BeforeUnwritten = before.Code == null,

            // What a map without triggers puts in a script is known without having them.
            Known = before.Own
                ?? (before.Code == Code(TriggerFiles.New().State(), info, out _)?.Hash()
                    ? Own([])
                    : Own([_opened, State]) with { Whole = false, Functions = before.Functions }),
        };

    /// <summary>What the triggers as they were at a time put in the map's script.</summary>
    /// <inheritdoc cref="Code(MapInfo, out string?, KeptTriggers?)"/>
    public TriggerCode? Code(TriggerState state, MapInfo info, out string? problem)
    {
        try
        {
            problem = null;
            return TriggerScript.Of(_catalog, state, info.ScriptLanguage);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // What a file can hold is not always what World Editor would have written, and is met only here.
            problem = exception.Message;
            return null;
        }
    }

    /// <summary>
    /// Why the triggers cannot go into a script in another language than they had at a time: they still have code of the user's from then,
    /// which stays in the language that it is written in. Null when they have none that goes into the script.
    /// </summary>
    /// <param name="then">What they were then. Code that was switched off counts when it is on now.</param>
    public string? CodeFrom(TriggerState then)
    {
        var had = Own([then]).Texts.ToHashSet(StringComparer.Ordinal);
        return State.OwnCode.Where(own => had.Contains(own.Code))
            .Select(own => Texts.Get("trigger.ownCode", ("trigger", own.Name), ("code", own.Code.Trim().Split('\n')[0].Trim())))
            .FirstOrDefault();
    }

    /// <summary>What is known of the triggers in a script that was made from these as they were at a time.</summary>
    /// <param name="state">What they were then.</param>
    /// <param name="info">The map's own info; null when it cannot be read.</param>
    public KeptTriggers Kept(TriggerState state, MapInfo? info)
    {
        var own = Own([state]);
        var kept = new KeptTriggers(state.ScriptNames, null) { Own = own };
        if (info == null || Code(state, info, out _) is not { } code)
        {
            return kept;
        }

        // What is switched off is in no script.
        var lua = info.ScriptLanguage == ScriptLanguage.Lua;
        var functions = ScriptCode.FunctionsIn(own.Texts.SelectMany(text => text.Split('\n')), lua);
        functions.IntersectWith(code.FunctionNames(lua));
        return kept with { Code = code.Hash(), Functions = functions };
    }

    // What the user wrote of some states, also in what is switched off. The map's own script is there as typed too, as some
    // scripts have it like that.
    private static KnownCode Own(IReadOnlyList<TriggerState> states) => new(
        [
            .. from state in states
               from text in state.WithCode.Select(trigger => state.CodeOf(trigger.Id))
                   .Prepend(ScriptText.Shown(state.HeaderCode)).Prepend(ScriptText.Written(ScriptText.Shown(state.HeaderCode)))
                   .Concat(state.Live.OfType<TriggerDefinition>().SelectMany(trigger => Functions.AllCode(trigger.Functions)))
               where text.Length > 0
               select text,
        ],
        states.SelectMany(state => state.Variables).Select(TriggerScript.NameOf).ToHashSet(StringComparer.Ordinal));

    /// <summary>
    /// The trigger files the map has to have for what the triggers are now. None for a file the map can do without: one it does
    /// not have, while nothing was edited.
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
    }

    /// <summary>
    /// The file with the cards' places, and the list of imports with it in. Neither when the map's says the same. What that says of
    /// another script than the map's counts for nothing, and stays in it until there is something else to write.
    /// </summary>
    /// <param name="now">Gives a file as the map has it now.</param>
    /// <param name="was">The triggers the script had by what the file says (<see cref="KeptTriggers.In"/>).</param>
    /// <param name="kept">The triggers the script has; null when it has these.</param>
    public IEnumerable<(string Name, byte[] Bytes)> LayoutFor(Func<string, byte[]?> now, KeptTriggers? was, KeptTriggers? kept)
    {
        if (Problem != null)
        {
            yield break;
        }

        var before = now(CardLayout.FileName);
        var file = CardLayout.Write(State.Places, kept);
        var changed = !file.AsSpan().SequenceEqual(CardLayout.Write(CardLayout.Read(before), was));
        if (changed)
        {
            yield return (CardLayout.FileName, file);
        }

        // Also when only the list lacks the file, as after a save that could write the one and not the other.
        if ((changed || before != null) && CardLayout.ImportsWith(now(ImportedFiles.MapFileName)) is { } imports)
        {
            yield return (ImportedFiles.MapFileName, imports);
        }
    }

    /// <summary>Whether what the file with the cards' places has can be read (<see cref="LayoutFor"/>); so can one with nothing in it.</summary>
    public static bool IsLayoutWhole(byte[] file) => CardLayout.IsWhole(file);

    /// <summary>
    /// The texts in the triggers: those typed in as values, what variables start with, and the user's own code. A file's path can be
    /// one, or be in one.
    /// </summary>
    /// <param name="state">The triggers as they were at a time.</param>
    public static IEnumerable<TriggerText> TextsIn(TriggerState state) =>
    [
        .. from trigger in state.Live.OfType<TriggerDefinition>()
           from parameter in trigger.Functions.SelectMany(Functions.AllParameters)
           where parameter.Type == TriggerFunctionParameterType.String
           select new TriggerText(TriggerTextOf.Value, trigger.Id, trigger.Name, parameter.Value),
        .. from variable in state.Variables
           where variable.IsInitialized
           select new TriggerText(TriggerTextOf.Variable, variable.Id, variable.Name, variable.InitialValue),
        .. from trigger in state.WithCode
           select new TriggerText(TriggerTextOf.Code, trigger.Id, trigger.Name, state.CodeOf(trigger.Id)),
        new TriggerText(TriggerTextOf.Header, null, "", ScriptText.Shown(state.HeaderCode)),
    ];

    private TriggerDefinition TriggerOf(int id) =>
        State.Live.OfType<TriggerDefinition>().FirstOrDefault(trigger => trigger.Id == id) ?? throw Found.Missing();
}

/// <summary>What a text in the triggers is.</summary>
public enum TriggerTextOf
{
    /// <summary>A value that was typed in.</summary>
    Value,

    /// <summary>What a variable starts with.</summary>
    Variable,

    /// <summary>The code of a trigger that is text.</summary>
    Code,

    /// <summary>The map's own script.</summary>
    Header,
}

/// <summary>A text in the triggers.</summary>
/// <param name="Of">What it is.</param>
/// <param name="Id">The trigger or the variable it is of.</param>
/// <param name="Name">That one's name.</param>
/// <param name="Text">The text.</param>
public sealed record TriggerText(TriggerTextOf Of, int? Id, string Name, string Text);
