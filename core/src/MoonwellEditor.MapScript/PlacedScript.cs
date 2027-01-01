using Moonwell.MapFiles;
using MoonwellEditor.Files;
using War3Net.Build.Audio;
using War3Net.Build.Environment;
using War3Net.Build.Info;
using War3Net.Build.Script;
using War3Net.Build.Widget;

namespace MoonwellEditor.MapScript;

/// <summary>What a save does to a script.</summary>
/// <param name="Text">The script; null when it stays as it is.</param>
/// <param name="Notes">
/// For the user: why a part that should have changed was left as it is, and what the script uses that is gone.
/// </param>
/// <param name="Doodads">
/// The map's <c>war3map.doo</c> when it has to change for the script: with a mark on each destructable the script makes now
/// (<see cref="ScriptMade"/>). Null when it stays as it is saved.
/// </param>
public sealed record ScriptChange(string? Text, IReadOnlyList<string> Notes, byte[]? Doodads = null)
{
    /// <summary>
    /// The parts left as they were, by what a note calls them. A later save that is told what they were made from can still
    /// write them, and says again why when it cannot.
    /// </summary>
    public IReadOnlyList<string> Behind { get; init; } = [];

    /// <summary>Whether the triggers' code was left out.</summary>
    public bool TriggersBehind { get; init; }
}

/// <summary>
/// The parts of a map's script that World Editor makes from the map's files: placed units and items
/// (<c>war3mapUnits.doo</c>), destructables (<c>war3map.doo</c>), regions (<c>war3map.w3r</c>), cameras (<c>war3map.w3c</c>),
/// sounds (<c>war3map.w3s</c>) and, from <c>war3map.w3i</c>, the camera bounds, start locations, random groups, item tables and the tileset's light and
/// sounds. The game makes doodads from <c>war3map.doo</c> itself.
/// </summary>
/// <remarks>
/// Only these are written again, as World Editor writes them; the rest of the script stays as it is. A part is written only
/// when what would be written for the files as they were is what the script has, so one that was changed by hand, or that an
/// unknown World Editor wrote, is left alone.
/// </remarks>
public static class PlacedScript
{
    /// <summary>
    /// The object files the parts take values from: units and their abilities, items and destructables. The script has a unit's
    /// team colour, for one, so it changes with that.
    /// </summary>
    public static IReadOnlyList<string> ObjectFiles { get; } =
    [
        "war3map.w3u", "war3mapSkin.w3u", "war3map.w3a", "war3mapSkin.w3a", "war3map.w3t", "war3mapSkin.w3t", "war3map.w3b", "war3mapSkin.w3b",
    ];

    /// <summary>
    /// The map's files the parts and the heading are made from, and those with the user's own code, which is told from the parts by them.
    /// </summary>
    public static IReadOnlyList<string> SourceFiles { get; } =
    [
        MapUnits.FileName, MapDoodads.FileName, MapRegions.FileName, MapCameras.FileName, MapSounds.FileName, MapInfo.FileName, MapEnvironment.FileName,
        LightFile.FileName, MapCustomTextTriggers.FileName, MapTriggers.FileName, WtsFile.FileName, .. ObjectFiles,
    ];

    /// <summary>
    /// The script <paramref name="script"/>, made from <paramref name="before"/>, with each part that
    /// <paramref name="after"/> changes written again, and with the triggers' code when a save writes that. Code that cannot
    /// go in leaves the triggers in the script as they were, and a note says why.
    /// </summary>
    /// <param name="script">The script; its line ends are kept.</param>
    /// <param name="before">What the script was made from.</param>
    /// <param name="after">The same as it is saved.</param>
    /// <param name="changed">The names of the files the save writes, and of the sounds' files that are other ones than the script's.</param>
    /// <param name="triggers">The triggers' code, when the save writes it again; null when the script's stays.</param>
    /// <param name="marks">Whether <c>war3map.doo</c> can be changed too.</param>
    /// <param name="behind">
    /// What each part that an earlier save left behind was made from, by what a note calls it (<see cref="ScriptChange.Behind"/>).
    /// </param>
    public static ScriptChange Write(
        string script,
        ScriptSources before,
        ScriptSources after,
        IReadOnlySet<string> changed,
        TriggerCode? triggers = null,
        bool marks = true,
        IReadOnlyDictionary<string, ScriptSources>? behind = null) =>
        ScriptSave.Write(new ScriptJob(script, before, after, changed, triggers, marks, behind));

