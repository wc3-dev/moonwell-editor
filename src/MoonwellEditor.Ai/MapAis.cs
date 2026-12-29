using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Imports;
using MoonwellEditor.Session;
using MoonwellEditor.Triggers;

namespace MoonwellEditor.Ai;

/// <summary>
/// The AIs in the open map: each is an imported <c>.wai</c>, and beside it is the script made from it, which a trigger starts. The
/// script follows every edit, but for one that somebody has written otherwise, or that nobody knows where it is from.
/// </summary>
/// <param name="map">The open map.</param>
/// <param name="functions">The functions an AI's conditions can have.</param>
internal sealed class MapAis(OpenMap map, GameFunctions functions)
{
    /// <summary>The extension of a script.</summary>
    public const string Script = ".ai";

    private IReadOnlyDictionary<string, MapAi> _all = new Dictionary<string, MapAi>();
    private int? _version;

    // What was read or made of what each file had in it, which an undo gives back. Read again it would have other functions in its
    // conditions, which are known by their numbers (FunctionView.Id).
    private readonly ConditionalWeakTable<object, AiData> _known = [];

    // The scripts that were made of an AI while the map is open, by what they say (KeyOf). Any other beside an AI that none can be made
    // of may be somebody's own.
    private readonly HashSet<string> _made = [];

    /// <summary>All of them, by their paths.</summary>
    public IReadOnlyDictionary<string, MapAi> All
    {
        get
        {
            var missed = _all.Values.Where(ai => ai.Missed).ToList();
            if (_version != map.ImportsVersion || missed.Count > 0)
            {
                _all = ReadAll();
                _version = map.ImportsVersion;
                if (missed.Exists(ai => _all.GetValueOrDefault(ai.Path)?.Missed != true))
                {
                    map.Found(map.Part<AiPart>());
                }
            }

            return _all;
        }
    }

    /// <summary>Why none of them can be edited, for the user; null when they can.</summary>
    public string? Problem => Imports.Problem;

    private ImportsPart Imports => map.Part<ImportsPart>();

    /// <summary>The path of the script of an AI, by that of the AI.</summary>
    public static string ScriptPath(string path) => Path.ChangeExtension(path, Script);

    /// <summary>Changes one, and its script with it.</summary>
    /// <param name="part">The part that makes the edit.</param>
    /// <param name="ai">The AI.</param>
    /// <param name="make">Makes the AI as it is afterwards.</param>
    /// <exception cref="RefusedException">
    /// <see cref="AiError.AiUnreadable"/>, <see cref="MapError.ChangedOnDisk"/>, <see cref="ImportsError.ListFile"/>, or what
    /// <paramref name="make"/> refuses.
    /// </exception>
    public void Edit(IMapPart part, MapAi ai, Func<AiData, AiData> make)
    {
        var before = ai.Need();
        var after = make(before);
        var (was, bytes) = (AiFile.Write(before), AiFile.Write(after));
        if (bytes.AsSpan().SequenceEqual(was))
        {
            return;
        }

        // The edit is made of what was read, which another program may have changed since. One that did not is held from now on.
        if ((MissingFiles.TryRead(() => Imports.ReadImport(ai.Path), out var now) && !now.AsSpan().SequenceEqual(was))
            || !Imports.ReadToEdit(ai.Path).AsSpan().SequenceEqual(was))
        {
            throw new RefusedException(MapError.ChangedOnDisk, Texts.Get("ai.changedOnDisk", ("name", ai.Path)));
        }

        var follows = Follows(ai);
        map.Do(part, edit =>
        {
            Imports.Put(edit, ai.Path, bytes, replace: true);
            _known.AddOrUpdate(Imports.With(AiFile.Extension).First(file => file.Path == ai.Path).Content, after);
            if (follows && MadeFor(ai.Path, after).Script is { } script)
            {
                // Whether it follows was decided by the one that is there now.
                Imports.ReadToEdit(ScriptPath(ai.Path));
                PutScript(edit, ai.Path, script);
            }
        });
    }

