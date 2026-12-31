namespace MoonwellEditor.MapScript;

/// <summary>What a comment at the top of a JASS script says of the map. World Editor writes none in Lua.</summary>
/// <param name="Name">The map's name.</param>
/// <param name="Author">Who made it.</param>
internal sealed record ScriptHeading(string Name, string Author);

/// <summary>That comment.</summary>
internal sealed partial class Script
{
    private const string HeadingRule = "//===========================================================================";
    private const string AuthorStart = "//   Map Author: ";

    // The name is on its own between two empty lines. An older World Editor has the date among the others too.
    private const int NameLine = 2;
    private const int MostHeading = 12;

    /// <summary>Writes the heading again. A script without World Editor's stays as it is.</summary>
    public void PutHeading(ScriptHeading heading)
    {
        if (Lua || Lines.Count < MostHeading || Lines[0] != HeadingRule || Lines[1].Trim() != "//" || Lines[NameLine + 1].Trim() != "//")
        {
            return;
        }

        var end = Lines.IndexOf(HeadingRule, NameLine, MostHeading - NameLine);
        var author = Lines.FindIndex(line => line.StartsWith(AuthorStart, StringComparison.Ordinal));
        if (author > NameLine && author < end)
        {
            Lines[NameLine] = $"// {OneLine(heading.Name)}";
            Lines[author] = AuthorStart + OneLine(heading.Author);
        }
    }

    // The rest of a text with a line break would be code.
    private static string OneLine(string text) => text.ReplaceLineEndings(" ");
}
