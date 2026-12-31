using MoonwellEditor.Files;
using War3Net.Build.Info;
using War3Net.CodeAnalysis;
using War3Net.CodeAnalysis.Jass;
using War3Net.CodeAnalysis.Jass.Extensions;
using War3Net.Common.Extensions;

namespace MoonwellEditor.MapScript;

/// <summary>What of the technology is other for some players: a function for each of them, and one that calls those.</summary>
internal abstract class TechnologyPart : PlacedPart
{
    public override IReadOnlyList<string> Files => [MapInfo.FileName];

    protected override IReadOnlyList<string> Calls => [Function];

    /// <summary>The function that <c>main</c> calls.</summary>
    protected abstract string Function { get; }

    /// <summary>The section it is in.</summary>
    protected abstract Section Section { get; }

    protected override IReadOnlyList<Section> Sections => [Section];

    /// <summary>The calls for one player: the native, the id of what it is about, and the value.</summary>
    protected abstract IReadOnlyList<(string Native, int Id, string Value)> For(PlacedFiles files, int player);

    public override Content Write(PlacedFiles files, IReadOnlySet<string> names)
    {
        // The data can name players that the map does not have.
        var players = files.Info.Players.Select(player => (Player: player.Id, Calls: For(files, player.Id)))
            .Where(each => each.Calls.Count > 0).ToList();
        return players.Count == 0 ? new Content() : new Content { Calls = Calls }.With(Section, ScriptLines.Functions(files, writer =>
        {
            foreach (var (player, calls) in players)
            {
                writer.WriteFunction($"{Function}_Player{player}");
                foreach (var (native, id, value) in calls)
                {
                    writer.WriteCall(native, JassExpression.Invoke("Player", JassLiteral.Int(player)), RawCodes.Of(id), value);
                }

                writer.EndFunction();
                writer.WriteLine();
            }

            writer.WriteFunction(Function);
            foreach (var (player, _) in players)
            {
                writer.WriteCall($"{Function}_Player{player}");
            }

            writer.EndFunction();
            writer.WriteLine();
        }));
    }
}

/// <summary>The upgrades that some players do not have, or have from the start.</summary>
internal sealed class UpgradesPart : TechnologyPart
{
    public override string Title => Texts.Get("script.part.upgrades");

    protected override string Function => "InitUpgrades";

    protected override Section Section => Section.Upgrades;

    // An upgrade can be had up to the first level that is not available, and the last one that is researched is there from the start.
    protected override IReadOnlyList<(string Native, int Id, string Value)> For(PlacedFiles files, int player)
    {
        var calls = new List<(string Native, int Id, string Value)>();
        foreach (var levels in files.Info.UpgradeData.Where(upgrade => upgrade.Players[player]).GroupBy(upgrade => upgrade.Id))
        {
            var of = levels.ToLookup(upgrade => upgrade.Availability, upgrade => upgrade.Level);
            if (of.Contains(UpgradeAvailability.Unavailable))
            {
                calls.Add(("SetPlayerTechMaxAllowed", levels.Key, JassLiteral.Int(of[UpgradeAvailability.Unavailable].Min())));
            }

            if (of.Contains(UpgradeAvailability.Researched))
            {
                calls.Add(("SetPlayerTechResearched", levels.Key, JassLiteral.Int(of[UpgradeAvailability.Researched].Max() + 1)));
            }
        }

        return calls;
    }
}

/// <summary>The units, items and abilities that some players do not have.</summary>
internal sealed class TechTreePart : TechnologyPart
{
    public override string Title => Texts.Get("script.part.techTree");

    protected override string Function => "InitTechTree";

    protected override Section Section => Section.TechTree;

    protected override IReadOnlyList<(string Native, int Id, string Value)> For(PlacedFiles files, int player) =>
    [
        .. files.Info.TechData.Where(tech => tech.Players[player]).Select(tech => files.IsAbility(tech.Id.ToRawcode())
            ? ("SetPlayerAbilityAvailable", tech.Id, JassKeyword.False)
            : ("SetPlayerTechMaxAllowed", tech.Id, JassLiteral.Int(0))),
    ];
}
