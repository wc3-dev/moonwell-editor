using War3Net.Build.Script;

namespace MoonwellEditor.Triggers;

/// <summary>
/// Which functions tell something, and where: the game's file has only their hints, such as "When responding to a 'Dies' unit
/// event". So the user is offered the unit that killed where a unit dies, and told that it is empty where one is trained.
/// </summary>
internal static class EventValues
{
    private const string TriggeringUnit = "GetTriggerUnit";
    private const string TriggeringPlayer = "GetTriggerPlayer";

    // What an event about a unit tells, by the end of its name in the script (EVENT_PLAYER_UNIT_DEATH and EVENT_UNIT_DEATH). All tell
    // the triggering unit too.
    private static readonly Dictionary<string, string[]> OfUnits = new(StringComparer.Ordinal)
    {
        ["DEATH"] = ["GetKillingUnitBJ", "GetDyingUnit"],
        ["DECAY"] = ["GetDecayingUnit"],
        ["CHANGE_OWNER"] = ["GetChangingUnitPrevOwner", "GetChangingUnit"],
        ["DAMAGED"] = Damage,
        ["DAMAGING"] = Damage,
        ["HERO_LEVEL"] = ["GetLevelingUnit"],
        ["HERO_SKILL"] = ["GetLearnedSkillBJ", "GetLearnedSkillLevel", "GetLearningUnit"],
        ["HERO_REVIVABLE"] = ["GetRevivableUnit"],
        ["USE_ITEM"] = ["GetManipulatedItem", "GetManipulatingUnit"],
        ["PICKUP_ITEM"] = ["GetManipulatedItem", "GetManipulatingUnit", "BlzGetAbsorbingItem", "BlzGetManipulatedItemWasAbsorbed"],
        ["DROP_ITEM"] = ["GetManipulatedItem", "GetManipulatingUnit"],
        ["SELL"] = ["GetSoldUnit", "GetBuyingUnit", "GetSellingUnit"],
        ["SELL_ITEM"] = ["GetSoldItem", "GetBuyingUnit", "GetSellingUnit"],
        ["PAWN_ITEM"] = ["GetSoldItem", "GetBuyingUnit", "GetSellingUnit"],
        ["STACK_ITEM"] =
        [
            "BlzGetStackingItemSource", "BlzGetStackingItemTarget", "BlzGetStackingItemTargetPreviousCharges", "GetManipulatedItem",
            "GetManipulatingUnit",
        ],
        ["ATTACKED"] = ["GetAttacker", "GetAttackedUnitBJ"],
        ["RESCUED"] = [],
        ["SUMMON"] = ["GetSummonedUnit", "GetSummoningUnit"],
        ["SPELL_CHANNEL"] = Spell,
        ["SPELL_CAST"] = Spell,
        ["SPELL_ENDCAST"] = Spell,
        ["SPELL_EFFECT"] = Spell,
        ["SPELL_FINISH"] = Spell,
        ["LOADED"] = ["GetLoadedUnitBJ", "GetTransportUnitBJ"],
        ["SELECTED"] = [],
        ["DESELECTED"] = [],
        ["ACQUIRED_TARGET"] = ["GetEventTargetUnit"],
        ["TARGET_IN_RANGE"] = ["GetEventTargetUnit"],
        ["TRAIN_START"] = ["GetTrainedUnitType"],
        ["TRAIN_CANCEL"] = ["GetTrainedUnitType"],
        ["TRAIN_FINISH"] = ["GetTrainedUnit", "GetTrainedUnitType"],
        ["CONSTRUCT_START"] = ["GetConstructingStructure"],
        ["CONSTRUCT_CANCEL"] = ["GetCancelledStructure"],
        ["CONSTRUCT_FINISH"] = ["GetConstructedStructure"],
        ["HERO_REVIVE_START"] = ["GetRevivingUnit"],
        ["HERO_REVIVE_CANCEL"] = ["GetRevivingUnit"],
        ["HERO_REVIVE_FINISH"] = ["GetRevivingUnit"],
        ["UPGRADE_START"] = [],
        ["UPGRADE_CANCEL"] = [],
        ["UPGRADE_FINISH"] = [],
        ["RESEARCH_START"] = ["GetResearched", "GetResearchingUnit"],
        ["RESEARCH_CANCEL"] = ["GetResearched", "GetResearchingUnit"],
        ["RESEARCH_FINISH"] = ["GetResearched", "GetResearchingUnit"],
        ["ISSUED_TARGET_ORDER"] =
        [
            "GetOrderTargetUnit", "GetOrderTargetItem", "GetOrderTargetDestructable", "GetIssuedOrderIdBJ", "GetOrderedUnit",
        ],
        ["ISSUED_POINT_ORDER"] = ["GetOrderPointLoc", "GetIssuedOrderIdBJ", "GetOrderedUnit"],
        ["ISSUED_ORDER"] = ["GetIssuedOrderIdBJ", "GetOrderedUnit"],
        ["EQUIP_ITEM"] = ["GetEquippedItem"],
        ["UNEQUIP_ITEM"] = ["GetUnequippedItem"],
    };

