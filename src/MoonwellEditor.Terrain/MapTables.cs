using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Build.Widget;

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

    /// <summary>Whether there is an item table with a number.</summary>
    internal bool Has(int table) => Items.Any(each => each.Number == table);

    /// <summary>Whether there is a random group with a number, and it has a position.</summary>
    internal bool Has(int group, int position) =>
        Groups.Any(each => each.Number == group && position >= 0 && position < each.Positions.Count);

    /// <summary>Those that are the very same in another map: by number, name and what is in them.</summary>
    internal MapTables SharedWith(MapTables other) => new(
        [.. Items.Where(table => other.Items.Any(each => Same(each, table)))],
        [.. Groups.Where(group => other.Groups.Any(each => Same(each, group)))]);

    /// <summary>
    /// Those that are still the ones that the same map had before, by number and name: once one is gone, its number can be given to
    /// another.
    /// </summary>
    internal MapTables NamedAs(MapTables before) => new(
        [.. Items.Where(table => before.Items.Any(each => (each.Number, each.Name) == (table.Number, table.Name)))],
        [.. Groups.Where(group => before.Groups.Any(each => (each.Number, each.Name) == (group.Number, group.Name)))]);

    /// <summary>Whether a thing drops from an item table, or is picked from a random group, that is not there.</summary>
    internal bool Lacks(WidgetData thing) => LacksDrops(thing) || LacksPick(thing);

    /// <summary>
    /// Moves a thing from the map with these tables to one with others. What it had of a table that is not there it gets as
    /// drops or a list of its own.
    /// </summary>
    internal void Move(WidgetData thing, MapTables others)
    {
        if (others.LacksDrops(thing) && !LacksDrops(thing))
        {
            thing.ItemTableSets.Clear();
            thing.ItemTableSets.AddRange(Chances.SetsOf(Items.First(table => table.Number == thing.MapItemTableId).Sets));
            thing.MapItemTableId = -1;
        }

        if (others.LacksPick(thing) && !LacksPick(thing) && thing is UnitData { RandomData: RandomUnitGlobalTable pick } unit)
        {
            // A line with nothing at the position is a chance of nothing, as what is left of 100 is.
            var chances = Groups.First(group => group.Number == pick.TableId).Lines
                .Select(line => new Chance(line.Ids.ElementAtOrDefault(pick.Column) ?? "", line.Percent))
                .Where(chance => chance.Id != "");
            unit.RandomData = Chances.DataOf(Chances.Of(pick) with { From = PickFrom.List, List = [.. chances] });
        }

        others.Fit(thing);
    }

    /// <summary>
    /// Takes from a thing what it had of a table that is not there. It drops nothing then, or is picked from all there is.
    /// </summary>
    internal void Fit(WidgetData thing)
    {
        if (LacksDrops(thing))
        {
            thing.MapItemTableId = -1;
            Properties.Mark(thing);
        }

        if (LacksPick(thing))
        {
            ((UnitData)thing).RandomData = new RandomUnitAny { Level = -1, Class = ItemClass.Any };
        }
    }

    /// <summary>Gives the map other tables. What a thing had of one that goes it loses in the same edit.</summary>
    /// <exception cref="RefusedException">
    /// <see cref="TerrainError.NoType"/>: two have one number, or one has none; <see cref="TerrainError.MarkName"/>: a new name is
    /// not one line of text; <see cref="TerrainError.TerrainFile"/>: the map's info has no room for them.
    /// </exception>
    internal static void Set(TerrainEdit edit, MapTables tables)
    {
        // A thing names the one it uses by its number.
        foreach (var numbers in new[] { tables.Items.Select(table => table.Number), tables.Groups.Select(group => group.Number) })
        {
            if (numbers.Any(number => number < 0) || numbers.Distinct().Count() < numbers.Count())
            {
                throw new RefusedException(TerrainError.NoType, Texts.Get("terrain.tableNumbers"));
            }
        }

        foreach (var name in tables.Names.Except(Of(edit.State.Info).Names))
        {
            MarkEdits.NeedOneLine(name);
        }

        SetInfo(edit, tables);
        ThingEdits.Each(edit, edit.State.Things.All.Where(thing => tables.Lacks(thing.Value)).Select(thing => thing.Key), tables.Fit);
    }

    private IEnumerable<string> Names => Items.Select(table => table.Name).Concat(Groups.Select(group => group.Name));

    private static bool Same(ItemTable one, ItemTable other) =>
        (one.Number, one.Name, one.Sets.Count) == (other.Number, other.Name, other.Sets.Count)
        && one.Sets.Zip(other.Sets).All(sets => sets.First.Items.SequenceEqual(sets.Second.Items));

    private static bool Same(RandomGroup one, RandomGroup other) =>
        (one.Number, one.Name, one.Lines.Count) == (other.Number, other.Name, other.Lines.Count)
        && one.Positions.SequenceEqual(other.Positions)
        && one.Lines.Zip(other.Lines).All(lines => lines.First.Percent == lines.Second.Percent && lines.First.Ids.SequenceEqual(lines.Second.Ids));

    private bool LacksDrops(WidgetData thing) => thing.MapItemTableId >= 0 && !Has(thing.MapItemTableId);

    private bool LacksPick(WidgetData thing) => thing is UnitData { RandomData: RandomUnitGlobalTable pick } && !Has(pick.TableId, pick.Column);

    // Whether the file of an info that has tables would have none: a protected map's ends before them, and War3Net writes it so again.
    private static bool EndsBefore(MapInfo info)
    {
        using var reader = new BinaryReader(new MemoryStream(TerrainOutputs.Bytes(writer => writer.Write(info))));
        var written = reader.ReadMapInfo();
        return written.RandomItemTables!.Count + written.RandomUnitTables!.Count == 0;
    }

    private static void SetInfo(TerrainEdit edit, MapTables tables) => edit.SetInfo(info =>
    {
        // Random groups came with layout 15 and item tables with 24. War3Net gives the info of an older map both lists, and leaves
        // out of the file what its layout has no room for.
        NeedRoom(tables.Groups.Count, MapInfoFormatVersion.v15, Texts.Get("terrain.noTables.groups"));
        NeedRoom(tables.Items.Count, MapInfoFormatVersion.v24, Texts.Get("terrain.noTables.items"));
        info.RandomItemTables!.Clear();
        info.RandomItemTables.AddRange(tables.Items.Select(table => new RandomItemTable
        {
            Index = table.Number,
            Name = table.Name,
            ItemSets = [.. Chances.SetsOf(table.Sets)],
        }));
        info.RandomUnitTables!.Clear();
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
        if (tables.Items.Count + tables.Groups.Count > 0 && EndsBefore(info))
        {
            throw new RefusedException(TerrainError.TerrainFile, Texts.Get("terrain.noTables.cut"));
        }

        void NeedRoom(int count, MapInfoFormatVersion since, string what)
        {
            if (count > 0 && info.FormatVersion < since)
            {
                throw new RefusedException(TerrainError.TerrainFile, Texts.Get("terrain.noTables", ("what", what)));
            }
        }
    });
}
