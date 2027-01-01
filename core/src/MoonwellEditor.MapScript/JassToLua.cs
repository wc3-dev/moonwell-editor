using System.Globalization;
using System.Text.RegularExpressions;
using MoonwellEditor.Files;
using War3Net.CodeAnalysis.Jass;
using War3Net.CodeAnalysis.Jass.Syntax;

namespace MoonwellEditor.MapScript;

/// <summary>
/// World Editor's Lua for the JASS it writes for placed things and triggers, line for line: no indent and no comment, spaces
/// as World Editor's Lua has them, <c>..</c> for text joined with <c>+</c> and <c>//</c> for whole numbers divided. A custom
/// script line is the map's own Lua: it keeps the JASS line's indent and is not read. Checked against World Editor's script
/// of every Lua map of the install.
/// </summary>
public sealed partial class JassToLua(ScriptTypes types)
{
    /// <summary>
    /// Starts a custom script line in the JASS that a Lua map's triggers are first written as. A line with two of them is not
    /// the first of its text.
    /// </summary>
    public const string UserCode = "\u0001";

    private readonly Dictionary<string, string> _locals = new(StringComparer.Ordinal);

    /// <summary>
    /// The variables whose changes an event waits for. The game sees those only in its table <c>globals</c>, so each is a field
    /// of that. The map's own Lua has to name them so itself.
    /// </summary>
    public IReadOnlySet<string> Watched { get; init; } = new HashSet<string>();

    /// <summary>The Lua lines of <paramref name="jass"/>, lines of JASS as World Editor writes them.</summary>
    /// <exception cref="InvalidDataException">It has too much in one another: a value is in it as it was typed.</exception>
    public List<string> Lines(IReadOnlyList<string> jass)
    {
        if (ScriptCode.IsTooDeep(string.Join('\n', jass.Where(line => !line.Contains(UserCode, StringComparison.Ordinal))), MostInside))
        {
            throw new InvalidDataException(Texts.Get("script.tooDeep"));
        }

        var lines = new List<string>();
        var returned = false;
        foreach (var line in jass.Where(line => !line.TrimStart().StartsWith("//", StringComparison.Ordinal)))
        {
            var text = line.Trim();

            // In Lua nothing can come after a return in its block. One of the user's own is as they want it.
            if (returned && text is not ("" or "else" or "endif" or "endloop" or "endfunction"))
            {
                lines[^1] = $"do {Return} end";
            }

            var own = text.StartsWith(UserCode, StringComparison.Ordinal);
            lines.Add(own ? line.Replace(UserCode, "", StringComparison.Ordinal) : Line(text));
            returned = !own && lines[^1] == Return;
        }

        return lines;
    }

    private const string Return = "return ";

    // Lua takes up to 200 in one another, with some of its own among them.
    private const int MostInside = 180;

    [GeneratedRegex(@"^function (\w+) takes (.+) returns (\w+)$")]
    private static partial Regex Declarator();

    private string Line(string text)
    {
        switch (text)
        {
            case "":
                return "";
            case "endfunction":
                _locals.Clear();
                return "end";
            case "endif" or "endloop":
                return "end";
            case "else":
                return "else";
            case "loop":
                return "while (true) do";
        }

        if (Declarator().Match(text) is { Success: true } function)
        {
            return Function(function.Groups[1].Value, function.Groups[2].Value, function.Groups[3].Value);
        }

        if (text.StartsWith("if ", StringComparison.Ordinal) && text.EndsWith(" then", StringComparison.Ordinal))
        {
            return $"if {Expression(text["if ".Length..^" then".Length])} then";
        }

        if (text.StartsWith("elseif ", StringComparison.Ordinal) && text.EndsWith(" then", StringComparison.Ordinal))
        {
            return $"elseif {Expression(text["elseif ".Length..^" then".Length])} then";
        }

        return Statement(JassSyntaxFactory.ParseStatement(text));
    }

