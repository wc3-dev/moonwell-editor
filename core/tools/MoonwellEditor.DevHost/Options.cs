namespace MoonwellEditor.DevHost;

/// <summary>What the program was started with.</summary>
public sealed record Options
{
    /// <summary>How to use the program.</summary>
    public const string Usage = """
        Serves the core to the page in a browser: start it, then npm run dev in moonwell-editor-web.

          --map <path>     opens this map, a folder or an archive, when the page loads
          --sample         opens a copy of a small sample map with a little of the game's data, for a computer without the game
          --game <folder>  the Warcraft III folder, in place of the one in the settings
          --settings <folder>
                           the folder of the settings and themes, %USERPROFILE%\.moonwell unless given
          --port <number>  the port to listen at, 5174 unless given
          --page <origin>  the page's address, http://localhost:5173 unless given
        """;

    /// <summary>The map to open; null for none.</summary>
    public string? Map { get; init; }

    /// <summary>True to use the sample map and data.</summary>
    public bool Sample { get; init; }

    /// <summary>The Warcraft III folder; null for the one in the settings.</summary>
    public string? Game { get; init; }

    /// <summary>The folder of the settings; null for the user's own.</summary>
    public string? Settings { get; init; }

    /// <summary>The port to listen at.</summary>
    public int Port { get; init; } = 5174;

    /// <summary>The page's origin.</summary>
    public string Page { get; init; } = "http://localhost:5173";

    /// <summary>Reads the arguments; null when they are not ones the program takes.</summary>
    public static Options? Read(IReadOnlyList<string> args)
    {
        var options = new Options();
        for (var i = 0; i < args.Count; i++)
        {
            if (args[i] == "--sample")
            {
                options = options with { Sample = true };
                continue;
            }

            if (i + 1 == args.Count)
            {
                return null;
            }

            var value = args[i + 1];
            switch (args[i])
            {
                case "--map":
                    options = options with { Map = Path.GetFullPath(value) };
                    break;
                case "--game":
                    options = options with { Game = Path.GetFullPath(value) };
                    break;
                case "--settings":
                    options = options with { Settings = Path.GetFullPath(value) };
                    break;
                case "--port" when int.TryParse(value, out var port) && port is > 0 and < 65536:
                    options = options with { Port = port };
                    break;
                case "--page" when Uri.TryCreate(value, UriKind.Absolute, out var page):
                    options = options with { Page = page.GetLeftPart(UriPartial.Authority) };
                    break;
                default:
                    return null;
            }

            i++;
        }

        return options;
    }
}
