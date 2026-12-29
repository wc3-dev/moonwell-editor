using System.Reflection;
using MoonwellEditor.Files.Sounds;
using MoonwellEditor.MapScript;
using War3Net.Build.Audio;

namespace MoonwellEditor.Sounds;

/// <summary>One of the map's sounds, or a piece of its music. What it has never changes: an edit gives the map another one.</summary>
/// <param name="Number">Its number while the map is open.</param>
/// <param name="Data">What <c>war3map.w3s</c> has of it.</param>
internal sealed record OwnSound(int Number, Sound Data)
{
    /// <summary>What the file says of a sound whose file is one of the map's.</summary>
    public const SoundFlags Imported = SoundFlags.UNK16;

    // How the file says that a sound has no text of a dialogue, and that it is none.
    private const int NoText = -1;
    private const int NoDialogue = 1;

    // The values of a sound of no row of the game's.
    private const int OwnPriority = 100;

    // What World Editor gives a piece of the game's music. The script does not have it.
    private static readonly SoundLabel OfMusic =
        new("", SoundNumbers.Volume, SoundNumbers.Pitch, 0, 10, 11, 600, 3500, SoundNumbers.DistanceCutoff, true, false, GameSounds.DefaultEffect);

    private static readonly PropertyInfo[] Values = typeof(Sound).GetProperties();

    /// <summary>Its name in the script.</summary>
    public string Name => Data.Name;

    /// <summary>Whether it is music, which the script has as a text.</summary>
    public bool Music => Data.Flags.HasFlag(SoundFlags.Music);

    /// <summary>A sound of the map's file. An older layout has less, for which it gets what says that there is none.</summary>
    public static OwnSound Read(int number, Sound data, MapSoundsFormatVersion version)
    {
        if (version < MapSoundsFormatVersion.v2)
        {
            data.DialogueTextKey = data.DialogueSpeakerNameKey = NoText;
        }

        if (version < MapSoundsFormatVersion.v3)
        {
            data.Unk11 = NoDialogue;
        }

        return new OwnSound(number, data);
    }

    /// <summary>One of the game's sounds as World Editor adds it to a map.</summary>
    /// <param name="number">Its number.</param>
    /// <param name="name">Its name in the script.</param>
    /// <param name="sound">The game's sound.</param>
    /// <param name="label">The values it has in the game; null for one without.</param>
    /// <param name="music">Whether it is used as music.</param>
    public static OwnSound OfGame(int number, string name, GameSound sound, SoundLabel? label, bool music)
    {
        if (label == null)
        {
            return new OwnSound(number, New(name, sound.Path, music ? SoundFlags.Music : 0));
        }

        var values = label.OfMusic ? OfMusic : label;
        var flags = (values.Is3D ? SoundFlags.Is3DSound | SoundFlags.StopWhenOutOfRange : 0)
            | (values.Looping ? SoundFlags.Looping : 0)
            | (music ? SoundFlags.Music : 0);
        var data = New(name, sound.Path, flags);
        data.SoundName = label.Label;
        data.EaxSetting = values.Effect;
        data.Volume = values.Volume;
        data.Pitch = Stored((float)values.Pitch, SoundNumbers.Pitch);
        data.PitchVariance = Stored(values.PitchVariance, 0);
        data.Priority = values.Priority;
        data.Channel = values.Channel == 0 ? SoundChannel.Undefined : (SoundChannel)values.Channel;
        data.MinDistance = Stored(values.MinDistance, 0);
        data.MaxDistance = Stored(values.MaxDistance, SoundNumbers.MaxDistance);
        data.DistanceCutoff = Stored(values.DistanceCutoff ?? SoundNumbers.DistanceCutoff, SoundNumbers.DistanceCutoff);
        data.ConeAngleInside = data.ConeAngleOutside = SoundNumbers.Unset;
        data.ConeOutsideVolume = -1;
        data.ConeOrientation = new(SoundNumbers.Unset);
        return new OwnSound(number, data);
    }