    private string Function(string name, string parameters, string returns)
    {
        types.AddFunction(name, returns);
        var names = new List<string>();
        if (parameters != "nothing")
        {
            foreach (var parameter in parameters.Split(','))
            {
                var parts = parameter.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
                _locals[parts[1]] = parts[0];
                names.Add(parts[1]);
            }
        }

        return $"function {name}({string.Join(", ", names)})";
    }

    private string Statement(JassStatementSyntax statement) => statement switch
    {
        JassCallStatementSyntax call => call.IdentifierName.Token.Text + Arguments(call.IdentifierName.Token.Text, call.ArgumentList),
        JassSetStatementSyntax set => Name(set.IdentifierName)
            + (set.ElementAccessClause is { } index ? $"[{Print(index.Expression)}]" : "")
            + " = " + Assigned(set.IdentifierName.Token.Text, Print(set.Value.Expression)),
        JassLocalVariableDeclarationStatementSyntax local => Local(local.Declarator),
        JassExitStatementSyntax exit => $"if ({Print(exit.Condition)}) then break end",
        JassReturnStatementSyntax { Value: null } => Return,
        JassReturnStatementSyntax returns => "return " + Print(returns.Value),
        _ => throw new InvalidDataException("No Lua for this JASS: " + statement),
    };

    private string Local(JassVariableOrArrayDeclaratorSyntax declarator)
    {
        switch (declarator)
        {
            case JassVariableDeclaratorSyntax variable:
                _locals[variable.IdentifierName.Token.Text] = TypeName(variable.Type);
                return variable.Value == null
                    ? "local " + variable.IdentifierName.Token.Text
                    : $"local {variable.IdentifierName.Token.Text} = {Print(variable.Value.Expression)}";
            case JassArrayDeclaratorSyntax array:
                _locals[array.IdentifierName.Token.Text] = TypeName(array.Type);
                return $"local {array.IdentifierName.Token.Text} = {NewArray(TypeName(array.Type))}";
            default:
                throw new InvalidDataException("No Lua for this JASS: " + declarator);
        }
    }

    /// <summary>A new array of a script type, as World Editor's Lua makes it: one with a default for a value type.</summary>
    public static string NewArray(string type) => type switch
    {
        "integer" => "__jarray(0)",
        "real" => "__jarray(0.0)",
        "boolean" => "__jarray(false)",
        "string" => "__jarray(\"\")",
        _ => "{}",
    };

    private static string TypeName(JassTypeSyntax type) => type switch
    {
        JassPredefinedTypeSyntax predefined => predefined.Token.Text,
        JassIdentifierNameSyntax name => name.Token.Text,
        _ => "",
    };

    private string Name(JassIdentifierNameSyntax name) =>
        Watched.Contains(name.Token.Text) ? "globals." + name.Token.Text : name.Token.Text;

    // A real variable that is set to a whole number gets it as a real one, but not a negative number, nor in a call.
    private string Assigned(string variable, string value) =>
        VariableType(variable) == "real" && value.All(char.IsAsciiDigit) ? value + ".0" : value;

    private string Expression(string text) => Print(JassSyntaxFactory.ParseExpression(text));

