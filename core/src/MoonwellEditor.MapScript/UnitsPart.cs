using System.Globalization;
using System.Text.RegularExpressions;
using MoonwellEditor.Files;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Build.Widget;
using War3Net.CodeAnalysis;
using War3Net.CodeAnalysis.Jass;
using War3Net.CodeAnalysis.Jass.Extensions;
using War3Net.Common.Extensions;

namespace MoonwellEditor.MapScript;

/// <summary>
/// The placed units and items: the units' item tables, <c>CreateAllItems</c>, and <c>CreateAllUnits</c> with a function for
/// each owner's buildings and units.
/// </summary>
internal sealed partial class UnitsPart : PlacedPart
{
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
            content.With(Section.UnitItemTables, ScriptLines.Functions(files, writer =>
            {
                foreach (var (unit, place) in dropping)
                {
                    ItemDrops.Write(writer, files, ItemDrops.Of(unit, place), unit.ItemTableSets);
                    writer.WriteLine();
                }

                writer.WriteLine();
            }));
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
            content.With(Section.Units, ScriptLines.Functions(files, writer => Owners(writer, files, names, units)));
        }

        return content;
    }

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

    public override bool Makes(string name) => KindOf(name) != null;

    // What the game makes of the units comes from the script alone, so a script that does not follow them is always told of.
    public override bool AlwaysFollows(IReadOnlySet<string> changed) => changed.Contains(MapUnits.FileName);

    // World Editor makes a unit into its variable. The editor before this one set the variable of a unit that a trigger named
    // for the first time in a line after that ("set gg_unit_hfoo_0001 = u"), and left the unit's other lines as they were.
    public override IReadOnlySet<string> NamesIn(Script script, IReadOnlySet<string> set) => set
        .Except(script.Part(Section.Units).Select(line => Afterwards().Match(line)).Where(match => match.Success).Select(match => match.Groups[1].Value))
        .ToHashSet(StringComparer.Ordinal);

    // Without those lines.
    public override Content Cut(Script script)
    {
        var content = base.Cut(script);
        return content.Sections.TryGetValue(Section.Units, out var lines)
            ? content.With(Section.Units, [.. lines.Where(line => !Afterwards().IsMatch(line))])
            : content;
    }

    [GeneratedRegex(@"^\s*(?:set\s+)?(gg_unit_.{4}_\d{4,})\s*=\s*u$")]
    private static partial Regex Afterwards();

    // A building by the game's data with the map's changes.
    private static bool IsBuilding(PlacedFiles files, UnitData unit) =>
        unit.IsRandomBuilding() || files.Field(unit.TypeId.ToRawcode(), "ubdg") == "1";

    // The functions for each player's buildings and units and the neutral ones, those that call them, and CreateAllUnits.
    private static void Owners(
        IndentedTextWriter writer, PlacedFiles files, IReadOnlySet<string> names, List<(UnitData Unit, int Place)> units)
    {
        const string Hostile = "PLAYER_NEUTRAL_AGGRESSIVE";
        const string Passive = "PLAYER_NEUTRAL_PASSIVE";
        var maker = new PlacedUnitWriter(writer, files, names);

        void Function(string name, Action body)
        {
            writer.WriteLine("//===========================================================================");
            writer.WriteFunction(name);
            body();
            writer.EndFunction();
            writer.WriteLine();
        }

        // Writes the function that makes some units, when there are any.
        bool Make(string name, string player, Func<UnitData, bool> which)
        {
            var these = units.FindAll(each => each.Unit.IsUnit() && !each.Unit.IsPlayerStartLocation() && which(each.Unit));
            if (these.Count > 0)
            {
                Function(name, () => maker.All(player, these));
            }

            return these.Count > 0;
        }

        void Call(string name, IEnumerable<string> calls) => Function(name, () =>
        {
            foreach (var call in calls)
            {
                writer.WriteCall(call);
            }
        });

        // The units, or the buildings, of an owner.
        Func<UnitData, bool> Of(int owner, bool buildings) =>
            unit => PlacedUnitWriter.OwnerOf(unit) == owner && IsBuilding(files, unit) == buildings;

        var (buildings, others) = (new List<string>(), new List<string>());
        for (var player = 0; player < files.Players; player++)
        {
            if (Make($"CreateBuildingsForPlayer{player}", JassLiteral.Int(player), Of(player, buildings: true)))
            {
                buildings.Add($"CreateBuildingsForPlayer{player}");
            }

            if (Make($"CreateUnitsForPlayer{player}", JassLiteral.Int(player), Of(player, buildings: false)))
            {
                others.Add($"CreateUnitsForPlayer{player}");
            }
        }

        var (hostileOwner, passiveOwner) = (files.Players, files.Players + 3);
        var hostileBuildings = Make("CreateNeutralHostileBuildings", Hostile, Of(hostileOwner, buildings: true));
        var hostile = Make("CreateNeutralHostile", Hostile, Of(hostileOwner, buildings: false));
        var passiveBuildings = Make("CreateNeutralPassiveBuildings", Passive, Of(passiveOwner, buildings: true));
        var passive = Make("CreateNeutralPassive", Passive, Of(passiveOwner, buildings: false));

        // World Editor writes these two even with nothing in them.
        Call("CreatePlayerBuildings", buildings);
        Call("CreatePlayerUnits", others);
        Call("CreateAllUnits",
        [
            .. hostileBuildings ? ["CreateNeutralHostileBuildings"] : Array.Empty<string>(),
            .. passiveBuildings ? ["CreateNeutralPassiveBuildings"] : Array.Empty<string>(),
            "CreatePlayerBuildings",
            .. hostile ? ["CreateNeutralHostile"] : Array.Empty<string>(),
            .. passive ? ["CreateNeutralPassive"] : Array.Empty<string>(),
            "CreatePlayerUnits",
        ]);
    }
}

