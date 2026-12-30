using System.Text.RegularExpressions;
using MoonwellEditor.Files;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.MapScript;

/// <summary>
/// The placed units and items: the units' item tables, <c>CreateAllItems</c>, and <c>CreateAllUnits</c> with a function for
/// each owner's buildings and units.
/// </summary>
internal sealed partial class UnitsPart : PlacedPart
{
    /// <summary>How the names of placed units start.</summary>
    public const string UnitKind = "gg_unit_";

    /// <summary>How the names of placed items start.</summary>
    public const string ItemKind = "gg_item_";

    /// <summary>How a name starts when it is a placed unit's or item's; null when it is neither.</summary>
    public static string? KindOf(string name) =>
        name.StartsWith(UnitKind, StringComparison.Ordinal) ? UnitKind : name.StartsWith(ItemKind, StringComparison.Ordinal) ? ItemKind : null;

    /// <summary>A placed unit's or item's name.</summary>
    public static string NameOf(UnitData placed) => placed.IsItem()
        ? TriggerNames.Item(placed.TypeId.ToRawcode(), placed.CreationNumber)
        : TriggerNames.Unit(placed.TypeId.ToRawcode(), placed.CreationNumber);

    public override string Title => Texts.Get("script.part.units");

    public override IReadOnlyList<string> Files => [MapUnits.FileName, MapRegions.FileName, MapInfo.FileName, .. PlacedScript.ObjectFiles];

    protected override IReadOnlyList<Section> Sections => [Section.UnitItemTables, Section.Items, Section.Units];

    protected override IReadOnlyList<string> Calls => ["CreateAllItems", "CreateAllUnits"];

    public override Content Write(PlacedFiles files, IReadOnlySet<string> names)
    {
        var units = files.Units.Select((unit, place) => (Unit: unit, Place: place)).ToList();
        var dropping = units.FindAll(each => each.Unit.IsUnit() && ItemDrops.HasOwn(each.Unit));
        var items = units.FindAll(each => each.Unit.IsItem() && !each.Unit.IsPlayerStartLocation()).ConvertAll(each => each.Unit);

        // An older World Editor wrote CreateAllUnits for a map without units too.
        var made = files.Info.FormatVersion >= MapInfoFormatVersion.v28
            ? units.Exists(each => each.Unit.IsUnit() && !each.Unit.IsPlayerStartLocation())
            : files.Info.FormatVersion >= MapInfoFormatVersion.v15 && files.HasUnits;
        var content = new Content
        {
            Calls = [.. items.Count > 0 ? ["CreateAllItems"] : Array.Empty<string>(), .. made ? ["CreateAllUnits"] : Array.Empty<string>()],
        };
        if (dropping.Count > 0)
        {
            content.With(Section.UnitItemTables, ItemDrops.Functions(files, dropping));
        }

        if (items.Count > 0)
        {
            content.With(Section.Items, ScriptLines.Functions(files, writer =>
            {
                new PlacedItemWriter(writer, files, names).All(items);
                writer.WriteLine();
            }));
        }

        if (made)
        {
            content.With(Section.Units, ScriptLines.Functions(files, writer => new AllUnitsWriter(writer, files, names, units).All()));
        }

        return content;
    }

    public override bool Makes(string name) => KindOf(name) != null;

    // What the game makes of the units comes from the script alone, so a script that does not follow them is always told of.
    public override bool AlwaysFollows(IReadOnlySet<string> changed) => changed.Contains(MapUnits.FileName);

    // World Editor makes a unit or an item into its variable. A script whose part is left as it is gets the variable of one that is named
    // for the first time in a line after that ("set gg_unit_hfoo_0001 = u"), and its other lines stay as they were.
    public override IReadOnlySet<string> NamesIn(Script script, IReadOnlySet<string> set) => set
        .Except(script.Part(Section.Units).Concat(script.Part(Section.Items))
            .Select(line => Afterwards().Match(line))
            .Where(match => match.Success)
            .Select(match => match.Groups["name"].Value))
        .ToHashSet(StringComparer.Ordinal);

    // Without those lines.
    public override Content Cut(Script script)
    {
        var content = base.Cut(script);
        foreach (var section in new[] { Section.Units, Section.Items })
        {
            content.With(section, [.. script.Part(section).Where(line => !Afterwards().IsMatch(line))]);
        }

        return content;
    }

    [GeneratedRegex(@"^\s*(?:set\s+)?(?:(?<name>gg_unit_.{4}_\d{4,})\s*=\s*u|(?<name>gg_item_.{4}_\d{4,})\s*=\s*i)$")]
    private static partial Regex Afterwards();
}
