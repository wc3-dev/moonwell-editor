using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.MapScript;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Build.Script;

namespace MoonwellEditor.Triggers.Tests;

/// <summary>The triggers of a map of the install, for a test to edit.</summary>
internal sealed class Trial : IMapNames
{
    private readonly Dictionary<string, byte[]> _written = new(StringComparer.OrdinalIgnoreCase);
    private readonly IMapStore? _store;

    /// <summary>The triggers of a map; of one that has no files when none is named.</summary>
    public Trial(string? map = InstallMaps.LostTemple)
        : this(map == null ? null : InstallMaps.Open(map))
    {
    }

    public Trial(IMapStore? store)
    {
        _store = store;
        Triggers = TriggerDocument.Read(File, InstallCatalog.Catalog);
    }

    public TriggerDocument Triggers { get; private set; }

    /// <summary>The map's script as it is on disk.</summary>
    public string Script => ScriptFile.TextOf(File(ScriptFile.Find(Info.ScriptLanguage, archive: true, File)!)!)!;

    public MapInfo Info
    {
        get
        {
            using var reader = new BinaryReader(new MemoryStream(File(MapInfo.FileName)!));
            return reader.ReadMapInfo();
        }
    }

    /// <summary>Lost Temple's one category.</summary>
    public int Category => Triggers.Tree.First(item => item.Kind == TriggerItemKind.Category).Id;

    public int Root => Triggers.Tree[0].Id;

    public IReadOnlyList<MapThing> Things { get; init; } = [];

    public IReadOnlyList<string> AiScripts { get; init; } = [];

    /// <summary>The units that a line can name.</summary>
    public IReadOnlyList<Choice> Units { get; init; } = [];

    /// <summary>The abilities that a line can name.</summary>
    public IReadOnlyList<Choice> Abilities { get; init; } = [];

    public IReadOnlyList<Choice> Objects(ObjectKind kind) => kind switch
    {
        ObjectKind.Unit => Units,
        ObjectKind.Ability => Abilities,
        _ => [],
    };

    public IReadOnlyList<string> Files(string extension) => extension == ".ai" ? AiScripts : [];

    public string? ObjectName(ObjectKind kind, string id) => (kind, id) == (ObjectKind.Unit, "hfoo")
        ? "Footman"
        : Abilities.FirstOrDefault(each => kind == ObjectKind.Ability && each.Value == id)?.Text;

    public string Text(string text) => text;

    /// <summary>A file as the last save left it.</summary>
    public byte[]? File(string name) => _written.GetValueOrDefault(name) ?? _store?.Read(name);

    /// <summary>
    /// A script, the map's own when none is given, with the triggers as they are now; and why it kept the ones it had, when it
    /// did.
    /// </summary>
    public (string Script, string? Problem) WriteScript(string? script = null)
    {
        script ??= Script;
        var sources = new ScriptSources(File, (_, _) => null, _ => false);
        var code = Triggers.Code(Info, out var problem);
        var change = PlacedScript.Write(script, sources, sources, new HashSet<string>(), code);
        return (change.Text ?? script, problem ?? change.Notes.SingleOrDefault());
    }

    /// <summary>Saves the triggers; gives the names of the files that changed.</summary>
    public IReadOnlyList<string> Save()
    {
        var changed = Triggers.FilesFor(File).Concat(Triggers.LayoutFor(File, null, null))
            .Where(file => File(file.Name) is not { } before || !before.AsSpan().SequenceEqual(file.Bytes))
            .ToList();
        foreach (var (name, bytes) in changed)
        {
            _written[name] = bytes;
        }

        return [.. changed.Select(file => file.Name)];
    }

    /// <summary>Saves the triggers and reads them again.</summary>
    public void Reopen()
    {
        Save();
        Triggers = TriggerDocument.Read(File, InstallCatalog.Catalog);
        Assert.Null(Triggers.Problem);
    }

    /// <summary>What War3Net reads from the file once the triggers are saved.</summary>
    public MapTriggers Written()
    {
        Save();
        using var reader = new BinaryReader(new MemoryStream(File(MapTriggers.FileName)!));
        return reader.ReadMapTriggers(InstallCatalog.Catalog.ForWar3Net);
    }

    /// <summary>A trigger as War3Net reads it once the triggers are saved.</summary>
    public TriggerDefinition Written(int id) => Written().TriggerItems.OfType<TriggerDefinition>().Single(each => each.Id == id);

    public T Edit<T>(Func<TriggerEdits, T> make) => Triggers.Edit(make);

    public void Edit(Action<TriggerEdits> make) => Triggers.Edit(make);

    /// <summary>Makes an edit that is to be refused, and gives why. It changes nothing.</summary>
    public TriggersError Refused(Action<TriggerEdits> make)
    {
        var before = Triggers.State;
        var refused = Assert.Throws<RefusedException>(() => Triggers.Edit(make));
        Assert.Same(before, Triggers.State);
        return Assert.IsType<TriggersError>(refused.Code);
    }

    /// <summary>Adds an item, to Lost Temple's category when no other is named.</summary>
    public int Add(TriggerItemKind kind, int? parent = null) => Edit(edits => edits.Add(kind, parent ?? Category));

    /// <summary>Adds a variable.</summary>
    public int AddVariable(string name, string type, string initial = "") =>
        Edit(edits => edits.AddVariable(new VariableInput(name, type, false, 1, initial), Category));

    /// <summary>Adds a function, to the end of the trigger's own list when no place is given.</summary>
    public string AddFunction(int trigger, FunctionKind kind, string name, FunctionPlace? place = null) =>
        Edit(edits => edits.AddFunction(trigger, place ?? new FunctionPlace(), kind, name));

    public void Set(int trigger, string path, ParameterKind kind, string value = "") =>
        Edit(edits => edits.SetParameter(trigger, path, kind, value));

    public TriggerView View(int trigger) => Triggers.Trigger(trigger, this);

    public ParameterChoices Choices(int trigger, string path) => Triggers.Choices(trigger, path, this);

    /// <summary>The names of a trigger's actions.</summary>
    public IEnumerable<string> Actions(int trigger) => View(trigger).Actions.Select(action => action.Name);

    /// <summary>The parameters of a trigger's first action.</summary>
    public IReadOnlyList<ParameterView> Parameters(int trigger) => Parameters(View(trigger).Actions[0]);

    public static IReadOnlyList<ParameterView> Parameters(FunctionView function) =>
        [.. function.Sentence.Select(part => part.Parameter).OfType<ParameterView>()];

    public static string Sentence(FunctionView function) => string.Concat(function.Sentence.Select(part => part.Text));
}

/// <summary>What the page has of the triggers.</summary>
internal static class PageViews
{
    /// <summary>A variable, from the cards of the category it is in.</summary>
    public static VariableView Variable(this TriggerDocument document, int id, IMapNames names) =>
        document.Cards(document.Tree.Single(item => item.Id == id).Parent ?? 0, names).Single(card => card.Id == id).Variable!;
}
