using System.Text;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Imports;
using MoonwellEditor.Session;
using MoonwellEditor.Triggers;

namespace MoonwellEditor.Ai;

/// <summary>
/// The AIs in the open map: each is an imported <c>.wai</c>, and beside it is the script made from it, which a trigger starts. The
/// script follows every edit, but for one that somebody has written otherwise.
/// </summary>
/// <param name="map">The open map.</param>
/// <param name="functions">The functions an AI's conditions can have.</param>
internal sealed class MapAis(OpenMap map, GameFunctions functions)
{
    /// <summary>The extension of a script.</summary>
    public const string Script = ".ai";

    private IReadOnlyDictionary<string, MapAi> _all = new Dictionary<string, MapAi>();
    private int? _version;

    /// <summary>All of them, by their paths.</summary>
    public IReadOnlyDictionary<string, MapAi> All
    {
        get
        {
            if (_version != map.ImportsVersion)
            {
                _all = ReadAll();
                _version = map.ImportsVersion;
            }

            return _all;
        }
    }

    /// <summary>Why none of them can be edited, for the user; null when they can.</summary>
    public string? Problem => Imports.Problem;

    private ImportsPart Imports => map.Part<ImportsPart>();

    /// <summary>Changes one, and its script with it.</summary>
    /// <param name="part">The part that makes the edit.</param>
    /// <param name="ai">The AI.</param>
    /// <param name="make">Makes the AI as it is afterwards.</param>
    /// <exception cref="RefusedException">
    /// <see cref="AiError.AiUnreadable"/>, <see cref="ImportsError.ListFile"/>, or what <paramref name="make"/> refuses.
    /// </exception>
    public void Edit(IMapPart part, MapAi ai, Func<AiData, AiData> make)
    {
        var before = ai.Need();
        var after = make(before);
        var bytes = AiFile.Write(after);
        if (bytes.AsSpan().SequenceEqual(AiFile.Write(before)))
        {
            return;
        }

        var follows = ScriptOf(ai).State != AiScriptState.Other;
        map.Do(part, edit =>
        {
            Imports.Put(edit, ai.Path, bytes, replace: true);
            if (follows && Made(after).Script is { } script)
            {
                Imports.Put(edit, ScriptPath(ai.Path), script, replace: true);
            }
        });
    }

    /// <summary>Puts an AI into the map, with its script when one can be made, and gives its path.</summary>
    /// <param name="part">The part that makes the edit.</param>
    /// <param name="ai">The AI.</param>
    /// <param name="path">Its path in the map; <c>.wai</c> is added to one without.</param>
    /// <param name="replace">Whether it may take the place of files that are there.</param>
    /// <exception cref="RefusedException">
    /// <see cref="ImportsError.PathTaken"/>, <see cref="ImportsError.BadPath"/> or <see cref="ImportsError.ListFile"/>.
    /// </exception>
    public string Add(IMapPart part, AiData ai, string path, bool replace)
    {
        var there = "";
        map.Do(part, edit =>
        {
            there = Imports.Put(edit, WithExtension(path), AiFile.Write(ai), replace);
            if (Made(ai).Script is { } script)
            {
                Imports.Put(edit, ScriptPath(there), script, replace);
            }
        });
        return there;
    }

    /// <summary>A path in the folder for imported files that no AI and no script has yet.</summary>
    public string FreePath(string name) => Enumerable.Range(1, int.MaxValue)
        .Select(number => ImportList.Folder + name + (number == 1 ? "" : $"{number}") + AiFile.Extension)
        .First(path => !Imports.Has(path) && !Imports.Has(ScriptPath(path)));

