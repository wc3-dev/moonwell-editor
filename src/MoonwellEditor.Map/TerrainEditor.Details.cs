using System.Numerics;
using MoonwellEditor.Files;
using MoonwellEditor.Model;
using War3Net.Build.Common;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Map;

/// <summary>An item or unit type and how likely it is.</summary>
/// <param name="Id">The type's id; a random item's (<c>YkI1</c>) picks one of its level by chance. Empty for none.</param>
/// <param name="Percent">Its chance, in percent.</param>
public sealed record Chance(string Id, int Percent);

/// <summary>One set of a drop table: the game drops one of its items.</summary>
/// <param name="Items">The items and their chances.</param>
public sealed record DropSet(IReadOnlyList<Chance> Items);

/// <summary>An item a placed unit carries.</summary>
/// <param name="Slot">Its slot, 0 to 5.</param>
/// <param name="Id">The item type's id.</param>
public sealed record HeldItem(int Slot, string Id);

/// <summary>An ability a placed unit has other than its type does.</summary>
/// <param name="Id">The ability's id.</param>
/// <param name="Autocast">Whether its autocast is on.</param>
/// <param name="Level">Its level, for a hero's.</param>
public sealed record HeldAbility(string Id, bool Autocast, int Level);

/// <summary>What a random unit, building or item turns into when the game starts.</summary>
/// <param name="Mode"><c>Any</c> of a level, one from a <c>Group</c> of the map's, or one of its own <c>List</c>.</param>
/// <param name="Level">Any: the level; -1 for every level.</param>
/// <param name="Class">Any, for an item: its class's number, 8 for every class.</param>
/// <param name="Group">Group: the random group's number.</param>
/// <param name="Position">Group: which of the group's positions, from 0.</param>
/// <param name="List">List: the types and their chances.</param>
public sealed record RandomPick(
    string Mode, int Level, int Class, int Group, int Position, IReadOnlyList<Chance> List);

/// <summary>Everything World Editor's properties of a placed thing show.</summary>
/// <param name="Number">Its number.</param>
/// <param name="Kind">What it is.</param>
/// <param name="TypeId">Its type's id.</param>
/// <param name="Name">Its type's name.</param>
/// <param name="Ref">The name triggers use for it; null for a doodad and a start location.</param>
/// <param name="X">Where it stands.</param>
/// <param name="Y">Where it stands.</param>
/// <param name="Z">How high its file has it.</param>
/// <param name="Facing">Its facing, in degrees counter-clockwise from east.</param>
/// <param name="ScaleX">A doodad's or destructable's scale along x.</param>
/// <param name="ScaleY">Its scale along y.</param>
/// <param name="ScaleZ">Its scale along z.</param>
/// <param name="Variation">Its variation, from 0.</param>
/// <param name="Variations">How many variations its type has.</param>
/// <param name="Skin">The type whose looks it has.</param>
/// <param name="FixedHeight">Whether a doodad keeps its height when the ground moves.</param>
/// <param name="Life">A destructable's life, in percent.</param>
/// <param name="Owner">A unit's player.</param>
/// <param name="Health">A unit's life in percent; -1 for its type's.</param>
/// <param name="Mana">A unit's mana; -1 for its type's.</param>
/// <param name="Gold">A gold mine's gold.</param>
/// <param name="Acquisition">How far a unit sees enemies to fight: -1 as its type, -2 as a camp, else a distance.</param>
/// <param name="Level">A hero's level.</param>
/// <param name="Strength">A hero's strength; 0 for its type's.</param>
/// <param name="Agility">A hero's agility; 0 for its type's.</param>
/// <param name="Intelligence">A hero's intelligence; 0 for its type's.</param>
/// <param name="Color">The player whose colour a unit has; -1 for its owner's.</param>
/// <param name="Waygate">The creation number of the region a waygate leads to; -1 for none.</param>
/// <param name="Items">What a unit carries.</param>
/// <param name="Abilities">The abilities a unit has other than its type does.</param>
/// <param name="DropTable">The number of the map's item table it drops from; -1 for its own <paramref name="Drops"/>.</param>
/// <param name="Drops">Its own drops, one item of each set.</param>
/// <param name="Random">What a random unit, building or item turns into; null for any other.</param>
public sealed record ThingDetails(
    int Number,
    ThingKind Kind,
    string TypeId,
    string Name,
    string? Ref,
    float X,
    float Y,
    float Z,
    float Facing,
    float ScaleX,
    float ScaleY,
    float ScaleZ,
    int Variation,
    int Variations,
    string Skin,
    bool FixedHeight,
    int Life,
    int Owner,
    int Health,
    int Mana,
    int Gold,
    float Acquisition,
    int Level,
    int Strength,
    int Agility,
    int Intelligence,
    int Color,
    int Waygate,
    IReadOnlyList<HeldItem> Items,
    IReadOnlyList<HeldAbility> Abilities,
    int DropTable,
    IReadOnlyList<DropSet> Drops,
    RandomPick? Random);

