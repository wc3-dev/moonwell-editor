using System.Text.RegularExpressions;

namespace MoonwellEditor.MapScript;

/// <summary>
/// The script types of the game's functions and globals (<c>common.j</c>, <c>Blizzard.j</c>) and of a map's own, which
/// say how World Editor's Lua writes a <c>+</c> or a <c>/</c>. A user type stands for the type it is made of.
/// </summary>
public sealed partial class ScriptTypes
{
    private readonly Dictionary<string, string> _functions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _globals = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string[]> _parameters = new(StringComparer.Ordinal);

    private ScriptTypes()
    {
    }

    /// <summary>The types of the functions and globals declared in <paramref name="scripts"/>, JASS files.</summary>
    public static ScriptTypes Read(params string?[] scripts)
    {
        var types = new ScriptTypes();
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
        var copy = new ScriptTypes();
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

        return copy;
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

    [GeneratedRegex(@"^(?:constant\s+)?(\w+)\s+(?:array\s+)?(\w+)\s*(?:=|$)")]
    private static partial Regex Global();

    [GeneratedRegex(@"^(?:constant\s+)?(?:native|function)\s+(\w+)\s+takes\s+(.+?)\s+returns\s+(\w+)")]
    private static partial Regex Function();
}