    /// <summary>
    /// The code that only the script has, such as all triggers of a protected map, for a note: functions by their names, and lines of those
    /// that World Editor makes. A script that is made anew from the map's files is without it. Null for none.
    /// </summary>
    /// <param name="script">The script.</param>
    /// <param name="sources">What it was made from.</param>
    /// <param name="triggers">The code of the triggers it was made with.</param>
    /// <param name="behind">What its parts that earlier saves left behind were made from (<see cref="Write"/>).</param>
    public static string? Alone(
        string script, ScriptSources sources, TriggerCode triggers, IReadOnlyDictionary<string, ScriptSources>? behind = null)
    {
        var files = new PlacedFiles(sources);

        // An optimiser can end lines with a \r alone, which the game reads as the end of one too.
        var old = new Script(script.ReplaceLineEndings("\n"), files.Lua, files.UserCode);
        var told = FromScript.In(old, files, []);
        files = new PlacedFiles(sources) { FromScript = told };
        var set = old.SetThings();
        var blank = ScriptFile.NameOf(files.Info.ScriptLanguage);
        var alone = old.NotIn(
        [
            .. ScriptFile.TextOf(BlankMap.Files(files.Lua, [blank])[blank]!)!.ReplaceLineEndings("\n").Split('\n'),
            .. PlacedPart.All.SelectMany(part => part.Write(
                behind?.GetValueOrDefault(part.Title) is { } late ? new PlacedFiles(late) { FromScript = told } : files, part.NamesIn(old, set)).All),
            .. triggers.Header, .. triggers.Natives, .. triggers.Scripts.SelectMany(item => item.Lines), .. triggers.Functions, .. triggers.InitGlobals,
            .. triggers.Variables, .. triggers.TriggerVariables, .. triggers.Watched,
        ]);

        // All of an optimised script can be one line.
        const int Longest = 60;
        return alone.Count == 0 ? null : ScriptSave.Listed(
            [.. alone.Select(code => code.ReplaceLineEndings(" ")).Select(code => code.Length > Longest ? code[..Longest] + "…" : code)]);
    }

    /// <summary>
    /// The parts that a save changes, by what a note calls them. One that cannot write the script leaves all of them behind.
    /// </summary>
    /// <param name="changed">The names of the files the save writes.</param>
    public static IReadOnlyList<string> PartsFrom(IReadOnlySet<string> changed) =>
        [.. PlacedPart.All.Where(part => part.IsMadeFrom(changed)).Select(part => part.Title)];

    /// <summary>
    /// The map's <c>war3map.doo</c> for a script that stays as it was: with the marks from before, as that goes on making the
    /// destructables it made. Null when it has them, or cannot be read.
    /// </summary>
    /// <param name="before">Gives a file of the map as it was before the save.</param>
    /// <param name="after">The same as it is saved.</param>
    public static byte[]? KeepMarks(Func<string, byte[]?> before, Func<string, byte[]?> after)
    {
        return Files(after).KeepMarks(Files(before));

        static PlacedFiles Files(Func<string, byte[]?> read) => new(new ScriptSources(read, (_, _) => null, _ => false));
    }

    /// <summary>Whether the heading of the script says something else after a save: the map's name, or who made it.</summary>
    /// <param name="before">Gives a file of the map as it was before the save.</param>
    /// <param name="after">The same as it is saved.</param>
    public static bool OtherHeading(Func<string, byte[]?> before, Func<string, byte[]?> after)
    {
        return Heading(before) != Heading(after);

        static ScriptHeading? Heading(Func<string, byte[]?> read) => new PlacedFiles(new ScriptSources(read, (_, _) => null, _ => false)).Heading;
    }

    /// <summary>The names that the map's sounds have their files by; none when their list cannot be read.</summary>
    /// <param name="read">Gives a file of the map; null when it has none.</param>
    public static IReadOnlySet<string> SoundFiles(Func<string, byte[]?> read)
    {
        try
        {
            return new PlacedFiles(new ScriptSources(read, (_, _) => null, _ => false)).Sounds
                .Select(sound => sound.FilePath.Replace('/', '\\')).ToHashSet(StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // War3Net throws whatever a broken file makes it throw.
            return new HashSet<string>();
        }
    }

    /// <summary>
    /// For tests: a part written for the files although nothing changed. Whether the files or the script have anything of it,
    /// where the script first differs from what is written (null when it does not), and the script with the part put in, to
    /// compare byte for byte (null when it differs or cannot be put in).
    /// </summary>
    internal static (bool Any, string? Difference, string? Text) Rewrite(string text, ScriptSources sources, PlacedPart part)
    {
        var files = new PlacedFiles(sources);
        var script = new Script(text, files.Lua, files.UserCode);
        files = new PlacedFiles(sources) { FromScript = FromScript.In(script, files, []) };
        var have = part.Cut(script);
        var written = part.Write(files, part.NamesIn(script, script.SetThings()));
        var difference = have.Difference(written);
        return (have.Any || written.Any, difference, difference == null && part.Put(script, written) ? script.ToString() : null);
    }
}