/// <summary>What to change of placed things, as <see cref="ThingDetails"/> has them; null leaves a value as it is.</summary>
/// <param name="X">Where it stands.</param>
/// <param name="Y">Where it stands.</param>
/// <param name="Z">How high a doodad or destructable stands; it keeps that height from then on.</param>
/// <param name="Facing">Its facing, in degrees.</param>
/// <param name="ScaleX">Its scale along x.</param>
/// <param name="ScaleY">Its scale along y.</param>
/// <param name="ScaleZ">Its scale along z.</param>
/// <param name="Variation">Its variation.</param>
/// <param name="Skin">The type whose looks it has.</param>
/// <param name="FixedHeight">Whether it keeps its height; false puts it on the ground.</param>
/// <param name="Life">A destructable's life, in percent.</param>
/// <param name="Owner">A unit's player.</param>
/// <param name="Health">A unit's life, in percent.</param>
/// <param name="Mana">A unit's mana.</param>
/// <param name="Gold">A gold mine's gold.</param>
/// <param name="Acquisition">How far a unit sees enemies to fight.</param>
/// <param name="Level">A hero's level.</param>
/// <param name="Strength">A hero's strength.</param>
/// <param name="Agility">A hero's agility.</param>
/// <param name="Intelligence">A hero's intelligence.</param>
/// <param name="Color">The player whose colour a unit has.</param>
/// <param name="Waygate">The creation number of the region a waygate leads to.</param>
/// <param name="Items">What a unit carries.</param>
/// <param name="Abilities">The abilities a unit has other than its type does.</param>
/// <param name="DropTable">The number of the map's item table it drops from.</param>
/// <param name="Drops">Its own drops.</param>
/// <param name="Random">What a random unit, building or item turns into.</param>
public sealed record ThingEdit(
    float? X = null,
    float? Y = null,
    float? Z = null,
    float? Facing = null,
    float? ScaleX = null,
    float? ScaleY = null,
    float? ScaleZ = null,
    int? Variation = null,
    string? Skin = null,
    bool? FixedHeight = null,
    int? Life = null,
    int? Owner = null,
    int? Health = null,
    int? Mana = null,
    int? Gold = null,
    float? Acquisition = null,
    int? Level = null,
    int? Strength = null,
    int? Agility = null,
    int? Intelligence = null,
    int? Color = null,
    int? Waygate = null,
    IReadOnlyList<HeldItem>? Items = null,
    IReadOnlyList<HeldAbility>? Abilities = null,
    int? DropTable = null,
    IReadOnlyList<DropSet>? Drops = null,
    RandomPick? Random = null);

/// <summary>The properties of placed things: all that World Editor's dialogs for units, items, doodads and destructables set.</summary>
public sealed partial class TerrainEditor
{
    private const string RandomUnit = "uDNR";
    private const string RandomBuilding = "bDNR";
    private const string RandomItem = "iDNR";
    private const float ToDegrees = 180f / MathF.PI;

