using System.Numerics;
using MoonwellEditor.MapScript;
using War3Net.Build.Common;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain;

/// <summary>The properties of placed things: all that World Editor's dialogs for them set.</summary>
internal static class Properties
{
    /// <summary>The properties of a thing.</summary>
    public static ThingProperties Of(TerrainState state, int number, WidgetData thing)
    {
        var types = state.Placing;
        var (kind, id) = (types.KindOf(thing), thing.TypeId.ToRawcode());
        var (doodad, unit) = (thing as DoodadData, thing as UnitData);
        var picked = kind is ThingKind.Unit or ThingKind.Item && PlacedThings.RandomName(id) != null;
        return new ThingProperties(
            number,
            kind,
            id,
            state.LooksIn(Files.Game.GraphicsMode.Sd).Find(kind.ObjectKind(), id)?.Name ?? PlacedThings.RandomName(id) ?? id,
            kind switch
            {
                ThingKind.Unit => TriggerNames.Unit(id, thing.CreationNumber),
                ThingKind.Item => TriggerNames.Item(id, thing.CreationNumber),
                ThingKind.Destructable => TriggerNames.Destructable(id, thing.CreationNumber),
                _ => null,
            },
            thing.Position.X,
            thing.Position.Y,
            thing.Position.Z,
            thing.Rotation / ThingEdits.Degree,
            thing.Scale.X,
            thing.Scale.Y,
            thing.Scale.Z,
            thing.Variation,
            types.VariationsOf(kind, id),
            thing.SkinId == 0 ? id : thing.SkinId.ToRawcode(),
            thing.IsFixed(),
            doodad?.Life ?? 100,
            kind is ThingKind.Unit or ThingKind.StartLocation ? unit!.OwnerId : -1,
            Own(unit?.HP),
            Own(unit?.MP),
            unit?.GoldAmount ?? 0,
            unit?.TargetAcquisition ?? -1,
            unit?.HeroLevel ?? 0,
            unit?.HeroStrength ?? 0,
            unit?.HeroAgility ?? 0,
            unit?.HeroIntelligence ?? 0,
            unit?.CustomPlayerColorId ?? -1,
            unit?.WaygateDestinationRegionId ?? -1,
            [.. (unit?.InventoryData ?? []).Select(held => new HeldItem(held.Slot, held.ItemId.ToRawcode()))],
            [
                .. (unit?.AbilityData ?? [])
                    .Select(held => new HeldAbility(held.AbilityId.ToRawcode(), held.IsAutocastActive, held.HeroAbilityLevel)),
            ],
            thing.MapItemTableId,
            Chances.Of(thing.ItemTableSets),
            picked ? Chances.Of(unit!.RandomData) : null);
    }

    /// <summary>Gives things other properties.</summary>
    public static void Set(TerrainEdit edit, SetPropertiesArgs args) => ThingEdits.Each(edit, args.Numbers, thing =>
    {
        var values = args.Values;
        var types = edit.State.Placing;
        var (kind, id) = (types.KindOf(thing), thing.TypeId.ToRawcode());
        thing.Rotation = values.Facing is { } facing ? Arrangements.Turned(facing * ThingEdits.Degree) : thing.Rotation;
        if (values.X != null || values.Y != null)
        {
            thing.Position = ThingEdits.Stood(
                edit, thing, new Vector2(values.X ?? thing.Position.X, values.Y ?? thing.Position.Y));
        }

        thing.SkinId = values.Skin is { } skin ? Chances.IdOf(skin.Length == 0 ? id : skin) : thing.SkinId;
        SetDrops(thing, values);
        if (thing is DoodadData doodad)
        {
            Set(edit, doodad, values, types.VariationsOf(kind, id));
        }
        else if (thing is UnitData unit)
        {
            Set(edit, unit, values, kind);
        }
    });

    // A unit's life or mana, or -1 for its type's: World Editor makes a unit with 0 as one with its type's, too.
    private static int Own(int? value) => value is > 0 ? value.Value : -1;

