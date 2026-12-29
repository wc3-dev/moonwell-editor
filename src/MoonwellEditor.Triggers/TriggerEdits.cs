using System.Text.RegularExpressions;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.MapScript;
using War3Net.Build.Script;

namespace MoonwellEditor.Triggers;

/// <summary>What changes about a trigger; each left out stays as it is.</summary>
/// <param name="Enabled">Whether it is enabled.</param>
/// <param name="InitiallyOn">Whether it is on when the game starts.</param>
/// <param name="RunOnInit">Whether a trigger that is text runs when the game starts.</param>
/// <param name="Description">Its comment.</param>
public sealed record TriggerOptions(
    bool? Enabled = null, bool? InitiallyOn = null, bool? RunOnInit = null, string? Description = null);

/// <summary>A function that was copied.</summary>
/// <param name="Function">The function.</param>
/// <param name="From">The triggers as they were then: they say what the variables it names were, and what was not renamed yet.</param>
internal sealed record CopiedFunction(TriggerFunction Function, TriggerState From);

/// <summary>
/// One edit of a map's triggers, while it is made (<see cref="TriggerDocument.Edit{T}"/>). It works on lists of its own, and
/// copies an item before it changes it, so the state it started from stays as it was.
/// </summary>
public sealed partial class TriggerEdits
{
    private readonly TriggerCatalog _catalog;
    private readonly CopiedFunction? _copied;
    private readonly List<TriggerItem> _items;
    private readonly List<VariableDefinition> _variables;

    // The items that are this edit's own, to change as it likes.
    private readonly HashSet<TriggerItem> _own = new(ReferenceEqualityComparer.Instance);

    internal TriggerEdits(TriggerState start, TriggerCatalog catalog, CopiedFunction? copied)
    {
        _catalog = catalog;
        _copied = copied;
        _items = [.. start.Items];
        _variables = [.. start.Variables];
        State = start with { Items = _items, Variables = _variables };
    }

    /// <summary>The triggers as the edit has them so far.</summary>
    internal TriggerState State { get; private set; }

    /// <summary>
    /// Adds a category, trigger, script or comment to a category, after what is in it, with the first free name of its kind.
    /// </summary>
    /// <returns>Its id.</returns>
    public int Add(TriggerItemKind kind, int parent)
    {
        var (item, name) = kind switch
        {
            TriggerItemKind.Category => (
                (TriggerItem)new TriggerCategoryDefinition { IsExpanded = true }, Texts.Get("trigger.new.category")),
            TriggerItemKind.Trigger => (NewTrigger(TriggerItemType.Gui), Texts.Get("trigger.new.trigger")),
            TriggerItemKind.Script => (NewTrigger(TriggerItemType.Script), Texts.Get("trigger.new.script")),
            TriggerItemKind.Comment => (NewTrigger(TriggerItemType.Comment), Texts.Get("trigger.new.comment")),
            _ => throw Found.Missing(),
        };
        item.Name = FreeName(name + " ");
        return Add(item, parent);
    }

    /// <summary>
    /// Renames an item. What names a trigger or a variable follows: parameters, and in a trigger that is text its own code.
    /// </summary>
    public void Rename(int id, string name)
    {
        var item = Find<TriggerItem>(id);
        name = name.Trim();
        if (item is TriggerVariableDefinition)
        {
            var variable = VariableOf(id);
            SetVariable(id, new VariableInput(
                name,
                variable.Type,
                variable.IsArray,
                variable.ArraySize,
                variable.IsInitialized ? variable.InitialValue : ""));
            return;
        }

        if (name.Length == 0 || name.Any(char.IsControl))
        {
            throw new RefusedException(TriggersError.BadName, Texts.Get("trigger.badName"));
        }

        ScriptText.Check(name);

        // "A B" and "A_B" are the same in the script. It does not have the categories, and World Editor's maps have some of one name.
        if (item is TriggerDefinition && Kinds.Of(item) != TriggerItemKind.Comment && State.Live.OfType<TriggerDefinition>().Any(other =>
            other.Id != id
            && Kinds.Of(other) != TriggerItemKind.Comment
            && SameInScript(other.Name, name)))
        {
            throw new RefusedException(TriggersError.NameTaken, Texts.Get("trigger.nameTaken", ("name", name)));
        }

        var before = item.Name;
        Own<TriggerItem>(id).Name = name;
        if (item is TriggerDefinition { Type: TriggerItemType.Gui, IsComment: false } trigger)
        {
            Follow(TriggerNames.Trigger(before), TriggerNames.Trigger(name));
            if (trigger.IsCustomTextTrigger)
            {
                SetCodeOf(id, Renamed(State.CodeOf(id), TriggerNames.Identifier(before), TriggerNames.Identifier(name)));
            }
        }
    }