    /// <summary>The properties of thing <paramref name="number"/>.</summary>
    /// <exception cref="ArgumentException">There is no such thing.</exception>
    public ThingDetails Details(int number)
    {
        var thing = WidgetOf(number);
        var doodad = thing as DoodadData;
        var unit = thing as UnitData;
        var (kind, id) = (KindOf(thing), thing.TypeId.ToRawcode());
        return new ThingDetails(
            number,
            Enum.Parse<ThingKind>(kind.ToString()),
            id,
            ViewOf(kind, id)?.Name ?? Placed.RandomName(id) ?? id,
            kind switch
            {
                PlaceKind.Unit => TriggerNames.Unit(id, thing.CreationNumber),
                PlaceKind.Item => TriggerNames.Item(id, thing.CreationNumber),
                PlaceKind.Destructable => TriggerNames.Destructable(id, thing.CreationNumber),
                _ => null,
            },
            thing.Position.X,
            thing.Position.Y,
            thing.Position.Z,
            thing.Rotation * ToDegrees,
            thing.Scale.X,
            thing.Scale.Y,
            thing.Scale.Z,
            thing.Variation,
            doodad == null ? 1 : Variations(kind, id),
            thing.SkinId == 0 ? id : thing.SkinId.ToRawcode(),
            IsFixed(thing),
            doodad?.Life ?? 100,
            unit?.OwnerId ?? -1,
            unit?.HP ?? -1,
            unit?.MP ?? -1,
            unit?.GoldAmount ?? 0,
            unit?.TargetAcquisition ?? -1,
            unit?.HeroLevel ?? 0,
            unit?.HeroStrength ?? 0,
            unit?.HeroAgility ?? 0,
            unit?.HeroIntelligence ?? 0,
            unit?.CustomPlayerColorId ?? -1,
            unit?.WaygateDestinationRegionId ?? -1,
            (unit?.InventoryData ?? []).Select(held => new HeldItem(held.Slot, held.ItemId.ToRawcode())).ToList(),
            (unit?.AbilityData ?? [])
                .Select(held => new HeldAbility(held.AbilityId.ToRawcode(), held.IsAutocastActive, held.HeroAbilityLevel)).ToList(),
            thing.MapItemTableId,
            DropsOf(thing.ItemTableSets),
            unit != null && IsRandom(kind, id) ? PickOf(unit.RandomData) : null);
    }

    /// <summary>
    /// Changes the properties of things as one undo step; what an edit names that a thing's kind does not have is left out.
    /// </summary>
    /// <exception cref="ArgumentException">There is no such thing, or an id is not four letters.</exception>
    public IReadOnlyList<int> Edit(IReadOnlyList<int> numbers, ThingEdit edit)
    {
        EndStroke();
        var ground = TerrainGrid.From(_terrain, _waterLevel);
        var things = numbers.Select(WidgetOf).ToList();
        var taken = _units?.Units.Any(unit => IsStart(unit) && unit.OwnerId == edit.Owner) == true;
        var changes = things.Select(thing =>
        {
            var after = Copy(thing);
            Apply(after, edit, taken, ground);
            return (Thing: thing, Before: Copy(thing), After: after);
        }).ToList();
        if (changes.Count > 0)
        {
            var areas = changes.SelectMany(each => each.Thing is DoodadData
                ? Footprints((DoodadData)each.Before).Concat(Footprints((DoodadData)each.After))
                : []).ToList();
            Change(
                () => changes.ForEach(each => Assign(each.Thing, each.After)),
                () => changes.ForEach(each => Assign(each.Thing, each.Before)),
                areas);
        }

        return numbers;
    }

