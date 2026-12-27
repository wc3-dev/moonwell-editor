using System.Text.RegularExpressions;

namespace MoonwellEditor.MapScript;

/// <summary>The variables that World Editor declares in it.</summary>
internal sealed partial class Script
{
    private const string GroupsComment = "// Random Groups";

    // The variables World Editor makes, by how their names start, in the order it declares them. In JASS those of the random
    // groups, the last, are under a comment of their own.
    private static readonly string[] VariableKinds =
        ["gg_rct_", "gg_cam_", "gg_snd_", "gg_trg_", "gg_unit_", "gg_item_", "gg_dest_", "gg_rg_"];

    /// <summary>The globals' lines that declare the variables World Editor makes of one kind, by how their names start.</summary>
    public IReadOnlyList<int> Variables(string kind)
    {
        var declaration = new Regex(Lua ? $@"^{kind}\w+ = " : $@"^\s*\w+(?:\s+array)?\s+{kind}\w+");
        return [.. Enumerable.Range(0, GlobalsEnd).Where(at => declaration.IsMatch(Lines[at]))];
    }

    /// <summary>
    /// Puts <paramref name="written"/>, declarations, in the place of the variables of one kind: where the script has them,
    /// else by World Editor's order of kinds. False when the script has no place for globals.
    /// </summary>
    public bool PutVariables(string kind, IReadOnlyList<string> written)
    {
        if (!HasGlobals)
        {
            return false;
        }

        var old = Variables(kind);
        if (written.Count == 0)
        {
            RemoveVariables(kind, _ => true);
            return true;
        }

        foreach (var at in old.Reverse())
        {
            Lines.RemoveAt(at);
        }

        InsertVariables(kind, old.Count > 0 ? old[0] : PlaceOf(kind), written);
        return true;
    }

    /// <summary>Takes away the variables of one kind whose names are not wanted.</summary>
    public void RemoveVariables(string kind, Predicate<string> unwanted)
    {
        var gone = Variables(kind).Where(at => unwanted(NameIn(Lines[at]))).ToList();
        foreach (var at in gone.AsEnumerable().Reverse())
        {
            Lines.RemoveAt(at);
        }

        var comment = CommentOf(Array.IndexOf(VariableKinds, kind));
        if (!Lua && !HasUnder(comment))
        {
            // Without variables the comment above them goes, and the blank line above that.
            var at = Lines.FindIndex(0, GlobalsEnd, line => line.Trim() == comment);
            if (at >= 0)
            {
                var blank = Lines[at - 1].Length == 0 ? 1 : 0;
                Lines.RemoveRange(at - blank, blank + 1);
            }
        }
    }

    /// <summary>
    /// Declares one more placed thing, after the last of <paramref name="before"/> the script has, else before the first of
    /// <paramref name="kinds"/>, else by World Editor's order of kinds. False when the script has no place for globals.
    /// </summary>
    public bool AddVariable(IReadOnlyList<string> kinds, string declaration, IReadOnlyCollection<string> before)
    {
        if (!HasGlobals)
        {
            return false;
        }

        var others = kinds.SelectMany(Variables).Order().ToList();
        var previous = others.FindLastIndex(at => before.Contains(NameIn(Lines[at])));
        InsertVariables(kinds[0], previous >= 0 ? others[previous] + 1 : others.Count > 0 ? others[0] : PlaceOf(kinds[0]), [declaration]);
        return true;
    }

    /// <summary>
    /// The placed things that have a variable the script sets, where it makes the thing or in the line after that. World
    /// Editor declares one too for a thing that only something switched off in the triggers names, and sets it nowhere. The user's
    /// own code can make a unit into such a variable too, which is not the placed one: only the parts that make things count, where
    /// the script has any.
    /// </summary>
    public HashSet<string> SetThings()
    {
        var parts = Parts().Where(part => part.Section is Section.Units or Section.Items or Section.Destructables).ToList();
        return (parts.Count > 0 ? parts.SelectMany(part => Lines.Take(part.At.From..part.At.To)) : Lines.Skip(GlobalsEnd))
            .Select(line => SetThing().Match(line))
            .Where(match => match.Success)
            .Select(match => match.Groups[1].Value)
            .ToHashSet(StringComparer.Ordinal);
    }

    /// <summary>Whether a line sets the variable of a thing that the one before it made (<c>gg_unit_hfoo_0001 = u</c>).</summary>
    public bool SetsMade(int line) => line < Lines.Count && SetThing().IsMatch(Lines[line]) && Content.Plain(Lines[line])[^2..] is "=u" or "=i";

    /// <summary>The placed things that have a variable, whether or not the script sets it.</summary>
    public HashSet<string> DeclaredThings() => Lines.Take(GlobalsEnd).SelectMany(TriggerNames.PlacedIn).ToHashSet(StringComparer.Ordinal);

    /// <summary>The placed things that the code after the globals names.</summary>
    public HashSet<string> UsedThings() =>
        TriggerNames.PlacedIn(ScriptCode.Of(Lines.Skip(GlobalsEnd), Lua)).ToHashSet(StringComparer.Ordinal);

    /// <summary>The first name of World Editor's in a line; "" for none.</summary>
    public static string NameIn(string line) => GeneratedName().Match(line).Value;

    [GeneratedRegex(@"(?<!\w)(?:gg_(?:unit|item|dest)_.{4}_\d{4,}|gg_\w+)")]
    private static partial Regex GeneratedName();

    [GeneratedRegex(@"^\s*(?:set\s+)?(gg_(?:unit|item|dest)_.{4}_\d{4,})\s*=\s*(?:u|i|\w*Create\w*\(.*)$")]
    private static partial Regex SetThing();

    [GeneratedRegex(@"\bgg_[a-z]+_")]
    private static partial Regex VariableKind();

    private static int KindOf(string line) =>
        VariableKind().Match(line) is { Success: true } match ? Array.IndexOf(VariableKinds, match.Value) : -1;

    // The comment that JASS has above the variables of a kind.
    private static string CommentOf(int kind) => kind == VariableKinds.Length - 1 ? GroupsComment : "// Generated";

    private bool HasUnder(string comment) =>
        Lines.Take(GlobalsEnd).Any(line => KindOf(line) is >= 0 and var kind && CommentOf(kind) == comment);

    private int PlaceOf(string kind)
    {
        var rank = Array.IndexOf(VariableKinds, kind);
        var generated = Enumerable.Range(0, GlobalsEnd).Where(at => KindOf(Lines[at]) >= 0).ToList();
        var later = generated.FindIndex(at => KindOf(Lines[at]) > rank);
        if (later < 0)
        {
            return generated.Count > 0 ? generated[^1] + 1 : GlobalsEnd;
        }

        // The random groups have a comment above them, and a blank line above that.
        var place = generated[later];
        return !Lua && Lines[place - 1].Trim() == GroupsComment ? Lines.FindLastIndex(place - 2, line => line.Length > 0) + 1 : place;
    }

    private void InsertVariables(string kind, int place, IReadOnlyList<string> written)
    {
        var comment = CommentOf(Array.IndexOf(VariableKinds, kind));
        var commented = Lua || HasUnder(comment) || Lines.Take(GlobalsEnd).Any(line => line.Trim() == comment);
        Lines.InsertRange(place, written);
        if (!commented)
        {
            var first = Lines[place - 1] == "globals" && comment != GroupsComment;
            Lines.InsertRange(place, first ? ["    " + comment] : ["", "    " + comment]);
        }
    }
}
