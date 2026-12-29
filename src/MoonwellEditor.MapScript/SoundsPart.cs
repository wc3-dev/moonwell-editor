using MoonwellEditor.Files;
using MoonwellEditor.Files.Sounds;
using War3Net.Build.Audio;
using War3Net.CodeAnalysis;
using War3Net.CodeAnalysis.Jass;
using War3Net.CodeAnalysis.Jass.Extensions;

namespace MoonwellEditor.MapScript;

/// <summary>
/// The sounds and the music: a variable for each, which <c>InitSounds</c> sets. A sound of the game's names the row of the game's
/// sound tables it has its values from, and only what differs from those is set after that.
/// </summary>
internal sealed class SoundsPart : PlacedPart
{
    // World Editor's length of a sound whose file it cannot read.
    private const int UnknownLength = 4000;

    public override string Title => Texts.Get("script.part.sounds");

    public override IReadOnlyList<string> Files => [MapSounds.FileName];

    protected override IReadOnlyList<Section> Sections => [Section.Sounds];

    protected override IReadOnlyList<string> Calls => ["InitSounds"];

    protected override string Kind => "gg_snd_";

    /// <summary>
    /// Another file at the same path plays for another time. The files that a save has changed are the script's sources and those of
    /// sounds, whatever these are called.
    /// </summary>
    public override bool IsMadeFrom(IReadOnlySet<string> changed) =>
        base.IsMadeFrom(changed) || changed.Any(name => !PlacedScript.SourceFiles.Contains(name));

    public override Content Write(PlacedFiles files, IReadOnlySet<string> names)
    {
        if (files.Sounds.Count == 0)
        {
            return new Content();
        }

        return new Content
        {
            Variables = [.. files.Sounds.Select(sound => Variable(files, sound))],
            Calls = Calls,
        }.With(Section.Sounds, ScriptLines.Functions(files, writer =>
        {
            writer.WriteFunction("InitSounds");
            foreach (var sound in files.Sounds)
            {
                Sound(writer, files, sound);
            }

            writer.EndFunction();
            writer.WriteLine();
        }));
    }

    // Music is a text in the script: what plays it takes its file or its name.
    private static string Variable(PlacedFiles files, Sound sound) => (files.Lua, IsMusic(sound)) switch
    {
        (true, true) => $"{sound.Name} = \"\"",
        (false, true) => $"    {"string",-23} {sound.Name}",
        _ => ScriptLines.Variables(files, "sound", [sound.Name])[0],
    };

    private static void Sound(IndentedTextWriter writer, PlacedFiles files, Sound sound)
    {
        var name = sound.Name;
        if (IsMusic(sound))
        {
            writer.WriteSet(name, JassLiteral.String(string.IsNullOrEmpty(sound.SoundName) ? sound.FilePath : sound.SoundName));
            return;
        }

        writer.WriteSet(name, JassExpression.InvokeSpaced(
            "CreateSound",
            JassLiteral.String(sound.FilePath),
            JassLiteral.Bool(sound.Flags.HasFlag(SoundFlags.Looping)),
            JassLiteral.Bool(sound.Flags.HasFlag(SoundFlags.Is3DSound)),
            JassLiteral.Bool(sound.Flags.HasFlag(SoundFlags.StopWhenOutOfRange)),
            JassLiteral.Int(sound.FadeInRate),
            JassLiteral.Int(sound.FadeOutRate),
            JassLiteral.String(sound.EaxSetting)));
        // One that the game does not have counts for nothing.
        var label = string.IsNullOrEmpty(sound.SoundName) ? null : files.SoundLabel(sound.SoundName);
        var row = files.FromScript.Rows.Of(sound);
        if (label != null || row != null)
        {
            writer.WriteCall("SetSoundParamsFromLabel", name, JassLiteral.String(row ?? sound.SoundName));
        }

        Dialogue(writer, sound, files.Lua);
        if (LengthOf(files, sound) is not SoundLengths.NotSaid and var length)
        {
            writer.WriteCall("SetSoundDuration", name, JassLiteral.Int(length));
        }

        if (row != null)
        {
            OlderValues(writer, sound);
        }
        else
        {
            Values(writer, sound, label);
        }
    }

    // What a unit's face does while it says something, and what is written under it. In Lua World Editor (3.0.1) writes the keys of
    // the texts only together with the face, and then those of none too. In JASS it writes each that is there.
    private static void Dialogue(IndentedTextWriter writer, Sound sound, bool lua)
    {
        var face = !string.IsNullOrEmpty(sound.FacialAnimationLabel) && !string.IsNullOrEmpty(sound.FacialAnimationGroupLabel);
        if (face)
        {
            writer.WriteCall("SetSoundFacialAnimationLabel", sound.Name, JassLiteral.String(sound.FacialAnimationLabel));
            writer.WriteCall("SetSoundFacialAnimationGroupLabel", sound.Name, JassLiteral.String(sound.FacialAnimationGroupLabel));
            writer.WriteCall("SetSoundFacialAnimationSetFilepath", sound.Name, JassLiteral.String(sound.FacialAnimationSetFilepath));
        }

        Key("SetDialogueSpeakerNameKey", sound.DialogueSpeakerNameKey);
        Key("SetDialogueTextKey", sound.DialogueTextKey);

        void Key(string native, int key)
        {
            if (lua ? face : key != SoundsFile.NoText)
            {
                writer.WriteCall(native, sound.Name, JassLiteral.String($"TRIGSTR_{JassLiteral.Int(key)}"));
            }
        }
    }