    private void Apply(WidgetData thing, ThingEdit edit, bool taken, TerrainGrid ground)
    {
        var (kind, id) = (KindOf(thing), thing.TypeId.ToRawcode());
        thing.Rotation = edit.Facing is { } facing ? Turned(facing / ToDegrees) : thing.Rotation;
        if (edit.X != null || edit.Y != null)
        {
            thing.Position = Stood(thing, new Vector2(edit.X ?? thing.Position.X, edit.Y ?? thing.Position.Y), thing.Rotation, ground);
        }

        thing.SkinId = edit.Skin is { } skin ? Id(skin.Length == 0 ? id : skin) : thing.SkinId;
        if (edit.DropTable is { } table)
        {
            thing.MapItemTableId = table;
            if (table >= 0)
            {
                thing.ItemTableSets.Clear();
            }
        }

        if (edit.Drops is { } drops)
        {
            Refill(thing.ItemTableSets, SetsOf(drops));
            thing.MapItemTableId = drops.Count > 0 ? -1 : thing.MapItemTableId;
        }

        if (thing is DoodadData doodad)
        {
            var scale = new Vector3(edit.ScaleX ?? doodad.Scale.X, edit.ScaleY ?? doodad.Scale.Y, edit.ScaleZ ?? doodad.Scale.Z);
            doodad.Scale = Vector3.Clamp(scale, new Vector3(0.1f), new Vector3(10f));
            doodad.Variation = Math.Clamp(edit.Variation ?? doodad.Variation, 0, Math.Max(Variations(kind, id) - 1, doodad.Variation));
            doodad.Life = (byte)Math.Clamp(edit.Life ?? doodad.Life, 0, 255);
            var fixedHeight = edit.FixedHeight ?? (edit.Z != null || IsFixed(doodad));
            doodad.State = (doodad.State & ~DoodadState.WithZ) | (fixedHeight ? DoodadState.WithZ : 0);
            Mark(doodad, kind);
            if (edit.Z is { } z && fixedHeight)
            {
                doodad.Position = doodad.Position with { Z = z };
            }
            else if (edit.FixedHeight == false)
            {
                doodad.Position = doodad.Position with { Z = ground.GroundAt(doodad.Position.X, doodad.Position.Y) };
            }

            return;
        }

        var unit = (UnitData)thing;
        if (edit.Owner is { } owner && kind != PlaceKind.Item && !(kind == PlaceKind.StartLocation && (taken || owner >= NeutralHostile)))
        {
            unit.OwnerId = owner;
        }

        if (kind != PlaceKind.Unit && kind != PlaceKind.Item)
        {
            return;
        }

        if (IsRandom(kind, id) && edit.Random is { } random)
        {
            unit.RandomData = RandomOf(random);
        }

        if (kind == PlaceKind.Item)
        {
            return;
        }

        unit.HP = Math.Max(edit.Health ?? unit.HP, -1);
        unit.MP = Math.Max(edit.Mana ?? unit.MP, -1);
        unit.GoldAmount = Math.Max(edit.Gold ?? unit.GoldAmount, 0);
        unit.TargetAcquisition = edit.Acquisition ?? unit.TargetAcquisition;
        unit.HeroLevel = Math.Max(edit.Level ?? unit.HeroLevel, 1);
        unit.HeroStrength = Math.Max(edit.Strength ?? unit.HeroStrength, 0);
        unit.HeroAgility = Math.Max(edit.Agility ?? unit.HeroAgility, 0);
        unit.HeroIntelligence = Math.Max(edit.Intelligence ?? unit.HeroIntelligence, 0);
        unit.CustomPlayerColorId = edit.Color ?? unit.CustomPlayerColorId;
        unit.WaygateDestinationRegionId = edit.Waygate ?? unit.WaygateDestinationRegionId;
        if (edit.Items is { } items)
        {
            Refill(unit.InventoryData, items.Where(item => item.Id.Length > 0 && item.Slot is >= 0 and < 6).OrderBy(item => item.Slot)
                .Select(item => new InventoryItemData { Slot = item.Slot, ItemId = Id(item.Id) }).ToList());
        }

        if (edit.Abilities is { } abilities)
        {
            Refill(unit.AbilityData, abilities.Select(ability => new ModifiedAbilityData
            {
                AbilityId = Id(ability.Id),
                IsAutocastActive = ability.Autocast,
                HeroAbilityLevel = Math.Max(ability.Level, 1),
            }).ToList());
        }
    }

    // The game makes a destructable from its file unless the file marks it, by neither of these flags, as the script's to
    // make: World Editor marks each that drops items or that a trigger names (every one in the install's maps).
    private const DoodadState Standing = DoodadState.Normal | DoodadState.NonSolidVisible;

    // Marks a destructable as the script's to make, or as the game's, by what it drops and which triggers name it.
    private void Mark(DoodadData doodad, PlaceKind kind)
    {
        if (kind != PlaceKind.Destructable)
        {
            return;
        }

        var scripted = doodad.MapItemTableId >= 0 || doodad.ItemTableSets.Count > 0 || _scripted.Contains(doodad);
        if (scripted)
        {
            doodad.State &= ~Standing;
        }
        else if ((doodad.State & Standing) == 0)
        {
            doodad.State |= DoodadState.Normal;
        }
    }

    // Marks the destructables triggers changed in this session name, and takes back the mark of those they no longer do.
    private void MarkNamed()
    {
        var (names, changed) = _session.NamedInTriggers();
        if (_doodads == null || (!changed && _scripted.Count == 0))
        {
            return;
        }

        foreach (var doodad in _doodads.Doodads)
        {
            var named = names.Contains(TriggerNames.Destructable(doodad.TypeId.ToRawcode(), doodad.CreationNumber));
            if (named && changed && (doodad.State & Standing) != 0)
            {
                _scripted.Add(doodad);
                doodad.State &= ~Standing;
            }
            else if (!named && _scripted.Remove(doodad))
            {
                Mark(doodad, PlaceKind.Destructable);
            }
        }
    }

    private static List<DropSet> DropsOf(IEnumerable<RandomItemSet> sets) => sets
        .Select(set => new DropSet(set.Items.Select(item => new Chance(IdText(item.ItemId), item.Chance)).ToList())).ToList();

