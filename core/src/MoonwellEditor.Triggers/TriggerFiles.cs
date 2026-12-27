using System.Collections.Immutable;
using MoonwellEditor.Files;
using War3Net.Build.Extensions;
using War3Net.Build.Script;

namespace MoonwellEditor.Triggers;

/// <summary>
/// The two files a map has its triggers in: <c>war3map.wtg</c>, and <c>war3map.wct</c> with the scripts. A
/// <see cref="TriggerState"/> has what they hold, and this the versions they are written in.
/// </summary>
internal sealed class TriggerFiles
{
    private readonly MapTriggers _triggers;
    private readonly MapCustomTextTriggers _customText;

    private TriggerFiles(MapTriggers triggers, MapCustomTextTriggers customText)
    {
        _triggers = triggers;
        _customText = customText;
    }

    /// <summary>
    /// Whether the triggers are in the format of World Editor before 1.31, which has no tree: the items have no ids, and
    /// nothing is written in it.
    /// </summary>
    public bool OldFormat => _triggers.SubVersion == null;

    /// <summary>How many scripts the file has. Each belongs to the trigger at its place.</summary>
    public int Scripts => _customText.CustomTextTriggers.Count;

    /// <summary>The files of a map that has none, as World Editor makes them.</summary>
    public static TriggerFiles New()
    {
        var triggers = new MapTriggers(MapTriggersFormatVersion.v7, MapTriggersSubVersion.v4) { GameVersion = 2 };
        triggers.TriggerItems.Add(NewRoot());
        return new TriggerFiles(triggers, NewCustomText());
    }

    /// <summary>The top of the tree, as World Editor makes it.</summary>
    public static TriggerCategoryDefinition NewRoot() =>
        new(TriggerItemType.RootCategory) { Id = 0, ParentId = -1, Name = "", IsExpanded = true };

    /// <summary>Reads a map's files. Either may be missing. Anything War3Net throws says that it cannot read them.</summary>
    public static TriggerFiles Read(byte[]? triggers, byte[]? customText, TriggerData functions) => new(
        triggers == null ? New()._triggers : Read(triggers, reader =>
        {
            CheckCounts(reader);
            return reader.ReadMapTriggers(functions);
        }),
        customText == null ? NewCustomText() : Read(customText, reader => reader.ReadMapCustomTextTriggers()));

    /// <summary>What they hold.</summary>
    public TriggerState State()
    {
        if (OldFormat)
        {
            Number();
        }
        else
        {
            NumberTwins();
        }

        var state = new TriggerState
        {
            Items = [.. _triggers.TriggerItems],
            Variables = [.. _triggers.Variables],
            Counts = _triggers.TriggerItemCounts.ToImmutableDictionary(),
            HeaderComment = _customText.GlobalCustomScriptComment ?? "",
            HeaderCode = _customText.GlobalCustomScriptCode?.Code ?? "",
        };
        var code = ImmutableDictionary.CreateBuilder<int, string>();
        foreach (var (trigger, script) in state.WithCode.Zip(_customText.CustomTextTriggers))
        {
            code[trigger.Id] = script.Code ?? "";
        }

        return state with { Code = code.ToImmutable() };
    }

    /// <summary><c>war3map.wtg</c> for a state.</summary>
    public byte[] Triggers(TriggerState state) => Triggers(state.Variables, state.Items, state.Counts);

    /// <summary>
    /// <c>war3map.wtg</c> for what was read. Only before <see cref="State"/> is asked for, which gives items other ids where a file needs
    /// that.
    /// </summary>
    public byte[] Triggers() => Triggers(_triggers.Variables, _triggers.TriggerItems, _triggers.TriggerItemCounts);

    /// <summary><c>war3map.wct</c> for a state.</summary>
    public byte[] CustomText(TriggerState state) =>
        Bytes(writer => writer.Write(new MapCustomTextTriggers(_customText.FormatVersion, _customText.SubVersion)
        {
            GlobalCustomScriptComment = state.HeaderComment,
            GlobalCustomScriptCode = new CustomTextTrigger { Code = state.HeaderCode },
            CustomTextTriggers =
                [.. state.WithCode.Select(trigger => new CustomTextTrigger { Code = state.Code.GetValueOrDefault(trigger.Id, "") })],
        }));

    /// <summary>Whether two items, with the variables they stand for, are written the same.</summary>
    public static bool Same(
        (TriggerItem Item, VariableDefinition? Variable) one, (TriggerItem Item, VariableDefinition? Variable) other)
    {
        return (ReferenceEquals(one.Item, other.Item) && ReferenceEquals(one.Variable, other.Variable))
            || Alone(one).AsSpan().SequenceEqual(Alone(other));

        static byte[] Alone((TriggerItem Item, VariableDefinition? Variable) each) =>
            Bytes(writer => writer.Write(new MapTriggers(MapTriggersFormatVersion.v7, MapTriggersSubVersion.v4)
            {
                Variables = each.Variable == null ? [] : [each.Variable],
                TriggerItems = [each.Item],
            }));
    }

    private byte[] Triggers(
        IEnumerable<VariableDefinition> variables, IEnumerable<TriggerItem> items, IReadOnlyDictionary<TriggerItemType, int> counts) =>
        Bytes(writer => writer.Write(new MapTriggers(_triggers.FormatVersion, _triggers.SubVersion)
        {
            GameVersion = _triggers.GameVersion,
            Variables = [.. variables],
            TriggerItems = [.. items],
            TriggerItemCounts = new Dictionary<TriggerItemType, int>(counts),
        }));