    /// <summary>A sound of a file that the map has itself, as World Editor adds it.</summary>
    public static OwnSound OfMap(int number, string name, string path, bool music) =>
        new(number, New(name, path.Replace('\\', '/'), Imported | (music ? SoundFlags.Music : 0)));

    /// <summary>
    /// The same sound with another path for its file, which is one of the map's: the game's have theirs. The script plays a piece of the
    /// game's music by its name, which is not that of a file at another path: it is music of the map's own from then on.
    /// </summary>
    /// <param name="path">The path.</param>
    /// <param name="game">The game's sounds.</param>
    public OwnSound At(string path, GameSounds game) => With(data =>
    {
        data.FilePath = path;
        var there = game.Find(path);
        if (Music && !string.IsNullOrEmpty(data.SoundName)
            && !data.SoundName.Equals(there?.Label, StringComparison.OrdinalIgnoreCase))
        {
            data.SoundName = "";
            data.Flags |= Imported;
        }

        if (there == null)
        {
            data.Flags |= Imported;
        }
    });

    /// <summary>The same sound with something changed.</summary>
    public OwnSound With(Action<Sound> change)
    {
        var copy = new Sound();
        foreach (var value in Values)
        {
            value.SetValue(copy, value.GetValue(Data));
        }

        change(copy);
        return this with { Data = copy };
    }

    /// <summary>The same sound with another's values: all but its name, its file and what belongs to a dialogue.</summary>
    public OwnSound WithValuesOf(OwnSound other) => With(data =>
    {
        const SoundFlags own = SoundFlags.Music | Imported;
        data.Flags = (data.Flags & own) | (other.Data.Flags & ~own);
        data.EaxSetting = other.Data.EaxSetting;
        (data.FadeInRate, data.FadeOutRate) = (other.Data.FadeInRate, other.Data.FadeOutRate);
        (data.Volume, data.Pitch, data.PitchVariance) = (other.Data.Volume, other.Data.Pitch, other.Data.PitchVariance);
        (data.Priority, data.Channel) = (other.Data.Priority, other.Data.Channel);
        (data.MinDistance, data.MaxDistance, data.DistanceCutoff) =
            (other.Data.MinDistance, other.Data.MaxDistance, other.Data.DistanceCutoff);
        (data.ConeAngleInside, data.ConeAngleOutside) = (other.Data.ConeAngleInside, other.Data.ConeAngleOutside);
        (data.ConeOutsideVolume, data.ConeOrientation) = (other.Data.ConeOutsideVolume, other.Data.ConeOrientation);
    });

    /// <summary>Whether two hold the same.</summary>
    public bool IsSame(OwnSound other) =>
        ReferenceEquals(Data, other.Data) || Values.All(value => Equals(value.GetValue(Data), value.GetValue(other.Data)));

    /// <summary>
    /// How the file has a number: World Editor leaves out of a sound of the game's what is its own usual one.
    /// </summary>
    public static float Stored(float value, float usual) => value == usual ? SoundNumbers.Unset : value;

    // As World Editor makes one of an imported file.
    private static Sound New(string name, string path, SoundFlags flags) => new()
    {
        Name = name,
        FilePath = path,
        EaxSetting = GameSounds.DefaultEffect,
        Flags = flags,
        Volume = SoundNumbers.Volume,
        Pitch = SoundNumbers.Pitch,
        Priority = OwnPriority,
        Channel = SoundChannel.General,
        MaxDistance = SoundNumbers.MaxDistance,
        DistanceCutoff = SoundNumbers.DistanceCutoff,
        ConeOutsideVolume = SoundNumbers.Volume,
        SoundName = "",
        DialogueTextKey = NoText,
        Unk2 = "",
        DialogueSpeakerNameKey = NoText,
        Unk5 = "",
        Unk7 = "",
        FacialAnimationLabel = "",
        FacialAnimationGroupLabel = "",
        FacialAnimationSetFilepath = "",
        Unk11 = NoDialogue,
    };
}
