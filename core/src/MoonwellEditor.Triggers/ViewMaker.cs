using System.Globalization;
using MoonwellEditor.MapScript;
using War3Net.Build.Script;

namespace MoonwellEditor.Triggers;

/// <summary>Makes what the page shows of a map's triggers.</summary>
/// <param name="catalog">The game's functions.</param>
/// <param name="state">The triggers.</param>
/// <param name="names">What is on the map.</param>
internal sealed class ViewMaker(TriggerCatalog catalog, TriggerState state, IMapNames names)
{
    /// <summary>The tree: the map, then every item in the file's order. One whose category is gone is right under the map.</summary>
    public static IReadOnlyList<TreeItem> Tree(TriggerState state)
    {
        var root = state.Root?.Id ?? 0;
        var ids = state.Live.Select(item => item.Id).ToHashSet();
        return
        [
            new TreeItem(root, null, TriggerItemKind.Root, "", true, true),
            .. state.Live.Where(item => item != state.Root).Select(item => new TreeItem(
                item.Id,
                ids.Contains(item.ParentId) ? item.ParentId : root,
                Kinds.Of(item),
                item.Name,
                item is not TriggerDefinition { IsEnabled: false },
                item is TriggerCategoryDefinition { IsExpanded: true })),
        ];
    }

    /// <summary>A card for everything right in a category, in the tree's order.</summary>
    public IReadOnlyList<CardView> Cards(int parent)
    {
        var inside = Tree(state).Where(item => item.Parent != null).ToLookup(item => item.Parent!.Value);
        var items = state.Live.DistinctBy(item => item.Id).ToDictionary(item => item.Id);
        return [.. inside[parent].Select(item => new CardView(
            item.Id,
            item.Kind,
            item.Name,
            state.Places.GetValueOrDefault(item.Id),
            items[item.Id] is TriggerDefinition trigger ? Trigger(trigger) : null,
            item.Kind == TriggerItemKind.Variable ? Variable(item.Id) : null,
            Count(item.Id, [])))];

        // A broken file may have a category in itself.
        int Count(int id, HashSet<int> seen) => seen.Add(id) ? inside[id].Sum(item => 1 + Count(item.Id, seen)) : 0;
    }

    /// <summary>A trigger, a script or a comment.</summary>
    public TriggerView Trigger(TriggerDefinition trigger)
    {
        var functions = trigger.Functions.Select((function, index) => Function(function, $"{index}")).ToList();
        return new TriggerView(
            trigger.Id,
            Kinds.Of(trigger),
            trigger.Name,
            trigger.Description ?? "",
            trigger.IsEnabled,
            trigger.IsInitiallyOn,
            trigger.RunOnMapInit,
            Of(FunctionKind.Event),
            Of(FunctionKind.Condition),
            Of(FunctionKind.Action),
            Kinds.Of(trigger) is TriggerItemKind.Custom or TriggerItemKind.Script ? state.CodeOf(trigger.Id) : null);

        IReadOnlyList<FunctionView> Of(FunctionKind kind) => [.. functions.Where(function => function.Kind == kind)];
    }

    /// <summary>What the parameter at a path can be set to.</summary>
    public ParameterChoices Choices(TriggerDefinition trigger, string path)
    {
        var found = Found.In(trigger, path);
        if (found.Parameter == null)
        {
            throw Found.Missing();
        }

        var type = found.Holder == null
            ? ParameterTypes.Index
            : ParameterTypes.Of(catalog, state, found.Holder, found.Holder.Parameters.IndexOf(found.Parameter));
        var inEvent = found.Function.Type == TriggerFunctionType.Event;
        return new ParameterChoices(
            TitleOf(type),
            catalog.Named(type),
            [
                .. state.Variables
                    .Where(variable => ParameterTypes.TakesVariable(catalog, type, variable.Type, variable.IsArray))
                    .Select(variable => new Choice(variable.Name, variable.Name)),
                .. names.Things.Where(thing => thing.Type == type)
                    .Select(thing => new Choice(thing.ScriptName, MapNames.Shown(thing.Name))),
                .. state.Live.OfType<TriggerDefinition>()
                    .Where(each => type == "trigger" && each is { Type: TriggerItemType.Gui, IsComment: false })
                    .Select(each => new Choice(TriggerNames.Trigger(each.Name), MapNames.Shown(each.Name))),
            ],
            [
                .. catalog.FunctionsByTitle
                    .Where(function => function.Offered && ParameterTypes.Takes(catalog, type, function, inEvent))
                    .Select(function => new Choice(function.Name, function.FullTitle)),
            ],
            ParameterTypes.TakesValue(catalog, type),
            ParameterTypes.HasLines(type),
            ParameterTypes.ObjectOf(type),
            ParameterTypes.FileOf(type) is { } extension ? names.Files(extension) : [],
            ParameterTypes.PickOf(type));
    }

