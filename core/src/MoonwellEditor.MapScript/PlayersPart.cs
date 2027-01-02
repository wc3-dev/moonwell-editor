using MoonwellEditor.Files;
using War3Net.Build.Common;
using War3Net.Build.Info;
using War3Net.CodeAnalysis;
using War3Net.CodeAnalysis.Jass;
using War3Net.CodeAnalysis.Jass.Extensions;

namespace MoonwellEditor.MapScript;

/// <summary><c>config</c>'s name and description of the map.</summary>
internal sealed class DescriptionPart : PlacedPart
{
    public override string Title => Texts.Get("script.part.description");

    public override IReadOnlyList<string> Files => [MapInfo.FileName];

    protected override (string Function, IReadOnlyList<string> Natives)? Natives => ("config", ["SetMapName", "SetMapDescription"]);

    public override Content Write(PlacedFiles files, IReadOnlySet<string> names) => new()
    {
        Lines =
        [
            MainLines.Call(files, "SetMapName", JassLiteral.String(files.Info.MapName)),
            MainLines.Call(files, "SetMapDescription", JassLiteral.String(files.Info.MapDescription)),
        ],
    };
}

/// <summary>
/// The players: how many there are and whether they start together, what <c>config</c> calls to set them up, and the functions with each
/// player's race, controller and place, the forces, and the priorities of the start locations.
/// </summary>
internal sealed class PlayersPart : PlacedPart
{
    private const string Slots = "InitCustomPlayerSlots";
    private const string Teams = "InitCustomTeams";
    private const string Priorities = "InitAllyPriorities";

    // The first World Editor that writes the skin of a player's interface.
    private const int WithSkins = 6140;

    public override string Title => Texts.Get("script.part.players");

    public override IReadOnlyList<string> Files => [MapInfo.FileName];

    protected override IReadOnlyList<Section> Sections => [Section.Players];

    protected override (string Function, IReadOnlyList<string> Natives)? Natives =>
        ("config", ["SetPlayers", "SetTeams", "SetGamePlacement", Slots, "SetPlayerSlotAvailable", "InitGenericPlayerSlots", Teams, Priorities]);

    // How many the map has and how they are placed, then a blank line and the start locations, then the calls.
    protected override int Block => 3;

    public override Content Write(PlacedFiles files, IReadOnlySet<string> names)
    {
        var info = files.Info;

        // Whatever forces they are in, and so also where each has one of their own: 3.0.1 does so, and all of the game's 466 maps (2027-01-02).
        var together = info.Players.Count(player => player.Controller == PlayerController.User) > 1;
        var hasPriorities = info.Players.Exists(player => PrioritiesOf(info, player).Any(each => each.Count > 0));
        List<string> lines =
        [
            MainLines.Call(files, "SetPlayers", JassLiteral.Int(info.Players.Count)),
            MainLines.Call(files, "SetTeams", JassLiteral.Int(info.Players.Count)),
            MainLines.Call(files, "SetGamePlacement", together ? "MAP_PLACEMENT_TEAMS_TOGETHER" : "MAP_PLACEMENT_USE_MAP_SETTINGS"),
            MainLines.Call(files, Slots),
        ];
        if (info.MapFlags.HasFlag(MapFlags.UseCustomForces))
        {
            lines.Add(MainLines.Call(files, Teams));
        }
        else
        {
            lines.AddRange(info.Players.Select(player => MainLines.Call(files, "SetPlayerSlotAvailable", Player(player.Id), "MAP_CONTROL_USER")));
            lines.Add(MainLines.Call(files, "InitGenericPlayerSlots"));
        }

        if (hasPriorities)
        {
            lines.Add(MainLines.Call(files, Priorities));
        }

        return new Content { Lines = lines }.With(Section.Players, ScriptLines.Functions(files, writer =>
        {
            WriteSlots(writer, files);
            WriteTeams(writer, info);
            if (hasPriorities)
            {
                WritePriorities(writer, info);
            }
        }));
    }

    private static string Player(int number) => JassExpression.Invoke("Player", JassLiteral.Int(number));

    // The priorities of the other start locations for one player, by their natives. The data can name players that the map does not have.
    private static IEnumerable<(string Native, IReadOnlyList<(int Place, bool High)> Others, int Count)> PrioritiesOf(MapInfo info, PlayerData player)
    {
        yield return Of("SetStartLoc", player.AllyLowPriorityFlags, player.AllyHighPriorityFlags);
        if (info.FormatVersion >= MapInfoFormatVersion.v31)
        {
            yield return Of("SetEnemyStartLoc", player.EnemyLowPriorityFlags, player.EnemyHighPriorityFlags);
        }

        // World Editor counts the player too where the data say so, but writes no line for it.
        (string, IReadOnlyList<(int, bool)>, int) Of(string native, Bitmask32 low, Bitmask32 high)
        {
            var named = info.Players.Select((other, place) => (other.Id, Place: place)).Where(other => low[other.Id] || high[other.Id]).ToList();
            return (native, [.. named.Where(other => other.Id != player.Id).Select(other => (other.Place, !low[other.Id]))], named.Count);
        }
    }

