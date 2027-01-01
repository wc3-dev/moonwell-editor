using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.MapScript;
using MoonwellEditor.Objects;
using MoonwellEditor.Session;
using MoonwellEditor.Terrain;
using War3Net.Build.Common;
using War3Net.Build.Info;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.MapSettings;

/// <summary>The open map's players, forces and priorities of start locations: what the page shows of them, and their edits.</summary>
/// <param name="map">The open map.</param>
internal sealed class PlayerSettings(OpenMap map)
{
    // The first format with priorities for enemies.
    private const MapInfoFormatVersion WithEnemies = MapInfoFormatVersion.v31;

    // Everybody, also players that the map does not have.
    private const int Everybody = -1;

    // How many a mask of players has room for.
    private const int MaskSize = 32;

    // The races that World Editor gives new players, by their numbers in turn.
    private static readonly PlayerRace[] NewRaces = [PlayerRace.Human, PlayerRace.Orc, PlayerRace.Undead, PlayerRace.NightElf];

    // What the forces' players share, each with what it needs.
    private static readonly (MapForceShare Share, ForceFlags Flag, ForceFlags Needs)[] Shares =
    [
        (MapForceShare.Allied, ForceFlags.Allied, 0),
        (MapForceShare.AlliedVictory, ForceFlags.AlliedVictory, 0),
        (MapForceShare.Vision, ForceFlags.ShareVision, 0),
        (MapForceShare.Control, ForceFlags.ShareUnitControl, ForceFlags.ShareVision),
        (MapForceShare.AdvancedControl, ForceFlags.ShareAdvancedUnitControl, ForceFlags.ShareUnitControl | ForceFlags.ShareVision),
    ];

    private readonly TerrainPart _terrain = map.Part<TerrainPart>();

    /// <summary>The players of a map, without those of a damaged one whose numbers no force has room for.</summary>
    public static IEnumerable<PlayerData> PlayersOf(MapInfo info) => info.Players.Where(player => player.Id is >= 0 and < MaskSize);

    /// <summary>All of it as the page shows it.</summary>
    public PlayersView View()
    {
        if (_terrain.Info is not { } info)
        {
            return new PlayersView(Texts.Get("mapSettings.noInfo"), false, false, [], [], [], []);
        }

        return new PlayersView(
            map.Store.WriteProblem(MapInfo.FileName),
            info.MapFlags.HasFlag(MapFlags.UseCustomForces),
            info.MapFlags.HasFlag(MapFlags.FixedPlayerSettingsForCustomForces),
            [
                .. Enumerable.Range(0, MapPlayerRules.Most).Select(number =>
                {
                    var there = info.Players.Find(player => player.Id == number);
                    var player = there ?? New(number);
                    return new MapPlayer(
                        number,
                        there == null ? NewName(number) : map.Strings.Shown(player.Name ?? ""),
                        there == null ? MapPlayerController.None : (MapPlayerController)player.Controller,
                        (MapPlayerRace)player.Race,
                        player.Flags.HasFlag(PlayerFlags.FixedStartPosition),
                        SkinOf(info.FormatVersion < InfoFormat.Latest ? PlayerRaceHud.Selectable : player.RaceHud));
                }),
            ],
            [
                .. info.Forces.Select(force => new MapForce(
                    map.Strings.Shown(force.Name ?? ""),
                    [.. PlayersOf(info).Select(player => player.Id).Where(number => force.Players[number]).Order()],
                    [.. Shares.Where(share => force.Flags.HasFlag(share.Flag)).Select(share => share.Share)])),
            ],
            AllyPrioritiesOf(info),
            EnemyPrioritiesOf(info));
    }

    /// <summary>Changes players.</summary>
    public void Set(IReadOnlyList<PlayerChange> changes) => Edit((edit, info) =>
    {
        foreach (var change in changes)
        {
            Set(edit, info, change);
        }
    });

    /// <summary>Gives the map forces of its own, or takes them.</summary>
    public void Use(UseForcesArgs args) => Edit((edit, info) =>
    {
        if (args.Custom is { } custom && custom != info.MapFlags.HasFlag(MapFlags.UseCustomForces))
        {
            info.MapFlags ^= MapFlags.UseCustomForces;
            if (custom)
            {
                Need(edit, info);
            }
            else
            {
                info.MapFlags &= ~MapFlags.FixedPlayerSettingsForCustomForces;
                Need(edit, info);
                info.Forces.RemoveRange(1, info.Forces.Count - 1);
                (info.Forces[0].Flags, info.Forces[0].Players) = (0, new Bitmask32(Everybody));
            }
        }

        if (args.Fixed is { } isFixed)
        {
            info.MapFlags = isFixed && info.MapFlags.HasFlag(MapFlags.UseCustomForces)
                ? info.MapFlags | MapFlags.FixedPlayerSettingsForCustomForces
                : info.MapFlags & ~MapFlags.FixedPlayerSettingsForCustomForces;
        }
    });

