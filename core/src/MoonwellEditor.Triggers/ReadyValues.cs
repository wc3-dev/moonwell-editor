namespace MoonwellEditor.Triggers;

/// <summary>
/// Makes values of a type out of what there is of other types: a unit gives its owner where a player is asked for, and its position
/// where a point is.
/// </summary>
/// <param name="catalog">The game's functions.</param>
internal sealed class ReadyValues(TriggerCatalog catalog)
{
    /// <summary>What the name of a thing on the map is in <see cref="MapClick.Text"/>.</summary>
    public const string Name = "{name}";

    // How a value of a type becomes one of another, the likeliest first.
    private static readonly Dictionary<(string From, string To), string[]> Ways = new()
    {
        [("unit", "player")] = ["GetOwningPlayer"],
        [("unit", "location")] = ["GetUnitLoc"],
        [("unit", "unitcode")] = ["GetUnitTypeId"],
        [("unit", "string")] = ["GetUnitName"],
        [("unit", "real")] = ["GetUnitLifePercent", Facing],
        [("unit", "integer")] = ["GetUnitLevel", "GetHeroLevel"],
        [("unit", "boolean")] = ["IsUnitAliveBJ", "IsUnitDeadBJ"],
        [("rect", "location")] = ["GetRectCenter", "GetRandomLocInRect"],
        [("rect", "group")] = ["GetUnitsInRectAll"],
        [("player", "force")] = ["GetForceOfPlayer"],
        [("player", "integer")] = ["GetConvertedPlayerId"],
        [("player", "string")] = ["GetPlayerName"],
        [("integer", "real")] = ["I2R"],
        [("integer", "string")] = ["I2S"],
        [("real", "integer")] = ["R2I"],
        [("real", "string")] = ["R2S"],
        [("item", "itemcode")] = ["GetItemTypeId"],
        [("item", "location")] = ["GetItemLoc"],
        [("destructable", "location")] = ["GetDestructableLoc"],
        [("destructable", "destructablecode")] = ["GetDestructableTypeId"],
        [("camerasetup", "location")] = ["CameraSetupGetDestPositionLoc"],
        [("group", "integer")] = ["CountUnitsInGroup"],
    };

    private static readonly string[] UnitKinds =
        ["UnitTypeHero", "UnitTypeStructure", "UnitTypeSummoned", "UnitTypeGround", "UnitTypeFlying", "UnitTypeMechanical", "UnitTypeUndead"];

    /// <summary>The function that gives the direction a unit looks in.</summary>
    public const string Facing = "GetUnitFacing";

    // The types for which people point at a thing that is not one itself: at a unit for its owner, but not for its level.
    private static readonly HashSet<string> MadeOfClicks = ["player", "force", "location", "group"];

    private static readonly (MapPick What, string Type, string? Code)[] Clicked =
    [
        (MapPick.Unit, "unit", "unitcode"),
        (MapPick.Item, "item", "itemcode"),
        (MapPick.Destructable, "destructable", "destructablecode"),
        (MapPick.Region, "rect", null),
        (MapPick.Camera, "camerasetup", null),
    ];

    /// <summary>Whether a value of a type is a player's own or the like: what a thing stands for without a word about it.</summary>
    /// <param name="way">The function that gives it.</param>
    public static bool IsPlain(string way) => way is "GetOwningPlayer" or "GetUnitLoc" or "GetRectCenter" or "GetForceOfPlayer" or "GetItemLoc";

    /// <summary>
    /// What there is, as values of a type; those that are seldom meant are marked as such. So is what is made of the triggering unit by
    /// another name of it, which is there by its own already.
    /// </summary>
    /// <param name="type">The type of the parameter.</param>
    /// <param name="hands">What there is where it stands.</param>
    public IEnumerable<(GivenValue Value, ReadyFrom From, bool Rare)> Of(string type, IReadOnlyList<Hand> hands)
    {
        foreach (var hand in hands)
        {
            foreach (var (at, value) in From(Call(hand.Name), hand.Type, type).Index())
            {
                yield return (value, hand.From, at > 0 || (hand.Also && value.Inside != null));
            }
        }

        foreach (var hand in type == "boolean" ? hands : [])
        {
            foreach (var (at, value) in KindsOf(Call(hand.Name), hand.Type).Index())
            {
                yield return (value, hand.From, at > 1 || hand.Also);
            }
        }

        foreach (var hand in hands)
        {
            foreach (var value in OthersFrom(Call(hand.Name), hand.Type, type))
            {
                yield return (value, hand.From, true);
            }
        }
    }

    /// <summary>What can be asked of a value, with a yes or a no for an answer: whether a unit is dead, or a hero.</summary>
    /// <param name="value">The value.</param>
    /// <param name="type">Its type.</param>
    public IEnumerable<GivenValue> Questions(GivenValue value, string type) =>
        [.. From(value, type, "boolean"), .. KindsOf(value, type), .. OthersFrom(value, type, "boolean")];

    // Whether a unit is of a kind, the likeliest first.
    private static IEnumerable<GivenValue> KindsOf(GivenValue value, string type) => type != "unit" ? []
        : UnitKinds.Select(kind => Call("IsUnitType", value, new GivenValue(ParameterKind.Preset, kind, null)));

    // What the functions that take a value alone make of it, but for the usual ways.
    private IEnumerable<GivenValue> OthersFrom(GivenValue value, string from, string to)
    {
        var usual = Ways.GetValueOrDefault((from, Plain(to)), []);
        return catalog.Functions
            .Where(function => function.Kind == FunctionKind.Call && function.Offered && function.Arguments is [var only] && only == from
                && ParameterTypes.Takes(catalog, to, function.Returns) && !usual.Contains(function.Name))
            .Select(function => Call(function.Name, value));
    }

    /// <summary>A value of a type as one of another: as it is, or what is made from it, the likeliest first. None when it cannot be.</summary>
    public IEnumerable<GivenValue> From(GivenValue value, string from, string to)
    {
        if (to is "AnyGlobal" or "Null")
        {
            return [];
        }

        if (ParameterTypes.Takes(catalog, to, from))
        {
            return [value];
        }

        // A player group is wanted where a player is there: that of the unit's owner is what people mean.
        return (from, to) == ("unit", "force")
            ? [Call("GetForceOfPlayer", Call("GetOwningPlayer", value))]
            : Ways.GetValueOrDefault((from, Plain(to)), [])
                .Where(name => catalog.Function(FunctionKind.Call, name) is { Offered: true })
                .Select(name => Call(name, value));
    }

    /// <summary>What a click on the map can give a parameter of a type, by what is clicked.</summary>
    /// <param name="type">The type.</param>
    /// <param name="inEvent">Whether it is an event's, which is set before there is anything to ask.</param>
    public IEnumerable<(MapPick What, GivenValue? Value)> Clicks(string type, bool inEvent)
    {
        foreach (var (what, own, code) in Clicked)
        {
            if (type == code)
            {
                yield return (what, new GivenValue(ParameterKind.Value, "", null));
            }
            else if (From(new GivenValue(ParameterKind.Variable, "", null), own, type).FirstOrDefault() is { } value
                && (value.Kind == ParameterKind.Variable || (!inEvent && MadeOfClicks.Contains(type))))
            {
                yield return (what, value);
            }
        }

        if (type == "location")
        {
            yield return (MapPick.Point, null);
        }
    }

    private static GivenValue Call(string name, params GivenValue[] inside) =>
        new(ParameterKind.Function, name, inside.Length == 0 ? null : inside);

    // A text that a type takes by another name.
    private string Plain(string type) => catalog.Type(type) is { AsBase: true, Base: { } made } ? made : type;
}