    /// <summary>
    /// Gives the path in the map of an AI in its folder. One that came there since the map was opened is among the map's from now on. One
    /// that the user took out, and that is there until a save, is put in again, as an edit.
    /// </summary>
    /// <param name="part">The part that makes the edit.</param>
    /// <param name="path">Its path in the map.</param>
    /// <param name="file">Its full path.</param>
    /// <exception cref="RefusedException">
    /// <see cref="AiError.AiUnreadable"/>, <see cref="MapError.OutsideFile"/>, or what <see cref="Add"/> refuses.
    /// </exception>
    public string Open(IMapPart part, string path, string file)
    {
        // The map's list can have named it before it was there.
        _version = null;
        return Imports.Finds(path) && All.GetValueOrDefault(ImportPath.Normal(path)) is { } there
            ? there.Path
            : Add(part, AiPart.Read(OutsideFiles.ReadNow(file), functions.Need()), path, replace: false);
    }

    /// <summary>Puts an AI into the map, with its script when one can be made, and gives its path.</summary>
    /// <param name="part">The part that makes the edit.</param>
    /// <param name="ai">The AI.</param>
    /// <param name="path">Its path in the map; <c>.wai</c> is added to one without.</param>
    /// <param name="replace">
    /// Whether it may take the place of files that are there, the script among them: that goes also when none can be made of this AI.
    /// </param>
    /// <exception cref="RefusedException">
    /// <see cref="ImportsError.PathTaken"/>, <see cref="ImportsError.BadPath"/> or <see cref="ImportsError.ListFile"/>.
    /// </exception>
    public string Add(IMapPart part, AiData ai, string path, bool replace)
    {
        var to = WithExtension(path);
        if (!replace && Imports.Finds(ScriptPath(to)))
        {
            throw new RefusedException(ImportsError.PathTaken, Texts.Get("imports.taken", ("path", ScriptPath(to))));
        }

        return Put(part, ai, to, replace, withScript: true);
    }

    /// <summary>
    /// Puts an AI into the map in place of the one that is there, if any, and gives its path. The script does as in an edit: one that is
    /// not the editor's stays.
    /// </summary>
    /// <param name="part">The part that makes the edit.</param>
    /// <param name="ai">The AI.</param>
    /// <param name="path">Its path in the map; <c>.wai</c> is added to one without.</param>
    /// <exception cref="RefusedException"><see cref="ImportsError.BadPath"/> or <see cref="ImportsError.ListFile"/>.</exception>
    public string Save(IMapPart part, AiData ai, string path)
    {
        var to = WithExtension(path);
        var withScript = Imports.Finds(to) && All.GetValueOrDefault(ImportPath.Normal(to)) is { } there
            ? Follows(there)
            : !Imports.Finds(ScriptPath(to));
        return Put(part, ai, to, replace: true, withScript);
    }

    /// <summary>Puts a file into the map that is only made from an AI, in place of one that is there, and gives its path.</summary>
    /// <exception cref="RefusedException"><see cref="ImportsError.BadPath"/> or <see cref="ImportsError.ListFile"/>.</exception>
    public string Put(IMapPart part, string path, byte[] bytes)
    {
        var there = "";
        map.Do(part, edit => there = Put(edit, path, bytes));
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
        map.Do(part, edit => PutScript(edit, ai.Path, script));
    }

    /// <summary>What there is to say of the script of one.</summary>
    /// <exception cref="RefusedException"><see cref="AiError.AiUnreadable"/>.</exception>
    public AiScriptView ScriptOf(MapAi ai)
    {
        var (_, problem) = MadeFor(ai.Path, ai.Need());
        return new AiScriptView(ScriptPath(ai.Path), StateOf(ai), problem);
    }

    /// <summary>
    /// The map takes the place of another one in the editor, which was the same: the scripts that were made in that are the editor's here.
    /// </summary>
    public void TakeOver(MapAis from) => _made.UnionWith(from._made);

    private static string WithExtension(string path) =>
        path.TrimEnd().EndsWith(AiFile.Extension, StringComparison.OrdinalIgnoreCase) ? path : path.TrimEnd() + AiFile.Extension;

    // The same for scripts that do the same. World Editor of old wrote a date and a number of its own into the comments.
    private static string KeyOf(byte[] script)
    {
        var lines = Encoding.Latin1.GetString(script).Split('\n')
            .Select(line => line.TrimEnd('\r')).Where(line => !line.StartsWith("//", StringComparison.Ordinal));
        return Convert.ToHexString(SHA256.HashData(Encoding.Latin1.GetBytes(string.Join('\n', lines))));
    }

