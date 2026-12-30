using MoonwellEditor.Files.Sounds;
using MoonwellEditor.MapScript;
using War3Net.Build.Audio;

namespace MoonwellEditor.Sounds;

/// <summary>The map's sounds and music.</summary>
/// <param name="Sounds">Each of them, in the file's order.</param>
/// <param name="Problem">Why they cannot be edited; null when they can.</param>
public sealed record SoundsView(IReadOnlyList<SoundView> Sounds, string? Problem);

/// <summary>What a sound's file is.</summary>
/// <param name="Format">What kind it is; unknown for one that is not there.</param>
/// <param name="Milliseconds">How long it plays; 0 when that is not known.</param>
/// <param name="Imported">Whether it is one that the map has itself, in place of the game's or not.</param>
/// <param name="Path">
/// Where it is, to load it from and to put another one in its place: the map and the game can have it with another extension than was
/// asked for.
/// </param>
public sealed record SoundFileView(SoundFormat Format, int Milliseconds, bool Imported, string Path);

/// <summary>One of the map's sounds, or a piece of its music.</summary>
/// <param name="Number">Its number while the map is open.</param>
/// <param name="Name">Its name, without what the script puts in front of it.</param>
/// <param name="ScriptName">The whole name, as triggers have it.</param>
/// <param name="Path">The path of its file.</param>
/// <param name="Music">Whether it is music, of which only the file and the name count.</param>
/// <param name="Imported">Whether its file is one of the map's.</param>
/// <param name="FromGame">Whether the game has values for it, to which it can be reset.</param>
/// <param name="Changed">Whether it has others than those.</param>
/// <param name="Looping">Whether it starts again at its end.</param>
/// <param name="Is3D">Whether it comes from a place.</param>
/// <param name="StopOutOfRange">Whether it ends once it is too far away to hear.</param>
/// <param name="Volume">How loud it is.</param>
/// <param name="FadeIn">How fast it gets loud when it starts.</param>
/// <param name="FadeOut">How fast it gets quiet when it ends.</param>
/// <param name="Pitch">How high it is; 1 is as recorded.</param>
/// <param name="MinDistance">How near it is at its loudest.</param>
/// <param name="MaxDistance">From where on it gets no quieter.</param>
/// <param name="DistanceCutoff">From where on it is not heard.</param>
/// <param name="Effect">The name of its effect.</param>
/// <param name="Channel">The number of its channel.</param>
public sealed record SoundView(
    int Number,
    string Name,
    string ScriptName,
    string Path,
    bool Music,
    bool Imported,
    bool FromGame,
    bool Changed,
    bool Looping,
    bool Is3D,
    bool StopOutOfRange,
    int Volume,
    int FadeIn,
    int FadeOut,
    float Pitch,
    float MinDistance,
    float MaxDistance,
    float DistanceCutoff,
    string Effect,
    int Channel)
{
    /// <summary>A sound as the page shows it: with World Editor's usual number for each that the file leaves out.</summary>
    /// <param name="sound">The sound.</param>
    /// <param name="standard">The same with the game's values; null when the game has none for it.</param>
    internal static SoundView Of(OwnSound sound, OwnSound? standard)
    {
        var view = Of(sound);

        // Of music only the file and the name count.
        return standard == null || sound.Music ? view : view with { FromGame = true, Changed = view != Of(sound.WithValuesOf(standard)) };
    }

    private static SoundView Of(OwnSound sound)
    {
        var data = sound.Data;
        return new SoundView(
            sound.Number,
            data.Name.StartsWith(TriggerNames.SoundPrefix, StringComparison.Ordinal) ? data.Name[TriggerNames.SoundPrefix.Length..] : data.Name,
            data.Name,
            data.FilePath,
            sound.Music,
            data.Flags.HasFlag(OwnSound.Imported),
            FromGame: false,
            Changed: false,
            data.Flags.HasFlag(SoundFlags.Looping),
            data.Flags.HasFlag(SoundFlags.Is3DSound),
            data.Flags.HasFlag(SoundFlags.StopWhenOutOfRange),
            data.Volume < 0 ? SoundNumbers.Volume : data.Volume,
            data.FadeInRate,
            data.FadeOutRate,
            SoundNumbers.Or(data.Pitch, SoundNumbers.Pitch),
            SoundNumbers.Or(data.MinDistance, 0),
            SoundNumbers.Or(data.MaxDistance, SoundNumbers.MaxDistance),
            SoundNumbers.Or(data.DistanceCutoff, SoundNumbers.DistanceCutoff),
            data.EaxSetting ?? "",
            data.Channel == SoundChannel.Undefined ? 0 : (int)data.Channel);
    }
}
