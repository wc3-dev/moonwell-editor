using MoonwellEditor.Files;
using War3Net.Build.Info;
using War3Net.Build.Widget;
using War3Net.CodeAnalysis;
using War3Net.CodeAnalysis.Jass;
using War3Net.CodeAnalysis.Jass.Extensions;

namespace MoonwellEditor.MapScript;

/// <summary>The random groups of <c>war3map.w3i</c>: an array for each, which <c>InitRandomGroups</c> fills.</summary>
internal sealed class RandomGroupsPart : PlacedPart
{
    public override string Title => Texts.Get("script.part.randomGroups");

    public override IReadOnlyList<string> Files => [MapInfo.FileName];

    protected override IReadOnlyList<Section> Sections => [Section.RandomGroups];

    protected override IReadOnlyList<string> Calls => ["InitRandomGroups"];

    protected override string Kind => "gg_rg_";

    /// <summary>What the map's groups have for something that is picked from one.</summary>
    public static string PositionOf(PlacedFiles files, RandomUnitGlobalTable picked)
    {
        var place = files.Info.RandomUnitTables?.FindIndex(table => table.Index == picked.TableId) ?? -1;
        return $"{ArrayOf(place >= 0 ? place : picked.TableId)}[{picked.Column}]";
    }

    public override Content Write(PlacedFiles files, IReadOnlySet<string> names)
    {
        if (files.Info.RandomUnitTables is not { Count: > 0 } groups)
        {
            return new Content();
        }

        return new Content
        {
            // World Editor does not align these.
            Variables = [.. groups.Select((_, place) => files.Lua
                ? $"{ArrayOf(place)} = {JassToLua.NewArray("integer")}"
                : $"    integer array {ArrayOf(place)}")],
            Calls = Calls,
        }.With(Section.RandomGroups, ScriptLines.Functions(files, writer =>
        {
            writer.WriteFunction("InitRandomGroups");
            writer.WriteLocal(JassKeyword.Integer, "curset");
            writer.WriteLine();
            for (var place = 0; place < groups.Count; place++)
            {
                Group(writer, files, groups[place], place);
            }

            writer.EndFunction();
            writer.WriteLine();
        }));
    }

    // World Editor numbers a group by its place in the map's list, not by the group's own number.
    private static string ArrayOf(int place) => $"gg_rg_{place:D3}";

    private static void Group(IndentedTextWriter writer, PlacedFiles files, RandomUnitTable group, int place)
    {
        void Set(int position, string unit) => writer.WriteSet($"{ArrayOf(place)}[{position}]", unit);

        writer.WriteComment($"Group {place} - {ScriptCode.OneLine(group.Name)}");
        ItemDrops.Distribute(writer, group.UnitSets.Select((set, number) => (JassLiteral.Int(number), set.Chance)));
        writer.WriteSet("curset", JassExpression.InvokeSpaced("RandomDistChoose"));
        writer.WriteLine();
        for (var set = 0; set < group.UnitSets.Count; set++)
        {
            if (set == 0)
            {
                writer.WriteIf("(curset == 0)");
            }
            else
            {
                writer.WriteElseIf($"(curset == {set})");
            }

            for (var position = 0; position < group.Types.Count; position++)
            {
                Set(position, ItemDrops.Thing(files, group.UnitSets[set].UnitIds[position]));
            }
        }

        // A group that has no lines yet gives nothing.
        var any = group.UnitSets.Count > 0;
        if (any)
        {
            writer.WriteElse();
        }

        for (var position = 0; position < group.Types.Count; position++)
        {
            Set(position, "-1");
        }

        if (any)
        {
            writer.WriteEndIf();
        }

        writer.WriteLine();
    }
}

/// <summary>The item tables of <c>war3map.w3i</c>, each a function that drops its items.</summary>
internal sealed class ItemTablesPart : PlacedPart
{
    public override string Title => Texts.Get("script.part.itemTables");

    public override IReadOnlyList<string> Files => [MapInfo.FileName];

    protected override IReadOnlyList<Section> Sections => [Section.MapItemTables];

    public override Content Write(PlacedFiles files, IReadOnlySet<string> names)
    {
        if (files.Info.RandomItemTables is not { Count: > 0 } tables)
        {
            return new Content();
        }

        return new Content().With(Section.MapItemTables, ScriptLines.Functions(files, writer =>
        {
            foreach (var table in tables)
            {
                ItemDrops.Write(writer, files, ItemDrops.OfTable(table.Index), table.ItemSets);
                writer.WriteLine();
            }

            writer.WriteLine();
        }));
    }
}