    private static void WriteSlots(IndentedTextWriter writer, PlacedFiles files)
    {
        var info = files.Info;
        writer.WriteFunction(Slots);
        for (var place = 0; place < info.Players.Count; place++)
        {
            var player = info.Players[place];
            var name = Player(player.Id);
            writer.WriteLine();
            writer.WriteComment($"Player {player.Id}");
            writer.WriteCall("SetPlayerStartLocation", name, JassLiteral.Int(place));
            if (player.Flags.HasFlag(PlayerFlags.FixedStartPosition))
            {
                writer.WriteCall("ForcePlayerStartLocation", name, JassLiteral.Int(place));
            }

            writer.WriteCall("SetPlayerColor", name, JassExpression.Invoke("ConvertPlayerColor", JassLiteral.Int(player.Id)));
            writer.WriteCall("SetPlayerRacePreference", name, RaceOf(player.Race));
            if ((int)info.EditorVersion >= WithSkins)
            {
                writer.WriteCall("SetPlayerRaceSkin", name, SkinOf(player.RaceHud));
            }

            writer.WriteCall("SetPlayerRaceSelectable", name, JassLiteral.Bool(
                player.Flags.HasFlag(PlayerFlags.RaceSelectable) || !info.MapFlags.HasFlag(MapFlags.FixedPlayerSettingsForCustomForces)));
            writer.WriteCall("SetPlayerController", name, ControllerOf(player.Controller));
            if (player.Controller == PlayerController.Rescuable)
            {
                foreach (var user in info.Players.Where(other => other.Controller == PlayerController.User))
                {
                    writer.WriteCall("SetPlayerAlliance", name, Player(user.Id), "ALLIANCE_RESCUABLE", JassKeyword.True);
                }
            }
        }

        writer.WriteLine();
        writer.EndFunction();
        writer.WriteLine();
    }

    private static string RaceOf(PlayerRace race) => race switch
    {
        PlayerRace.Human => "RACE_PREF_HUMAN",
        PlayerRace.Orc => "RACE_PREF_ORC",
        PlayerRace.Undead => "RACE_PREF_UNDEAD",
        PlayerRace.NightElf => "RACE_PREF_NIGHTELF",
        _ => "RACE_PREF_RANDOM",
    };

    private static string SkinOf(PlayerRaceHud skin) => skin switch
    {
        PlayerRaceHud.Human => "RACE_PREF_HUMAN",
        PlayerRaceHud.Orc => "RACE_PREF_ORC",
        PlayerRaceHud.Undead => "RACE_PREF_UNDEAD",
        PlayerRaceHud.NightElf => "RACE_PREF_NIGHTELF",
        PlayerRaceHud.Forsaken => "RACE_PREF_FORSAKEN",
        PlayerRaceHud.Selectable => "RACE_PREF_USER_SELECTABLE",
        _ => "RACE_PREF_RANDOM",
    };

    private static string ControllerOf(PlayerController controller) => controller switch
    {
        PlayerController.User => "MAP_CONTROL_USER",
        PlayerController.Computer => "MAP_CONTROL_COMPUTER",
        PlayerController.Rescuable => "MAP_CONTROL_RESCUABLE",
        PlayerController.Neutral => "MAP_CONTROL_NEUTRAL",
        _ => "MAP_CONTROL_NONE",
    };

    private static void WriteTeams(IndentedTextWriter writer, MapInfo info)
    {
        writer.WriteFunction(Teams);
        var team = 0;
        foreach (var force in info.Forces)
        {
            var players = info.Players.Where(player => force.Players[player.Id]).Select(player => player.Id).ToList();
            if (players.Count == 0)
            {
                // It does not count for the others' numbers either.
                continue;
            }

            writer.WriteComment($"Force: {ScriptCode.OneLine(force.Name)}");
            foreach (var player in players)
            {
                writer.WriteCall("SetPlayerTeam", Player(player), JassLiteral.Int(team));
                if (force.Flags.HasFlag(ForceFlags.AlliedVictory))
                {
                    writer.WriteCall("SetPlayerState", Player(player), "PLAYER_STATE_ALLIED_VICTORY", "1");
                }
            }

            foreach (var (flag, title, function) in Shares)
            {
                if (players.Count > 1 && force.Flags.HasFlag(flag))
                {
                    WriteShare(writer, players, title, function);
                }
            }

            writer.WriteLine();
            team++;
        }

        writer.EndFunction();
        writer.WriteLine();
    }

    private static readonly (ForceFlags Flag, string Title, string Function)[] Shares =
    [
        (ForceFlags.Allied, "Allied", "SetPlayerAllianceStateAllyBJ"),
        (ForceFlags.ShareVision, "Shared Vision", "SetPlayerAllianceStateVisionBJ"),
        (ForceFlags.ShareUnitControl, "Shared Control", "SetPlayerAllianceStateControlBJ"),
        (ForceFlags.ShareAdvancedUnitControl, "Shared Advanced Control", "SetPlayerAllianceStateFullControlBJ"),
    ];

    private static void WriteShare(IndentedTextWriter writer, IReadOnlyList<int> players, string title, string function)
    {
        writer.WriteLine();
        writer.WriteComment($"  {title}");
        foreach (var one in players)
        {
            foreach (var other in players.Where(other => other != one))
            {
                writer.WriteCall(function, Player(one), Player(other), JassKeyword.True);
            }
        }
    }

    private static void WritePriorities(IndentedTextWriter writer, MapInfo info)
    {
        writer.WriteFunction(Priorities);
        for (var place = 0; place < info.Players.Count; place++)
        {
            foreach (var (native, others, count) in PrioritiesOf(info, info.Players[place]).Where(each => each.Count > 0))
            {
                writer.WriteLine();
                writer.WriteCall(native + "PrioCount", JassLiteral.Int(place), JassLiteral.Int(count));
                for (var i = 0; i < others.Count; i++)
                {
                    writer.WriteCall(
                        native + "Prio",
                        JassLiteral.Int(place),
                        JassLiteral.Int(i),
                        JassLiteral.Int(others[i].Place),
                        others[i].High ? "MAP_LOC_PRIO_HIGH" : "MAP_LOC_PRIO_LOW");
                }
            }
        }

        writer.EndFunction();
        writer.WriteLine();
    }
}
