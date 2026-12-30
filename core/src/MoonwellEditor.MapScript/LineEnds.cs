using System.Text;

namespace MoonwellEditor.MapScript;

/// <summary>
/// The line ends of a script's text. Not all have to be the same, as the user's own code can come from another program: a line
/// that stays keeps its own end, and one that is put in gets the end most lines have.
/// </summary>
internal sealed class LineEnds
{
    private const string Windows = "\r\n";
    private const string Plain = "\n";

    private readonly string _most;

    // The lines as they were read, with the end of each but the last and where each is that is not blank. Nothing when all ends
    // are the same.
    private readonly List<string> _read = [];
    private readonly List<string> _ends = [];
    private readonly Dictionary<string, int> _places = new(ReferenceEqualityComparer.Instance);

    /// <summary>The line ends of a text, and its lines without them.</summary>
    public LineEnds(string text, out List<string> lines)
    {
        lines = LinesOf(text);
        var (all, windows) = (lines.Count - 1, text.Length - lines.Sum(line => line.Length) - (lines.Count - 1));
        _most = windows * 2 > all ? Windows : Plain;
        if (windows == 0 || windows == all)
        {
            return;
        }

        _read = [.. lines];
        var end = 0;
        for (var i = 0; i < all; i++)
        {
            end += lines[i].Length;
            _ends.Add(text[end] == '\r' ? Windows : Plain);
            end += _ends[i].Length;
            if (lines[i].Length > 0)
            {
                _places[lines[i]] = i;
            }
        }
    }

    /// <summary>A text's lines, without their ends.</summary>
    public static List<string> LinesOf(string text) => [.. text.Replace(Windows, Plain, StringComparison.Ordinal).Split('\n')];

    /// <summary>The text that lines make, of which those that stayed are the same strings as were read.</summary>
    public string Join(IReadOnlyList<string> lines)
    {
        if (_ends.Count == 0)
        {
            return string.Join(_most, lines);
        }

        var places = PlacesOf(lines);
        var text = new StringBuilder();
        for (var i = 0; i < lines.Count; i++)
        {
            text.Append(lines[i]);
            if (i + 1 < lines.Count)
            {
                text.Append(places[i] >= 0 && places[i] < _ends.Count ? _ends[places[i]] : _most);
            }
        }

        return text.ToString();
    }

    // Where each line was in the text as it was read; -1 for one that was put in. All blank lines are one string, so such a
    // line is told by the one before it or after it.
    private int[] PlacesOf(IReadOnlyList<string> lines)
    {
        var places = new int[lines.Count];
        var next = 0;
        for (var i = 0; i < lines.Count; i++)
        {
            places[i] = _places.TryGetValue(lines[i], out var place) ? place
                : next < _read.Count && _read[next] == lines[i] ? next
                : -1;
            next = places[i] >= 0 ? places[i] + 1 : _read.Count;
        }

        for (var i = lines.Count - 2; i >= 0; i--)
        {
            if (places[i] < 0 && places[i + 1] > 0 && _read[places[i + 1] - 1] == lines[i])
            {
                places[i] = places[i + 1] - 1;
            }
        }

        return places;
    }
}
