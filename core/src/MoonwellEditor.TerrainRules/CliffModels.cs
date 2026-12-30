using System.Text.RegularExpressions;
using MoonwellEditor.Files.Game;

namespace MoonwellEditor.TerrainRules;

/// <summary>The cliff and ramp models the game has in a graphics mode. Each folder is listed once.</summary>
public sealed class CliffModels(IGameFiles files, GraphicsMode mode)
{
    private readonly Dictionary<string, IReadOnlyDictionary<string, int>> _folders = new(StringComparer.OrdinalIgnoreCase);

    internal IGameFiles Files { get; } = files;

    /// <summary>The models of a folder (<c>Cliffs</c>) by their letters, each with its highest variation's number.</summary>
    internal IReadOnlyDictionary<string, int> In(string folder)
    {
        if (_folders.TryGetValue(folder, out var known))
        {
            return known;
        }

        var name = new Regex("^" + Regex.Escape(folder) + "([A-Z]{4})([0-9]+)$", RegexOptions.IgnoreCase);
        var found = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var path in Files.List($"Doodads/Terrain/{folder}/", ".mdx", mode))
        {
            var match = name.Match(Path.GetFileNameWithoutExtension(path));
            if (match.Success)
            {
                var letters = match.Groups[1].Value.ToUpperInvariant();
                found[letters] = Math.Max(found.GetValueOrDefault(letters), int.Parse(match.Groups[2].Value));
            }
        }

        _folders[folder] = found;
        return found;
    }
}