/// <summary>The lines that make units, in the body of an owner's function.</summary>
internal sealed class PlacedUnitWriter(IndentedTextWriter writer, PlacedFiles files, IReadOnlySet<string> names)
{
    // The ability of a haunted gold mine.
    private const string HauntedMine = "Abgm";

    // Is on in the owner's number of a night elf building that was placed uprooted.
    private const int Uprooted = 0x10000;

    /// <summary>The number of the player who owns a unit.</summary>
    public static int OwnerOf(UnitData unit) => unit.OwnerId & ~Uprooted;

    /// <summary>Makes an owner's units, by their creation numbers.</summary>
    public void All(string player, IEnumerable<(UnitData Unit, int Place)> units)
    {
        writer.WriteLocal("player", "p", JassExpression.Invoke("Player", player));
        writer.WriteLocal("unit", "u");
        writer.WriteLocal(JassKeyword.Integer, "unitID");
        writer.WriteLocal("trigger", "t");
        writer.WriteLocal(JassKeyword.Real, "life");
        writer.WriteLine();
        foreach (var (unit, place) in units.OrderBy(each => each.Unit.CreationNumber))
        {
            var name = TriggerNames.Unit(unit.TypeId.ToRawcode(), unit.CreationNumber);
            One(unit, place, names.Contains(name) ? name : "u");
        }
    }

    /// <summary>An angle in degrees, worked out in single precision as World Editor does.</summary>
    public static string Degrees(float radians) => (radians * 57.29578f).ToString("F3", CultureInfo.InvariantCulture);

    private void One(UnitData unit, int place, string name)
    {
        if (unit.IsRandomUnit() || unit.IsRandomBuilding())
        {
            ItemDrops.Choose(writer, files, "unitID", unit.RandomData, any => unit.IsRandomBuilding()
                ? JassExpression.InvokeSpaced("ChooseRandomNPBuilding")
                : JassExpression.InvokeSpaced("ChooseRandomCreep", JassLiteral.Int(any.Level)));
            writer.WriteIf("(unitID != -1)");
            Make(unit, name, "unitID", files.Skins ? "unitID" : null);
            Set(unit, place, name);
            writer.WriteEndIf();
            return;
        }

        // A haunted gold mine has a native of its own, which makes it with its mine.
        var skin = unit.SkinId == 0 ? unit.TypeId : unit.SkinId;
        if (Has(unit, HauntedMine))
        {
            writer.WriteSet(name, JassExpression.InvokeSpaced("CreateBlightedGoldmine", ["p", .. Place(unit)]));
        }
        else
        {
            Make(unit, name, JassLiteral.FourCC(unit.TypeId), files.Skins || skin != unit.TypeId ? JassLiteral.FourCC(skin) : null);
        }

        if ((unit.OwnerId & Uprooted) != 0)
        {
            writer.WriteCall("IssueImmediateOrder", name, JassLiteral.String("unroot"));
        }

        if (unit.HeroLevel > 1)
        {
            writer.WriteCall("SetHeroLevel", name, JassLiteral.Int(unit.HeroLevel), JassKeyword.False);
        }

        Attribute("SetHeroStr", unit.HeroStrength);
        Attribute("SetHeroAgi", unit.HeroAgility);
        Attribute("SetHeroInt", unit.HeroIntelligence);
        Set(unit, place, name);

        void Attribute(string native, int value)
        {
            if (value > 0)
            {
                writer.WriteCall(native, name, JassLiteral.Int(value), JassKeyword.True);
            }
        }
    }

    private void Make(UnitData unit, string name, string type, string? skin)
    {
        string[] args = ["p", type, .. Place(unit), .. skin == null ? Array.Empty<string>() : [skin]];
        writer.WriteSet(name, JassExpression.InvokeSpaced(skin == null ? "CreateUnit" : "BlzCreateUnitWithSkin", args));
    }

    private static string[] Place(UnitData unit) =>
        [JassLiteral.Real(unit.Position.X), JassLiteral.Real(unit.Position.Y), Degrees(unit.Rotation)];

    // Whether a unit's type has one of some abilities, or a custom one based on it.
    private bool Has(UnitData unit, params string[] abilities) => (files.Field(unit.TypeId.ToRawcode(), "uabi") ?? "").Split(',')
        .Any(each => abilities.Contains(files.BaseOf(each) ?? each));

