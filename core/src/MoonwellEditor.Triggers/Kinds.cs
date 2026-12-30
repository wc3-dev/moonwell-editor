using War3Net.Build.Script;

namespace MoonwellEditor.Triggers;

/// <summary>What an item of the trigger tree is.</summary>
public enum TriggerItemKind
{
    /// <summary>The map itself, at the top of the tree.</summary>
    Root,

    /// <summary>A category.</summary>
    Category,

    /// <summary>A trigger made of functions.</summary>
    Trigger,

    /// <summary>A trigger that was turned into text.</summary>
    Custom,

    /// <summary>Code that goes with the map's own.</summary>
    Script,

    /// <summary>A comment.</summary>
    Comment,

    /// <summary>A variable.</summary>
    Variable,
}

/// <summary>What a function of a trigger is.</summary>
public enum FunctionKind
{
    /// <summary>An event.</summary>
    Event,

    /// <summary>A condition.</summary>
    Condition,

    /// <summary>An action.</summary>
    Action,

    /// <summary>One that gives a parameter its value.</summary>
    Call,
}

/// <summary>What a parameter holds.</summary>
public enum ParameterKind
{
    /// <summary>One of the game's named values.</summary>
    Preset,

    /// <summary>A variable of the map, or a thing on it by the name the script gives it.</summary>
    Variable,

    /// <summary>A function.</summary>
    Function,

    /// <summary>A value that was typed in.</summary>
    Value,

    /// <summary>Nothing yet.</summary>
    None,
}

/// <summary>The kinds in War3Net's terms.</summary>
internal static class Kinds
{
    public static TriggerFunctionType Of(FunctionKind kind) => kind switch
    {
        FunctionKind.Event => TriggerFunctionType.Event,
        FunctionKind.Condition => TriggerFunctionType.Condition,
        FunctionKind.Action => TriggerFunctionType.Action,
        _ => TriggerFunctionType.Call,
    };

    public static FunctionKind Of(TriggerFunctionType type) => type switch
    {
        TriggerFunctionType.Event => FunctionKind.Event,
        TriggerFunctionType.Condition => FunctionKind.Condition,
        TriggerFunctionType.Action => FunctionKind.Action,
        _ => FunctionKind.Call,
    };

    public static ParameterKind Of(TriggerFunctionParameterType type) => type switch
    {
        TriggerFunctionParameterType.Preset => ParameterKind.Preset,
        TriggerFunctionParameterType.Variable => ParameterKind.Variable,
        TriggerFunctionParameterType.Function => ParameterKind.Function,
        TriggerFunctionParameterType.String => ParameterKind.Value,
        _ => ParameterKind.None,
    };

    public static TriggerItemKind Of(TriggerItem item) => item switch
    {
        { Type: TriggerItemType.RootCategory } => TriggerItemKind.Root,
        TriggerCategoryDefinition => TriggerItemKind.Category,
        TriggerVariableDefinition => TriggerItemKind.Variable,

        // A comment from before World Editor 1.32 is a trigger with a mark.
        { Type: TriggerItemType.Comment } or TriggerDefinition { IsComment: true } => TriggerItemKind.Comment,
        { Type: TriggerItemType.Script } => TriggerItemKind.Script,
        TriggerDefinition { IsCustomTextTrigger: true } => TriggerItemKind.Custom,
        _ => TriggerItemKind.Trigger,
    };
}
