using War3Net.Build.Audio;
using War3Net.Build.Extensions;

namespace MoonwellEditor.MapScript;

/// <summary>
/// The sounds' file, <c>war3map.w3s</c>. World Editor 1.32 gave a sound the texts of a dialogue. War3Net leaves those of a file from
/// before that at 0, which is the number of a text.
/// </summary>
public static class SoundsFile
{
    /// <summary>How the file says that a sound has no text of a dialogue.</summary>
    public const int NoText = -1;

    /// <summary>How the file says that a sound is of no dialogue.</summary>
    public const int NoDialogue = 1;

    /// <summary>Reads the file. A sound of an older layout, which has less, gets what says that there is none.</summary>
    public static MapSounds Read(BinaryReader reader)
    {
        var file = reader.ReadMapSounds();
        foreach (var sound in file.Sounds)
        {
            if (file.FormatVersion < MapSoundsFormatVersion.v2)
            {
                sound.DialogueTextKey = sound.DialogueSpeakerNameKey = NoText;
            }

            if (file.FormatVersion < MapSoundsFormatVersion.v3)
            {
                sound.Unk11 = NoDialogue;
            }
        }

        return file;
    }
}