    /// <summary>Gives one another path, and its script with it. What starts the script follows.</summary>
    /// <returns>The path as the map has it.</returns>
    /// <exception cref="RefusedException">What <see cref="ImportsPart.Move"/> refuses.</exception>
    public string Move(IMapPart part, MapAi ai, string path)
    {
        var to = WithExtension(path);
        map.Do(part, edit => Imports.Move(edit, FilesOf(ai).ToDictionary(file => file, file => file == ai.Path ? to : ScriptPath(to))));
        return All.Keys.First(each => each.Equals(ImportPath.Normal(to), StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Takes one out of the map, and its script with it.</summary>
    /// <exception cref="RefusedException"><see cref="ImportsError.ListFile"/>.</exception>
    public void Remove(IMapPart part, MapAi ai) => map.Do(part, edit => Imports.Remove(edit, FilesOf(ai)));

    /// <summary>Makes the script of one anew, whatever is there.</summary>
    /// <exception cref="RefusedException">
    /// <see cref="AiError.AiUnreadable"/>, <see cref="AiError.NoScript"/> or <see cref="ImportsError.ListFile"/>.
    /// </exception>
    public void WriteScript(IMapPart part, MapAi ai)
    {
        var script = AiPart.ScriptOf(ai.Need(), functions);
        map.Do(part, edit => Imports.Put(edit, ScriptPath(ai.Path), script, replace: true));
    }

    /// <summary>What there is to say of the script of one.</summary>
    /// <exception cref="RefusedException"><see cref="AiError.AiUnreadable"/>.</exception>
    public AiScriptView ScriptOf(MapAi ai)
    {
        var path = ScriptPath(ai.Path);
        var there = Imports.ReadImport(path);
        var (made, problem) = Made(ai.Need());
        var state = there == null ? AiScriptState.None
            : made == null ? AiScriptState.Old
            : IsSame(made, there) ? AiScriptState.Made
            : AiScriptState.Other;
        return new AiScriptView(path, state, problem);
    }

    private static string ScriptPath(string path) => Path.ChangeExtension(path, Script);

    private static string WithExtension(string path) =>
        path.TrimEnd().EndsWith(AiFile.Extension, StringComparison.OrdinalIgnoreCase) ? path : path.TrimEnd() + AiFile.Extension;

    // World Editor of old wrote a date and a number of its own into the comments.
    private static bool IsSame(byte[] one, byte[] other)
    {
        return Lines(one).SequenceEqual(Lines(other));

        static IEnumerable<string> Lines(byte[] script) => Encoding.Latin1.GetString(script).Split('\n')
            .Select(line => line.TrimEnd('\r')).Where(line => !line.StartsWith("//", StringComparison.Ordinal));
    }

    private IReadOnlyList<string> FilesOf(MapAi ai) =>
        ScriptPath(ai.Path) is var script && Imports.Has(script) ? [ai.Path, script] : [ai.Path];

    // The script, or why there is none.
    private (byte[]? Script, string? Problem) Made(AiData ai)
    {
        try
        {
            return (AiPart.ScriptOf(ai, functions), null);
        }
        catch (RefusedException exception) when (exception.Code is AiError.NoScript)
        {
            return (null, exception.Message);
        }
    }

    // What has not changed since is not read again.
    private Dictionary<string, MapAi> ReadAll()
    {
        var all = new Dictionary<string, MapAi>(StringComparer.OrdinalIgnoreCase);
        foreach (var (path, content) in Imports.With(AiFile.Extension))
        {
            if (_all.GetValueOrDefault(path) is { } known && known.Content == content)
            {
                all[path] = known;
            }
            else if (Imports.ReadImport(path) is { } bytes)
            {
                all[path] = Read(path, content, bytes);
            }
        }

        return all;
    }

    private MapAi Read(string path, object content, byte[] bytes)
    {
        try
        {
            return new MapAi(path, content, AiFile.Read(bytes, functions.Need()), null);
        }
        catch (InvalidDataException exception)
        {
            return new MapAi(path, content, null, exception.Message);
        }
    }
}

/// <summary>An AI in the map.</summary>
/// <param name="Path">Its path there.</param>
/// <param name="Content">Another one once the file has something else in it (<see cref="ImportsPart.With"/>).</param>
/// <param name="Now">The AI; null when it cannot be read.</param>
/// <param name="Unreadable">Why it cannot be read, for the user.</param>
internal sealed record MapAi(string Path, object Content, AiData? Now, string? Unreadable)
{
    /// <summary>The AI.</summary>
    /// <exception cref="RefusedException"><see cref="AiError.AiUnreadable"/>.</exception>
    public AiData Need() => Now ?? throw new RefusedException(AiError.AiUnreadable, Unreadable!);
}