    /// <summary>
    /// Has the parameters that name things follow them to other names, also in what is switched off, and what was copied when it is
    /// pasted. The user's own code stays as it is.
    /// </summary>
    /// <param name="names">The names now, by those before.</param>
    public void Follow(IReadOnlyDictionary<string, string> names)
    {
        ChangeUses(names.ContainsKey, parameter => parameter.Value = names[parameter.Value]);
        State = State with { Renamed = State.Renamed.Add(names) };
    }

    /// <summary>
    /// Has the parameters that name such things hold nothing, also in what is switched off, and in what was copied when it is pasted.
    /// The user's own code stays as it is.
    /// </summary>
    /// <param name="names">The names of what is gone, as parameters have them.</param>
    public void Forget(IReadOnlySet<string> names)
    {
        ChangeUses(names.Contains, Clear);
        State = State with { Renamed = State.Renamed.Add(names.ToDictionary(name => name, _ => "")) };
    }

    /// <summary>Changes what is set about a trigger, or a comment's text.</summary>
    public void SetOptions(int id, TriggerOptions options)
    {
        var trigger = Own<TriggerDefinition>(id);
        trigger.IsEnabled = options.Enabled ?? trigger.IsEnabled;
        trigger.IsInitiallyOn = options.InitiallyOn ?? trigger.IsInitiallyOn;
        trigger.RunOnMapInit = options.RunOnInit ?? trigger.RunOnMapInit;
        trigger.Description = options.Description is { } text
            ? ScriptText.Text(text, trigger.Description ?? "")
            : trigger.Description;
    }

    /// <summary>Sets the text of a script, or of a trigger that is text.</summary>
    public void SetCode(int id, string code)
    {
        if (Kinds.Of(Find<TriggerDefinition>(id)) is not (TriggerItemKind.Script or TriggerItemKind.Custom))
        {
            throw Found.Missing();
        }

        SetCodeOf(id, code);
    }

    /// <summary>Sets the map's own script, its comment, or both; one left out stays as it is.</summary>
    public void SetHeader(string? comment, string? code) => State = State with
    {
        HeaderComment = comment == null ? State.HeaderComment : ScriptText.Text(comment, State.HeaderComment),
        HeaderCode = code == null ? State.HeaderCode : ScriptText.Stored(code, State.HeaderCode),
    };

    /// <summary>
    /// Deletes an item, and a category with all that is in it. Parameters that name a trigger or variable that goes hold
    /// nothing afterwards.
    /// </summary>
    public void Delete(int id)
    {
        if (Find<TriggerItem>(id) == State.Root)
        {
            throw Found.Missing();
        }

        var gone = WithInside(id);
        var ids = gone.Select(item => item.Id).ToHashSet();
        _items.RemoveAll(gone.Contains);
        _items.AddRange(gone.Select(ItemIds.Deleted));
        _variables.RemoveAll(variable => ids.Contains(variable.Id));
        State = State with { Code = State.Code.RemoveRange(ids), Places = State.Places.RemoveRange(ids) };
        CountAnew();

        // All at once, as it goes through every trigger there is.
        var names = gone.Select(item => item switch
        {
            TriggerVariableDefinition => item.Name,
            TriggerDefinition { Type: TriggerItemType.Gui, IsComment: false } => TriggerNames.Trigger(item.Name),
            _ => null,
        }).OfType<string>().ToHashSet(StringComparer.Ordinal);
        if (names.Count > 0)
        {
            Forget(names);
        }
    }

    /// <summary>
    /// Moves an item, with what is in it. In another category its card has no place yet: the one it had is on the grid of the first.
    /// </summary>
    /// <param name="id">Its id.</param>
    /// <param name="parent">The category it goes to.</param>
    /// <param name="index">Its place among what is right in that, once it is taken out; one past the last for the end.</param>
    public void Move(int id, int parent, int index)
    {
        if (WithInside(id).Exists(item => item.Id == parent) || Find<TriggerItem>(id) == State.Root)
        {
            throw new RefusedException(TriggersError.BadPlace, Texts.Get("trigger.intoItself"));
        }

        var item = Own<TriggerItem>(id);
        parent = item is TriggerCategoryDefinition ? CategoryOf(parent) : NamedCategoryOf(parent);
        var moved = WithInside(id);
        _items.RemoveAll(moved.Contains);
        if (item.ParentId != parent)
        {
            State = State with { Places = State.Places.Remove(id) };
        }

        item.ParentId = parent;
        Insert(moved, parent, index);
        if (item is TriggerVariableDefinition)
        {
            OwnVariable(id).ParentId = parent;
        }
    }

