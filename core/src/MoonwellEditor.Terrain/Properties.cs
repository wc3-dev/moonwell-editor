using System.Numerics;
using MoonwellEditor.Bridge;
using MoonwellEditor.MapScript;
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
            Number: number,
            Kind: kind,
            TypeId: id,
            Name: state.LooksIn(Files.Game.GraphicsMode.Sd).Find(kind.ObjectKind(), id)?.Name ?? PlacedThings.RandomName(id) ?? id,
            Ref: types.ScriptNameOf(thing),
            X: thing.Position.X,
            Y: thing.Position.Y,
            Z: thing.Position.Z,
            Facing: Arrangements.Turned(thing.Rotation) / ThingEdits.Degree,
            ScaleX: thing.Scale.X,
            ScaleY: thing.Scale.Y,
            ScaleZ: thing.Scale.Z,
            Variation: thing.Variation,
            Variations: types.VariationsOf(kind, id),
            Skin: thing.SkinId == 0 ? id : thing.SkinId.ToRawcode(),
            FixedHeight: thing.IsFixed(),
            Life: doodad?.Life ?? 100,
            Owner: kind is ThingKind.Unit or ThingKind.StartLocation ? UnitOwner.Of(unit!) : -1,
            Health: Own(unit?.HP),
            Mana: Own(unit?.MP),
            Gold: unit?.GoldAmount ?? 0,
            Acquisition: unit?.TargetAcquisition ?? -1,
            Level: unit?.HeroLevel ?? 0,
            Strength: unit?.HeroStrength ?? 0,
            Agility: unit?.HeroAgility ?? 0,
            Intelligence: unit?.HeroIntelligence ?? 0,
            Color: unit?.CustomPlayerColorId ?? -1,
            Waygate: unit?.WaygateDestinationRegionId ?? -1,
            Items: [.. (unit?.InventoryData ?? []).Select(held => new HeldItem(held.Slot, held.ItemId.ToRawcode()))],
            Abilities:
            [
                .. (unit?.AbilityData ?? [])
                    .Select(held => new HeldAbility(held.AbilityId.ToRawcode(), held.IsAutocastActive, held.HeroAbilityLevel)),
            ],
            DropTable: thing.MapItemTableId,
            Drops: Chances.Of(thing.ItemTableSets),
            Random: picked ? Chances.Of(unit!.RandomData) : null);
    }

    /// <summary>Gives things other properties, each those that it has (<see cref="ThingTypes.ValuesOf"/>).</summary>
    /// <exception cref="RefusedException">
    /// <see cref="TerrainError.NoType"/>: the map has no such item table or random group, that holds nothing of the kind, or something is
    /// no id;
    /// <see cref="TerrainError.TerrainFile"/>: a thing's file has no room for a skin.
    /// </exception>
    public static void Set(TerrainEdit edit, SetPropertiesArgs args)
    {
        var tables = MapTables.Of(edit.State.Info);
        if (args.Values.DropTable is >= 0 and var table && !tables.Has(table))
        {
            throw new RefusedException(TerrainError.NoType, Files.Texts.Get("terrain.noTable", ("number", table)));
        }

        if (args.Values.Random is { From: PickFrom.Group } pick
            && args.Numbers.Any(number => !tables.Has(pick.Group, pick.Position, edit.Thing(number))))
        {
            throw MapTables.NoGroup(pick.Group, pick.Position);
        }

        ThingEdits.Each(edit, args.Numbers, thing => Set(edit, thing, args.Values));
    }

    // A unit's life or mana, or -1 for its type's: World Editor makes a unit with 0 as one with its type's, too.
    private static int Own(int? value) => value is > 0 ? value.Value : -1;

    // Those of some values that a thing has.
    private static ThingValues Of(ThingValues values, IReadOnlySet<ThingValue> has)
    {
        return values with
        {
            Z = Only(ThingValue.Z, values.Z),
            Facing = Only(ThingValue.Facing, values.Facing),
            ScaleX = Only(ThingValue.ScaleX, values.ScaleX),
            ScaleY = Only(ThingValue.ScaleY, values.ScaleY),
            ScaleZ = Only(ThingValue.ScaleZ, values.ScaleZ),
            Variation = Only(ThingValue.Variation, values.Variation),
            FixedHeight = Only(ThingValue.FixedHeight, values.FixedHeight),
            Life = Only(ThingValue.Life, values.Life),
            Owner = Only(ThingValue.Owner, values.Owner),
            Health = Only(ThingValue.Health, values.Health),
            Mana = Only(ThingValue.Mana, values.Mana),
            Gold = Only(ThingValue.Gold, values.Gold),
            Acquisition = Only(ThingValue.Acquisition, values.Acquisition),
            Level = Only(ThingValue.Level, values.Level),
            Strength = Only(ThingValue.Strength, values.Strength),
            Agility = Only(ThingValue.Agility, values.Agility),
            Intelligence = Only(ThingValue.Intelligence, values.Intelligence),
            Color = Only(ThingValue.Color, values.Color),
            Waygate = Only(ThingValue.Waygate, values.Waygate),
            Items = Only(ThingValue.Items, values.Items),
            Abilities = Only(ThingValue.Abilities, values.Abilities),
            Random = Only(ThingValue.Random, values.Random),

            // Anything can lose what it drops, as an earlier version gave some to a doodad.
            DropTable = values.DropTable < 0 ? values.DropTable : Only(ThingValue.Drops, values.DropTable),
            Drops = values.Drops is [] ? values.Drops : Only(ThingValue.Drops, values.Drops),
        };

        T? Only<T>(ThingValue value, T? asked) => has.Contains(value) ? asked : default;
    }

    private static void Set(TerrainEdit edit, WidgetData thing, ThingValues asked)
    {
        var types = edit.State.Placing;
        var (kind, id) = (types.KindOf(thing), thing.TypeId.ToRawcode());
        var values = Of(asked, types.ValuesOf(thing));
        if (values.Facing is { } facing)
        {
            ThingEdits.Face(edit, thing, () => thing.Rotation = Arrangements.Turned(facing * ThingEdits.Degree));
        }

        if (values.X != null || values.Y != null)
        {
            var at = types.PlaceOf(thing);
            thing.Position = ThingEdits.Stood(edit, thing, new Vector2(values.X ?? at.X, values.Y ?? at.Y));
        }

        if (values.Skin is { } skin)
        {
            thing.SkinId = Chances.IdOf(skin.Length == 0 ? id : skin);
            if (thing.SkinId != thing.TypeId && !edit.State.KeepsSkin(thing))
            {
                throw new RefusedException(TerrainError.TerrainFile, Files.Texts.Get("terrain.noSkins"));
            }
        }

        SetDrops(thing, values);
        if (thing is DoodadData doodad)
        {
            Set(edit, doodad, values, types.VariationsOf(kind, id));
        }
        else if (thing is UnitData unit)
        {
            Set(edit, unit, values, kind, types);
        }
    }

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

    /// <summary>
    /// Puts right the doodads that an earlier version of the editor gave items to drop, as it did to those selected with a tree.
    /// It marked them as the script's to make too, which cannot make a doodad, so they were missing in the game. One of a type
    /// that neither the map nor the game has can be a destructable, and stays as it is.
    /// </summary>
    /// <returns>Whether there were any.</returns>
    public static bool Mend(TerrainState state, Func<bool> canWrite)
    {
        var wrong = state.Things.All.Values.OfType<DoodadData>()
            .Where(each => ScriptMade.Is(each) && each.Drops() && state.Placing.IsDoodad(each)).ToList();
        if (wrong.Count == 0 || !canWrite())
        {
            return false;
        }

        foreach (var doodad in wrong)
        {
            doodad.MapItemTableId = -1;
            doodad.ItemTableSets.Clear();
            Mark(doodad);
        }

        return true;
    }

    private static void Set(TerrainEdit edit, DoodadData doodad, ThingValues values, int variations)
    {
        var types = edit.State.Placing;
        float Sized(float? asked, float now) => asked is { } scale ? types.Sized(doodad, scale) : now;
        doodad.Scale = new Vector3(
            Sized(values.ScaleX, doodad.Scale.X), Sized(values.ScaleY, doodad.Scale.Y), Sized(values.ScaleZ, doodad.Scale.Z));
        doodad.Variation = values.Variation is { } variation ? Math.Clamp(variation, 0, variations - 1) : doodad.Variation;
        doodad.Life = (byte)Math.Clamp(values.Life ?? doodad.Life, 0, byte.MaxValue);
        var stays = values.FixedHeight ?? (values.Z != null || doodad.IsFixed());
        var height = values.Z ?? ThingEdits.HeightOf(edit, doodad);
        doodad.State = stays ? doodad.State | DoodadState.WithZ : doodad.State & ~DoodadState.WithZ;
        if (stays)
        {
            doodad.Position = doodad.Position with { Z = height };
        }
        else if (values.FixedHeight == false)
        {
            doodad.Position = doodad.Position with { Z = edit.GroundAt(doodad.Position.X, doodad.Position.Y) };
        }
    }

    private static void Set(TerrainEdit edit, UnitData unit, ThingValues values, ThingKind kind, ThingTypes types)
    {
        if (values.Owner is { } owner && owner != UnitOwner.Of(unit) && ThingEdits.MayOwn(edit, unit, owner))
        {
            UnitOwner.Give(unit, owner);
        }

        if (values.Random is { } random)
        {
            unit.RandomData = Chances.DataOf(random);
        }

        if (kind == ThingKind.Unit)
        {
            Set(unit, values, types);
        }
    }

    private static void Set(UnitData unit, ThingValues values, ThingTypes types)
    {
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
            unit.AbilityData.AddRange(abilities.Where(ability => ability.Id.Length > 0).Select(ability => new ModifiedAbilityData
            {
                AbilityId = Chances.IdOf(ability.Id),
                IsAutocastActive = ability.Autocast,
                HeroAbilityLevel = Math.Clamp(ability.Level, 0, types.LevelsOf(ability.Id)),
            }));
        }
    }
}
