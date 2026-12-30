namespace MoonwellEditor.Files.Game;

/// <summary>What both sides know about the game's players. A player is given by a number from 0, for player 1.</summary>
public static class PlayerRules
{
    /// <summary>
    /// The colours of players 1 to 24, 0xRRGGBB, as the game's own maps have them on their minimaps and, within a step, its
    /// team colour pictures.
    /// </summary>
    public static IReadOnlyList<int> Colors { get; } =
    [
        0xFF0303, 0x0042FF, 0x1BE7BA, 0x550081, 0xFFFC00, 0xFF8A0D, 0x21C000, 0xE45CB0, 0x949697, 0x7EC0F2, 0x106247, 0x4F2B05,
        0x9C0000, 0x0000C3, 0x00EBFF, 0xBD00FF, 0xECCD87, 0xF7A58B, 0xBFFF81, 0xDBB8EB, 0x4F5055, 0xECF0FF, 0x00781E, 0xA56F34,
    ];

    /// <summary>The colour of the players after those, the neutral ones.</summary>
    public static int NeutralColor => 0x2E2D2E;

    /// <summary>The player who owns the hostile creeps.</summary>
    public static int NeutralHostile => 24;

    /// <summary>The player who owns the critters, shops and mines.</summary>
    public static int NeutralPassive => 27;
}
