using War3Net.Build.Info;
using War3Net.Build.Widget;

namespace MoonwellEditor.MapScript;

/// <summary>Whose a placed unit is, by the number that its file has for the player.</summary>
public static class UnitOwner
{
    // Is on in the owner's number of a night elf building that was placed uprooted.
    private const int Uprooted = 0x10000;

    /// <summary>
    /// How many players a map can have in the World Editor it was saved with. The four neutral ones come right after them, the
    /// hostile one first and the passive one last. A map that names no World Editor is from before 2003 or from another program:
    /// the layout of its info tells which, as 26 and later are all from World Editors with 24 players (590 maps, 2026-12-25).
    /// </summary>
    public static int Players(MapInfo info) =>
        ((int)info.EditorVersion == 0 ? info.FormatVersion >= MapInfoFormatVersion.v26 : (int)info.EditorVersion >= PlacedFiles.Editor129)
            ? 24
            : 12;

    /// <summary>The number of the player who owns a unit.</summary>
    public static int Of(UnitData unit) => unit.OwnerId & ~Uprooted;

    /// <summary>Whether a unit is a night elf building that was placed uprooted.</summary>
    public static bool IsUprooted(UnitData unit) => (unit.OwnerId & Uprooted) != 0;

    /// <summary>Gives a unit to a player. One that was placed uprooted stays so.</summary>
    public static void Give(UnitData unit, int player) => unit.OwnerId = player | (unit.OwnerId & Uprooted);
}