    // What the other events tell, by their names. One that is not here is not known.
    private static readonly Dictionary<string, string[]> OfOthers = new(StringComparer.Ordinal)
    {
        ["MapInitializationEvent"] = [],
        ["TriggerRegisterTimerEventSingle"] = [],
        ["TriggerRegisterTimerEventPeriodic"] = [],
        ["TriggerRegisterTimerExpireEventBJ"] = ["GetExpiredTimer"],
        ["TriggerRegisterGameStateEventTimeOfDay"] = [],
        ["TriggerRegisterVariableEvent"] = [],
        ["TriggerRegisterGameLoadedEventBJ"] = [],
        ["TriggerRegisterGameSavedEventBJ"] = ["GetSaveBasicFilename"],
        ["TriggerRegisterGameEvent"] = ["GetTournamentFinishSoonTimeRemaining"],
        ["TriggerRegisterDialogEventBJ"] = ["GetClickedButtonBJ", "GetClickedDialogBJ", TriggeringPlayer],
        ["TriggerRegisterDeathEvent"] = ["GetDyingDestructable"],
        ["TriggerRegisterDestDeathInRegionEvent"] = ["GetDyingDestructable"],
        ["TriggerRegisterPlayerChatEvent"] = [TriggeringPlayer, "GetEventPlayerChatString", "GetEventPlayerChatStringMatched"],
        ["TriggerRegisterPlayerEventEndCinematic"] = [TriggeringPlayer],
        ["TriggerRegisterPlayerSelectionEventBJ"] = [TriggeringUnit, TriggeringPlayer],
        ["TriggerRegisterPlayerKeyEventBJ"] = [TriggeringPlayer],
        ["TriggerRegisterPlayerMouseEventBJ"] = [TriggeringPlayer],
        ["TriggerRegisterPlayerStateEvent"] = [TriggeringPlayer],
        ["TriggerRegisterPlayerEventAllianceChanged"] = [TriggeringPlayer],
        ["TriggerRegisterPlayerAllianceChange"] = [TriggeringPlayer],
        ["TriggerRegisterPlayerEventVictory"] = [TriggeringPlayer],
        ["TriggerRegisterPlayerEventDefeat"] = [TriggeringPlayer],
        ["TriggerRegisterPlayerEventLeave"] = [TriggeringPlayer],
        ["TriggerRegisterEnterRectSimple"] = [TriggeringUnit, "GetEnteringUnit"],
        ["TriggerRegisterLeaveRectSimple"] = [TriggeringUnit, "GetLeavingUnit"],
        ["TriggerRegisterUnitInRangeSimple"] = [TriggeringUnit],
        ["TriggerRegisterUnitLifeEvent"] = [TriggeringUnit],
        ["TriggerRegisterUnitManaEvent"] = [TriggeringUnit],
    };

