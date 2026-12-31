using System.Globalization;
using MoonwellEditor.Files;
using MoonwellEditor.MapScript;
using War3Net.Build.Script;

namespace MoonwellEditor.Triggers;

/// <summary>Makes what the page shows of a map's triggers.</summary>
/// <param name="catalog">The game's functions.</param>
/// <param name="state">The triggers.</param>
/// <param name="names">What is on the map.</param>
internal sealed class ViewMaker(TriggerCatalog catalog, TriggerState state, IMapNames names)
{
    // What the game's file calls the parameters that are degrees round.
    private static readonly string[] AngleNames = ["Direction", "Facing", "Angle"];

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
            items[item.Id] is TriggerDefinition trigger ? Trigger(trigger) : null,
            item.Kind == TriggerItemKind.Variable ? Variable(item.Id) : null,
            Count(item.Id, [])))];

        // A broken file may have a category in itself.
        int Count(int id, HashSet<int> seen) => seen.Add(id) ? inside[id].Sum(item => 1 + Count(item.Id, seen)) : 0;
    }

    /// <summary>A trigger, a script or a comment.</summary>
    public TriggerView Trigger(TriggerDefinition trigger)
    {
        var functions = trigger.Functions.Select(function => Function(function)).ToList();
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
        var empty = EventValues.Empty(catalog, trigger);
        var number = NumberOf(type, found);
        var hands = AtHand.For(catalog, trigger, path);
        var ready = Ready(type, hands, inEvent);
        if (number is { Angle: true })
        {
            // Of all that a unit has as a number, only this is a direction.
            var usual = hands.Where(hand => !hand.Also).Select(hand => hand.Name).ToHashSet();
            ready = ready.Select(each => each with
            {
                Rare = each.Value is not { Value: ReadyValues.Facing, Inside: [{ } unit] } || !usual.Contains(unit.Value),
            });
        }

        return new ParameterChoices(
            TitleOf(type),
            catalog.Named(type),
            VariablesFor(type),
            [.. FunctionsFor(type, inEvent).Select(function => new FunctionChoice(
                function.Name, function.FullTitle, function.Reads, !inEvent && empty.Contains(function.Name)))],
            ParameterTypes.TakesValue(catalog, type),
            ParameterTypes.HasLines(type),
            ParameterTypes.ObjectOf(type),
            ParameterTypes.FileOf(type) is { } extension ? names.Files(extension) : [],
            [.. ready],
            [.. new ReadyValues(catalog).Clicks(type, inEvent).Select(click =>
                new MapClick(click.What, click.Value, click.Value == null ? "" : Bare(TextOf(Clicked(click.Value), type, ""))))],
            number);
    }

    /// <summary>
    /// The map's variables, and the things on it, that a parameter of a type takes. Of things that share a name in the script, which
    /// cannot tell them apart, it is the first.
    /// </summary>
    public IReadOnlyList<Choice> VariablesFor(string type) => [.. AllFor(type).DistinctBy(choice => choice.Value)];

    private IEnumerable<Choice> AllFor(string type) =>
    [
        .. state.Variables
            .Where(variable => ParameterTypes.TakesVariable(catalog, type, variable.Type, variable.IsArray))
            .Select(variable => new Choice(variable.Name, variable.Name)),
        .. names.Things.Where(thing => thing.Type == type)
            .Select(thing => new Choice(thing.ScriptName, MapNames.Shown(thing.Name))),
        .. state.Live.OfType<TriggerDefinition>()
            .Where(each => type == "trigger" && each is { Type: TriggerItemType.Gui, IsComment: false })
            .Select(each => new Choice(TriggerNames.Trigger(each.Name), MapNames.Shown(each.Name))),
    ];

    /// <summary>The functions that a parameter of a type takes, by their titles.</summary>
    public IEnumerable<CatalogFunction> FunctionsFor(string type, bool inEvent) => catalog.FunctionsByTitle
        .Where(function => function.Offered && ParameterTypes.Takes(catalog, type, function, inEvent));

    /// <summary>
    /// The values that are ready for a parameter of a type: of what there is where it stands, then of the map's regions and its variables
    /// of other types. None in an event, which is set before there is anything.
    /// </summary>
    public IEnumerable<ReadyValue> Ready(string type, IReadOnlyList<Hand> hands, bool inEvent)
    {
        if (inEvent)
        {
            return [];
        }

        var values = new ReadyValues(catalog);
        var maker = new FunctionMaker(catalog, state);
        return values.Of(type, hands)
            .Concat(
                from thing in names.Things.DistinctBy(thing => thing.ScriptName)
                where thing.Type == "rect"
                from way in Made(thing.ScriptName, thing.Type).Index()
                select (way.Item, ReadyFrom.Region, way.Index > 0))
            .Concat(
                from variable in state.Variables
                where !variable.IsArray
                from value in Made(variable.Name, variable.Type)
                select (value, ReadyFrom.Variable, true))
            .Select(each => new ReadyValue(
                each.Item1, Bare(TextOf(maker.Parameter(type, each.Item1, inEvent: false), type, "")), each.Item2, each.Item3));

        // One of the type itself is in the list of the variables.
        IEnumerable<GivenValue> Made(string name, string from) =>
            values.From(new GivenValue(ParameterKind.Variable, name, null), from, type).Where(value => value.Kind == ParameterKind.Function);
    }

    /// <summary>A text without the parentheses that World Editor has around a function in a sentence.</summary>
    public static string Bare(string text) => text is ['(', .., ')'] ? text[1..^1] : text;

    // What a click on the map gives, with a name that stands for the thing's own. It is only shown.
    private TriggerFunctionParameter Clicked(GivenValue value)
    {
        if (value.Kind != ParameterKind.Function)
        {
            return new TriggerFunctionParameter { Type = TriggerFunctionParameterType.Variable, Value = ReadyValues.Name };
        }

        var function = new TriggerFunction { Type = TriggerFunctionType.Call, Name = value.Value, IsEnabled = true };
        function.Parameters.AddRange((value.Inside ?? []).Select(inside => Clicked(inside!)));
        return new TriggerFunctionParameter { Type = TriggerFunctionParameterType.Function, Value = value.Value, Function = function };
    }

    // What is to know of a number to set it without typing; null for any other value.
    private NumberRange? NumberOf(string type, Found found)
    {
        if (type is not ("integer" or "real"))
        {
            return null;
        }

        var index = found.Holder?.Parameters.IndexOf(found.Parameter!) ?? -1;
        var known = found.Holder == null ? null : catalog.Function(Kinds.Of(found.Holder.Type), found.Holder.Name);
        var name = known?.Sentence.FirstOrDefault(part => part.Argument == index)?.Text ?? "";
        var (least, most) = known?.Limits.ElementAtOrDefault(index) ?? default;
        return new NumberRange(
            type == "integer",
            type == "real" && AngleNames.Any(each => name.Contains(each, StringComparison.OrdinalIgnoreCase)),
            least,
            most);
    }

    /// <summary>What the page shows of the game's functions.</summary>
    public static CatalogView Catalog(TriggerCatalog catalog) => new(
        catalog.Categories,
        [
            .. catalog.FunctionsByTitle
                .Where(function => function.Offered && function.Kind != FunctionKind.Call)
                .Select(function => new FunctionEntry(
                    function.Name,
                    function.Kind,
                    function.Category?.Key ?? "",
                    function.FullTitle,
                    function.Sentence,
                    function.Hint,
                    OftenUsed.Functions[function.Kind].Contains(function.Name)
                        ? OftenUsed.Functions[function.Kind].Index().First(each => each.Item == function.Name).Index
                        : null)),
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
            Named(variable.Type, initial) == null ? names.Text(initial) : "");
    }

    private string TitleOf(string type) => catalog.Type(type)?.Title ?? type;

    // The name a type has for a value; null when it has none.
    private string? Named(string type, string value) =>
        catalog.Named(type).FirstOrDefault(choice => choice.Value == value)?.Text;

    /// <summary>A function.</summary>
    /// <param name="function">The function.</param>
    /// <param name="path">The path of the parameter that it is in; null for one of a trigger's own, or in a block.</param>
    public FunctionView Function(TriggerFunction function, string? path = null)
    {
        path ??= function.Path();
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
                    .. function.ChildFunctions
                        .Where(child => child.Branch == block.Branch)
                        .Select(child => Function(child)),
                ]))]);
    }

    private ParameterView Parameter(TriggerFunctionParameter parameter, string type, string name, string path)
    {
        var kind = KindOf(parameter, type);
        var function = parameter.Function == null ? null : Function(parameter.Function, path);
        var index = parameter.ArrayIndexer == null
            ? null
            : Parameter(parameter.ArrayIndexer, ParameterTypes.Index, "", path + "/i");
        return new ParameterView(
            path,
            name,
            kind,
            parameter.Function?.Name ?? parameter.Value,
            TextOf(parameter, type, name, function == null ? "" : string.Concat(function.Sentence.Select(part => part.Text)), index?.Text),
            kind == ParameterKind.Value ? names.Text(parameter.Value) : "",
            function,
            index);
    }

    /// <summary>
    /// What a parameter shows in a sentence. It makes no view of the functions in it, which would number each for good: this is for one
    /// that the trigger may never have.
    /// </summary>
    /// <param name="parameter">The parameter.</param>
    /// <param name="type">Its type.</param>
    /// <param name="name">Its name, for one that holds nothing.</param>
    public string TextOf(TriggerFunctionParameter parameter, string type, string name) => TextOf(
        parameter,
        type,
        name,
        parameter.Function == null ? "" : SentenceOf(parameter.Function),
        parameter.ArrayIndexer == null ? null : TextOf(parameter.ArrayIndexer, ParameterTypes.Index, ""));

    private string SentenceOf(TriggerFunction function) => string.Concat(
        (catalog.Function(Kinds.Of(function.Type), function.Name)?.Sentence ?? [])
            .Where(part => part.Argument is null || part.Argument < function.Parameters.Count)
            .Select(part => part.Argument is { } argument
                ? TextOf(function.Parameters[argument], ParameterTypes.Of(catalog, state, function, argument), part.Text)
                : part.Text));

    private string TextOf(TriggerFunctionParameter parameter, string type, string name, string sentence, string? index) =>
        KindOf(parameter, type) switch
        {
            ParameterKind.Preset => Named(type, parameter.Value) ?? catalog.Preset(parameter.Value)?.Title ?? parameter.Value,
            ParameterKind.Variable => (MapNames.Shown(parameter.Value, state, names) ?? parameter.Value) + (index == null ? "" : $"[{index}]"),
            ParameterKind.Function => $"({sentence})",
            ParameterKind.Value => Literal(type, parameter.Value) is var text && string.IsNullOrWhiteSpace(text)
                ? Texts.Get("trigger.emptyText")
                : text,
            _ => name,
        };

    // The file has yes and no as typed values.
    private ParameterKind KindOf(TriggerFunctionParameter parameter, string type) =>
        parameter.Type == TriggerFunctionParameterType.String && Named(type, parameter.Value) != null
            ? ParameterKind.Preset
            : Kinds.Of(parameter.Type);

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