    // A null given for text is empty text.
    private string Arguments(string function, JassArgumentListSyntax arguments) =>
        $"({string.Join(", ", arguments.ArgumentList.Items.Select((argument, index) =>
            argument is JassLiteralExpressionSyntax { Token.SyntaxKind: JassSyntaxKind.NullKeyword }
            && types.Parameter(function, index) == "string"
                ? "\"\""
                : Print(argument)))})";

    private string Print(JassExpressionSyntax expression) => expression switch
    {
        JassLiteralExpressionSyntax literal => Literal(literal.Token),
        JassIdentifierNameSyntax name => Name(name),
        JassParenthesizedExpressionSyntax { Expression: JassParenthesizedExpressionSyntax inner } => Print(inner),
        JassParenthesizedExpressionSyntax inner => $"({Print(inner.Expression)})",
        JassUnaryExpressionSyntax { OperatorToken.SyntaxKind: JassSyntaxKind.NotKeyword } not => "not " + Print(not.Expression),

        // Lua has no plus before a number.
        JassUnaryExpressionSyntax { OperatorToken.SyntaxKind: JassSyntaxKind.PlusToken } plus => Print(plus.Expression),
        JassUnaryExpressionSyntax unary => unary.OperatorToken.Text + Print(unary.Expression),
        JassBinaryExpressionSyntax binary => $"{Print(binary.Left)} {Operator(binary)} {Print(binary.Right)}",
        JassInvocationExpressionSyntax call => call.IdentifierName.Token.Text + Arguments(call.IdentifierName.Token.Text, call.ArgumentList),
        JassFunctionReferenceExpressionSyntax reference => reference.IdentifierName.Token.Text,
        JassElementAccessExpressionSyntax element =>
            $"{Name(element.IdentifierName)}[{Print(element.ElementAccessClause.Expression)}]",
        _ => throw new InvalidDataException("No Lua for this JASS: " + expression),
    };

    private static string Literal(JassSyntaxToken token) => token.SyntaxKind switch
    {
        JassSyntaxKind.NullKeyword => "nil",
        JassSyntaxKind.FourCCLiteralToken => $"FourCC({JassLiteral.String(token.Text[1..^1])})",
        JassSyntaxKind.HexadecimalLiteralToken when token.Text.StartsWith('$') => "0x" + token.Text[1..],

        // A number that starts with a zero is octal in JASS, and not in Lua.
        JassSyntaxKind.OctalLiteralToken => Convert.ToInt32(token.Text, 8).ToString(CultureInfo.InvariantCulture),
        JassSyntaxKind.RealLiteralToken when token.Text.StartsWith('.') => "0" + token.Text,
        JassSyntaxKind.RealLiteralToken when token.Text.EndsWith('.') => token.Text + "0",
        _ => token.Text,
    };

    private string Operator(JassBinaryExpressionSyntax binary) => binary.OperatorToken.SyntaxKind switch
    {
        JassSyntaxKind.ExclamationEqualsToken => "~=",
        JassSyntaxKind.PlusToken when TypeOf(binary.Left) == "string" || TypeOf(binary.Right) == "string" => "..",
        JassSyntaxKind.SlashToken when TypeOf(binary.Left) == "integer" && TypeOf(binary.Right) == "integer" => "//",
        _ => binary.OperatorToken.Text,
    };

    // The script type of what an expression gives; null when it is not known.
    private string? TypeOf(JassExpressionSyntax expression) => expression switch
    {
        JassLiteralExpressionSyntax literal => literal.Token.SyntaxKind switch
        {
            JassSyntaxKind.RealLiteralToken => "real",
            JassSyntaxKind.StringLiteralToken => "string",
            JassSyntaxKind.TrueKeyword or JassSyntaxKind.FalseKeyword => "boolean",
            JassSyntaxKind.NullKeyword => null,
            _ => "integer",
        },
        JassIdentifierNameSyntax name => VariableType(name.Token.Text),
        JassElementAccessExpressionSyntax element => VariableType(element.IdentifierName.Token.Text),
        JassInvocationExpressionSyntax call => types.Function(call.IdentifierName.Token.Text),
        JassParenthesizedExpressionSyntax inner => TypeOf(inner.Expression),
        JassUnaryExpressionSyntax { OperatorToken.SyntaxKind: JassSyntaxKind.NotKeyword } => "boolean",
        JassUnaryExpressionSyntax unary => TypeOf(unary.Expression),
        JassBinaryExpressionSyntax binary => binary.OperatorToken.SyntaxKind switch
        {
            JassSyntaxKind.PlusToken or JassSyntaxKind.MinusToken or JassSyntaxKind.AsteriskToken or JassSyntaxKind.SlashToken =>
                Arithmetic(TypeOf(binary.Left), TypeOf(binary.Right)),
            _ => "boolean",
        },
        _ => null,
    };

    private static string? Arithmetic(string? left, string? right) =>
        left == "string" || right == "string" ? "string"
        : left == "real" || right == "real" ? "real"
        : left == "integer" && right == "integer" ? "integer"
        : null;

    private string? VariableType(string name) => _locals.GetValueOrDefault(name) ?? types.Global(name);
}
