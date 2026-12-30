namespace MoonwellEditor.MapScript;

/// <summary>
/// A part of the script World Editor makes from the map's files, each written or left alone as a whole. The functions follow
/// War3Net's <c>MapScriptBuilder</c> (MIT), with what World Editor does differently, checked against every map of the install.
/// </summary>
internal abstract class PlacedPart
{
    /// <summary>The parts, in the order they are written.</summary>
    public static IReadOnlyList<PlacedPart> All { get; } =
    [
        new RandomGroupsPart(), new ItemTablesPart(), new SoundsPart(), new UnitsPart(), new DestructablesPart(), new RegionsPart(),
        new CamerasPart(), new CameraBoundsPart(), new StartLocationsPart(), new SurroundingsPart(),
    ];

    /// <summary>What a note to the user calls it.</summary>
    public abstract string Title { get; }

    /// <summary>The map's files it is made from.</summary>
    public abstract IReadOnlyList<string> Files { get; }

    /// <summary>Its sections of the script.</summary>
    protected virtual IReadOnlyList<Section> Sections => [];

    /// <summary>The functions <c>main</c> calls when it has them.</summary>
    protected virtual IReadOnlyList<string> Calls => [];

    /// <summary>How its variables' names start; null when it declares none.</summary>
    protected virtual string? Kind => null;

    /// <summary>The function its own lines are in, <c>main</c> or <c>config</c>, and the natives they call; null for none.</summary>
    protected virtual (string Function, IReadOnlyList<string> Natives)? Natives => null;

    /// <summary>What World Editor writes for the files; nothing when they make nothing.</summary>
    /// <param name="files">The files.</param>
    /// <param name="names">The placed things that have a variable.</param>
    public abstract Content Write(PlacedFiles files, IReadOnlySet<string> names);

    /// <summary>Whether it can be another one once a save has changed some files, by their names.</summary>
    public virtual bool IsMadeFrom(IReadOnlySet<string> changed) => Files.Any(changed.Contains);

    /// <summary>Whether it makes a placed thing, by the thing's name, and so changes once a trigger names that.</summary>
    public virtual bool Makes(string name) => false;

    /// <summary>The placed things a script's own lines of it make into variables, out of all that the script sets one for.</summary>
    public virtual IReadOnlySet<string> NamesIn(Script script, IReadOnlySet<string> set) => set;

    /// <summary>
    /// Whether the user hears that a script does not have it as World Editor writes it, even when nothing in the script would
    /// change for these files.
    /// </summary>
    public virtual bool AlwaysFollows(IReadOnlySet<string> changed) => false;

    /// <summary>What a script has of it.</summary>
    public virtual Content Cut(Script script)
    {
        var content = new Content
        {
            Variables = Kind is { } kind ? [.. script.Variables(kind).Select(at => script.Lines[at])] : [],
            Calls = [.. Calls.Where(script.MainCalls)],
            Lines = Natives is var (function, natives) ? [.. script.CallsIn(function, natives).Select(at => script.Lines[at])] : [],
        };
        foreach (var section in Sections)
        {
            content.With(section, script.Part(section));
        }

        return content;
    }

    /// <summary>
    /// Puts a content in the place of what a script has of it. False when the script is not laid out for it; it may then be
    /// changed in part.
    /// </summary>
    public bool Put(Script script, Content content) =>
        PutLines(script, content.Lines)
        && Calls.All(call => script.PutCall(call, content.Calls.Contains(call)))
        && (Kind is not { } kind || script.PutVariables(kind, content.Variables))
        && Sections.All(section => script.PutPart(section, content.Sections.GetValueOrDefault(section) ?? []));

    // Line for line: another number of them would need more of main or config than these lines.
    private bool PutLines(Script script, IReadOnlyList<string> written)
    {
        if (Natives is not var (function, natives))
        {
            return true;
        }

        var places = script.CallsIn(function, natives);
        if (places.Count != written.Count)
        {
            return false;
        }

        foreach (var (at, line) in places.Zip(written))
        {
            var old = script.Lines[at];
            if (Content.Plain(old) != Content.Plain(line))
            {
                script.Lines[at] = old[..(old.Length - old.TrimStart().Length)] + line.TrimStart();
            }
        }

        return true;
    }
}
