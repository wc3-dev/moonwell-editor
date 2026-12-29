using System.Text.RegularExpressions;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using War3Net.Build.Script;

namespace MoonwellEditor.Triggers;

/// <summary>What a variable is.</summary>
/// <param name="Name">
/// Its name: a letter, then letters, digits and <c>_</c>, which is not the last. It does not start with <c>gg_</c>, as the names of the
/// things on the map do.
/// </param>
/// <param name="Type">Its type's key.</param>
/// <param name="IsArray">Whether it is an array.</param>
/// <param name="Size">An array's size; not looked at for any other.</param>
/// <param name="Initial">What it starts with, as the map's file has it; empty for what its type starts with.</param>
public sealed record VariableInput(string Name, string Type, bool IsArray, int Size, string Initial);

/// <summary>The edits of variables.</summary>
public sealed partial class TriggerEdits
{
    /// <summary>Adds a variable to a category, after what is in it: a whole number with the first free name.</summary>
    /// <returns>Its id.</returns>
    public int AddVariable(int parent) => AddVariable(
        new VariableInput(
            FreeName("Variable_", free => _variables.Exists(variable => SameVariable(variable.Name, free))), "integer", false, 1, ""),
        parent);

    /// <summary>Adds a variable to a category, after what is in it.</summary>
    /// <returns>Its id.</returns>
    public int AddVariable(VariableInput input, int parent)
    {
        Check(input, null);
        var id = Add(new TriggerVariableDefinition { Name = input.Name }, parent);
        _variables.Add(Filled(new VariableDefinition { Unk = 1, Id = id, ParentId = Find<TriggerItem>(id).ParentId }, input));
        return id;
    }

    /// <summary>
    /// Changes a variable. Parameters that name it follow its name; with another type they hold nothing, and as an array they
    /// have an index. An event that waits for it then waits for none: the game tells of no change in an array.
    /// </summary>
    public void SetVariable(int id, VariableInput input)
    {
        var (name, type, isArray) = (VariableOf(id).Name, VariableOf(id).Type, VariableOf(id).IsArray);
        Check(input, name);
        if (type != input.Type)
        {
            ClearUses(name);
        }
        else if (isArray != input.IsArray)
        {
            if (input.IsArray)
            {
                ChangeUses(each => each == name, Clear, Watched);
            }

            ChangeUses(each => each == name, parameter => SetArray(parameter, input.IsArray));
        }

        if (name != input.Name)
        {
            Follow(name, input.Name);
            Own<TriggerVariableDefinition>(id).Name = input.Name;
        }

        Filled(OwnVariable(id), input);
    }

    private VariableDefinition Filled(VariableDefinition variable, VariableInput input)
    {
        // A value is stored by its type.
        var same = variable.InitialValue == input.Initial && variable.Type == input.Type;
        variable.Name = input.Name;
        variable.Type = input.Type;
        variable.IsArray = input.IsArray;
        variable.ArraySize = input.IsArray ? Math.Max(input.Size, 1) : 1;
        variable.IsInitialized = input.Initial.Length > 0;
        if (!same)
        {
            variable.InitialValue = IsNamed(input.Type, input.Initial)
                ? input.Initial
                : ParameterTypes.Stored(_catalog, input.Type, ScriptText.Text(input.Initial, variable.InitialValue ?? ""));
        }

        return variable;
    }

    // Gives a parameter that names a variable an index, or takes it away.
    private static void SetArray(TriggerFunctionParameter parameter, bool isArray) =>
        parameter.ArrayIndexer = isArray ? Functions.Typed("0") : null;

    // The parameters in a function that are for the variable an event waits for, also of one that an action adds or that is
    // switched off.
    private IEnumerable<TriggerFunctionParameter> Watched(TriggerFunction function) => function.AllFunctions().SelectMany(each =>
        each.Parameters.Where((_, index) => ParameterTypes.Of(_catalog, State, each, index) == ParameterTypes.VariableName));

    private VariableDefinition VariableOf(int id) =>
        _variables.Find(variable => variable.Id == id) ?? throw Found.Missing();

    // A variable to change: a copy in its place.
    private VariableDefinition OwnVariable(int id)
    {
        var variable = VariableOf(id);
        var copy = new VariableDefinition
        {
            Name = variable.Name,
            Type = variable.Type,
            Unk = variable.Unk,
            IsArray = variable.IsArray,
            ArraySize = variable.ArraySize,
            IsInitialized = variable.IsInitialized,
            InitialValue = variable.InitialValue,
            Id = variable.Id,
            ParentId = variable.ParentId,
        };
        _variables[_variables.IndexOf(variable)] = copy;
        return copy;
    }

    private void Check(VariableInput input, string? before)
    {
        // The triggers name the things on the map by names that start so, and cannot tell one of them from a variable. A name that the
        // map has already may stay, as some of World Editor's start with an underscore.
        if (input.Name != before && (!VariableName().IsMatch(input.Name) || MapNames.IsThing(input.Name)))
        {
            throw new RefusedException(
                TriggersError.BadName, Texts.Get("trigger.badVariableName", ("name", input.Name)));
        }

        if (input.Name != before && _variables.Exists(variable => variable.Name != before && SameVariable(variable.Name, input.Name)))
        {
            throw new RefusedException(TriggersError.NameTaken, Texts.Get("trigger.nameTaken", ("name", input.Name)));
        }

        if (_variables.Find(variable => variable.Name == before) is { } same && same.Type == input.Type
            && (same.IsInitialized ? same.InitialValue : "") == input.Initial)
        {
            // What the map has stays, also what the list of this game does not have.
            return;
        }

        if (_catalog.Type(input.Type) is not { Variable: true } type)
        {
            throw Found.Missing();
        }

        if (input.Initial.Length > 0 && !IsInitial(type, input.Initial))
        {
            throw new RefusedException(
                TriggersError.BadTriggerValue, Texts.Get("trigger.badInitial", ("value", input.Initial), ("type", type.Title)));
        }
    }

    private static bool SameVariable(string one, string other) => string.Equals(one, other, StringComparison.OrdinalIgnoreCase);

    // Whether a variable of a type can start with a value: one the type has a name for, a number or a text, or an object's id.
    private bool IsInitial(CatalogType type, string value) =>
        IsNamed(type.Key, value)
        || type.Script switch
        {
            "string" => true,
            "boolean" => value is "true" or "false",
            "integer" or "real" => ParameterTypes.IsValue(_catalog, type.Key, value),
            _ => false,
        };

    private bool IsNamed(string type, string value) => _catalog.Preset(value)?.Type == type;

    [GeneratedRegex(@"^[A-Za-z](?:\w*[A-Za-z0-9])?\z", RegexOptions.ECMAScript)]
    private static partial Regex VariableName();
}
