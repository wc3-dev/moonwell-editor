using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Objects;
using MoonwellEditor.Session;
using MoonwellEditor.Terrain;
using War3Net.Build.Common;
using War3Net.Build.Info;
using War3Net.Common.Extensions;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.MapSettings;

/// <summary>
/// What the open map's players do not have of the game's technology, or have from the start: what the page shows of it, and its edits.
/// </summary>
/// <param name="map">The open map.</param>
internal sealed class TechnologySettings(OpenMap map)
{
    private static readonly (TechnologyKind Kind, MapFlags Flag)[] Flags =
    [
        (TechnologyKind.Techtree, MapFlags.UseCustomTechtree),
        (TechnologyKind.Abilities, MapFlags.UseCustomAbilities),
        (TechnologyKind.Upgrades, MapFlags.UseCustomUpgrades),
    ];

    private readonly TerrainPart _terrain = map.Part<TerrainPart>();
    private readonly MapSettingsPart _part = map.Part<MapSettingsPart>();
    private readonly ObjectsPart _objects = map.Part<ObjectsPart>();

    /// <summary>All of it as the page shows it.</summary>
    public TechnologyView View()
    {
        if (_terrain.Info is not { } info)
        {
            return new TechnologyView(Texts.Get("mapSettings.noInfo"), [], [], [], [], new Dictionary<string, int>());
        }

        var players = PlayerSettings.PlayersOf(info).Select(player => player.Id).Order().ToList();
        return new TechnologyView(
            _terrain.InfoProblem ?? CutOf(info),
            [.. Flags.Where(flag => info.MapFlags.HasFlag(flag.Flag)).Select(flag => flag.Kind)],
            players,
            [
                .. info.TechData.GroupBy(tech => tech.Id)
                    .Select(techs => new UnavailableTech(techs.Key.ToRawcode(), [.. players.Where(player => techs.Any(tech => tech.Players[player]))]))
                    .Where(tech => tech.Players.Count > 0),
            ],
            [
                .. info.UpgradeData.GroupBy(upgrade => (upgrade.Id, upgrade.Level, upgrade.Availability))
                    .Select(same => new UpgradeLevel(
                        same.Key.Id.ToRawcode(),
                        same.Key.Level + 1,
                        (UpgradeState)same.Key.Availability,
                        [.. players.Where(player => same.Any(upgrade => upgrade.Players[player]))]))
                    .Where(level => level.Players.Count > 0 && level.State != UpgradeState.Available),
            ],
            _objects.Tree(ObjectKind.Upgrade).Select(upgrade => (upgrade.Id, Levels: _objects.LevelsOf(ObjectKind.Upgrade, upgrade.Id)))
                .Where(upgrade => upgrade.Levels > 1).ToDictionary(upgrade => upgrade.Id, upgrade => upgrade.Levels));
    }

    /// <summary>Has the map change nothing of a kind of technology any more.</summary>
    public void Reset(TechnologyKind kind) => Edit(info =>
    {
        info.MapFlags &= ~Flags.Single(each => each.Kind == kind).Flag;
        switch (kind)
        {
            case TechnologyKind.Upgrades:
                info.UpgradeData.Clear();
                break;
            default:
                info.TechData.RemoveAll(tech => IsAbility(tech.Id) == (kind == TechnologyKind.Abilities));
                break;
        }
    });

    /// <summary>Says whether players have units, items or abilities.</summary>
    public void Set(SetTechArgs args) => Edit(info =>
    {
        Check(info, args.Players);
        foreach (var id in args.Ids)
        {
            var number = IdOf(id, args.Kind == TechnologyKind.Abilities ? [ObjectKind.Ability] : [ObjectKind.Unit, ObjectKind.Item]);
            var techs = info.TechData.Where(tech => tech.Id == number).ToList();
            foreach (var tech in techs)
            {
                Take(tech.Players, args.Players);
            }

            if (!args.Available)
            {
                if (techs.Count == 0)
                {
                    techs.Add(new TechData { Id = number, Players = new Bitmask32(0) });
                    info.TechData.Add(techs[0]);
                }

                Give(techs[0].Players, args.Players);
            }
        }

        // World Editor has the abilities before the rest.
        List<TechData> left = [.. info.TechData.Where(tech => tech.Players != 0).OrderBy(tech => !IsAbility(tech.Id))];
        info.TechData.Clear();
        info.TechData.AddRange(left);
        info.MapFlags |= Flags.Single(each => each.Kind == args.Kind).Flag;
    });

