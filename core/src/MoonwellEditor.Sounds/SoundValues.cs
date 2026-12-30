using MoonwellEditor.MapScript;
using War3Net.Build.Audio;

namespace MoonwellEditor.Sounds;

/// <summary>The values of a sound that the page changes.</summary>
internal static class SoundValues
{
    /// <summary>Changes the values of a sound that are given, each kept to what World Editor lets it be.</summary>
    public static void Set(Sound sound, SetSoundsArgs args)
    {
        // Of a sound of the game's the file leaves out what is usual.
        float Stored(float value, float usual) => string.IsNullOrEmpty(sound.SoundName) ? value : OwnSound.Stored(value, usual);
        float Distance(float? value, float now, float usual) =>
            value is { } distance ? Stored(Math.Clamp(distance, 0, SoundRules.MostDistance), usual) : now;
        SoundFlags Flag(SoundFlags flag, bool? on) => on switch { true => flag, false => 0, _ => sound.Flags & flag };

        const SoundFlags set = SoundFlags.Looping | SoundFlags.Is3DSound | SoundFlags.StopWhenOutOfRange;
        sound.Flags = (sound.Flags & ~set)
            | Flag(SoundFlags.Looping, args.Looping)
            | Flag(SoundFlags.Is3DSound, args.Is3D)
            | Flag(SoundFlags.StopWhenOutOfRange, args.StopOutOfRange);
        sound.Volume = args.Volume is { } volume ? Math.Clamp(volume, 0, SoundRules.MostVolume) : sound.Volume;
        sound.FadeInRate = args.FadeIn is { } fadeIn ? Math.Clamp(fadeIn, 0, SoundRules.MostFade) : sound.FadeInRate;
        sound.FadeOutRate = args.FadeOut is { } fadeOut ? Math.Clamp(fadeOut, 0, SoundRules.MostFade) : sound.FadeOutRate;
        sound.Pitch = args.Pitch is { } pitch
            ? Stored(Math.Clamp(pitch, SoundRules.LeastPitch, SoundRules.MostPitch), SoundNumbers.Pitch)
            : sound.Pitch;
        sound.MinDistance = Distance(args.MinDistance, sound.MinDistance, 0);
        sound.MaxDistance = Distance(args.MaxDistance, sound.MaxDistance, SoundNumbers.MaxDistance);
        sound.DistanceCutoff = Distance(args.DistanceCutoff, sound.DistanceCutoff, SoundNumbers.DistanceCutoff);
        sound.EaxSetting = args.Effect is { } effect && SoundRules.Effects.Contains(effect) ? effect : sound.EaxSetting;
        if (args.Channel is { } channel)
        {
            channel = Math.Clamp(channel, 0, SoundRules.Channels - 1);
            sound.Channel = channel == 0 && !string.IsNullOrEmpty(sound.SoundName) ? SoundChannel.Undefined : (SoundChannel)channel;
        }
    }
}
