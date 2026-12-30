using MoonwellEditor.Files;
using MoonwellEditor.Objects;

namespace MoonwellEditor.Ai;

/// <summary>What an AI of a race would build, train, research and attack with, for the page to offer first, by the types' ids.</summary>
/// <param name="Heroes">Its heroes.</param>
/// <param name="Units">Its other units.</param>
/// <param name="Buildings">Its buildings.</param>
/// <param name="Upgrades">Its upgrades.</param>
public sealed record AiTypes(
    IReadOnlyList<string> Heroes, IReadOnlyList<string> Units, IReadOnlyList<string> Buildings, IReadOnlyList<string> Upgrades)
{
    // The folders of the object editor's trees, which every object is in one of.
    private static readonly Dictionary<AiRace, string> Races = new()
    {
        [AiRace.Human] = Folder("human"),
        [AiRace.Orc] = Folder("orc"),
        [AiRace.Undead] = Folder("undead"),
        [AiRace.NightElf] = Folder("nightElf"),
    };

    /// <summary>
    /// Those of a race: the game's for melee games, after the map's own. An AI of a custom race gets the map's own of every race.
    /// </summary>
    internal static AiTypes Of(ObjectsPart objects, AiRace race)
    {
        var units = objects.Tree(ObjectKind.Unit);
        return new AiTypes(In(units, "heroes"), In(units, "units"), In(units, "buildings"), In(objects.Tree(ObjectKind.Upgrade)));

        IReadOnlyList<string> In(IReadOnlyList<TreeEntry> tree, string? folder = null) =>
            [.. tree.Where(entry => !entry.Hidden && Fits(entry, folder)).Select(entry => entry.Id)];

        // A custom object is in the same folders inside that of the custom ones.
        bool Fits(TreeEntry entry, string? folder)
        {
            var own = entry.BaseId != null;
            var path = own ? entry.Path.Skip(1).ToList() : entry.Path;
            return (Races.TryGetValue(race, out var name) ? path.Contains(name) : own)
                && (folder == null || (path[^1] == Folder(folder) && (own || path.Contains(Folder("melee")))));
        }
    }

    private static string Folder(string key) => Texts.Get("folder." + key);
}