    // What an action leaves for those after it, by the beginning of its name.
    private static readonly (string Action, string[] Leaves)[] Left =
    [
        ("CreateNUnitsAtLoc", ["GetLastCreatedUnit", "GetLastCreatedGroup"]),
        ("CreateCorpseLocBJ", ["GetLastCreatedUnit"]),
        ("CreatePermanentCorpseLocBJ", ["GetLastCreatedUnit"]),
        ("ReplaceUnitBJ", ["GetLastReplacedUnitBJ"]),
        ("RestoreUnitLoc", ["GetLastRestoredUnitBJ"]),
        ("CreateItemLoc", ["GetLastCreatedItem"]),
        ("UnitAddItemByIdSwapped", ["GetLastCreatedItem"]),
        ("UnitRemoveItem", ["GetLastRemovedItem"]),
        ("UnitEquipItem", ["GetLastEquippedItem"]),
        ("CreateDestructableLoc", ["GetLastCreatedDestructable"]),
        ("CreateDeadDestructableLocBJ", ["GetLastCreatedDestructable"]),
        ("AddSpecialEffect", ["GetLastCreatedEffectBJ"]),
        ("CreateTextTag", ["GetLastCreatedTextTag"]),
        ("AddLightningLoc", ["GetLastCreatedLightningBJ"]),
        ("AddWeatherEffectSaveLast", ["GetLastCreatedWeatherEffect"]),
        ("CreateImageBJ", ["GetLastCreatedImage"]),
        ("CreateUbersplatBJ", ["GetLastCreatedUbersplat"]),
        ("CreateMinimapIcon", ["GetLastCreatedMinimapIcon"]),
        ("CreateFogModifier", ["GetLastCreatedFogModifier"]),
        ("PlaySound", ["GetLastPlayedSound"]),
        ("PlayMusic", ["GetLastPlayedMusic"]),
        ("CreateQuestItemBJ", ["GetLastCreatedQuestItemBJ"]),
        ("CreateQuestBJ", ["GetLastCreatedQuestBJ"]),
        ("CreateDefeatConditionBJ", ["GetLastCreatedDefeatConditionBJ"]),
        ("DialogAddButton", ["GetLastCreatedButtonBJ"]),
        ("CreateLeaderboardBJ", ["GetLastCreatedLeaderboard"]),
        ("CreateMultiboardBJ", ["GetLastCreatedMultiboard"]),
        ("CreateTimerDialogBJ", ["GetLastCreatedTimerDialogBJ"]),
        ("StartTimerBJ", ["GetLastCreatedTimerBJ"]),
        ("InitGameCacheBJ", ["GetLastCreatedGameCacheBJ"]),
        ("InitHashtableBJ", ["GetLastCreatedHashtableBJ"]),
    ];

    // What a function goes over, for what is in it, by the beginning of its name.
    private static readonly (string Loop, string Over)[] Loops =
    [
        ("ForGroup", "GetEnumUnit"),
        ("ForForce", "GetEnumPlayer"),
        ("ForLoopA", "GetForLoopIndexA"),
        ("ForLoopB", "GetForLoopIndexB"),
        ("EnumDestructables", "GetEnumDestructable"),
        ("EnumItems", "GetEnumItem"),
    ];

    // Others for the unit that the event is about: they are the triggering unit, which people know best.
    private static readonly HashSet<string> SameAsTriggeringUnit =
    [
        "GetDyingUnit", "GetDecayingUnit", "GetChangingUnit", "GetLevelingUnit", "GetLearningUnit", "GetRevivableUnit",
        "GetManipulatingUnit", "GetAttackedUnitBJ", "GetSpellAbilityUnit", "GetOrderedUnit", "GetResearchingUnit", "GetEnteringUnit",
        "GetLeavingUnit", "BlzGetEventDamageTarget", "GetConstructingStructure", "GetCancelledStructure", "GetConstructedStructure",
    ];

    private static readonly HashSet<string> OfSomeEvents =
        [.. OfUnits.Values.Concat(OfOthers.Values).SelectMany(each => each).Append(TriggeringUnit).Except([TriggeringPlayer])];

