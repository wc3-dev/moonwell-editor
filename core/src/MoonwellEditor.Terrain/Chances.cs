using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using War3Net.Build.Common;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain;

/// <summary>What is picked by chance, in the map's files and for the page.</summary>
internal static class Chances
{
    private const int IdLength = 4;

    // The number of any class, in the names of the random items that are dropped (YYI1) and for the page.
    private const int AnyClass = 8;

    // The highest level that the file of placed units and items can hold, in three bytes.
    private const int MostLevel = (1 << 23) - 1;

    /// <summary>The number of a type's id in the map's files; 0 for an empty one, which is none.</summary>
    /// <exception cref="RefusedException"><see cref="TerrainError.NoType"/>: it is not an id.</exception>
    public static int IdOf(string id) => id.Length switch
    {
        0 => 0,
        IdLength => id.FromRawcode(),
        _ => throw new RefusedException(TerrainError.NoType, Texts.Get("terrain.noType", ("id", id))),
    };

    /// <summary>The id of a number in the map's files; empty for 0.</summary>
    public static string IdOf(int id) => id == 0 ? "" : id.ToRawcode();

    /// <summary>The drops of a thing or of one of the map's item tables.</summary>
    public static IReadOnlyList<DropSet> Of(IEnumerable<RandomItemSet> sets) =>
        [.. sets.Select(set => new DropSet([.. set.Items.Select(item => new Chance(IdOf(item.ItemId), item.Chance))]))];

    /// <summary>The same as the map's files have them; a set with nothing in it is none.</summary>
    public static IEnumerable<RandomItemSet> SetsOf(IEnumerable<DropSet> drops) => drops.Where(drop => drop.Items.Count > 0).Select(drop =>
    {
        var set = new RandomItemSet();
        set.Items.AddRange(drop.Items.Select(item => new RandomItemSetItem { ItemId = IdOf(item.Id), Chance = Percent(item.Percent) }));
        return set;
    });

    /// <summary>What a unit or item picked by chance turns into; any of all when its file does not say.</summary>
    public static RandomPick Of(RandomUnitData? data) => data switch
    {
        RandomUnitGlobalTable group => new RandomPick(PickFrom.Group, -1, AnyClass, group.TableId, group.Column, []),
        RandomUnitCustomTable own => new RandomPick(
            PickFrom.List, -1, AnyClass, 0, 0, [.. own.RandomUnits.Select(unit => new Chance(IdOf(unit.UnitId), unit.Chance))]),
        RandomUnitAny any => new RandomPick(PickFrom.Any, any.Level, any.Class == ItemClass.Any ? AnyClass : (int)any.Class - 1, 0, 0, []),
        _ => new RandomPick(PickFrom.Any, -1, AnyClass, 0, 0, []),
    };

    /// <summary>The same as the map's files have it.</summary>
    /// <exception cref="RefusedException"><see cref="TerrainError.NoType"/>: a class or an id that cannot be stored.</exception>
    public static RandomUnitData DataOf(RandomPick pick)
    {
        switch (pick.From)
        {
            case PickFrom.Group:
                return new RandomUnitGlobalTable { TableId = pick.Group, Column = pick.Position };
            case PickFrom.List:
                var own = new RandomUnitCustomTable();
                own.RandomUnits.AddRange(
                    pick.List.Select(each => new RandomUnitTableUnit { UnitId = IdOf(each.Id), Chance = Percent(each.Percent) }));
                return own;
            default:
                return new RandomUnitAny { Level = Math.Clamp(pick.Level, -1, MostLevel), Class = Stored(pick.Class) };
        }
    }

    // A placed item's class has one more in the file than in the names of the random items that are dropped, and 0 is any.
    private static ItemClass Stored(int number)
    {
        var stored = number == AnyClass ? ItemClass.Any : (ItemClass)(number + 1);
        return Enum.IsDefined(stored) ? stored : throw new RefusedException(TerrainError.NoType, Texts.Get("terrain.noType", ("id", $"{number}")));
    }

    /// <summary>A chance in percent.</summary>
    public static int Percent(int chance) => Math.Clamp(chance, 0, 100);
}