    private static List<RandomItemSet> SetsOf(IEnumerable<DropSet> drops) => drops.Where(drop => drop.Items.Count > 0).Select(drop =>
    {
        var set = new RandomItemSet();
        set.Items.AddRange(drop.Items.Select(item => new RandomItemSetItem { ItemId = Id(item.Id), Chance = Math.Clamp(item.Percent, 0, 100) }));
        return set;
    }).ToList();

    private static RandomPick PickOf(RandomUnitData? data) => data switch
    {
        RandomUnitGlobalTable group => new RandomPick("Group", -1, (int)ItemClass.Any, group.TableId, group.Column, []),
        RandomUnitCustomTable own => new RandomPick(
            "List", -1, (int)ItemClass.Any, 0, 0, own.RandomUnits.Select(unit => new Chance(IdText(unit.UnitId), unit.Chance)).ToList()),
        RandomUnitAny any => new RandomPick("Any", any.Level, (int)any.Class, 0, 0, []),
        _ => new RandomPick("Any", -1, (int)ItemClass.Any, 0, 0, []),
    };

    private static RandomUnitData RandomOf(RandomPick pick)
    {
        switch (pick.Mode)
        {
            case "Group":
                return new RandomUnitGlobalTable { TableId = pick.Group, Column = pick.Position };
            case "List":
                var own = new RandomUnitCustomTable();
                own.RandomUnits.AddRange(pick.List
                    .Select(each => new RandomUnitTableUnit { UnitId = Id(each.Id), Chance = Math.Clamp(each.Percent, 0, 100) }));
                return own;
            default:
                return new RandomUnitAny { Level = pick.Level, Class = (ItemClass)pick.Class };
        }
    }

    // A type's id as the files hold it: 0 for none.
    private static int Id(string id) => id.Length switch
    {
        0 => 0,
        4 => id.FromRawcode(),
        _ => throw new ArgumentException(Texts.Get("app.terrain.noType", ("id", id))),
    };

    private static string IdText(int id) => id == 0 ? "" : id.ToRawcode();

    // A copy of a thing that shares nothing with it.
    internal static WidgetData Copy(WidgetData thing)
    {
        WidgetData copy = thing is DoodadData ? new DoodadData() : new UnitData();
        Assign(copy, thing);
        return copy;
    }

    // Gives a thing every value of another of its sort; the lists are copied.
    private static void Assign(WidgetData to, WidgetData from)
    {
        (to.TypeId, to.SkinId, to.Variation, to.CreationNumber) = (from.TypeId, from.SkinId, from.Variation, from.CreationNumber);
        (to.Position, to.Rotation, to.Scale, to.MapItemTableId) = (from.Position, from.Rotation, from.Scale, from.MapItemTableId);
        Refill(to.ItemTableSets, SetsOf(DropsOf(from.ItemTableSets)));
        if (to is DoodadData doodad && from is DoodadData other)
        {
            (doodad.State, doodad.Life, doodad.GroupId, doodad.Unk1) = (other.State, other.Life, other.GroupId, other.Unk1);
            (doodad.Roll, doodad.Pitch, doodad.DoodadLights) = (other.Roll, other.Pitch, other.DoodadLights);
            return;
        }

        var (unit, was) = ((UnitData)to, (UnitData)from);
        (unit.Flags, unit.OwnerId, unit.Unk1, unit.Unk2, unit.GroupId) = (was.Flags, was.OwnerId, was.Unk1, was.Unk2, was.GroupId);
        (unit.Unk4, unit.Unk5, unit.Unk6, unit.HP, unit.MP) = (was.Unk4, was.Unk5, was.Unk6, was.HP, was.MP);
        (unit.GoldAmount, unit.TargetAcquisition, unit.HeroLevel) = (was.GoldAmount, was.TargetAcquisition, was.HeroLevel);
        (unit.HeroStrength, unit.HeroAgility, unit.HeroIntelligence) = (was.HeroStrength, was.HeroAgility, was.HeroIntelligence);
        (unit.CustomPlayerColorId, unit.WaygateDestinationRegionId) = (was.CustomPlayerColorId, was.WaygateDestinationRegionId);
        unit.RandomData = was.RandomData == null ? null : RandomOf(PickOf(was.RandomData));
        Refill(unit.InventoryData, was.InventoryData
            .Select(item => new InventoryItemData { Slot = item.Slot, ItemId = item.ItemId }).ToList());
        Refill(unit.AbilityData, was.AbilityData.Select(ability => new ModifiedAbilityData
        {
            AbilityId = ability.AbilityId,
            IsAutocastActive = ability.IsAutocastActive,
            HeroAbilityLevel = ability.HeroAbilityLevel,
        }).ToList());
    }
}