    // A table of the map's takes the place of the thing's own drops, and the other way round.
    private static void SetDrops(WidgetData thing, ThingValues values)
    {
        var dropped = thing.Drops();
        if (values.DropTable is { } table)
        {
            thing.MapItemTableId = Math.Max(table, -1);
            if (table >= 0)
            {
                thing.ItemTableSets.Clear();
            }
        }

        if (values.Drops is { } drops)
        {
            thing.ItemTableSets.Clear();
            thing.ItemTableSets.AddRange(Chances.SetsOf(drops));
            thing.MapItemTableId = thing.ItemTableSets.Count > 0 ? -1 : thing.MapItemTableId;
        }

        if (dropped != thing.Drops())
        {
            Mark(thing);
        }
    }

    /// <summary>
    /// Marks a destructable as the script's to make when it drops items, and as the game's when it does not. Which ones the
    /// triggers name is seen to by the save, in a map whose script the editor writes.
    /// </summary>
    public static void Mark(WidgetData thing)
    {
        if (thing is DoodadData doodad)
        {
            ScriptMade.Set(doodad, thing.Drops());
        }
    }

    private static void Set(TerrainEdit edit, DoodadData doodad, ThingValues values, int variations)
    {
        doodad.Scale = ThingEdits.Sized(
            new Vector3(values.ScaleX ?? doodad.Scale.X, values.ScaleY ?? doodad.Scale.Y, values.ScaleZ ?? doodad.Scale.Z));
        doodad.Variation = values.Variation is { } variation ? Math.Clamp(variation, 0, variations - 1) : doodad.Variation;
        doodad.Life = (byte)Math.Clamp(values.Life ?? doodad.Life, 0, byte.MaxValue);
        var stays = values.FixedHeight ?? (values.Z != null || doodad.IsFixed());
        doodad.State = stays ? doodad.State | DoodadState.WithZ : doodad.State & ~DoodadState.WithZ;
        if (values.Z is { } height && stays)
        {
            doodad.Position = doodad.Position with { Z = height };
        }
        else if (values.FixedHeight == false)
        {
            doodad.Position = doodad.Position with { Z = edit.GroundAt(doodad.Position.X, doodad.Position.Y) };
        }
    }

    private static void Set(TerrainEdit edit, UnitData unit, ThingValues values, ThingKind kind)
    {
        if (values.Owner is { } owner && owner != unit.OwnerId && ThingEdits.MayOwn(edit, unit, owner))
        {
            unit.OwnerId = owner;
        }

        if (kind == ThingKind.StartLocation)
        {
            return;
        }

        if (values.Random is { } random && PlacedThings.RandomName(unit.TypeId.ToRawcode()) != null)
        {
            unit.RandomData = Chances.DataOf(random);
        }

        if (kind == ThingKind.Item)
        {
            return;
        }

        unit.HP = values.Health is { } health ? Own(health) : unit.HP;
        unit.MP = values.Mana is { } mana ? Own(mana) : unit.MP;
        unit.GoldAmount = Math.Max(values.Gold ?? unit.GoldAmount, 0);
        unit.TargetAcquisition = values.Acquisition ?? unit.TargetAcquisition;
        unit.HeroLevel = values.Level is { } level ? Math.Max(level, 1) : unit.HeroLevel;
        unit.HeroStrength = Math.Max(values.Strength ?? unit.HeroStrength, 0);
        unit.HeroAgility = Math.Max(values.Agility ?? unit.HeroAgility, 0);
        unit.HeroIntelligence = Math.Max(values.Intelligence ?? unit.HeroIntelligence, 0);
        unit.CustomPlayerColorId = Math.Max(values.Color ?? unit.CustomPlayerColorId, -1);
        unit.WaygateDestinationRegionId = Math.Max(values.Waygate ?? unit.WaygateDestinationRegionId, -1);
        if (values.Items is { } items)
        {
            unit.InventoryData.Clear();
            unit.InventoryData.AddRange(items
                .Where(item => item.Id.Length > 0 && item.Slot >= 0 && item.Slot < ThingRules.ItemSlots).OrderBy(item => item.Slot)
                .Select(item => new InventoryItemData { Slot = item.Slot, ItemId = Chances.IdOf(item.Id) }));
        }

        if (values.Abilities is { } abilities)
        {
            unit.AbilityData.Clear();
            unit.AbilityData.AddRange(abilities.Select(ability => new ModifiedAbilityData
            {
                AbilityId = Chances.IdOf(ability.Id),
                IsAutocastActive = ability.Autocast,
                HeroAbilityLevel = Math.Max(ability.Level, 1),
            }));
        }
    }
}
