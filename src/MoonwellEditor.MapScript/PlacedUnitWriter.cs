using System.Globalization;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
using War3Net.Build.Widget;
using War3Net.CodeAnalysis;
using War3Net.CodeAnalysis.Jass;
using War3Net.CodeAnalysis.Jass.Extensions;
using War3Net.Common.Extensions;

namespace MoonwellEditor.MapScript;

/// <summary>The lines that make units, in the body of an owner's function.</summary>
internal sealed class PlacedUnitWriter(IndentedTextWriter writer, PlacedFiles files, IReadOnlySet<string> names)
{
    // The ability of a haunted gold mine.
    private const string HauntedMine = "Abgm";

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

        if (UnitOwner.IsUprooted(unit))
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

    // What is set on a unit once it is made.
    private void Set(UnitData unit, int place, string name)
    {
        SetLifeAndMana(unit, name);

        // A gold mine, as it is, entangled or haunted.
        if (Has(unit, "Agld", "Aegm", HauntedMine))
        {
            writer.WriteCall("SetResourceAmount", name, JassLiteral.Int(unit.GoldAmount));
        }

        SetWaygate(unit, name);
        SetColor(unit, name);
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
            SetDrops(unit, place, name);
        }
    }

    // World Editor leaves a life or mana of 0 to the type, as it does one of -1.
    private void SetLifeAndMana(UnitData unit, string name)
    {
        if (unit.HP > 0)
        {
            writer.WriteSet("life", JassExpression.InvokeSpaced("GetUnitState", name, "UNIT_STATE_LIFE"));
            writer.WriteCall("SetUnitState", name, "UNIT_STATE_LIFE", JassExpression.Multiply(JassLiteral.Real(unit.HP * 0.01f, 2), "life"));
        }

        if (unit.MP > 0)
        {
            writer.WriteCall("SetUnitState", name, "UNIT_STATE_MANA", JassLiteral.Int(unit.MP));
        }
    }

    // Units from old maps have a region without being waygates. In a damaged map two regions can have one number.
    private void SetWaygate(UnitData unit, string name)
    {
        if (unit.WaygateDestinationRegionId != -1 && Has(unit, "Awrp")
            && files.Regions.FirstOrDefault(region => region.CreationNumber == unit.WaygateDestinationRegionId) is { } to)
        {
            var region = TriggerNames.Region(to.Name);
            writer.WriteCall("WaygateSetDestination", name, $"GetRectCenterX({region})", $"GetRectCenterY({region})");
            writer.WriteCall("WaygateActivate", name, JassKeyword.True);
        }
    }

    // A unit's own colour counts only for a type that allows one (a waygate); else its type's colour (a Mercenary Camp's) is set.
    private void SetColor(UnitData unit, string name)
    {
        var type = unit.TypeId.ToRawcode();
        var color = unit.CustomPlayerColorId != -1 && files.Field(type, "utcc") == "1" ? unit.CustomPlayerColorId
            : int.TryParse(files.Field(type, "utco"), CultureInfo.InvariantCulture, out var standard) ? standard : -1;
        if (color != -1)
        {
            writer.WriteCall("SetUnitColor", name, JassExpression.Invoke("ConvertPlayerColor", JassLiteral.Int(color)));
        }
    }

    private void SetDrops(UnitData unit, int place, string name)
    {
        writer.WriteSet("t", JassExpression.InvokeSpaced("CreateTrigger"));
        writer.WriteCall("TriggerRegisterUnitEvent", "t", name, "EVENT_UNIT_DEATH");
        if (files.Info.FormatVersion >= MapInfoFormatVersion.v24)
        {
            writer.WriteCall("TriggerRegisterUnitEvent", "t", name, "EVENT_UNIT_CHANGE_OWNER");
        }

        writer.WriteCall("TriggerAddAction", "t", JassExpression.FunctionRef(ItemDrops.Of(unit, place)));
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
    // is turned on by its own order (Defend) has another to undo that, and one that is only cast has neither. A custom ability
    // always gets what its own field has, whatever it is based on: an empty order for none.
    private string? Order(string ability, bool on) =>
        files.BaseOf(ability) != null ? files.Field(ability, on ? "aoro" : "aorf") ?? ""
        : on ? files.Field(ability, "aoro") ?? (files.Field(ability, "aoru") == null ? null : files.Field(ability, "aord"))
        : files.Field(ability, "aorf");
}
