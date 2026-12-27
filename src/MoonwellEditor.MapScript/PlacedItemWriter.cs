using System.Globalization;
using War3Net.Build.Extensions;
using War3Net.Build.Widget;
using War3Net.CodeAnalysis;
using War3Net.CodeAnalysis.Jass;
using War3Net.CodeAnalysis.Jass.Extensions;
using War3Net.Common.Extensions;

namespace MoonwellEditor.MapScript;

/// <summary>The lines of <c>CreateAllItems</c>.</summary>
internal sealed class PlacedItemWriter(IndentedTextWriter writer, PlacedFiles files, IReadOnlySet<string> names)
{
    /// <summary>Writes the function, with the items by type in the order of World Editor's sort.</summary>
    public void All(IReadOnlyList<UnitData> placed)
    {
        // World Editor 3.0 and later set an item's colour; earlier ones keep no variable for it.
        writer.WriteFunction("CreateAllItems");
        writer.WriteLocal(JassKeyword.Integer, "itemID");
        if (files.Editor3)
        {
            writer.WriteLocal("item", "i");
        }

        writer.WriteLine();
        var items = placed.ToArray();
        CrtSort.Sort(items, (a, b) => string.CompareOrdinal(a.TypeId.ToRawcode(), b.TypeId.ToRawcode()));
        foreach (var item in items)
        {
            var name = TriggerNames.Item(item.TypeId.ToRawcode(), item.CreationNumber);
            One(item, names.Contains(name) ? name : files.Editor3 ? "i" : null);
        }

        writer.EndFunction();
    }

    // Name is the variable the item is made into; null for none.
    private void One(UnitData item, string? name)
    {
        void Make(string native, params string[] args)
        {
            if (name == null)
            {
                writer.WriteCall(native, args);
            }
            else
            {
                writer.WriteSet(name, JassExpression.InvokeSpaced(native, args));
            }
        }

        var (x, y) = (JassLiteral.Real(item.Position.X), JassLiteral.Real(item.Position.Y));
        if (item.IsRandomItem())
        {
            ItemDrops.Choose(writer, files, "itemID", item.RandomData, any => ItemDrops.Random(files, (int)any.Class, any.Level));
            writer.WriteIf("(itemID != -1)");
            if (files.Skins)
            {
                Make("BlzCreateItemWithSkin", "itemID", x, y, "itemID");
            }
            else
            {
                Make("CreateItem", "itemID", x, y);
            }

            writer.WriteEndIf();
            return;
        }

        var (type, skin) = (JassLiteral.FourCC(item.TypeId), JassLiteral.FourCC(item.SkinId == 0 ? item.TypeId : item.SkinId));
        if (files.Skins || skin != type)
        {
            Make("BlzCreateItemWithSkin", type, x, y, skin);
        }
        else
        {
            Make("CreateItem", type, x, y);
        }

        if (files.Editor3)
        {
            // As a unit's (above), but 0 where the map's tables have no colour for items, as The Frozen Throne's.
            var id = item.TypeId.ToRawcode();
            var color = item.CustomPlayerColorId != -1 && files.Field(id, "itcc") == "1" ? item.CustomPlayerColorId
                : int.TryParse(files.Field(id, "itco"), CultureInfo.InvariantCulture, out var standard) ? standard : 0;
            if (color != -1)
            {
                writer.WriteCall(files.ColorsItem, name!, JassExpression.Invoke("ConvertPlayerColor", JassLiteral.Int(color)));
            }
        }
    }
}