    private static MapCustomTextTriggers NewCustomText() =>
        new(MapCustomTextTriggersFormatVersion.v1, MapCustomTextTriggersSubVersion.v4)
        {
            GlobalCustomScriptComment = "",
            GlobalCustomScriptCode = new CustomTextTrigger { Code = "" },
        };

    // Gives the items of an old format ids as the new one has them, so that they can be shown.
    private void Number()
    {
        var categories = new Dictionary<int, int>();
        var (category, trigger) = (0, 0);
        foreach (var item in _triggers.TriggerItems)
        {
            if (item is TriggerCategoryDefinition)
            {
                var id = ItemIds.Of(TriggerItemType.Category, category++);
                categories.TryAdd(item.Id, id);
                (item.Id, item.ParentId) = (id, 0);
            }
            else
            {
                item.Id = ItemIds.Of(TriggerItemType.Gui, trigger++);
                item.ParentId = categories.GetValueOrDefault(item.ParentId);
            }
        }

        _triggers.TriggerItems.Insert(0, NewRoot());
    }

    // Everything goes by the ids, so an item whose id another one before it has gets a free one. World Editor never writes such a file.
    // It is in the tree's order, so what is in a category comes after it, and is in the nearest one before it that has the id.
    private void NumberTwins()
    {
        var items = _triggers.TriggerItems;
        var ids = new HashSet<int>();
        var categories = new Dictionary<int, int>();
        var variables = _triggers.Variables.ToList();
        foreach (var item in items.Where(item => item is not DeletedTriggerItem))
        {
            var (id, parent) = (item.Id, item.ParentId);
            var variable = item is TriggerVariableDefinition ? variables.Find(each => each.Id == id && each.Name == item.Name) : null;
            item.ParentId = categories.GetValueOrDefault(parent, parent);
            if (!ids.Add(id))
            {
                item.Id = ItemIds.Free(item.Type, items);
                ids.Add(item.Id);
            }

            if (item is TriggerCategoryDefinition)
            {
                categories[id] = item.Id;
            }
            else if (variable != null)
            {
                variables.Remove(variable);
                if ((item.Id, item.ParentId) != (id, parent))
                {
                    (variable.Id, variable.ParentId) = (item.Id, item.ParentId);
                }
            }
        }
    }

    // The file has how many items of each type there ever were, and War3Net makes one for each that is not in it: a damaged number
    // would take all memory. In real maps it is 1,003 at most (500 maps, 2026-12-25).
    private static void CheckCounts(BinaryReader reader)
    {
        const int Most = 100_000;
        var file = reader.BaseStream;
        file.Position = sizeof(int);
        if (Enum.IsDefined((MapTriggersSubVersion)reader.ReadInt32()))
        {
            file.Position += sizeof(int);
            foreach (var _ in Enum.GetValues<TriggerItemType>())
            {
                if (reader.ReadInt32() is > Most and var count)
                {
                    throw new InvalidDataException(Texts.Get("trigger.itemCount", ("count", count)));
                }

                var deleted = reader.ReadInt32();
                file.Position += Math.Max(deleted, 0) * (long)sizeof(int);
            }
        }

        file.Position = 0;
    }

    private static T Read<T>(byte[] bytes, Func<BinaryReader, T> read)
    {
        using var reader = new FileReader(new MemoryStream(bytes));
        return read(reader);
    }

    private static byte[] Bytes(Action<BinaryWriter> write)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream))
        {
            write(writer);
        }

        return stream.ToArray();
    }
}

/// <summary>
/// Reads no more than the file has. A script's length can be damaged, and room would be made for all of it, some gigabytes.
/// </summary>
internal sealed class FileReader(Stream file) : BinaryReader(file)
{
    /// <inheritdoc/>
    public override byte[] ReadBytes(int count) => base.ReadBytes((int)Math.Min(count, BaseStream.Length - BaseStream.Position));
}

/// <summary>The ids of the tree's items: the item's type in the highest byte, then a number of its own.</summary>
internal static class ItemIds
{
    private const int Number = 0xFFFFFF;

    /// <summary>The id of an item.</summary>
    public static int Of(TriggerItemType type, int number) => ((int)Enum.Parse<TriggerItemTypeId>(type.ToString()) << 24) | number;

    /// <summary>
    /// The first id of a type that no item has, deleted ones included: World Editor drops an item with the id of one, and all
    /// that is in it. A file lists the deleted ones by their numbers alone, without the type.
    /// </summary>
    public static int Free(TriggerItemType type, IEnumerable<TriggerItem> items)
    {
        var used = items.Where(item => item.Type == type).Select(item => item.Id & Number).ToHashSet();
        return Of(type, Enumerable.Range(0, Number).First(number => !used.Contains(number)));
    }

    /// <summary>
    /// What a file has for an item that was deleted. In World Editor's files the numbers of the items there are and of those deleted
    /// leave none out (500 maps, 2026-12-27).
    /// </summary>
    public static TriggerItem Deleted(TriggerItem item)
    {
        // War3Net makes one only from a file.
        using var reader = new BinaryReader(new MemoryStream(BitConverter.GetBytes(item.Id & Number)));
        return reader.ReadDeletedTriggerItem(item.Type, null!, MapTriggersFormatVersion.v7, MapTriggersSubVersion.v4);
    }
}
