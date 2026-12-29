using War3Net.Build.Info;

namespace MoonwellEditor.MapScript;

/// <summary>What World Editor's versions write differently for a placed unit.</summary>
/// <param name="SetsNoMana">
/// Whether a unit with a mana of 0 is given it. The World Editor of 2009 and those before it did that (seen in 60 maps); today's leaves it
/// to the type.
/// </param>
/// <param name="GivesNoOrder">
/// Whether a custom ability that has no order gets an empty one, as today. The World Editor of 2009 wrote none.
/// </param>
internal sealed record UnitWays(bool SetsNoMana, bool GivesNoOrder)
{
    // The first of World Editor's builds that is known to write an empty order (2026-12-29). Which one began it is not known.
    private const int GivesNoOrderSince = 6059;

    /// <summary>Today's.</summary>
    public static UnitWays Now { get; } = new(SetsNoMana: false, GivesNoOrder: true);

    /// <summary>Those of a script: as its lines show, and where they do not, as the World Editor that saved the map writes.</summary>
    public static UnitWays In(Script script, MapInfo info)
    {
        var lines = script.Part(Section.Units).Select(Content.Plain).ToList();
        return new UnitWays(
            lines.Exists(line => line.EndsWith(",UNIT_STATE_MANA,0)", StringComparison.Ordinal)),
            (int)info.EditorVersion >= GivesNoOrderSince
                || lines.Exists(line => line.Contains("IssueImmediateOrder(", StringComparison.Ordinal) && line.EndsWith(",\"\")", StringComparison.Ordinal)));
    }
}