    // What is set on a unit once it is made. World Editor leaves a life or mana of 0 to the type, as it does one of -1.
    private void Set(UnitData unit, int place, string name)
    {
        var type = unit.TypeId.ToRawcode();
        if (unit.HP > 0)
        {
            writer.WriteSet("life", JassExpression.InvokeSpaced("GetUnitState", name, "UNIT_STATE_LIFE"));
            writer.WriteCall("SetUnitState", name, "UNIT_STATE_LIFE", JassExpression.Multiply(JassLiteral.Real(unit.HP * 0.01f, 2), "life"));
        }

        if (unit.MP > 0)
        {
            writer.WriteCall("SetUnitState", name, "UNIT_STATE_MANA", JassLiteral.Int(unit.MP));
        }

        // A gold mine, as it is, entangled or haunted.
        if (Has(unit, "Agld", "Aegm", HauntedMine))
        {
            writer.WriteCall("SetResourceAmount", name, JassLiteral.Int(unit.GoldAmount));
        }

        // Units from old maps have a region without being waygates.
        if (unit.WaygateDestinationRegionId != -1 && Has(unit, "Awrp")
            && files.Regions.SingleOrDefault(region => region.CreationNumber == unit.WaygateDestinationRegionId) is { } to)
        {
            var region = TriggerNames.Region(to.Name);
            writer.WriteCall("WaygateSetDestination", name, $"GetRectCenterX({region})", $"GetRectCenterY({region})");
            writer.WriteCall("WaygateActivate", name, JassKeyword.True);
        }

        // A unit's own colour counts only for a type that allows one (a waygate); else its type's colour (a Mercenary
        // Camp's) is set.
        var color = unit.CustomPlayerColorId != -1 && files.Field(type, "utcc") == "1" ? unit.CustomPlayerColorId
            : int.TryParse(files.Field(type, "utco"), out var standard) ? standard : -1;
        if (color != -1)
        {
            writer.WriteCall("SetUnitColor", name, JassExpression.Invoke("ConvertPlayerColor", JassLiteral.Int(color)));
        }

        if (unit.TargetAcquisition != -1f)
        {
            writer.WriteCall("SetUnitAcquireRange", name, JassLiteral.Real(unit.TargetAcquisition == -2f ? 200f : unit.TargetAcquisition));
        }

        foreach (var ability in unit.AbilityData)
        {
            Ability(ability, name);
        }

        foreach (var item in unit.InventoryData)
        {
            writer.WriteCall("UnitAddItemToSlotById", name, JassLiteral.FourCC(item.ItemId), JassLiteral.Int(item.Slot));
        }

        if (ItemDrops.Any(unit))
        {
            writer.WriteSet("t", JassExpression.InvokeSpaced("CreateTrigger"));
            writer.WriteCall("TriggerRegisterUnitEvent", "t", name, "EVENT_UNIT_DEATH");
            if (files.Info.FormatVersion >= MapInfoFormatVersion.v24)
            {
                writer.WriteCall("TriggerRegisterUnitEvent", "t", name, "EVENT_UNIT_CHANGE_OWNER");
            }

            writer.WriteCall("TriggerAddAction", "t", JassExpression.FunctionRef(ItemDrops.Of(unit, place)));
        }
    }

    private void Ability(ModifiedAbilityData ability, string name)
    {
        var id = ability.AbilityId.ToRawcode();
        if (files.Field(id, "aher") == "1")
        {
            for (var i = 0; i < ability.HeroAbilityLevel; i++)
            {
                writer.WriteCall("SelectHeroSkill", name, JassLiteral.FourCC(ability.AbilityId));
            }

            // One the hero has not learnt takes no order.
            if (ability.HeroAbilityLevel == 0)
            {
                return;
            }
        }

        if (Order(id, ability.IsAutocastActive) is { } order)
        {
            writer.WriteCall("IssueImmediateOrder", name, JassLiteral.String(order));
        }
    }

    // The order for an ability that is on, or off; null for none. An autocast ability has orders to turn it on and off. One that
    // is turned on by its own order (Defend) has another to undo that, and one that is only cast has neither. For a custom
    // ability World Editor looks at the one it is based on, and then writes what its own field has, an empty order for none.
    private string? Order(string ability, bool on) =>
        files.BaseOf(ability) is { } standard ? Order(standard, on: true) == null ? null : files.Field(ability, on ? "aoro" : "aorf") ?? ""
        : on ? files.Field(ability, "aoro") ?? (files.Field(ability, "aoru") == null ? null : files.Field(ability, "aord"))
        : files.Field(ability, "aorf");
}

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
                : int.TryParse(files.Field(id, "itco"), out var standard) ? standard : 0;
            if (color != -1)
            {
                writer.WriteCall(files.ColorsItem, name!, JassExpression.Invoke("ConvertPlayerColor", JassLiteral.Int(color)));
            }
        }
    }
}
