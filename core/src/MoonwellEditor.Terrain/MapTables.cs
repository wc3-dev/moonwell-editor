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

/// <summary>A position of a random group to take out of it.</summary>
/// <param name="Group">The group's number.</param>
/// <param name="Position">Which of its positions, from 0.</param>
public sealed record RemovePositionArgs(int Group, int Position);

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

    /// <summary>
    /// Whether there is a random group with a number, and it has a position that a thing can be picked from: an item from one for items, and
    /// a unit or a building from one for either.
    /// </summary>
    internal bool Has(int group, int position, WidgetData thing) =>
        Groups.Any(each => each.Number == group && Has(each, position) && each.Positions[position] == GroupPosition.Item == IsItem(thing));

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
    /// <param name="thing">The thing.</param>
    /// <param name="others">The tables of the map it goes to.</param>
    /// <param name="positionOf">
    /// Where a position of a group is there, by the group's number and the position's place here; null when it is gone.
    /// </param>
    internal void Move(WidgetData thing, MapTables others, Func<int, int, int?> positionOf)
    {
        if (others.LacksDrops(thing) && !LacksDrops(thing))
        {
            thing.ItemTableSets.Clear();
            thing.ItemTableSets.AddRange(Chances.SetsOf(Items.First(table => table.Number == thing.MapItemTableId).Sets));
            thing.MapItemTableId = -1;
        }

        if (!LacksPick(thing) && thing is UnitData { RandomData: RandomUnitGlobalTable pick } unit)
        {
            // A line with nothing at the position is a chance of nothing, as what is left of 100 is.
            var chances = Groups.First(group => group.Number == pick.TableId).Lines
                .Select(line => new Chance(line.Ids.ElementAtOrDefault(pick.Column) ?? "", line.Percent))
                .Where(chance => chance.Id != "");
            unit.RandomData = positionOf(pick.TableId, pick.Column) is { } position && others.Has(pick.TableId, position, thing)
                ? new RandomUnitGlobalTable { TableId = pick.TableId, Column = position }
                : Chances.DataOf(Chances.Of(pick) with { From = PickFrom.List, List = [.. chances] });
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
            ((UnitData)thing).RandomData = OfAll();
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

        if (tables.IsSame(Of(edit.State.Info)))
        {
            return;
        }

        SetInfo(edit, tables);
        ThingEdits.Each(edit, edit.State.Things.All.Where(thing => tables.Lacks(thing.Value)).Select(thing => thing.Key), tables.Fit);
    }

    /// <summary>
    /// Takes a position out of a random group. What was picked from it is picked from all there is then, and what is picked from a later one
    /// goes on so: those come one place forward.
    /// </summary>
    /// <exception cref="RefusedException"><see cref="TerrainError.NoType"/>: there is none; else as in <see cref="Set"/>.</exception>
    internal static void RemovePosition(TerrainEdit edit, RemovePositionArgs args)
    {
        var tables = Of(edit.State.Info);
        if (!tables.Groups.Any(group => group.Number == args.Group && Has(group, args.Position)))
        {
            throw NoGroup(args.Group, args.Position);
        }

        var later = edit.State.Things.All.Where(thing =>
            thing.Value is UnitData { RandomData: RandomUnitGlobalTable pick } && pick.TableId == args.Group && pick.Column >= args.Position);
        ThingEdits.Each(edit, later.Select(thing => thing.Key), thing =>
        {
            if (thing is UnitData { RandomData: RandomUnitGlobalTable { Column: var at } } unit)
            {
                unit.RandomData = at == args.Position ? OfAll() : new RandomUnitGlobalTable { TableId = args.Group, Column = at - 1 };
            }
        });
        Set(edit, tables with { Groups = [.. tables.Groups.Select(group => group.Number == args.Group ? Without(group, args.Position) : group)] });
        edit.PositionGone(args);
    }

    /// <summary>What is thrown when the map has no such position in a random group.</summary>
    internal static RefusedException NoGroup(int group, int position) =>
        new(TerrainError.NoType, Texts.Get("terrain.noGroup", ("number", group), ("position", position)));

    private static RandomGroup Without(RandomGroup group, int position) => group with
    {
        Positions = [.. group.Positions.Where((_, at) => at != position)],
        Lines = [.. group.Lines.Select(line => line with { Ids = [.. line.Ids.Where((_, at) => at != position)] })],
    };

    private static bool Has(RandomGroup group, int position) => position >= 0 && position < group.Positions.Count;

    private static bool IsItem(WidgetData thing) => thing is UnitData unit && unit.IsItem();

    private static RandomUnitAny OfAll() => new() { Level = -1, Class = ItemClass.Any };

    private bool IsSame(MapTables other) => (Items.Count, Groups.Count) == (other.Items.Count, other.Groups.Count)
        && Items.Zip(other.Items).All(tables => Same(tables.First, tables.Second))
        && Groups.Zip(other.Groups).All(groups => Same(groups.First, groups.Second));

    private IEnumerable<string> Names => Items.Select(table => table.Name).Concat(Groups.Select(group => group.Name));

    private static bool Same(ItemTable one, ItemTable other) =>
        (one.Number, one.Name, one.Sets.Count) == (other.Number, other.Name, other.Sets.Count)
        && one.Sets.Zip(other.Sets).All(sets => sets.First.Items.SequenceEqual(sets.Second.Items));

    private static bool Same(RandomGroup one, RandomGroup other) =>
        (one.Number, one.Name, one.Lines.Count) == (other.Number, other.Name, other.Lines.Count)
        && one.Positions.SequenceEqual(other.Positions)
        && one.Lines.Zip(other.Lines).All(lines => lines.First.Percent == lines.Second.Percent && lines.First.Ids.SequenceEqual(lines.Second.Ids));

    private bool LacksDrops(WidgetData thing) => thing.MapItemTableId >= 0 && !Has(thing.MapItemTableId);

    private bool LacksPick(WidgetData thing) => thing is UnitData { RandomData: RandomUnitGlobalTable pick } && !Has(pick.TableId, pick.Column, thing);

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
