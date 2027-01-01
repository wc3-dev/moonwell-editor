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
        new CamerasPart(), new CameraBoundsPart(), new StartLocationsPart(), new SurroundingsPart(), new EnvironmentPart(),
        new UpgradesPart(), new TechTreePart(), new DescriptionPart(), new PlayersPart(),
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

    /// <summary>
    /// How many of its own lines come first and are always there. The others are one after another, and there can be more or fewer of them.
    /// </summary>
    protected virtual int Block => 0;

    /// <summary>
    /// The native whose call its own lines follow after a blank line, for a part that can have none at all; null for any other.
    /// </summary>
    protected virtual string? Before => null;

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
        && PutLocals(script, content.Locals)
        && Calls.All(call => script.PutCall(call, content.Calls.Contains(call)))
        && (Kind is not { } kind || script.PutVariables(kind, content.Variables))
        && Sections.All(section => script.PutPart(section, content.Sections.GetValueOrDefault(section) ?? []));

    /// <summary>Puts its local variables of <c>main</c> in the place of what the script has of them. False when that cannot be.</summary>
    protected virtual bool PutLocals(Script script, IReadOnlyList<string> written) => true;

    // Line for line, but for those that there can be more or fewer of: they have to stand together then.
    private bool PutLines(Script script, IReadOnlyList<string> written)
    {
        if (Natives is not var (function, natives))
        {
            return true;
        }

        var places = script.CallsIn(function, natives);
        if (places.Count != written.Count)
        {
            var count = places.Count - Block;
            var before = Before == null ? [] : script.CallsIn(function, [Before]);
            if (before.Count == 0 && (count <= 0 || written.Count <= Block))
            {
                return false;
            }

            var from = count > 0 ? places[Block] : before[^1] + (script.Lines[before[^1] + 1].Length == 0 ? 2 : 1);
            if (count > 0 && places[^1] - from != count - 1)
            {
                return false;
            }

            var indent = IndentOf(script.Lines[count > 0 ? from : before[^1]]);
            script.Lines.RemoveRange(from, count);
            script.Lines.InsertRange(from, written.Skip(Block).Select(line => indent + line.TrimStart()));
            (places, written) = ([.. places.Take(Block)], [.. written.Take(Block)]);
        }

        foreach (var (at, line) in places.Zip(written))
        {
            var old = script.Lines[at];
            if (Content.Plain(old) != Content.Plain(line))
            {
                script.Lines[at] = IndentOf(old) + line.TrimStart();
            }
        }

        return true;

        static string IndentOf(string line) => line[..(line.Length - line.TrimStart().Length)];
    }
}