    /// <summary>Adds an empty force after the others. Its players are allies who see the same, as World Editor makes one.</summary>
    public void AddForce() => Edit((edit, info) =>
    {
        Custom(info);
        Need(edit, info);
        if (info.Forces.Count >= MapPlayerRules.Most)
        {
            throw new RefusedException(ObjectsError.BadValue, Texts.Get("mapSettings.mostForces", ("most", MapPlayerRules.Most)));
        }

        info.Forces.Add(NewForce(edit, info, new Bitmask32(0)));
    });

    /// <summary>Changes a force.</summary>
    public void SetForce(SetForceArgs args) => Edit((edit, info) =>
    {
        var force = ForceOf(info, args.Force);
        if (args.Name is { } name)
        {
            force.Name = Named(edit, force.Name, name);
        }

        if (args.Shares is { } shares)
        {
            var flags = Shares.Where(share => shares.Contains(share.Share)).Aggregate((ForceFlags)0, (sum, share) => sum | share.Flag | share.Needs);
            var known = Shares.Aggregate((ForceFlags)0, (sum, share) => sum | share.Flag);
            force.Flags = (force.Flags & ~known) | flags;
        }
    });

    /// <summary>Removes a force.</summary>
    public void RemoveForce(int place) => Edit((_, info) =>
    {
        var force = ForceOf(info, place);
        if (info.Forces.Count == 1)
        {
            throw new RefusedException(ObjectsError.BadValue, Texts.Get("mapSettings.lastForce"));
        }

        var heir = info.Forces[place == 0 ? 1 : place - 1];
        heir.Players = new Bitmask32(heir.Players | force.Players);
        info.Forces.RemoveAt(place);
    });

    /// <summary>Moves players into a force.</summary>
    public void Move(IReadOnlyList<int> players, int place) => Edit((_, info) =>
    {
        var target = ForceOf(info, place);
        Custom(info);
        foreach (var player in players)
        {
            PlayerOf(info, player);
            foreach (var force in info.Forces)
            {
                Put(force.Players, player, force == target);
            }
        }
    });

    /// <summary>Changes priorities of start locations.</summary>
    public void Set(SetPrioritiesArgs args) => Edit((_, info) =>
    {
        if (args.Enemies && info.FormatVersion < WithEnemies)
        {
            InfoFormat.Raise(info, map.Store);
        }

        foreach (var (number, other, priority) in args.Priorities)
        {
            PlayerOf(info, other);
            var player = PlayerOf(info, number);
            var (low, high) = args.Enemies
                ? (player.EnemyLowPriorityFlags, player.EnemyHighPriorityFlags)
                : (player.AllyLowPriorityFlags, player.AllyHighPriorityFlags);
            Put(low, other, priority == MapPriority.Low);
            Put(high, other, priority == MapPriority.High);
        }

        var any = AllyPrioritiesOf(info).Count + EnemyPrioritiesOf(info).Count > 0;
        info.MapFlags = any ? info.MapFlags | MapFlags.ModifyAllyPriorities : info.MapFlags & ~MapFlags.ModifyAllyPriorities;
    });

    private static string NewName(int number) => Texts.Get("mapSettings.playerName", ("number", number + 1));

    private static PlayerData New(int number) => new(number)
    {
        Controller = PlayerController.User,
        Race = NewRaces[number % NewRaces.Length],
        RaceHud = PlayerRaceHud.Selectable,
        AllyLowPriorityFlags = new Bitmask32(0),
        AllyHighPriorityFlags = new Bitmask32(0),
        EnemyLowPriorityFlags = new Bitmask32(0),
        EnemyHighPriorityFlags = new Bitmask32(0),
    };

    private static MapPlayerSkin SkinOf(PlayerRaceHud skin) => skin switch
    {
        PlayerRaceHud.Human => MapPlayerSkin.Human,
        PlayerRaceHud.Orc => MapPlayerSkin.Orc,
        PlayerRaceHud.Undead => MapPlayerSkin.Undead,
        PlayerRaceHud.NightElf => MapPlayerSkin.NightElf,
        PlayerRaceHud.Forsaken => MapPlayerSkin.Forsaken,
        _ => MapPlayerSkin.Selected,
    };

    private static PlayerRaceHud HudOf(MapPlayerSkin skin) => skin switch
    {
        MapPlayerSkin.Human => PlayerRaceHud.Human,
        MapPlayerSkin.Orc => PlayerRaceHud.Orc,
        MapPlayerSkin.Undead => PlayerRaceHud.Undead,
        MapPlayerSkin.NightElf => PlayerRaceHud.NightElf,
        MapPlayerSkin.Forsaken => PlayerRaceHud.Forsaken,
        _ => PlayerRaceHud.Selectable,
    };

    private static List<StartPriority> AllyPrioritiesOf(MapInfo info) =>
        PrioritiesOf(info, player => (player.AllyLowPriorityFlags, player.AllyHighPriorityFlags));

    private static List<StartPriority> EnemyPrioritiesOf(MapInfo info) =>
        info.FormatVersion < WithEnemies ? [] : PrioritiesOf(info, player => (player.EnemyLowPriorityFlags, player.EnemyHighPriorityFlags));

