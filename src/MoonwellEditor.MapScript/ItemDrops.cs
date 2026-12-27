using War3Net.Build.Common;
using War3Net.Build.Info;
using War3Net.Build.Widget;
using War3Net.CodeAnalysis;
using War3Net.CodeAnalysis.Jass;
using War3Net.CodeAnalysis.Jass.Extensions;
using War3Net.Common.Extensions;

namespace MoonwellEditor.MapScript;

/// <summary>
/// The functions that drop items when something dies: one for each item table of the map, and one for each unit or
/// destructable with items of its own.
/// </summary>
internal static class ItemDrops
{
    // The classes a random item can be of, by their numbers in the file of placed units and items; and the letter for each in the
    // name of a random item that is dropped (YiI3).
    private static readonly string[] Classes =
        ["ANY", "PERMANENT", "CHARGED", "POWERUP", "ARTIFACT", "PURCHASABLE", "CAMPAIGN", "MISCELLANEOUS", "EQUIPMENT"];

    private const string ClassLetters = "Yijklmnop";

    /// <summary>The function of one of the map's item tables.</summary>
    public static string OfTable(int table) => $"ItemTable{table:D6}_DropItems";

    /// <summary>The function for a unit or destructable, by its place in its file.</summary>
    public static string Of(WidgetData thing, int place) => thing switch
    {
        { MapItemTableId: not -1 } => OfTable(thing.MapItemTableId),
        UnitData => $"Unit{place:D6}_DropItems",
        _ => $"Doodad{place:D6}_DropItems",
    };

    /// <summary>Whether a unit or destructable has items of its own to drop.</summary>
    public static bool HasOwn(WidgetData thing) => thing.ItemTableSets.Any(set => set.Items.Count > 0);

    /// <summary>Whether a unit or destructable drops items, its own or a table's.</summary>
    public static bool Any(WidgetData thing) => thing.MapItemTableId != -1 || HasOwn(thing);

    /// <summary>The functions of units or destructables with items of their own, each with its place in its file.</summary>
    public static List<string> Functions<T>(PlacedFiles files, IEnumerable<(T Thing, int Place)> dropping)
        where T : WidgetData => ScriptLines.Functions(files, writer =>
    {
        foreach (var (thing, place) in dropping)
        {
            Write(writer, files, Of(thing, place), thing.ItemTableSets);
            writer.WriteLine();
        }

        writer.WriteLine();
    });

    /// <summary>Writes a function that drops one item of each set.</summary>
    public static void Write(IndentedTextWriter writer, PlacedFiles files, string function, IEnumerable<RandomItemSet> sets)
    {
        writer.WriteFunction(function);
        writer.WriteAlignedLocal("widget", "trigWidget", JassKeyword.Null);
        writer.WriteAlignedLocal("unit", "trigUnit", JassKeyword.Null);
        writer.WriteAlignedLocal(JassKeyword.Integer, "itemID", "0");
        writer.WriteAlignedLocal(JassKeyword.Boolean, "canDrop", JassKeyword.True);
        writer.WriteLine();
        writer.WriteSet("trigWidget", "bj_lastDyingWidget");
        writer.WriteIf("(trigWidget == null)");
        writer.WriteSet("trigUnit", "GetTriggerUnit()");
        writer.WriteEndIf();
        writer.WriteLine();
        writer.WriteIf("(trigUnit != null)");
        writer.WriteSet("canDrop", "not IsUnitHidden(trigUnit)");
        writer.WriteIf("(canDrop and GetChangingUnit() != null)");
        writer.WriteSet("canDrop", "(GetChangingUnitPrevOwner() == Player(PLAYER_NEUTRAL_AGGRESSIVE))");
        writer.WriteEndIf();
        writer.WriteEndIf();
        writer.WriteLine();
        writer.WriteIf("(canDrop)");
        foreach (var (set, number) in sets.Select((set, number) => (set, number)))
        {
            writer.WriteComment($"Item set {number}");

            Distribute(writer, set.Items.Select(item => (Thing(files, item.ItemId), item.Chance)));
            writer.WriteSet("itemID", JassExpression.InvokeSpaced("RandomDistChoose"));
            writer.WriteIf("(trigUnit != null)");
            writer.WriteCall("UnitDropItem", "trigUnit", "itemID");
            writer.WriteElse();
            writer.WriteCall("WidgetDropItem", "trigWidget", "itemID");
            writer.WriteEndIf();
            writer.WriteLine();
        }

        writer.WriteEndIf();
        writer.WriteLine();
        writer.WriteSet("bj_lastDyingWidget", JassKeyword.Null);
        writer.WriteCallCompact("DestroyTrigger", JassExpression.Invoke("GetTriggeringTrigger"));
        writer.EndFunction();
    }

