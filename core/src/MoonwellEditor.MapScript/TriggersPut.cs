using MoonwellEditor.Files;

namespace MoonwellEditor.MapScript;

/// <summary>
/// Puts the triggers' code into a script, with a variable for each placed thing they name: World Editor makes one only for those.
/// </summary>
/// <param name="script">The script, which is changed.</param>
/// <param name="triggers">The code.</param>
/// <param name="files">The map's files.</param>
/// <param name="wanted">The names of the placed things that need a variable.</param>
/// <param name="left">The parts of the script that this save leaves as they were.</param>
internal sealed class TriggersPut(
    Script script, TriggerCode triggers, PlacedFiles files, IReadOnlySet<string> wanted, IReadOnlyCollection<PlacedPart> left)
{
    private readonly string _uses = triggers.Uses(script.Lua);

    /// <summary>
    /// What the code uses and nothing declares, once it is in, though the script had it or did not use it before. In Lua such a name is
    /// nothing, and the rest runs all the same: some maps go by that.
    /// </summary>
    public IReadOnlyList<string> Undeclared { get; private set; } = [];

    /// <summary>Does it.</summary>
    /// <returns>Why the code cannot go in, with the script changed in part; null when it is in.</returns>
    public string? Put()
    {
        if (WouldLoseOthers())
        {
            return Texts.Get("script.triggersLost");
        }

        if (script.LostTo(triggers) is { Count: > 0 } others)
        {
            return Texts.Get("script.codeLost", ("names", ScriptSave.Listed(others)));
        }

        if ((NotMade() ?? Missing()) is { } reason)
        {
            return reason;
        }

        var before = script.Copy();
        if (!script.PutTriggers(triggers))
        {
            return Texts.Get("script.triggersCut");
        }

        var used = script.UsedThings();
        foreach (var kind in new[] { UnitsPart.UnitKind, UnitsPart.ItemKind, DestructablesPart.DestructableKind })
        {
            script.RemoveVariables(kind, name => !triggers.Named.Contains(name) && !used.Contains(name));
        }

        var undeclared = NotDeclared(before);
        if (!script.Lua)
        {
            // JASS takes no name that nothing declares: the map would not start.
            return undeclared.Concat(NotThere()).FirstOrDefault() is { } name ? Texts.Get("script.notDeclared", ("name", name)) : null;
        }

        Undeclared = undeclared.Count == 0 ? [] : [.. undeclared.Except(UsedIn(before).Except(TakenNames.VariablesOf(before)))];
        return null;
    }

    // A protected map has its triggers in its script alone, where they would all be lost. The editor before this one wrote
    // no u behind a name that ends in a _. When the script has the triggers from before those in the files, as those could
    // not be written, only their number tells: names change, and a protected map has far fewer in its files.
    private bool WouldLoseOthers()
    {
        if (triggers.Before is not { } known)
        {
            return false;
        }

        var has = script.Variables("gg_trg_").Select(at => Script.NameIn(script.Lines[at])).ToList();
        var ours = triggers.BeforeUnwritten ? known.Count : has.Count(name => known.Contains(name) || known.Contains(name + "u"));
        return ours * 2 < has.Count;
    }

    // Has the script set and declare a variable for each thing wanted, and gives why it cannot. The user's text may name what the map does
    // not have, as in a comment; what their code uses and the map has cannot be missing either.
    private string? NotMade()
    {
        var things = new ThingsPut(script, files);
        var named = wanted.Union(triggers.Named).ToHashSet(StringComparer.Ordinal);
        var inCode = TriggerNames.PlacedIn(_uses).ToHashSet(StringComparer.Ordinal);
        if (things.Put(wanted, named).FirstOrDefault(name => triggers.Placed.Contains(name) || (inCode.Contains(name) && things.Has(name) != false)) is { } missing)
        {
            return Texts.Get("script.notMade", ("name", missing));
        }

        // World Editor declares what only something switched off names, too, and sets it nowhere.
        foreach (var name in named.Except(wanted).Except(script.DeclaredThings()).Order(StringComparer.Ordinal))
        {
            things.Declare(name, named);
        }

        return null;
    }

    // Why the triggers' code cannot go in, when it uses something the script does not have: null when it has all. The map can
    // have that all the same, when a save left the part it is in behind: before the map was opened, what the part was made from
    // is not known any more.
    private string? Missing()
    {
        var missing = triggers.Needed.Concat(TakenNames.In(_uses)).Except(TakenNames.DeclaredIn(script)).ToList();
        foreach (var part in missing.Count > 0 ? PlacedPart.All : [])
        {
            Content written;
            try
            {
                written = part.Write(files, wanted);
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                // War3Net throws whatever a broken file makes it throw. Nobody edited this one.
                continue;
            }

            if (missing.Find(name => TakenNames.Has(written.Declarations, name)) is { } made)
            {
                (string, object?)[] of = [("part", part.Title), ("name", made)];
                return left.Contains(part) ? Texts.Get("script.missingNow", of) : Texts.Get("script.missing", of);
            }
        }

        return missing.Find(triggers.Needed.Contains) is { } needed ? Texts.Get("script.notMade", ("name", needed)) : null;
    }

    // What the code uses that the script does not declare, now that it is in. Of the rest of the script that counts only for what the
    // triggers had before: it can use a variable of theirs too.
    private IReadOnlyList<string> NotDeclared(Script before)
    {
        var now = TakenNames.VariablesOf(script);
        var used = TakenNames.UsedVariables(_uses, script.Lua);
        var gone = TakenNames.VariablesOf(before).Except(now).ToHashSet(StringComparer.Ordinal);
        if (gone.Count > 0)
        {
            used.UnionWith(UsedIn(script).Where(gone.Contains));
        }

        // Those that an event waits for are declared at the end.
        var watched = TakenNames.UsedVariables(string.Join('\n', triggers.Watched.Select(line => line.Split('=')[0])), script.Lua);
        return [.. used.Except(now).Except(watched).Order(StringComparer.Ordinal)];
    }

    // The functions that the user's JASS uses and neither the script nor the game has, now that it is in.
    private IEnumerable<string> NotThere()
    {
        if (triggers.Calls.Count == 0)
        {
            return [];
        }

        var here = ScriptTypes.Read(string.Join('\n', script.Lines));
        var unknown = triggers.Calls.Where(name => here.Function(name) == null).ToList();
        if (unknown.Count == 0)
        {
            return [];
        }

        var own = files.OwnGameScripts;
        return unknown.Where(name => own.Function(name) == null).Order(StringComparer.Ordinal);
    }

    private static HashSet<string> UsedIn(Script script) =>
        TakenNames.UsedVariables(ScriptCode.Of(script.Lines.Skip(script.GlobalsEnd), script.Lua), script.Lua);
}
