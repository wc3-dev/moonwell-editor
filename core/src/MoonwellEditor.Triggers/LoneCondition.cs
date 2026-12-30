using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using War3Net.Build.Extensions;
using War3Net.Build.Script;

namespace MoonwellEditor.Triggers;

/// <summary>
/// A condition that is in no trigger, as an AI has them. It is written as <c>war3map.wtg</c> has a trigger's, with a zero for none.
/// </summary>
public static class LoneCondition
{
    private const MapTriggersFormatVersion Format = MapTriggersFormatVersion.v7;

    // The id of the trigger that one is in while it is edited.
    private const int Trigger = 0;

    /// <summary>Reads one; null for none. War3Net throws whatever it runs into in one that is broken.</summary>
    /// <param name="reader">The file it is in.</param>
    /// <param name="catalog">The functions it can use.</param>
    public static TriggerFunction? Read(BinaryReader reader, TriggerCatalog catalog)
    {
        var start = reader.BaseStream.Position;
        if (reader.ReadInt32() == 0)
        {
            return null;
        }

        // The number before it is what a function is in: 1 for a condition.
        reader.BaseStream.Position = start;
        return reader.ReadTriggerFunction(catalog.ForWar3Net, Format, null, false);
    }

    /// <summary>Writes one; null for none.</summary>
    public static void Write(BinaryWriter writer, TriggerFunction? condition)
    {
        if (condition == null)
        {
            writer.Write(0);
        }
        else
        {
            writer.Write(condition, Format, null);
        }
    }

    /// <summary>A new one with the game's own values, or with nothing where there are none.</summary>
    /// <param name="name">The name of what it asks: one of the conditions of <see cref="TriggerCatalog.View"/>.</param>
    /// <param name="catalog">The functions it can use.</param>
    /// <exception cref="RefusedException"><see cref="TriggersError.NotThere"/>.</exception>
    public static TriggerFunction New(string name, TriggerCatalog catalog) =>
        Edited(null, catalog, edits => edits.AddFunction(Trigger, new FunctionPlace(), FunctionKind.Condition, name));

    /// <summary>One with another value for a parameter. The one it is made from stays as it is.</summary>
    /// <param name="condition">The condition.</param>
    /// <param name="path">The parameter, by its path in <see cref="View"/>.</param>
    /// <param name="kind">What the parameter holds then.</param>
    /// <param name="value">The key of a named value, the name of a function, or what was typed.</param>
    /// <param name="catalog">The functions it can use.</param>
    /// <param name="holder">The number of the function whose parameter it is; null for whichever is there.</param>
    /// <exception cref="RefusedException">A <see cref="TriggersError"/>.</exception>
    public static TriggerFunction With(
        TriggerFunction condition, string path, ParameterKind kind, string value, TriggerCatalog catalog, int? holder = null) =>
        Edited(condition, catalog, edits => edits.SetParameter(Trigger, path, new GivenValue(kind, value, null), holder));

    /// <summary>What the page shows of it.</summary>
    /// <param name="condition">The condition.</param>
    /// <param name="catalog">The functions it can use.</param>
    /// <param name="names">How the map's objects are called.</param>
    public static FunctionView View(TriggerFunction condition, TriggerCatalog catalog, IMapNames names) =>
        new ViewMaker(catalog, new TriggerState(), names).Function(condition);

    /// <summary>What a parameter can be set to.</summary>
    /// <param name="condition">The condition.</param>
    /// <param name="path">The parameter, by its path in <see cref="View"/>.</param>
    /// <param name="catalog">The functions it can use.</param>
    /// <param name="names">How the map's objects are called.</param>
    /// <exception cref="RefusedException"><see cref="TriggersError.NotThere"/>.</exception>
    public static ParameterChoices Choices(TriggerFunction condition, string path, TriggerCatalog catalog, IMapNames names) =>
        new ViewMaker(catalog, new TriggerState(), names).Choices(InTrigger(condition), path);

    /// <summary>What it asks, as World Editor writes it into the script of an AI: <c>( GetGold(  ) >= 500 )</c>.</summary>
    /// <param name="condition">The condition.</param>
    /// <param name="catalog">The functions it can use.</param>
    /// <exception cref="InvalidDataException">It cannot be written, as one with a parameter that has no value.</exception>
    public static string Script(TriggerFunction condition, TriggerCatalog catalog)
    {
        return Call(condition, FunctionKind.Condition);

        string Call(TriggerFunction function, FunctionKind kind)
        {
            var known = catalog.Function(kind, function.Name)
                ?? throw new InvalidDataException(Texts.Get("trigger.noFunction", ("name", function.Name)));
            var arguments = function.Parameters.Zip(known.Arguments, Value).ToList();
            return function.Name switch
            {
                "GetBooleanAnd" => $"( {arguments[0]} and {arguments[1]} )",
                "GetBooleanOr" => $"( {arguments[0]} or {arguments[1]} )",
                "OperatorInt" or "OperatorReal" => Comparison(arguments),
                _ when kind == FunctionKind.Condition => Comparison(arguments),
                _ => $"{known.ScriptName}( {string.Join(", ", arguments)} )",
            };
        }

        string Value(TriggerFunctionParameter parameter, string type) => Kinds.Of(parameter.Type) switch
        {
            ParameterKind.Preset => catalog.Preset(parameter.Value) is { } preset
                ? TriggerJass.Named(preset)
                : throw new InvalidDataException(Texts.Get("trigger.noPreset", ("name", parameter.Value))),
            ParameterKind.Function => Call(parameter.Function ?? throw NoValue(), ParameterTypes.KindFor(type)),
            ParameterKind.Value => TriggerJass.Literal(catalog, type, parameter.Value),
            _ => throw NoValue(),
        };

        static string Comparison(List<string> arguments) => $"( {arguments[0]} {arguments[1].Trim('"')} {arguments[2]} )";

        static InvalidDataException NoValue() => new(Texts.Get("trigger.noValue"));
    }

    // It is edited as the only condition of a trigger.
    private static TriggerFunction Edited(TriggerFunction? condition, TriggerCatalog catalog, Action<TriggerEdits> make)
    {
        var edits = new TriggerEdits(new TriggerState { Items = [InTrigger(condition)] }, catalog, null);
        make(edits);
        return edits.State.Live.OfType<TriggerDefinition>().Single().Functions.Single();
    }

    private static TriggerDefinition InTrigger(TriggerFunction? condition)
    {
        var trigger = new TriggerDefinition(TriggerItemType.Gui) { Id = Trigger, Name = "" };
        if (condition != null)
        {
            trigger.Functions.Add(condition);
        }

        return trigger;
    }
}
