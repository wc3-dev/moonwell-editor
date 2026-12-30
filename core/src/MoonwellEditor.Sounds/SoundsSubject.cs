using MoonwellEditor.Bridge;
using MoonwellEditor.Session;

namespace MoonwellEditor.Sounds;

/// <summary>The open map's sounds and music, and the game's and the map's files that can become one.</summary>
/// <param name="map">The open map.</param>
public sealed class SoundsSubject(MapSubject map) : Subject("sounds")
{
    /// <inheritdoc/>
    public override IReadOnlyList<Command> Commands =>
    [
        Command.Of("list", () => Part.Shown()),
        Command.Of("game", () => Part.Game.All),
        Command.Of<SoundFileArgs, SoundFileView>("file", File),
        Command.Of<AddSoundsArgs, IReadOnlyList<int>>("add", args => Part.Add(args.Paths, args.Music)),
        Command.Do<RenameSoundArgs>("rename", args => Part.Rename(args.Number, args.Name)),
        Command.Do<SetSoundsArgs>("set", args => Part.Change(args)),
        Command.Do<SoundNumbersArgs>("reset", args => Part.Reset(args.Numbers)),
        Command.Do<SoundNumbersArgs>("remove", args => Part.Remove(args.Numbers)),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Errors => [typeof(SoundError), typeof(MapError)];

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Rules => [typeof(SoundRules)];

    private SoundPart Part => map.Need().Part<SoundPart>();

    private SoundFileView File(SoundFileArgs args)
    {
        var part = Part;
        var file = part.FileOf(args.Path);
        var own = part.OwnPathOf(args.Path);
        return new SoundFileView(file.Format, file.Milliseconds, own != null, own ?? part.Game.PathOf(args.Path) ?? args.Path);
    }
}

/// <summary>What <c>sounds.file</c> takes.</summary>
/// <param name="Path">The path of a sound's file, as the map or the game has it.</param>
public sealed record SoundFileArgs(string Path);

/// <summary>What <c>sounds.add</c> takes. It gives the numbers of the new sounds, in the order of their paths.</summary>
/// <param name="Paths">Paths of the game's sounds, or of files the map has.</param>
/// <param name="Music">Whether they become music, which plays over all else and which the script has as a text.</param>
public sealed record AddSoundsArgs(IReadOnlyList<string> Paths, bool Music);

/// <summary>What <c>sounds.rename</c> takes. Triggers and regions that have the sound follow.</summary>
/// <param name="Number">The sound's number.</param>
/// <param name="Name">Its new name, of which only the letters, the digits and <c>_</c> count.</param>
public sealed record RenameSoundArgs(int Number, string Name);

/// <summary>What takes the numbers of some of the map's sounds.</summary>
/// <param name="Numbers">The numbers.</param>
public sealed record SoundNumbersArgs(IReadOnlyList<int> Numbers);

/// <summary>What <c>sounds.set</c> takes. What is left out stays, and a number is kept to what it can be.</summary>
/// <param name="Numbers">The numbers of the sounds.</param>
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
public sealed record SetSoundsArgs(
    IReadOnlyList<int> Numbers,
    bool? Looping = null,
    bool? Is3D = null,
    bool? StopOutOfRange = null,
    int? Volume = null,
    int? FadeIn = null,
    int? FadeOut = null,
    float? Pitch = null,
    float? MinDistance = null,
    float? MaxDistance = null,
    float? DistanceCutoff = null,
    string? Effect = null,
    int? Channel = null);