    private static List<StartPriority> PrioritiesOf(MapInfo info, Func<PlayerData, (Bitmask32 Low, Bitmask32 High)> flags) =>
    [
        .. from player in PlayersOf(info)
           let masks = flags(player)
           from other in PlayersOf(info)
           where other.Id != player.Id
           let priority = masks.Low[other.Id] ? MapPriority.Low : masks.High[other.Id] ? MapPriority.High : MapPriority.None
           where priority != MapPriority.None
           select new StartPriority(player.Id, other.Id, priority),
    ];

    private static void Put(Bitmask32 mask, int place, bool on) => mask[place] = on;

    private static void Custom(MapInfo info) => info.MapFlags |= MapFlags.UseCustomForces;

    private static ForceData ForceOf(MapInfo info, int place) => place >= 0 && place < info.Forces.Count
        ? info.Forces[place]
        : throw new RefusedException(MapSettingsError.NoSetting, Texts.Get("mapSettings.noForce", ("number", place + 1)));

    private static PlayerData PlayerOf(MapInfo info, int number) => info.Players.Find(player => player.Id == number)
        ?? throw new RefusedException(MapSettingsError.NoSetting, Texts.Get("mapSettings.noPlayer", ("number", number + 1)));

    private void Edit(Action<Edit, MapInfo> change) => map.Part<MapSettingsPart>().EditInfo(change);

    // A map that was never saved by World Editor can be without a force.
    private void Need(Edit edit, MapInfo info)
    {
        if (info.Forces.Count == 0)
        {
            info.Forces.Add(NewForce(edit, info, new Bitmask32(Everybody)));
        }
    }

    private ForceData NewForce(Edit edit, MapInfo info, Bitmask32 players) => new()
    {
        Name = Named(edit, "", FreeName(info)),
        Flags = ForceFlags.Allied | ForceFlags.ShareVision,
        Players = players,
    };

    // The first that no other force has, as World Editor takes it.
    private string FreeName(MapInfo info)
    {
        var taken = info.Forces.Select(force => map.Strings.Shown(force.Name ?? "")).ToHashSet(StringComparer.Ordinal);
        return Enumerable.Range(1, taken.Count + 1).Select(number => Texts.Get("mapSettings.forceName", ("number", number))).First(name => !taken.Contains(name));
    }

    private string Named(Edit edit, string? had, string name) =>
        SettingStrings.Put(map, edit, had ?? "", SettingValues.Parse(Texts.Get("mapSettings.nameField"), Files.Game.FieldType.String, null, null, name));

    private void Set(Edit edit, MapInfo info, PlayerChange change)
    {
        if (change.Number < 0 || change.Number >= MapPlayerRules.Most)
        {
            throw new RefusedException(MapSettingsError.NoSetting, Texts.Get("mapSettings.noPlayer", ("number", change.Number + 1)));
        }

        var player = info.Players.Find(each => each.Id == change.Number);
        if (change.Controller == MapPlayerController.None)
        {
            info.Players.Remove(player!);
            return;
        }

        if (player == null)
        {
            // In a map from before World Editor 1.29 the next numbers are the neutral players'.
            if (change.Number >= UnitOwner.Players(info))
            {
                InfoFormat.Raise(info, map.Store);
            }

            player = Add(edit, info, change.Number, change.Name ?? NewName(change.Number));
        }
        else if (change.Name is { } name)
        {
            player.Name = Named(edit, player.Name, name);
        }

        if (change.Controller is { } controller)
        {
            player.Controller = (PlayerController)controller;
        }

        if (change.Race is { } race)
        {
            player.Race = (PlayerRace)race;
            player.Flags = race == MapPlayerRace.Selectable ? player.Flags | PlayerFlags.RaceSelectable : player.Flags & ~PlayerFlags.RaceSelectable;
        }

        if (change.FixedStart is { } start)
        {
            player.Flags = start ? player.Flags | PlayerFlags.FixedStartPosition : player.Flags & ~PlayerFlags.FixedStartPosition;
        }

        if (change.Skin is { } skin && (info.FormatVersion >= InfoFormat.Latest || skin != MapPlayerSkin.Selected))
        {
            InfoFormat.Raise(info, map.Store);
            player.RaceHud = HudOf(skin);
        }
    }

    // They stand in the order of their numbers. One that is in no force goes into the first. The others' start locations mean nothing to
    // one yet: World Editor leaves whatever was in memory where there is no player, and takes it out too as one comes.
    private PlayerData Add(Edit edit, MapInfo info, int number, string name)
    {
        var player = New(number);
        player.Name = Named(edit, "", name);
        foreach (var other in info.Players)
        {
            foreach (var mask in (Bitmask32[])[other.AllyLowPriorityFlags, other.AllyHighPriorityFlags, other.EnemyLowPriorityFlags, other.EnemyHighPriorityFlags])
            {
                Put(mask, number, false);
            }
        }

        info.Players.Insert(info.Players.TakeWhile(other => other.Id < number).Count(), player);
        Need(edit, info);
        if (!info.Forces.Exists(force => force.Players[number]))
        {
            Put(info.Forces[0].Players, number, true);
        }

        return player;
    }
}
