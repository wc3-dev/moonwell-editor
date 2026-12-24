using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using War3Net.Build.Info;

namespace MoonwellEditor.Terrain;

/// <summary>One of the map's item tables, which placed things can drop from.</summary>
/// <param name="Number">Its number, which a thing's properties name.</param>
/// <param name="Name">Its name.</param>
/// <param name="Sets">Its sets: the game drops one item of each.</param>
public sealed record ItemTable(int Number, string Name, IReadOnlyList<DropSet> Sets);

/// <summary>A line of a random group: what its positions are when it is picked.</summary>
/// <param name="Percent">Its chance, in percent.</param>
/// <param name="Ids">The type at each position; empty for none.</param>
public sealed record GroupLine(int Percent, IReadOnlyList<string> Ids);

/// <summary>What a position of a random group holds.</summary>
public enum GroupPosition
{
    /// <summary>A unit.</summary>
    Unit,

    /// <summary>A building.</summary>
    Building,

    /// <summary>An item.</summary>
    Item,
}

/// <summary>One of the map's random groups: the game picks one line for all the things placed from it.</summary>
/// <param name="Number">Its number, which a thing's properties name.</param>
/// <param name="Name">Its name.</param>
/// <param name="Positions">What each of its positions holds.</param>
/// <param name="Lines">Its lines.</param>
public sealed record RandomGroup(int Number, string Name, IReadOnlyList<GroupPosition> Positions, IReadOnlyList<GroupLine> Lines);

/// <summary>What the map has to pick from by chance, in <c>war3map.w3i</c>.</summary>
/// <param name="Items">Its item tables.</param>
/// <param name="Groups">Its random groups.</param>
public sealed record MapTables(IReadOnlyList<ItemTable> Items, IReadOnlyList<RandomGroup> Groups)
{
    /// <summary>The tables of a map; none without its info.</summary>
    internal static MapTables Of(MapInfo? info) => new(
        [.. (info?.RandomItemTables ?? []).Select(table => new ItemTable(table.Index, table.Name ?? "", Chances.Of(table.ItemSets)))],
        [
            .. (info?.RandomUnitTables ?? []).Select(table => new RandomGroup(
                table.Index,
                table.Name ?? "",
                [.. table.Types.Select(type => (GroupPosition)type)],
                [.. table.UnitSets.Select(set => new GroupLine(set.Chance, [.. set.UnitIds.Select(Chances.IdOf)]))])),
        ]);

    /// <summary>Gives the map other tables.</summary>
    internal static void Set(TerrainEdit edit, MapTables tables) => edit.SetInfo(info =>
    {
        // A file of before there were such tables has none, and cannot hold them.
        if (info.RandomItemTables == null || info.RandomUnitTables == null)
        {
            throw new RefusedException(TerrainError.TerrainFile, Texts.Get("terrain.noTables"));
        }

        info.RandomItemTables.Clear();
        info.RandomItemTables.AddRange(tables.Items.Select(table => new RandomItemTable
        {
            Index = table.Number,
            Name = table.Name,
            ItemSets = [.. Chances.SetsOf(table.Sets)],
        }));
        info.RandomUnitTables.Clear();
        info.RandomUnitTables.AddRange(tables.Groups.Select(group => new RandomUnitTable
        {
            Index = group.Number,
            Name = group.Name,
            Types = [.. group.Positions.Select(position => (WidgetType)position)],
            UnitSets =
            [
                .. group.Lines.Select(line => new RandomUnitSet
                {
                    Chance = Chances.Percent(line.Percent),
                    UnitIds = [.. group.Positions.Select((_, at) => at < line.Ids.Count ? Chances.IdOf(line.Ids[at]) : 0)],
                }),
            ],
        }));
    });
}