    private static string[] Damage =>
    [
        "GetEventDamageSource", "GetEventDamage", "BlzGetEventIsAttack", "BlzGetEventAttackType", "BlzGetEventDamageType",
        "BlzGetEventWeaponType", "BlzGetEventDamageTarget",
    ];

    private static string[] Spell =>
    [
        "GetSpellTargetUnit", "GetSpellTargetLoc", "GetSpellAbilityId", "GetSpellTargetItem", "GetSpellTargetDestructable",
        "GetSpellAbilityUnit",
    ];

    /// <summary>Every name of the game's that this goes by, for a test.</summary>
    public static IEnumerable<string> Calls => OfSomeEvents
        .Concat(Left.SelectMany(each => each.Leaves)).Concat(Loops.Select(each => each.Over)).Append(TriggeringPlayer);

    /// <summary>What the events of a trigger tell, the usual ones first; each thing once, though it has several names.</summary>
    public static IEnumerable<string> Told(TriggerCatalog catalog, TriggerDefinition trigger) =>
        Events(trigger).SelectMany(each => Told(catalog, each) ?? []).Where(name => !SameAsTriggeringUnit.Contains(name)).Distinct();

    /// <summary>The other names that the events of a trigger have for the triggering unit: the dying unit, where one dies.</summary>
    public static IEnumerable<string> AlsoTold(TriggerCatalog catalog, TriggerDefinition trigger) =>
        Events(trigger).SelectMany(each => Told(catalog, each) ?? []).Where(SameAsTriggeringUnit.Contains).Distinct();

    /// <summary>
    /// The functions that give nothing in a trigger, as none of its events tells what they ask. None while it has no event, or one that
    /// is not known: another trigger can run it.
    /// </summary>
    public static IReadOnlySet<string> Empty(TriggerCatalog catalog, TriggerDefinition trigger)
    {
        var told = Events(trigger).Select(each => Told(catalog, each)).ToList();
        return told.Count == 0 || told.Contains(null)
            ? new HashSet<string>()
            : OfSomeEvents.Except(told.SelectMany(each => each!)).ToHashSet();
    }

    /// <summary>What an action leaves for those after it.</summary>
    public static IEnumerable<string> LeftBy(TriggerFunction action) =>
        Left.FirstOrDefault(each => action.Name.StartsWith(each.Action, StringComparison.Ordinal)).Leaves ?? [];

    /// <summary>What a function goes over, for what is in it; null for one that does not.</summary>
    public static string? OverIn(TriggerFunction function) =>
        Loops.FirstOrDefault(each => function.Name.StartsWith(each.Loop, StringComparison.Ordinal)).Over;

    private static IEnumerable<TriggerFunction> Events(TriggerDefinition trigger) =>
        trigger.Functions.Where(function => function is { Type: TriggerFunctionType.Event, IsEnabled: true });

    // What an event tells; null for one that is not known.
    private static IEnumerable<string>? Told(TriggerCatalog catalog, TriggerFunction function)
    {
        if (OfOthers.TryGetValue(function.Name, out var told))
        {
            return told;
        }

        var code = function.Parameters
            .Where(parameter => parameter.Type == TriggerFunctionParameterType.Preset)
            .Select(parameter => catalog.Preset(parameter.Value)?.Code)
            .FirstOrDefault(code => code?.StartsWith("EVENT_", StringComparison.Ordinal) == true);
        var ofPlayer = code?.StartsWith("EVENT_PLAYER_", StringComparison.Ordinal) == true;
        var name = code?.Replace("EVENT_PLAYER_", "", StringComparison.Ordinal).Replace("EVENT_", "", StringComparison.Ordinal)
            .Replace("UNIT_", "", StringComparison.Ordinal);
        return name != null && OfUnits.TryGetValue(name, out var more)
            ? [TriggeringUnit, .. more, .. ofPlayer ? [TriggeringPlayer] : Array.Empty<string>()]
            : null;
    }
}
