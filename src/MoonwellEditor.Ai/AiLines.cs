using System.Text;

namespace MoonwellEditor.Ai;

/// <summary>The lines of an AI's script, with the ends World Editor gives them.</summary>
internal sealed class AiLines
{
    /// <summary>The line over a function.</summary>
    public const string Rule = "//===========================================================================";

    private readonly StringBuilder _text = new();

    /// <summary>Adds a line, or several.</summary>
    public void Add(string lines)
    {
        // A name can have other signs in it that .NET takes for the end of a line, and the game does not.
        foreach (var line in lines.Split('\n'))
        {
            _text.Append(line.EndsWith('\r') ? line[..^1] : line).Append("\r\n");
        }
    }

    /// <inheritdoc/>
    public override string ToString() => _text.ToString();
}

/// <summary>
/// Writes the lines of a list that has conditions: those that follow each other with the same condition are in one block.
/// </summary>
/// <param name="lines">Where they go.</param>
/// <param name="ask">What a condition asks, in the script; null for one that always holds.</param>
/// <param name="depth">How far in they are.</param>
internal sealed class AiBlocks(AiLines lines, Func<AiWhen, string?> ask, int depth = 1)
{
    private string? _in;

    /// <summary>Goes to the block of the next line of the list.</summary>
    public void Enter(AiWhen when)
    {
        if (ask(when) is var asked && asked == _in)
        {
            return;
        }

        Leave();
        if (asked != null)
        {
            Add($"if ({asked}) then");
            _in = asked;
        }
    }

    /// <summary>Ends the last block.</summary>
    public void Leave()
    {
        if (_in != null)
        {
            _in = null;
            Add("endif");
        }
    }

    /// <summary>Adds a line to the block.</summary>
    public void Add(string line) => lines.Add(new string(' ', 4 * (depth + (_in == null ? 0 : 1))) + line);
}
