using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Imports;
using MoonwellEditor.Session;

namespace MoonwellEditor.Ai;

/// <summary>
/// The AI scripts in the open map that are beside no AI made of lists. Somebody wrote them, as Blizzard did those of its campaigns, or
/// the AI that they were made from is not in the map. No list can be made of a script, so each is edited as a text.
/// </summary>
/// <param name="map">The open map.</param>
/// <param name="ais">The AIs in it, whose scripts are not among these.</param>
internal sealed class MapAiScripts(OpenMap map, MapAis ais)
{
    // What the page was given of each, and what its file was then (ImportsPart.With).
    private readonly Dictionary<string, (object Content, byte[] Bytes)> _shown = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Their paths, in order.</summary>
    public IReadOnlyList<string> Paths => [.. Files.Select(file => file.Path)];

    private ImportsPart Imports => map.Part<ImportsPart>();

    private IEnumerable<(string Path, object Content)> Files
    {
        get
        {
            var made = ais.All.Keys.Select(MapAis.ScriptPath).ToHashSet(StringComparer.OrdinalIgnoreCase);
            return Imports.With(MapAis.Script).Where(file => !made.Contains(file.Path));
        }
    }

    /// <summary>One of them as it is now.</summary>
    /// <exception cref="RefusedException"><see cref="AiError.NoAi"/> or <see cref="AiError.AiUnreadable"/>.</exception>
    public AiScriptTextView View(string path)
    {
        var file = Need(path);
        var bytes = Read(file.Path);
        _shown[file.Path] = (file.Content, bytes);
        return new AiScriptTextView(file.Path, AiScriptText.Shown(bytes), Imports.Problem ?? Imports.ProblemAt(file.Path));
    }

    /// <summary>Gives one another text, one step to undo.</summary>
    /// <param name="part">The part that makes the edit.</param>
    /// <param name="path">Its path.</param>
    /// <param name="text">All of its text.</param>
    /// <exception cref="RefusedException">
    /// <see cref="AiError.NoAi"/>, <see cref="AiError.AiUnreadable"/>, <see cref="AiError.BadAiValue"/>,
    /// <see cref="MapError.ChangedOnDisk"/>, or what <see cref="ImportsPart.Put"/> refuses.
    /// </exception>
    public void Edit(IMapPart part, string path, string text)
    {
        var file = Need(path);

        // The text is made of what the page was given, which another program may have changed since. One that did not is held from now on.
        var given = _shown.GetValueOrDefault(file.Path);
        var known = given.Content == file.Content ? given.Bytes : null;
        RefuseChanged(Read(file.Path));
        var now = Imports.ReadToEdit(file.Path) ?? throw Missing(file.Path);
        RefuseChanged(now);

        var bytes = AiScriptText.Stored(text, now);
        if (!bytes.AsSpan().SequenceEqual(now))
        {
            map.Do(part, edit => Imports.Put(edit, file.Path, bytes, replace: true));
        }

        void RefuseChanged(byte[] there)
        {
            if (known != null && !there.AsSpan().SequenceEqual(known))
            {
                throw new RefusedException(MapError.ChangedOnDisk, Texts.Get("ai.changedOnDisk", ("name", file.Path)));
            }
        }
    }

    private static RefusedException Missing(string path) =>
        new(AiError.AiUnreadable, Texts.Get("ai.scriptMissing", ("path", path)));

    private (string Path, object Content) Need(string path)
    {
        var name = ImportPath.Normal(path);
        var file = Files.FirstOrDefault(file => file.Path.Equals(name, StringComparison.OrdinalIgnoreCase));
        return file.Path != null ? file : throw new RefusedException(AiError.NoAi, Texts.Get("ai.none", ("path", path)));
    }

    private byte[] Read(string path)
    {
        try
        {
            return Imports.ReadImport(path) ?? throw Missing(path);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or MapArchiveException)
        {
            throw new RefusedException(AiError.AiUnreadable, exception.Message, exception);
        }
    }
}