    private static bool SameInScript(string one, string other) =>
        string.Equals(TriggerNames.Identifier(one), TriggerNames.Identifier(other), StringComparison.OrdinalIgnoreCase);

    // The code of a trigger that is text has the trigger's own name in it, and the script needs its InitTrig under the new
    // one. After Trig_ only World Editor's own endings count (Trig_Foo_Actions, Trig_Foo_Func001C): Trig_Foo_Bar_Actions,
    // gg_trg_Foo_Bar and InitTrig_Foo_Bar are of another trigger, "Foo Bar".
    private static string Renamed(string code, string before, string name) => Regex.Replace(
        code,
        $@"\b(?:(InitTrig_|gg_trg_){before}\b|(Trig_){before}(?=\b|_(?:Actions|Conditions|Func\d)))",
        match => match.Groups[1].Value + match.Groups[2].Value + name);

    private static TriggerItem Copy(TriggerItem item)
    {
        switch (item)
        {
            case TriggerCategoryDefinition category:
                return new TriggerCategoryDefinition(category.Type)
                {
                    Id = category.Id,
                    ParentId = category.ParentId,
                    Name = category.Name,
                    IsComment = category.IsComment,
                    IsExpanded = category.IsExpanded,
                };
            case TriggerVariableDefinition variable:
                return new TriggerVariableDefinition(variable.Type)
                {
                    Id = variable.Id, ParentId = variable.ParentId, Name = variable.Name,
                };
            case TriggerDefinition trigger:
                var copy = new TriggerDefinition(trigger.Type)
                {
                    Id = trigger.Id,
                    ParentId = trigger.ParentId,
                    Name = trigger.Name,
                    Description = trigger.Description,
                    IsComment = trigger.IsComment,
                    IsEnabled = trigger.IsEnabled,
                    IsCustomTextTrigger = trigger.IsCustomTextTrigger,
                    IsInitiallyOn = trigger.IsInitiallyOn,
                    RunOnMapInit = trigger.RunOnMapInit,
                };
                copy.Functions.AddRange(trigger.Functions.Select(Functions.Own));
                return copy;
            default:
                throw Found.Missing();
        }
    }

    private static void Clear(TriggerFunctionParameter parameter)
    {
        parameter.Type = TriggerFunctionParameterType.Undefined;
        parameter.Value = "";
        parameter.ArrayIndexer = null;
    }

    private static TriggerDefinition NewTrigger(TriggerItemType type) => new(type)
    {
        Description = "",
        IsComment = type == TriggerItemType.Comment,
        IsEnabled = true,
        IsCustomTextTrigger = type == TriggerItemType.Script,
        IsInitiallyOn = true,
    };

    private T Find<T>(int id)
        where T : TriggerItem =>
        State.Live.FirstOrDefault(item => item.Id == id) as T ?? throw Found.Missing();

    // An item to change: a copy in its place, unless it is this edit's own already.
    private T Own<T>(int id)
        where T : TriggerItem
    {
        var item = Find<T>(id);
        if (_own.Contains(item))
        {
            return item;
        }

        var copy = (T)Copy(item);
        _items[_items.IndexOf(item)] = copy;
        _own.Add(copy);
        return copy;
    }

    private void SetCodeOf(int id, string code) =>
        State = State with { Code = State.Code.SetItem(id, ScriptText.Stored(code, State.Code.GetValueOrDefault(id, ""))) };

    // Adds a new item, which has all but its id and its category.
    private int Add(TriggerItem item, int parent)
    {
        parent = item is TriggerCategoryDefinition ? CategoryOf(parent) : NamedCategoryOf(parent);
        item.Id = ItemIds.Free(item.Type, _items);
        item.ParentId = parent;
        _own.Add(item);
        Insert([item], parent, int.MaxValue);
        CountAnew();
        return item.Id;
    }

    private int CategoryOf(int id)
    {
        // A file of another program may have no top.
        if (State.Root == null)
        {
            _items.Insert(0, TriggerFiles.NewRoot());
            CountAnew();
        }

        return Find<TriggerCategoryDefinition>(id).Id;
    }

