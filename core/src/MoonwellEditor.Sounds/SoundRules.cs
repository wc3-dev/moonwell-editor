using MoonwellEditor.Files.Sounds;
using MoonwellEditor.MapScript;

namespace MoonwellEditor.Sounds;

/// <summary>What the values of a sound can be, as World Editor's Sound Editor has it (3.0.1).</summary>
public static class SoundRules
{
    /// <summary>The most characters a name can have, without what the script puts in front of it.</summary>
    public static int MostName => 90 - TriggerNames.SoundPrefix.Length;

    /// <summary>The loudest a sound can be. The quietest is 0.</summary>
    public static int MostVolume => SoundNumbers.Volume;

    /// <summary>The highest rate a sound can fade at. The lowest is 0.</summary>
    public static int MostFade => 127;

    /// <summary>The lowest pitch.</summary>
    public static float LeastPitch => 0.1f;

    /// <summary>The highest pitch.</summary>
    public static float MostPitch => 2;

    /// <summary>The largest distance. The smallest is 0.</summary>
    public static float MostDistance => 100000;

    /// <summary>How many channels there are, by their numbers from 0 on.</summary>
    public static int Channels => 23;

    /// <summary>
    /// What a sound's file can be called. The game goes by what is in it, so one kind can stand under the name of another.
    /// </summary>
    public static IReadOnlyList<string> Extensions => SoundFile.Extensions;

    /// <summary>The effects.</summary>
    public static IReadOnlyList<string> Effects { get; } =
        ["DefaultEAXON", "SpellsEAX", "DoodadsEAX", "CombatSoundsEAX", "MissilesEAX", "KotoDrumsEAX", "HeroAcksEAX"];
}