    /// <summary>What the page shows of the game's functions.</summary>
    public static CatalogView Catalog(TriggerCatalog catalog) => new(
        catalog.Categories,
        [
            .. catalog.FunctionsByTitle
                .Where(function => function.Offered && function.Kind != FunctionKind.Call)
                .Select(function => new FunctionEntry(
                    function.Name, function.Kind, function.Category?.Key ?? "", function.FullTitle, function.Sentence, function.Hint)),
        ],
        [
            .. catalog.Types.Where(type => type.Variable).Select(type => new VariableType(
                type.Key,
                type.Title,
                catalog.Named(type.Key),
                ParameterTypes.TakesValue(catalog, type.Key),
                ParameterTypes.HasLines(type.Key),
                ParameterTypes.ObjectOf(type.Key))),
        ]);

    /// <summary>A variable; null when there is none of that id.</summary>
    public VariableView? Variable(int id)
    {
        if (state.Variables.FirstOrDefault(each => each.Id == id) is not { } variable)
        {
            return null;
        }

        var initial = variable.IsInitialized ? variable.InitialValue : "";
        return new VariableView(
            id,
            variable.Name,
            variable.Type,
            TitleOf(variable.Type),
            variable.IsArray,
            variable.ArraySize,
            initial,
            Named(variable.Type, initial) ?? Literal(variable.Type, initial));
    }

    private string TitleOf(string type) => catalog.Type(type)?.Title ?? type;

    // The name a type has for a value; null when it has none.
    private string? Named(string type, string value) =>
        catalog.Named(type).FirstOrDefault(choice => choice.Value == value)?.Text;

    /// <summary>A function.</summary>
    /// <param name="function">The function.</param>
    /// <param name="path">Where it is.</param>
    public FunctionView Function(TriggerFunction function, string path)
    {
        var kind = Kinds.Of(function.Type);
        var known = catalog.Function(kind, function.Name)
            ?? throw new InvalidDataException($"The game has no trigger function {function.Name}.");
        return new FunctionView(
            function.Id(),
            path,
            function.Name,
            kind,
            known.Title,
            known.Category?.Key ?? "",
            function.IsEnabled,
            [.. known.Sentence.Where(part => part.Argument is null || part.Argument < function.Parameters.Count).Select(part =>
            {
                if (part.Argument is not { } argument)
                {
                    return new TextPart(part.Text);
                }

                var type = ParameterTypes.Of(catalog, state, function, argument);
                var parameter = Parameter(function.Parameters[argument], type, part.Text, $"{path}/p{argument}");
                return new TextPart(parameter.Text, parameter);
            })],
            [.. Block.Of(function.Name).Select(block => new BlockView(
                block.Branch,
                catalog.Label(block.Title),
                block.Kind,
                [
                    .. function.ChildFunctions.Index()
                        .Where(child => child.Item.Branch == block.Branch)
                        .Select(child => Function(child.Item, $"{path}/c{child.Index}")),
                ]))]);
    }

    private ParameterView Parameter(TriggerFunctionParameter parameter, string type, string name, string path)
    {
        var kind = parameter.Type == TriggerFunctionParameterType.String && Named(type, parameter.Value) != null
            ? ParameterKind.Preset
            : Kinds.Of(parameter.Type);
        var function = parameter.Function == null ? null : Function(parameter.Function, path);
        var index = parameter.ArrayIndexer == null
            ? null
            : Parameter(parameter.ArrayIndexer, ParameterTypes.Index, "", path + "/i");
        var text = kind switch
        {
            ParameterKind.Preset => Named(type, parameter.Value) ?? catalog.Preset(parameter.Value)?.Title ?? parameter.Value,
            ParameterKind.Variable => (MapNames.Shown(parameter.Value, state, names) ?? parameter.Value)
                + (index == null ? "" : $"[{index.Text}]"),
            ParameterKind.Function => $"({string.Concat(function?.Sentence.Select(part => part.Text) ?? [])})",
            ParameterKind.Value => Literal(type, parameter.Value),
            _ => name,
        };
        return new ParameterView(
            path,
            name,
            kind,
            parameter.Function?.Name ?? parameter.Value,
            text,
            kind == ParameterKind.Value ? names.Text(parameter.Value) : "",
            function,
            index);
    }

    // A typed value as World Editor shows it: a real with two decimals, an object by its name, a text of the strings file.
    private string Literal(string type, string value)
    {
        if ((catalog.Type(type)?.Script ?? type) == "real"
            && double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
        {
            return number.ToString("F2", CultureInfo.InvariantCulture);
        }

        return (ParameterTypes.ObjectOf(type) is { } kind ? names.ObjectName(kind, value) : null) ?? names.Text(value);
    }
}