    /// <summary>Says what players have of upgrades.</summary>
    public void Set(SetUpgradesArgs args) => Edit(info =>
    {
        Check(info, args.Players);
        foreach (var (id, only) in args.Upgrades)
        {
            var number = IdOf(id, [ObjectKind.Upgrade]);
            var levels = _objects.LevelsOf(ObjectKind.Upgrade, id);
            var there = info.UpgradeData.Where(upgrade => upgrade.Id == number).ToLookup(upgrade => upgrade.Level);
            List<UpgradeData>[] ofLevels = [.. Enumerable.Range(0, levels).Select(level => there[level].ToList())];
            if (only is { } typed && (typed < 1 || typed > levels))
            {
                throw new RefusedException(MapSettingsError.NoSetting, Texts.Get("mapSettings.noLevel", ("name", id), ("level", typed), ("levels", levels)));
            }

            foreach (var player in args.Players)
            {
                for (var level = 0; level < levels; level++)
                {
                    var had = ofLevels[level].Find(upgrade => upgrade.Players[player])?.Availability ?? UpgradeAvailability.Available;
                    var place = only is { } one ? level.CompareTo(one - 1) : 0;
                    var state = (UpgradeAvailability)args.State;
                    Put(info, ofLevels[level], number, level, player, had, Now(had, state, place));
                }
            }
        }

        info.UpgradeData.RemoveAll(upgrade => upgrade.Players == 0);
        info.MapFlags |= MapFlags.UseCustomUpgrades;
    });

    private void Edit(Action<MapInfo> change) => _part.EditInfo((_, info) =>
    {
        if (CutOf(info) is { } cut)
        {
            throw new RefusedException(MapSettingsError.MapSettingsFile, cut);
        }

        change(info);
    });

    // Why the info's file of a protected map has no room for any of it; null where there is room.
    private static string? CutOf(MapInfo info) => TerrainPart.EndsEarly(info) ? Texts.Get("mapSettings.cut") : null;

    // What a level is once another one is set to a state: below that (-1), it (0), or above it (1). A level that can be had is no less than
    // those above it, as the game gives them one after another.
    private static UpgradeAvailability Now(UpgradeAvailability had, UpgradeAvailability state, int place) => place switch
    {
        0 => state,
        < 0 => (UpgradeAvailability)Math.Max((int)had, (int)state),
        _ => (UpgradeAvailability)Math.Min((int)had, (int)state),
    };

    // The info's entries of the level are at hand too: to look for them each time takes seconds for all upgrades at once.
    private static void Put(
        MapInfo info, List<UpgradeData> ofLevel, int id, int level, int player, UpgradeAvailability had, UpgradeAvailability now)
    {
        if (had == now)
        {
            return;
        }

        foreach (var upgrade in ofLevel)
        {
            Take(upgrade.Players, [player]);
        }

        if (now == UpgradeAvailability.Available)
        {
            return;
        }

        var same = ofLevel.Find(upgrade => upgrade.Availability == now);
        if (same == null)
        {
            same = new UpgradeData { Id = id, Level = level, Availability = now, Players = new Bitmask32(0) };
            ofLevel.Add(same);
            info.UpgradeData.Add(same);
        }

        Give(same.Players, [player]);
    }

    private static void Give(Bitmask32 mask, IReadOnlyList<int> players) => players.ToList().ForEach(player => mask[player] = true);

    private static void Take(Bitmask32 mask, IReadOnlyList<int> players) => players.ToList().ForEach(player => mask[player] = false);

    private static void Check(MapInfo info, IReadOnlyList<int> players)
    {
        if (players.Where(player => !info.Players.Exists(there => there.Id == player)).Cast<int?>().FirstOrDefault() is { } missing)
        {
            throw new RefusedException(MapSettingsError.NoSetting, Texts.Get("mapSettings.noPlayer", ("number", missing + 1)));
        }
    }

    private int IdOf(string id, IReadOnlyList<ObjectKind> kinds) => kinds.Any(kind => _objects.NameOf(kind, id) != null)
        ? id.FromRawcode()
        : throw new RefusedException(MapSettingsError.NoSetting, Texts.Get("mapSettings.noObject", ("name", id)));

    private bool IsAbility(int id) => _objects.NameOf(ObjectKind.Ability, id.ToRawcode()) != null;
}
