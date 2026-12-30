using System.Globalization;
using War3Net.Build.Script;

namespace MoonwellEditor.Triggers;

/// <summary>What the parameters of a type take. The types are those of the game's <c>UI\TriggerData.txt</c>.</summary>
internal static class ParameterTypes
{
    /// <summary>The type of an array's index.</summary>
    public const string Index = "integer";

    /// <summary>The type of the variable of an event, which is given its name.</summary>
    public const string VariableName = "VarAsString_Real";

    /// <summary>The type of an order. The script has a number for each, and the user knows them by their names.</summary>
    public const string Order = "ordercode";

    /// <summary>The function that gives the order of a name.</summary>
    public const string OrderOfName = "String2OrderIdBJ";

    // Set Variable's parameters: any variable, and a value of its type.
    private const string AnyVariable = "AnyGlobal";
    private const string OfVariable = "Null";

    // Types that offer names and take a typed value too, beside those of files (CatalogType.OfFiles).
    private static readonly HashSet<string> NamedOrTyped =
        ["real", "unitcode", "heroskillcode", "weathereffectcode", "timedlifebuffcode", "musicfile"];

    /// <summary>The type of a function's parameter; empty when the game has no such.</summary>
    public static string Of(TriggerCatalog catalog, TriggerState state, TriggerFunction function, int index)
    {
        var type = catalog.Function(Kinds.Of(function.Type), function.Name)?.Arguments.ElementAtOrDefault(index) ?? "";
        return type == OfVariable ? state.TypeOf(function.Parameters[0].Value) ?? type : type;
    }

    /// <summary>The kind of function that fills a parameter: what another function is to do or ask, or one that gives a value.</summary>
    public static FunctionKind KindFor(string type) => type switch
    {
        "code" => FunctionKind.Action,
        "boolexpr" or "boolcall" => FunctionKind.Condition,
        "eventcall" => FunctionKind.Event,
        _ => FunctionKind.Call,
    };

    /// <summary>
    /// Whether a parameter takes a function. In an event's own the game allows fewer. One with blocks can only be in a list: in a
    /// parameter nothing can be put in them.
    /// </summary>
    public static bool Takes(TriggerCatalog catalog, string type, CatalogFunction function, bool inEvent) =>
        function.Kind == KindFor(type)
        && Block.Of(function.Name).Count == 0
        && (function.Kind != FunctionKind.Call
            || (Takes(catalog, type, function.Returns) && (function.InEvents || !inEvent)));

    /// <summary>Whether a parameter takes a variable, by the variable's type and whether it is an array.</summary>
    public static bool TakesVariable(TriggerCatalog catalog, string type, string variable, bool array = false) => type switch
    {
        AnyVariable => true,
        "integervar" => variable == "integer",

        // The game tells of no change in an array.
        VariableName => variable == "real" && !array,
        _ => Takes(catalog, type, variable),
    };

    /// <summary>
    /// Whether a parameter takes a value that is typed in, or for an object chosen from a list: one made of a number or a text,
    /// unless the type names all its values.
    /// </summary>
    public static bool TakesValue(TriggerCatalog catalog, string type)
    {
        if (type is OfVariable or "integervar")
        {
            return false;
        }

        // The game's file misspells a type in one place: it has no name for it then, and it is a number.
        return catalog.Type(type) is not { } known
            || (known.Script is "integer" or "real" or "string"
                && (known.OfFiles || NamedOrTyped.Contains(type) || catalog.Named(type).Count == 0));
    }

    /// <summary>Whether a typed value can have several lines, as World Editor's box for it: a text the player reads.</summary>
    public static bool HasLines(string type) => type is "string" or "StringExt";

    /// <summary>
    /// The type a script has the values of a type in. One that the game's file misspells is a whole number.
    /// </summary>
    public static string InScript(TriggerCatalog catalog, string type) => catalog.Type(type)?.Script ?? "integer";

    /// <summary>
    /// Whether a typed value is one of the type: a number, or for a type that only the script has as a number, such as those of
    /// objects, an id too. A whole number can be an id as the script has it, as that of a skin is (<c>'hfoo'</c>). A type whose values
    /// are texts takes any.
    /// </summary>
    public static bool IsValue(TriggerCatalog catalog, string type, string value) => InScript(catalog, type) switch
    {
        "integer" => IsWhole(value) || (type == "integer" ? value is ['\'', .. var id, '\''] && IsId(id) : type != Order && IsId(value)),
        "real" => double.TryParse(
            value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var real)
            && double.IsFinite(real),
        _ => true,
    };

    /// <summary>Whether a value is a whole number.</summary>
    public static bool IsWhole(string value) => int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _);

    /// <summary>Whether a value can be an id, as objects have: four characters that a script has between single quotes.</summary>
    public static bool IsId(string value) => value.Length == 4 && value.All(each => each is > ' ' and <= '~' and not ('\'' or '"' or '\\'));

    /// <summary>Whether a value of a type is the id of an object. Four digits are one too, as no such type takes a number.</summary>
    public static bool IsObject(string type, string value) => ObjectOf(type) != null && IsId(value);

    /// <summary>
    /// A typed value as World Editor stores it: a number without a plus or zeros it does not need, as JASS takes one that starts
    /// with a zero for octal, and a real with two decimals. More of them, which no map of World Editor's has, are kept.
    /// </summary>
    public static string Stored(TriggerCatalog catalog, string type, string value)
    {
        if (value.Length == 0 || IsObject(type, value) || (type != "real" && (InScript(catalog, type) != "integer" || !IsWhole(value))))
        {
            return value;
        }

        var parts = value.TrimStart('+', '-').Split('.');
        var number = parts[0].TrimStart('0') is { Length: > 0 } whole ? whole : "0";
        if (type == "real")
        {
            number += "." + (parts.ElementAtOrDefault(1) ?? "").PadRight(2, '0');
        }

        return value[0] == '-' && number.Any(digit => digit is > '0' and <= '9') ? "-" + number : number;
    }

    /// <summary>The kind of the objects a type's values are the ids of; null for any other type.</summary>
    public static ObjectKind? ObjectOf(string type) => type switch
    {
        "unitcode" => ObjectKind.Unit,
        "itemcode" => ObjectKind.Item,
        "destructablecode" => ObjectKind.Destructable,
        "doodadcode" => ObjectKind.Doodad,
        "abilcode" or "heroskillcode" => ObjectKind.Ability,
        "buffcode" => ObjectKind.Buff,
        "techcode" => ObjectKind.Upgrade,
        _ => null,
    };

    /// <summary>The extension of the files a type's values are the paths of, where the map's are offered; null for any other type.</summary>
    public static string? FileOf(string type) => type == "aiscript" ? ".ai" : null;

    /// <summary>Whether a parameter of a type takes a value of another.</summary>
    public static bool Takes(TriggerCatalog catalog, string type, string value) =>
        value == type
        || (catalog.Type(type) is { AsBase: true } known && value == known.Base)
        || (type == "handle"
            && catalog.Type(value)?.Script is not (null or "integer" or "real" or "boolean" or "string" or "code"));
}