    // World Editor's files have nothing but categories right under the top (every map of the install). For anything else the
    // top means the first category, which is made when there is none.
    private int NamedCategoryOf(int id)
    {
        id = CategoryOf(id);
        if (id != State.Root!.Id)
        {
            return id;
        }

        return State.Live.FirstOrDefault(item => item.Type == TriggerItemType.Category)?.Id ?? Add(TriggerItemKind.Category, id);
    }

    // A name with the first number that no item has, nor anything else that it may not be the same as.
    private string FreeName(string name, Func<string, bool>? isTaken = null)
    {
        var taken = State.Live.Select(item => TriggerNames.Identifier(item.Name)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        for (var number = 1; ; number++)
        {
            var free = $"{name}{number:D3}";
            if (!taken.Contains(TriggerNames.Identifier(free)) && isTaken?.Invoke(free) != true)
            {
                return free;
            }
        }
    }

    // An item, then what is in it at any depth, in the file's order.
    private List<TriggerItem> WithInside(int id)
    {
        var found = new List<TriggerItem> { Find<TriggerItem>(id) };
        var ids = new HashSet<int> { id };
        int before;
        do
        {
            before = found.Count;
            foreach (var item in State.Live)
            {
                if (ids.Contains(item.ParentId) && ids.Add(item.Id))
                {
                    found.Add(item);
                }
            }
        }
        while (found.Count > before);

        return found;
    }

    // Puts items before the one that is at an index right in a category, or after all in it, so that the file stays in the
    // tree's order.
    private void Insert(List<TriggerItem> items, int parent, int index)
    {
        var inside = State.Live.Where(item => item.ParentId == parent && item.Id != parent).ToList();
        index = Math.Max(index, 0);
        _items.InsertRange(
            index < inside.Count ? _items.IndexOf(inside[index]) : _items.IndexOf(WithInside(parent)[^1]) + 1,
            items);
    }

    /// <summary>
    /// Has the values that are a file's path follow it to another one: parameters, also in what is switched off, and what variables
    /// start with, and in what was copied when it is pasted. The user's own code stays as it is.
    /// </summary>
    /// <param name="renamed">Gives what a path has to be now; null when it can stay.</param>
    public void FollowFiles(Func<string, string?> renamed)
    {
        var moved = new Dictionary<string, string>(StringComparer.Ordinal);
        Change(
            parameter => parameter.Type == TriggerFunctionParameterType.String && Now(parameter.Value) != null,
            parameter => parameter.Value = moved[parameter.Value]);
        foreach (var variable in _variables.Where(variable => variable.IsInitialized && Now(variable.InitialValue) != null).ToList())
        {
            OwnVariable(variable.Id).InitialValue = moved[variable.InitialValue];
        }

        foreach (var parameter in _copied?.Function.AllParameters().Where(each => each.Type == TriggerFunctionParameterType.String) ?? [])
        {
            Now(State.ValueHere(parameter.Value, _copied!.From));
        }

        if (moved.Count > 0)
        {
            State = State with { Moved = State.Moved.Add(moved) };
        }

        // What a value has to be now, which is kept.
        string? Now(string value)
        {
            if (!moved.TryGetValue(value, out var now) && renamed(value) is { } other)
            {
                moved[value] = now = other;
            }

            return now;
        }
    }

    private void CountAnew() => State = State with { Counts = State.Counts.Clear() };

    private void Follow(string before, string now)
    {
        if (before != now)
        {
            Follow(new Dictionary<string, string>(StringComparer.Ordinal) { [before] = now });
        }
    }

    private void ClearUses(string name) => ChangeUses(each => each == name, Clear);

    // Changes each parameter that names one of some variables or things on the map, of all that a function has or of some.
    private void ChangeUses(
        Func<string, bool> named,
        Action<TriggerFunctionParameter> change,
        Func<TriggerFunction, IEnumerable<TriggerFunctionParameter>>? some = null) =>
        Change(parameter => parameter.Type == TriggerFunctionParameterType.Variable && named(parameter.Value), change, some);

    private void Change(
        Func<TriggerFunctionParameter, bool> which,
        Action<TriggerFunctionParameter> change,
        Func<TriggerFunction, IEnumerable<TriggerFunctionParameter>>? some = null)
    {
        foreach (var trigger in State.Live.OfType<TriggerDefinition>().Where(trigger => Uses(trigger).Any()).ToList())
        {
            foreach (var parameter in Uses(Own<TriggerDefinition>(trigger.Id)).ToList())
            {
                change(parameter);
            }
        }

        IEnumerable<TriggerFunctionParameter> Uses(TriggerDefinition trigger) => trigger.Functions
            .SelectMany(some ?? Functions.AllParameters)
            .Where(which);
    }
}
