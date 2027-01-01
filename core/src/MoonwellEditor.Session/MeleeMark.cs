using MoonwellEditor.Files;

namespace MoonwellEditor.Session;

/// <summary>
/// The mark of a melee map in its info, which decides the tables that the game reads under the data set Default
/// (<see cref="MapOptions"/>). World Editor works it out at each save: it takes it off a map that gets content of its own, and gives it
/// back to one that has none any more (3.0.1, asked with one kind of content at a time, 2026-12-29; the 472 maps of the install are so).
/// </summary>
internal static class MeleeMark
{
    /// <summary>
    /// Puts the info with the right mark into a save that writes anything, once, after all the parts that count have put theirs: a part that
    /// puts the info itself has the mark of when the map was opened. The mark stays as it is on disk when something that counts cannot be
    /// read, and all of the info does when it cannot be written.
    /// </summary>
    /// <param name="save">The save.</param>
    /// <param name="parts">The map's parts, each of which says what it has that counts (<see cref="IMapPart.AgainstMelee"/>).</param>
    /// <param name="writeProblem">Why a file of the map cannot be written, by its name; null when it can.</param>
    public static void Write(SaveFiles save, IReadOnlyList<IMapPart> parts, Func<string, string?> writeProblem)
    {
        if (save.IsMarked || save.Written.Count == 0 || MeleeInfo.Read(save.Read(MeleeInfo.FileName)) is not { } info)
        {
            return;
        }

        save.IsMarked = true;
        var was = (MeleeInfo.Read(save.Before(MeleeInfo.FileName)) ?? info).Marked;
        var against = Against(save, info, parts, onlyWhether: !was);
        var isMelee = against == null ? was : against.Count == 0;
        if (info.Marked != isMelee)
        {
            if (writeProblem(MeleeInfo.FileName) != null || info.Turned() is not { } turned)
            {
                return;
            }

            save.Put(MeleeInfo.FileName, turned);
        }

        if (was != isMelee)
        {
            save.Note(isMelee ? Texts.Get("melee.back") : Texts.Get("melee.gone", ("reasons", string.Join(", ", against!))));
        }
    }

    // What the map has against it; null when that cannot be told. To look on after the first of them can take a while in a large map,
    // and a map without the mark has none to lose.
    private static List<string>? Against(SaveFiles save, MeleeInfo info, IReadOnlyList<IMapPart> parts, bool onlyWhether)
    {
        if (MeleeInfo.TextFiles.Any(name => save.IsDamaged(name) && !save.Changed(name)))
        {
            return null;
        }

        var against = info.Against(save.Read).ToList();
        foreach (var part in parts)
        {
            if (onlyWhether && against.Count > 0)
            {
                break;
            }

            if (part.AgainstMelee() is not { } found)
            {
                return null;
            }

            against.AddRange(found);
        }

        return against;
    }
}
