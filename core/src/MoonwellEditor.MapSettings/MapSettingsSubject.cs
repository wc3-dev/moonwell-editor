using MoonwellEditor.Bridge;
using MoonwellEditor.Objects;
using MoonwellEditor.Session;
using MoonwellEditor.Terrain;

namespace MoonwellEditor.MapSettings;

/// <summary>
/// The open map's settings: all that World Editor has in its Scenario menu, and its gameplay constants, interface and post processing. The
/// size and the bounds of the map are the terrain's (<c>terrain.bounds</c>).
/// </summary>
/// <param name="map">The open map.</param>
public sealed class MapSettingsSubject(MapSubject map) : Subject("mapSettings")
{
    /// <inheritdoc/>
    public override IReadOnlyList<Command> Commands =>
    [
        Command.Of<SheetArgs, SheetView>("sheet", args => new Sheets(map.Need()).View(args.Sheet)),
        Command.Do<SetSheetArgs>("set", args => new Sheets(map.Need()).Set(args.Sheet, args.Values)),
        Command.Do<SheetArgs>("reset", args => new Sheets(map.Need()).Reset(args.Sheet)),
        Command.Of("players", () => new PlayerSettings(map.Need()).View()),
        Command.Do<SetPlayersArgs>("setPlayers", args => new PlayerSettings(map.Need()).Set(args.Players)),
        Command.Do<UseForcesArgs>("useForces", args => new PlayerSettings(map.Need()).Use(args)),
        Command.Do("addForce", () => new PlayerSettings(map.Need()).AddForce()),
        Command.Do<SetForceArgs>("setForce", args => new PlayerSettings(map.Need()).SetForce(args)),
        Command.Do<RemoveForceArgs>("removeForce", args => new PlayerSettings(map.Need()).RemoveForce(args.Force)),
        Command.Do<MovePlayersArgs>("movePlayers", args => new PlayerSettings(map.Need()).Move(args.Players, args.Force)),
        Command.Do<SetPrioritiesArgs>("setPriorities", args => new PlayerSettings(map.Need()).Set(args)),
        Command.Of("technology", () => new TechnologySettings(map.Need()).View()),
        Command.Do<ResetTechnologyArgs>("resetTechnology", args => new TechnologySettings(map.Need()).Reset(args.Kind)),
        Command.Do<SetTechArgs>("setTech", args => new TechnologySettings(map.Need()).Set(args)),
        Command.Do<SetUpgradesArgs>("setUpgrades", args => new TechnologySettings(map.Need()).Set(args)),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Errors => [typeof(MapSettingsError), typeof(TerrainError), typeof(ObjectsError), typeof(MapError)];

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Rules => [typeof(MapPlayerRules)];
}

/// <summary>What <c>mapSettings.sheet</c> and <c>mapSettings.reset</c> take.</summary>
/// <param name="Sheet">The group of settings.</param>
public sealed record SheetArgs(SettingSheet Sheet);

/// <summary>What <c>mapSettings.set</c> takes: values of a group of settings, all in one edit.</summary>
/// <param name="Sheet">The group of settings.</param>
/// <param name="Values">The values, by the ids of their fields and level 0. When one is refused, none is set.</param>
public sealed record SetSheetArgs(SettingSheet Sheet, IReadOnlyList<NewValue> Values);
