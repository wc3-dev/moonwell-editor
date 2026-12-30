namespace MoonwellEditor.Triggers;

/// <summary>The functions that triggers are mostly made of, and what else people call some of them.</summary>
internal static class OftenUsed
{
    /// <summary>The events, conditions and actions that are used most, of each kind the first the most.</summary>
    public static IReadOnlyDictionary<FunctionKind, IReadOnlyList<string>> Functions { get; } =
        new Dictionary<FunctionKind, IReadOnlyList<string>>
        {
            [FunctionKind.Event] =
            [
                "TriggerRegisterAnyUnitEventBJ", "MapInitializationEvent", "TriggerRegisterTimerEventPeriodic",
                "TriggerRegisterEnterRectSimple", "TriggerRegisterTimerEventSingle", "TriggerRegisterPlayerChatEvent",
                "TriggerRegisterPlayerUnitEventSimple", "TriggerRegisterUnitEvent",
            ],
            [FunctionKind.Condition] =
            [
                "OperatorCompareBoolean", "OperatorCompareInteger", "OperatorCompareUnitCode", "OperatorComparePlayer",
                "OperatorCompareAbilityId", "OperatorCompareReal", "OrMultiple", "AndMultiple",
            ],
            [FunctionKind.Action] =
            [
                "CreateNUnitsAtLoc", "AdjustPlayerStateBJ", "SetVariable", "IfThenElseMultiple", "DisplayTextToForce", "KillUnit",
                "TriggerSleepAction", "IssuePointOrderLoc", "AddSpecialEffectLocBJ", "ForGroupMultiple", "SetUnitLifePercentBJ",
                "SetUnitPositionLoc", "CreateTextTagUnitBJ", "UnitApplyTimedLifeBJ", "RemoveUnit", "ForLoopAMultiple",
                "UnitDamageTargetBJ", "SetUnitOwner",
            ],
        };

    /// <summary>How many of the conditions compare two values, which nobody says: "wave greater 5".</summary>
    public const int Comparisons = 6;

    /// <summary>Other words for what a function does, by its name.</summary>
    public static IReadOnlyDictionary<string, string> AlsoCalled { get; } = new Dictionary<string, string>
    {
        ["AdjustPlayerStateBJ"] = "give gold lumber money resource income bounty",
        ["SetPlayerState"] = "gold lumber",
        ["CreateNUnitsAtLoc"] = "spawn make unit summon",
        ["DisplayTextToForce"] = "show print say message",
        ["TriggerSleepAction"] = "delay pause sleep",
        ["AddSpecialEffectLocBJ"] = "sfx spawn effect",
        ["KillUnit"] = "die destroy",
        ["IssuePointOrderLoc"] = "move attack walk send go",
        ["IssueTargetOrder"] = "attack",
        ["SetUnitPositionLoc"] = "teleport",
        ["CreateTextTagUnitBJ"] = "damage number",
        ["SetUnitLifePercentBJ"] = "heal health hp",
        ["SetUnitLifeBJ"] = "heal health hp",
        ["IfThenElseMultiple"] = "if then else branch check",
        ["ForGroupMultiple"] = "loop each all units",
        ["ForLoopAMultiple"] = "loop repeat times",
        ["CustomScriptCode"] = "lua jass code",
        ["AddHeroXPSwapped"] = "give exp level",
        ["EnableTrigger"] = "enable",
        ["DisableTrigger"] = "disable",
        ["TriggerRegisterAnyUnitEventBJ"] = "dies killed attacked casts any",
    };

    /// <summary>What people call a function in place of its title, by its name.</summary>
    public static IReadOnlyDictionary<string, string> AlsoTitled { get; } = new Dictionary<string, string>
    {
        ["EnableTrigger"] = "enable trigger",
        ["DisableTrigger"] = "disable trigger",
        ["DisplayTextToForce"] = "show text",
        ["StartTimerBJ"] = "create timer",
        ["CustomVictoryBJ"] = "end game",
        ["CustomDefeatBJ"] = "end game",
    };

    /// <summary>The signs that people type for a comparison, by the name of its value.</summary>
    public static IReadOnlyDictionary<string, string> Signs { get; } = new Dictionary<string, string>
    {
        ["OperatorEqual"] = "==",
        ["OperatorNotEqual"] = "!=",
        ["OperatorGreater"] = ">",
        ["OperatorGreaterEq"] = ">=",
        ["OperatorLess"] = "<",
        ["OperatorLessEq"] = "<=",
        ["OperatorEqualENE"] = "==",
        ["OperatorNotEqualENE"] = "!=",
        ["LimitOpEqual"] = "==",
        ["LimitOpNotEqual"] = "!=",
        ["LimitOpGreaterThan"] = ">",
        ["LimitOpGreaterThanOrEqual"] = ">=",
        ["LimitOpLessThan"] = "<",
        ["LimitOpLessThanOrEqual"] = "<=",
    };

    /// <summary>The functions that give a value of a type most often, the first the most.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> Values { get; } = new Dictionary<string, IReadOnlyList<string>>
    {
        ["player"] = ["GetTriggerPlayer", "GetEnumPlayer"],
        ["location"] = ["GetRectCenter", "GetRandomLocInRect", "PolarProjectionBJ", "Location"],
        ["integer"] = ["GetRandomInt", "OperatorInt", "CountUnitsInGroup"],
        ["real"] = ["GetRandomReal", "OperatorReal", "GetUnitLifePercent"],
        ["string"] = ["OperatorString", "GetUnitName", "GetPlayerName", "I2S"],
        ["StringExt"] = ["OperatorString", "GetUnitName", "GetPlayerName", "I2S"],
        ["unit"] = ["GroupPickRandomUnit"],
        ["boolean"] = ["IsUnitType", "IsUnitEnemy", "IsUnitAliveBJ"],
        ["group"] = ["GetUnitsInRectAll", "GetUnitsInRangeOfLocAll", "GetUnitsOfPlayerAll"],
        ["force"] = ["GetPlayersAll", "GetForceOfPlayer"],
        ["unitcode"] = ["GetUnitTypeId"],
    };
}