    private IReadOnlyList<string> FilesOf(MapAi ai) =>
        ScriptPath(ai.Path) is var script && Imports.Finds(script) ? [ai.Path, script] : [ai.Path];

    // Whether another script takes the place of the one that is there, or of none.
    private bool Follows(MapAi ai) => StateOf(ai) != AiScriptState.Other;

    private AiScriptState StateOf(MapAi ai)
    {
        // Of one that cannot be read nobody knows whose it is.
        if (!MissingFiles.TryRead(() => Imports.ReadImport(ScriptPath(ai.Path)), out var there))
        {
            return AiScriptState.Other;
        }

        if (there == null)
        {
            return AiScriptState.None;
        }

        var key = KeyOf(there);
        if (ai.Now == null || Made(ai.Now).Script is not { } script)
        {
            return _made.Contains(key) ? AiScriptState.Old : AiScriptState.Other;
        }

        if (key != KeyOf(script))
        {
            return AiScriptState.Other;
        }

        _made.Add(key);
        return AiScriptState.Made;
    }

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

    // The same of one beside an AI: a map from elsewhere can have the AI at a path that no new file can have.
    private (byte[]? Script, string? Problem) MadeFor(string path, AiData ai)
    {
        var made = Made(ai);
        return made.Script != null && Imports.ProblemAt(ScriptPath(path)) is { } problem ? (null, problem) : made;
    }

    private string Put(IMapPart part, AiData ai, string path, bool replace, bool withScript)
    {
        var there = "";
        map.Do(part, edit =>
        {
            there = replace ? Put(edit, path, AiFile.Write(ai)) : Imports.Put(edit, path, AiFile.Write(ai));
            if (withScript && MadeFor(there, ai).Script is { } script)
            {
                PutScript(edit, there, script);
            }
            else if (withScript && Imports.Finds(ScriptPath(there)))
            {
                // It is another AI's.
                Imports.Remove(edit, [ScriptPath(there)]);
            }
        });
        return there;
    }

    private string Put(Edit edit, string path, byte[] bytes)
    {
        // One that came into the folder since it was looked through gives way too.
        Imports.Finds(path);
        return Imports.Put(edit, path, bytes, replace: true);
    }

    private void PutScript(Edit edit, string path, byte[] script)
    {
        Put(edit, ScriptPath(path), script);
        _made.Add(KeyOf(script));
    }

    // What has not changed since is not read again.
    private Dictionary<string, MapAi> ReadAll()
    {
        var all = new Dictionary<string, MapAi>(StringComparer.OrdinalIgnoreCase);
        foreach (var (path, content) in Imports.With(AiFile.Extension))
        {
            if (_all.GetValueOrDefault(path) is { Missed: false } known && known.Content == content)
            {
                // It can have another path, be it only by its capital letters.
                all[path] = known with { Path = path };
                continue;
            }

            if (_known.TryGetValue(content, out var before))
            {
                all[path] = new MapAi(path, content, before, null);
                continue;
            }

            try
            {
                if (Imports.ReadImport(path) is { } bytes)
                {
                    all[path] = Read(path, content, bytes);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or MapArchiveException)
            {
                // Another program can have it just now. What is damaged in an archive stays so.
                all[path] = new MapAi(path, content, null, exception.Message) { Missed = exception is not MapArchiveException };
            }
        }

        return all;
    }

    private MapAi Read(string path, object content, byte[] bytes)
    {
        try
        {
            var ai = AiFile.Read(bytes, functions.Need());
            _known.AddOrUpdate(content, ai);
            return new MapAi(path, content, ai, null);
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
    /// <summary>Whether it could not be read when it was last asked for, and may be the next time.</summary>
    public bool Missed { get; init; }

    /// <summary>The AI.</summary>
    /// <exception cref="RefusedException"><see cref="AiError.AiUnreadable"/>.</exception>
    public AiData Need() => Now ?? throw new RefusedException(AiError.AiUnreadable, Unreadable!);
}