    /// <summary>Writes the chances that one of some things is chosen; what is left of 100 is for none.</summary>
    public static void Distribute(IndentedTextWriter writer, IEnumerable<(string Thing, int Chance)> chances)
    {
        writer.WriteCall("RandomDistReset");
        var left = 100;
        foreach (var (thing, chance) in chances)
        {
            writer.WriteCall("RandomDistAddItem", thing, JassLiteral.Int(chance));
            left -= chance;
        }

        if (left > 0)
        {
            writer.WriteCall("RandomDistAddItem", "-1", JassLiteral.Int(left));
        }
    }

    /// <summary>
    /// What one of some chances gives: the id of a unit, a building or an item, the choice of a random one where the id stands for
    /// that, or -1 for nothing.
    /// </summary>
    public static string Thing(PlacedFiles files, int id) => id == 0 ? "-1" : id.ToRawcode() switch
    {
        ['Y', 'Y', 'U', var level] => JassExpression.InvokeSpaced("ChooseRandomCreep", JassLiteral.Int(level - '0')),
        ['Y', 'Y', 'B', _] => JassExpression.InvokeSpaced("ChooseRandomNPBuilding"),
        ['Y', var letter, 'I', var level] when ClassLetters.Contains(letter) => Random(files, ClassLetters.IndexOf(letter), level - '0'),
        _ => JassLiteral.FourCC(id),
    };

    /// <summary>
    /// Writes the choice of a random unit's, building's or item's type into <paramref name="variable"/>; <paramref name="any"/>
    /// gives the one of any type. A thing without a choice, as one that got its type from another, is any of all.
    /// </summary>
    public static void Choose(
        IndentedTextWriter writer, PlacedFiles files, string variable, RandomUnitData? random, Func<RandomUnitAny, string> any)
    {
        switch (random ?? new RandomUnitAny { Level = -1 })
        {
            case RandomUnitAny all:
                writer.WriteSet(variable, any(all));
                break;

            case RandomUnitGlobalTable group:
                writer.WriteSet(variable, RandomGroupsPart.PositionOf(files, group));
                break;

            case RandomUnitCustomTable own:
                Distribute(writer, own.RandomUnits.Select(each => (Thing(files, each.UnitId), each.Chance)));
                writer.WriteSet(variable, JassExpression.InvokeSpaced("RandomDistChoose"));
                break;
        }
    }

    /// <summary>
    /// The choice of a random item of a class, by its number, and a level; of a level alone in a map that does not sort its
    /// items into classes. World Editor 2.0.4 and later also name the kind of equipment and the tag it can have, any here.
    /// </summary>
    public static string Random(PlacedFiles files, int itemClass, int level)
    {
        var (type, number) = ("ITEM_TYPE_" + Classes[itemClass], JassLiteral.Int(level));
        return !files.Info.MapFlags.HasFlag(MapFlags.UseItemClassificationSystem) ? JassExpression.InvokeSpaced("ChooseRandomItem", number)
            : files.FiltersItems ? JassExpression.InvokeSpaced(
                "ChooseRandomItemExWithFilter", type, number, "EQUIPMENT_TYPE_ANY", "ITEMTAG_TYPE_ANY")
            : JassExpression.InvokeSpaced("ChooseRandomItemEx", type, number);
    }
}
