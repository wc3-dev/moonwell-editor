using MoonwellEditor.Files;
using War3Net.Build.Info;

namespace MoonwellEditor.Map;

/// <summary>One of the map's item tables, which placed units, items and destructables can drop from.</summary>
/// <param name="Number">Its number, which a thing's drops name.</param>
/// <param name="Name">Its name.</param>
/// <param name="Sets">Its sets: the game drops one item of each.</param>
public sealed record ItemTable(int Number, string Name, IReadOnlyList<DropSet> Sets);

/// <summary>One line of a random group: what its positions hold together.</summary>
/// <param name="Percent">Its chance, in percent.</param>
/// <param name="Ids">The type at each of the group's positions; empty for none.</param>
public sealed record GroupLine(int Percent, IReadOnlyList<string> Ids);

/// <summary>One of the map's random groups: when the game starts it picks one line for all the things placed from it.</summary>
/// <param name="Number">Its number, which a random unit names.</param>
/// <param name="Name">Its name.</param>
/// <param name="Positions">What each position holds: <c>Unit</c>, <c>Building</c> or <c>Item</c>.</param>
/// <param name="Lines">Its lines.</param>
public sealed record RandomGroup(int Number, string Name, IReadOnlyList<string> Positions, IReadOnlyList<GroupLine> Lines);

/// <summary>The map's item tables and random groups.</summary>
/// <param name="Items">The item tables.</param>
/// <param name="Groups">The random groups.</param>
public sealed record MapTables(IReadOnlyList<ItemTable> Items, IReadOnlyList<RandomGroup> Groups);

/// <summary>The map's item tables and random groups, which <c>war3map.w3i</c> holds.</summary>
public sealed partial class TerrainEditor
{
    /// <summary>The map's item tables and random groups as edited; none without its info file.</summary>
    public MapTables Tables() => new(
        (_info?.RandomItemTables ?? [])
            .Select(table => new ItemTable(table.Index, table.Name ?? "", DropsOf(table.ItemSets))).ToList(),
        (_info?.RandomUnitTables ?? []).Select(table => new RandomGroup(
            table.Index,
            table.Name ?? "",
            table.Types.Select(type => type.ToString()).ToList(),
            table.UnitSets.Select(set => new GroupLine(set.Chance, set.UnitIds.Select(IdText).ToList())).ToList())).ToList());

    /// <summary>Gives the map other item tables and random groups, as one undo step.</summary>
    /// <exception cref="ArgumentException">The map has no info file, or an id is not four letters.</exception>
    public void SetTables(MapTables tables)
    {
        EndStroke();
        if (_info is not { RandomItemTables: { } itemTables, RandomUnitTables: { } unitTables })
        {
            throw new ArgumentException(Texts.Get("app.terrain.noFile", ("name", InfoFile)));
        }

        var items = tables.Items.Select(table => new RandomItemTable
        {
            Index = table.Number,
            Name = table.Name,
            ItemSets = SetsOf(table.Sets),
        }).ToList();
        var groups = tables.Groups.Select(group => new RandomUnitTable
        {
            Index = group.Number,
            Name = group.Name,
            Types = group.Positions.Select(position => Enum.TryParse<WidgetType>(position, out var type) ? type : WidgetType.Unit).ToList(),
            UnitSets = group.Lines.Select(line => new RandomUnitSet
            {
                Chance = Math.Clamp(line.Percent, 0, 100),
                UnitIds = Enumerable.Range(0, group.Positions.Count).Select(at => at < line.Ids.Count ? Id(line.Ids[at]) : 0).ToArray(),
            }).ToList(),
        }).ToList();
        var (oldItems, oldGroups) = (itemTables.ToList(), unitTables.ToList());
        void Put(List<RandomItemTable> newItems, List<RandomUnitTable> newGroups)
        {
            Refill(itemTables, newItems);
            Refill(unitTables, newGroups);
            _infoEdited = true;
            Version++;
        }

        Put(items, groups);
        _session.Record(() => Put(oldItems, oldGroups), () => Put(items, groups));
    }
}
