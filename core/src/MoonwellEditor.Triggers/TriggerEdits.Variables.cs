using System.Text.RegularExpressions;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using War3Net.Build.Script;

namespace MoonwellEditor.Triggers;

/// <summary>What a variable is.</summary>
/// <param name="Name">Its name: a letter, then letters, digits and <c>_</c>, which is not the last.</param>
/// <param name="Type">Its type's key.</param>
/// <param name="IsArray">Whether it is an array.</param>
/// <param name="Size">An array's size; not looked at for any other.</param>
/// <param name="Initial">What it starts with, as the map's file has it; empty for what its type starts with.</param>
public sealed record VariableInput(string Name, string Type, bool IsArray, int Size, string Initial);

/// <summary>The edits of variables.</summary>
public sealed partial class TriggerEdits
{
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
    /// have an index.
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
            ChangeUses(name, parameter => parameter.ArrayIndexer = input.IsArray ? Functions.Typed("0") : null);
        }

        if (name != input.Name)
        {
            ChangeUses(name, parameter => parameter.Value = input.Name);
            Own<TriggerVariableDefinition>(id).Name = input.Name;
        }

        Filled(OwnVariable(id), input);
    }

    private static VariableDefinition Filled(VariableDefinition variable, VariableInput input)
    {
        variable.Name = input.Name;
        variable.Type = input.Type;
        variable.IsArray = input.IsArray;
        variable.ArraySize = input.IsArray ? Math.Max(input.Size, 1) : 1;
        variable.IsInitialized = input.Initial.Length > 0;
        if (variable.InitialValue != input.Initial)
        {
            variable.InitialValue = ParameterTypes.Stored(input.Type, input.Initial);
        }

        return variable;
    }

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
        if (!VariableName().IsMatch(input.Name))
        {
            throw new RefusedException(
                TriggersError.BadName, Texts.Get("trigger.badVariableName", ("name", input.Name)));
        }

        if (_variables.Exists(variable => variable.Name != before
            && string.Equals(variable.Name, input.Name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new RefusedException(TriggersError.NameTaken, Texts.Get("trigger.nameTaken", ("name", input.Name)));
        }

        ScriptText.Check(input.Initial);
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

    // Whether a variable of a type can start with a value: one the type has a name for, a number or a text, or an object's id.
    private bool IsInitial(CatalogType type, string value) =>
        _catalog.Preset(value)?.Type == type.Key
        || type.Script switch
        {
            "string" => true,
            "boolean" => value is "true" or "false",
            "integer" when type.Key != "integer" => value.Length == 4,
            "integer" or "real" => ParameterTypes.IsValue(type.Key, value),
            _ => false,
        };

    [GeneratedRegex(@"^[A-Za-z](?:\w*[A-Za-z0-9])?\z", RegexOptions.ECMAScript)]
    private static partial Regex VariableName();
}
