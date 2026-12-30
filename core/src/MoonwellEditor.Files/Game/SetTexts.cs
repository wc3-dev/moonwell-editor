using System.Globalization;
using Moonwell.GameData;
using MoonwellObject = Moonwell.GameData.StandardObject;

namespace MoonwellEditor.Files.Game;

/// <summary>
/// The texts that the game's files give for one data set and version. Most of what differs between the balance sets is in tables of
/// their own, which Moonwell's reader reads. The texts are in the common files, under a key with the set behind it:
/// <c>Ubertip:custom,V0</c>, or <c>Art:hd:custom,V0</c> and <c>Name:custom,hd,V0</c> for one graphics mode. The reader knows only the
/// plain keys and those of the modes.
/// </summary>
/// <param name="fields">The fields of a kind.</param>
internal sealed class SetTexts(IReadOnlyList<Field> fields)
{
    // The fields by the key that the text files have them under. One that has a column for each level is in a table, and the
    // requirements of an upgrade's levels have a key each.
    private readonly ILookup<string, (Field Field, int? Place)> _fields = fields
        .Where(field => !field.Column.Contains('{') && !(field.PerLevel && field.ListOf != null))
        .Select(field => (Field: field, Column: field.Column.Split('[', ']')))
        .ToLookup(
            each => each.Column[0],
            each => (each.Field, each.Column.Length > 1 ? int.Parse(each.Column[1], CultureInfo.InvariantCulture) : (int?)null),
            StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The values that an object's texts for the sets give, by set and by the key of the value (<c>utub</c>, <c>gub1:2</c>), in each
    /// graphics mode. A level that a list has no text for is empty.
    /// </summary>
    /// <param name="rows">What the files have of the object.</param>
    /// <param name="levels">How many levels it has in a set.</param>
    public Dictionary<string, Dictionary<string, IReadOnlyDictionary<GraphicsMode, string>>> Of(ObjectRows rows, Func<string, int> levels)
    {
        var sets = new Dictionary<string, Dictionary<string, IReadOnlyDictionary<GraphicsMode, string>>>(StringComparer.Ordinal);
        var keys = from key in rows.Values.Keys
                   let parts = key.Split(':', ',')
                   where parts.Length > 2 && parts[^1] is ['V', _]
                   let set = parts.Skip(1).FirstOrDefault(part => part is "custom" or "melee")
                   where set != null
                   select (Column: parts[0], Set: set, Version: parts[^1]);
        foreach (var (column, set, version) in keys.Distinct())
        {
            var name = $"{set}_{version.ToLowerInvariant()}";
            foreach (var (field, place) in _fields[column])
            {
                foreach (var level in field.PerLevel ? Enumerable.Range(1, levels(name)) : [0])
                {
                    if (!sets.TryGetValue(name, out var values))
                    {
                        sets[name] = values = new Dictionary<string, IReadOnlyDictionary<GraphicsMode, string>>(StringComparer.Ordinal);
                    }

                    values[level == 0 ? field.Id : $"{field.Id}:{level}"] = Enum.GetValues<GraphicsMode>().ToDictionary(
                        mode => mode, mode => Entry(rows, KeysOf(column, set, version, mode), level == 0 ? place : level - 1));
                }
            }
        }

        return sets;
    }

    // The keys a mode's text can have, the first one first: Definitive Edition takes Reforged's where it has none.
    private static IEnumerable<string> KeysOf(string column, string set, string version, GraphicsMode mode)
    {
        string[] modes = mode == GraphicsMode.De ? ["de", "hd"] : [mode.Key()];
        return
        [
            .. modes.SelectMany(each => new[] { $"{column}:{each}:{set},{version}", $"{column}:{set},{each},{version}" }),
            $"{column}:{set},{version}",
            .. modes.Select(each => $"{column}:{each}"),
            column,
        ];
    }

    // An entry of the first text there is, or all of it. A text in quotes is one entry, commas and all.
    private static string Entry(ObjectRows rows, IEnumerable<string> keys, int? place)
    {
        if (keys.FirstOrDefault(rows.Values.ContainsKey) is not { } key)
        {
            return "";
        }

        var text = rows.Values[key];
        if (place is not { } at)
        {
            return text;
        }

        var entries = rows.Wrapped?.Contains(key, StringComparer.OrdinalIgnoreCase) == true ? [text.Trim()] : Entries(text);
        return at < entries.Count ? entries[at] : "";
    }

    // As Moonwell splits a text: a quote that nothing closes is a sign like others, and what follows a closing one is left out.
    private static List<string> Entries(string text)
    {
        var entries = new List<string>();
        for (var from = 0; from <= text.Length;)
        {
            var start = from + (text.Length - from - text.AsSpan(from).TrimStart().Length);
            var close = start < text.Length && text[start] == '"' ? text.IndexOf('"', start + 1) : -1;
            var end = text.IndexOf(',', close < 0 ? from : close);
            end = end < 0 ? text.Length : end;
            entries.Add((close < 0 ? text[from..end] : text[(start + 1)..close]).Trim());
            from = end + 1;
        }

        return entries;
    }
}