    // A value that the file leaves out is World Editor's own, not the row's. Of a sound with a row only those are set that differ
    // from the row's, as a pitch of 0.8 always does.
    private static void Values(IndentedTextWriter writer, Sound sound, SoundLabel? label)
    {
        var name = sound.Name;
        var channel = sound.Channel == SoundChannel.Undefined ? 0 : (int)sound.Channel;
        if (channel != label?.Channel)
        {
            writer.WriteCall("SetSoundChannel", name, JassLiteral.Int(channel));
        }

        writer.WriteCall("SetSoundVolume", name, JassLiteral.Int(sound.Volume));
        var pitch = SoundNumbers.Or(sound.Pitch, SoundNumbers.Pitch);
        if (pitch != label?.Pitch)
        {
            writer.WriteCall("SetSoundPitch", name, JassLiteral.Real(pitch));
        }

        if (!sound.Flags.HasFlag(SoundFlags.Is3DSound))
        {
            return;
        }

        var (min, max) = (SoundNumbers.Or(sound.MinDistance, 0), SoundNumbers.Or(sound.MaxDistance, SoundNumbers.MaxDistance));
        if (label == null || (min, max) != (label.MinDistance, label.MaxDistance))
        {
            writer.WriteCall("SetSoundDistances", name, JassLiteral.Real(min), JassLiteral.Real(max));
        }

        var cutoff = SoundNumbers.Or(sound.DistanceCutoff, SoundNumbers.DistanceCutoff);
        if (cutoff != label?.DistanceCutoff)
        {
            writer.WriteCall("SetSoundDistanceCutoff", name, JassLiteral.Real(cutoff));
        }

        // The tables say nothing of a cone.
        var cone = (SoundNumbers.Or(sound.ConeAngleInside, 0), SoundNumbers.Or(sound.ConeAngleOutside, 0),
            sound.ConeOutsideVolume == -1 ? SoundNumbers.Volume : sound.ConeOutsideVolume);
        if (label == null || cone != (0, 0, SoundNumbers.Volume))
        {
            writer.WriteCall(
                "SetSoundConeAngles", name, JassLiteral.Real(cone.Item1), JassLiteral.Real(cone.Item2), JassLiteral.Int(cone.Item3));
        }

        var (x, y, z) = (SoundNumbers.Or(sound.ConeOrientation.X, 0), SoundNumbers.Or(sound.ConeOrientation.Y, 0),
            SoundNumbers.Or(sound.ConeOrientation.Z, 0));
        if (label == null || (x, y, z) != (0, 0, 0))
        {
            writer.WriteCall("SetSoundConeOrientation", name, JassLiteral.Real(x), JassLiteral.Real(y), JassLiteral.Real(z));
        }
    }

    // World Editor before 1.31 left to its row what the file leaves out of a sound of the game's, and the file does not name that row.
    // Later ones lose it.
    private static void OlderValues(IndentedTextWriter writer, Sound sound)
    {
        var name = sound.Name;
        if (sound.Channel != SoundChannel.Undefined)
        {
            writer.WriteCall("SetSoundChannel", name, JassLiteral.Int((int)sound.Channel));
        }

        if (sound.Volume != -1)
        {
            writer.WriteCall("SetSoundVolume", name, JassLiteral.Int(sound.Volume));
        }

        if (sound.Pitch != SoundNumbers.Unset)
        {
            writer.WriteCall("SetSoundPitch", name, JassLiteral.Real(sound.Pitch));
        }

        if (!sound.Flags.HasFlag(SoundFlags.Is3DSound))
        {
            return;
        }

        if (sound.MinDistance != SoundNumbers.Unset || sound.MaxDistance != SoundNumbers.Unset)
        {
            writer.WriteCall(
                "SetSoundDistances", name, JassLiteral.Real(SoundNumbers.Or(sound.MinDistance, 0)),
                JassLiteral.Real(SoundNumbers.Or(sound.MaxDistance, SoundNumbers.MaxDistance)));
        }

        if (sound.DistanceCutoff != SoundNumbers.Unset)
        {
            writer.WriteCall("SetSoundDistanceCutoff", name, JassLiteral.Real(sound.DistanceCutoff));
        }
    }

    private static int LengthOf(PlacedFiles files, Sound sound) =>
        files.FromScript.Lengths.Of(sound) ?? (files.SoundLength(sound.FilePath) is > 0 and var length ? length : UnknownLength);

    private static bool IsMusic(Sound sound) => sound.Flags.HasFlag(SoundFlags.Music);
}
