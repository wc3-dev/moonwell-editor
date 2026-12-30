using System.Text.RegularExpressions;

namespace MoonwellEditor.MapScript;

/// <summary>
/// The script types of the game's functions and globals (<c>common.j</c>, <c>Blizzard.j</c>) and of a map's own, which
/// say how World Editor's Lua writes a <c>+</c> or a <c>/</c>, and what a function takes. A user type stands for the type it is
/// made of.
/// </summary>
public sealed partial class ScriptTypes
{
    private readonly Dictionary<string, string> _functions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _globals = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string[]> _parameters = new(StringComparer.Ordinal);

    // The types the game declares, each with the one it extends.
    private readonly Dictionary<string, string> _types = new(StringComparer.Ordinal);

    private ScriptTypes()
    {
    }

    /// <summary>Whether all the scripts were there, so that a function that is not known is in none of them.</summary>
    public bool IsWhole { get; private init; }

    /// <summary>The types of the functions and globals declared in <paramref name="scripts"/>, JASS files.</summary>
    public static ScriptTypes Read(params string?[] scripts)
    {
        var types = new ScriptTypes { IsWhole = scripts.Length > 0 && !scripts.Contains(null) };
        foreach (var script in scripts.OfType<string>())
        {
            var inGlobals = false;
            foreach (var line in script.Split('\n'))
            {
                var text = line.Trim();
                if (text == "globals" || text == "endglobals")
                {
                    inGlobals = text == "globals";
                }
                else if (inGlobals && Global().Match(text) is { Success: true } global)
                {
                    types._globals[global.Groups[2].Value] = global.Groups[1].Value;
                }
                else if (Type().Match(text) is { Success: true } type)
                {
                    types._types[type.Groups[1].Value] = type.Groups[2].Value;
                }
                else if (Function().Match(text) is { Success: true } function)
                {
                    types._functions[function.Groups[1].Value] = function.Groups[3].Value;
                    types._parameters[function.Groups[1].Value] = function.Groups[2].Value == "nothing"
                        ? []
                        : [.. function.Groups[2].Value.Split(',').Select(parameter => parameter.Trim().Split(' ')[0])];
                }
            }
        }

        return types;
    }

    /// <summary>A copy, to which a map's own are added.</summary>
    public ScriptTypes Copy()
    {
        var copy = new ScriptTypes { IsWhole = IsWhole };
        foreach (var (name, type) in _functions)
        {
            copy._functions[name] = type;
        }

        foreach (var (name, type) in _globals)
        {
            copy._globals[name] = type;
        }

        foreach (var (name, parameters) in _parameters)
        {
            copy._parameters[name] = parameters;
        }

        foreach (var (name, extends) in _types)
        {
            copy._types[name] = extends;
        }

        return copy;
    }

    /// <summary>
    /// Whether what takes one type takes a value of another: of the same, of one that extends it, or a whole number where a real
    /// is taken. A type that is not known takes everything, and is taken everywhere.
    /// </summary>
    public bool Takes(string? type, string? value)
    {
        if (type == null || value == null || !IsKnown(type) || !IsKnown(value) || (type, value) == ("real", "integer"))
        {
            return true;
        }

        for (var each = value; each != null; each = _types.GetValueOrDefault(each))
        {
            if (each == type)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>What a function returns; null when it is not known.</summary>
    public string? Function(string name) => _functions.GetValueOrDefault(name);

    /// <summary>The type of a function's parameter, by its number from 0; null when it is not known.</summary>
    public string? Parameter(string function, int index) =>
        _parameters.TryGetValue(function, out var parameters) && index < parameters.Length ? parameters[index] : null;

    /// <summary>A global's type (an array's, its items'); null when it is not known.</summary>
    public string? Global(string name) => _globals.GetValueOrDefault(name);

    /// <summary>Adds a function.</summary>
    public void AddFunction(string name, string returns) => _functions[name] = returns;

    /// <summary>Adds a global.</summary>
    public void AddGlobal(string name, string type) => _globals[name] = type;

    private bool IsKnown(string type) =>
        type is "integer" or "real" or "boolean" or "string" or "code" or "handle" || _types.ContainsKey(type);

    [GeneratedRegex(@"^type\s+(\w+)\s+extends\s+(\w+)")]
    private static partial Regex Type();

    [GeneratedRegex(@"^(?:constant\s+)?(\w+)\s+(?:array\s+)?(\w+)\s*(?:=|$)")]
    private static partial Regex Global();

    [GeneratedRegex(@"^(?:constant\s+)?(?:native|function)\s+(\w+)\s+takes\s+(.+?)\s+returns\s+(\w+)")]
    private static partial Regex Function();
}
