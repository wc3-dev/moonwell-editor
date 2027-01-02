using System.Globalization;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Session;
using War3Net.Build.Audio;
using War3Net.Build.Extensions;

namespace MoonwellEditor.Objects;

/// <summary>Edits of an object's fields. Each changes the files in place, as steps that can be undone and redone.</summary>
public sealed partial class ObjectsPart
{
    private const string Triggers = "war3map.wtg";

    // The files besides the object files whose texts can name an entry of the strings file: the map's info or the campaign's,
    // its triggers and the texts of its interface; and its script, which only an archive may have in a folder.
    private static readonly string[] OtherTexts =
        ["war3map.w3i", CampaignFile.FileName, Triggers, "war3map.wct", "war3mapSkin.txt", "war3mapMisc.txt"];
    private static readonly string[] Scripts = ["war3map.j", "war3map.lua", @"scripts\war3map.j", @"scripts\war3map.lua"];

    /// <summary>
    /// Sets fields of an object, as one edit. When one of them is refused, none is set. They can be of a level the object has,
    /// or of one that this edit gives it.
    /// <para>
    /// A value (see <see cref="FieldValues.Parse"/>) goes to the skin file when the game keeps the field there, else to the
    /// main file. One equal to the standard value removes the map's modification instead, unless the standard value differs
    /// between graphics modes. Text whose modification holds <c>TRIGSTR_n</c> changes that entry of <c>war3map.wts</c> and
    /// keeps the reference, unless another modification of the map or another of its files refers to the same entry (or one
    /// that cannot be read, which might): then the new text is written inline, so what else shows the entry keeps its text.
    /// </para>
    /// </summary>
    /// <exception cref="RefusedException">An <see cref="ObjectsError"/>.</exception>
    public void Set(ObjectKind kind, string id, IReadOnlyList<NewValue> values)
    {
        var levels = LevelsWith(kind, id, values);
        var fields = values
            .Select(each => (Target: Target(kind, id, each.Field, each.Level, levels, number => EffectWith(kind, id, number, values)), each.Value))
            .Select(each => (each.Target, Value: each.Value is { } text ? Parse(each.Target, text) : null))
            .ToList();
        _map.Do(this, edit =>
        {
            // As the map was before the edit: when two of its fields share an entry of the strings file, both texts are
            // written inline.
            var references = TriggerStrings();
            foreach (var (target, value) in fields)
            {
                // One before may have made the object's records, or taken them away.
                Set(edit, target with { Found = _kinds[kind].Find(id) }, value, references);
            }
        }, about: new EditedObject(kind, id));
    }

    /// <summary>
    /// Takes away all that the map changes of an object, as one edit: also at levels that it does not have now, and in fields that
    /// it does not show. A custom object is then as its base, and stays in the files.
    /// </summary>
    /// <returns>How many fields were changed. One changed at several levels counts once.</returns>
    /// <exception cref="RefusedException">An <see cref="ObjectsError"/>.</exception>
    public int Reset(ObjectKind kind, string id)
    {
        var (found, _) = Locate(kind, id);
        RefuseReadOnly(kind, found);
        if (found == null)
        {
            return 0;
        }

        var fields = new HashSet<string>(StringComparer.Ordinal);
        _map.Do(this, edit =>
        {
            foreach (var skin in new[] { false, true })
            {
                foreach (var entry in EntriesOf(kind, found, skin))
                {
                    foreach (var mod in entry.Mods.ToList())
                    {
                        var ofCampaign = OfCampaign(kind, found, mod, skin);
                        if (Equals(ofCampaign, mod.Value))
                        {
                            continue;
                        }

                        fields.Add(mod.FieldId());
                        if (ofCampaign == null)
                        {
                            RemoveMod(edit, kind, skin, entry, mod);
                        }
                        else
                        {
                            PutValue(edit, mod, ofCampaign);
                        }
                    }
                }
            }
        }, about: new EditedObject(kind, id));
        return fields.Count;
    }

    // How many levels of an object an edit can set values of: as many as it has, or as the edit gives it when those are more.
    // The values of the levels an edit takes away can go with them.
    private int LevelsWith(ObjectKind kind, string id, IReadOnlyList<NewValue> values)
    {
        var resolver = ResolverOf(kind);
        var (found, standard) = Locate(kind, id);
        var now = resolver.Levels(standard, found);
        return values.LastOrDefault(each => resolver.IsLevelCount(each.Field)) is { } count
            ? Math.Max(now, count.Value is { } text ? Resolver.LevelsIn(text) : resolver.Levels(standard, null))
            : now;
    }

    // The effect of a number that an upgrade has, as an edit leaves it. What an effect's values can be goes by it.
    private string EffectWith(ObjectKind kind, string id, string number, IReadOnlyList<NewValue> values)
    {
        var resolver = ResolverOf(kind);
        var (found, standard) = Locate(kind, id);
        var field = Resolver.EffectField(number);
        if (values.LastOrDefault(each => each.Field == field) is not { } set)
        {
            return resolver.Effect(number, standard!, found);
        }

        return set.Value is { } text && FieldValues.Parse(_game, _game.Kind(kind).Field(field)!, text) is FieldValue.Text effect
            ? effect.Value
            : resolver.Effect(number, standard!, null);
    }

    // A typed value as the field's file stores it. World Editor takes any number of levels, and the page cannot show them all.
    private FieldValue Parse(FieldTarget target, string text)
    {
        var value = FieldValues.Parse(_game, target.Field, text);
        return value is FieldValue.Int count && count.Value > ObjectRules.MostLevels && ResolverOf(target.Kind).IsLevelCount(target.Field.Id)
            ? throw new RefusedException(ObjectsError.BadValue, Texts.Get(
                "error.tooManyLevels",
                ("field", target.Field.Label),
                ("limit", ObjectRules.MostLevels.ToString(CultureInfo.InvariantCulture)),
                ("value", text)))
            : value;
    }

    private void Set(Edit edit, FieldTarget target, FieldValue? value, IReadOnlyList<(int Number, FieldMod Mod)> references)
    {
        // What the campaign says of it is the standard value for the map, and the game's own is a change of that.
        var ofCampaign = _map.Store.CampaignObjects?.Value(target.Kind, target.Id, target.Standard.Id, target.Field.Id, target.Level, target.Field.Skin);
        value ??= ofCampaign;
        if (value == null || (ofCampaign == null && IsStandard(target, value)))
        {
            RemoveMods(edit, target);
        }
        else if (!SetTriggerString(edit, target, value, references))
        {
            WriteMod(edit, target, value);
        }
    }

    // Whether a value is the standard one in every graphics mode.
    private bool IsStandard(FieldTarget target, FieldValue value) =>
        ResolverOf(target.Kind) is var resolver
        && resolver.Modes(target.Field, target.Level, target.Standard) == null
        && FieldValues.IsStandard(_game, target.Field, value, resolver.StandardValue(target.Field, target.Level, target.Standard));

    // The object and field an edit is about, checked: the object exists, the field applies to it at that level, of as many as
    // the edit can set values of, and the object can be edited.
    private FieldTarget Target(ObjectKind kind, string id, string field, int level, int levels, Func<string, string> effect)
    {
        var data = _game.Kind(kind);
        var (found, standard) = Locate(kind, id);
        var info = data.Field(field);
        if (info == null || standard == null || !data.Applies(info, standard))
        {
            throw new RefusedException(
                ObjectsError.NoField, Texts.Get("error.noField", ("kind", Kinds.Key(kind)), ("id", id), ("field", field)));
        }

        if (info.PerLevel && (level < 1 || level > levels))
        {
            throw new RefusedException(
                ObjectsError.NoField,
                Texts.Get("error.noLevel", ("field", field), ("id", id), ("levels", levels), ("level", level)));
        }

        if (!info.PerLevel && level != 0)
        {
            throw new RefusedException(
                ObjectsError.NoField, Texts.Get("error.noLevels", ("field", field), ("id", id), ("level", level)));
        }

        RefuseReadOnly(kind, found);
        return new FieldTarget(kind, ResolverOf(kind).OfEffect(info, effect) ?? info, level, id, standard, found);
    }

    // When the value shown is a TRIGSTR_n text the strings file has, and no other modification refers to that entry, sets
    // the entry to the new text and returns true; the modification keeps the reference. Else returns false, and the value is
    // to be written inline.
    private bool SetTriggerString(
        Edit edit, FieldTarget target, FieldValue value, IReadOnlyList<(int Number, FieldMod Mod)> references)
    {
        // The value shown is the field's own file's, else the other file's.
        var (field, skin) = (target.Field, target.Field.Skin);
        var shown = target.Found?.Entry(skin)?.Last(field.Id, target.Level)
            ?? target.Found?.Entry(!skin)?.Last(field.Id, target.Level);
        if (value is not FieldValue.Text text
            || shown?.Value is not FieldValue.Text reference
            || WtsFile.TriggerString(reference.Value) is not { } number
            || _map.Strings.ReadOnly
            || _map.Strings.Get(number) is not { } old)
        {
            return false;
        }

        if (old == text.Value)
        {
            return true;
        }

        // An entry that something else also shows is not changed under it. What an unreadable file shows is not known.
        if (_unreadable.Count > 0 || references.Any(each => each.Number == number && !ReferenceEquals(each.Mod, shown))
            || UsesElsewhere(number, copies: true) > 0)
        {
            return false;
        }

        return _map.Strings.Set(edit, number, text.Value)
            ? true
            : throw new RefusedException(ObjectsError.BadText, Texts.Get("error.badString", ("name", reference.Value)));
    }

    /// <summary>
    /// How many of the objects' values name an entry of the map's strings; more than there can be while a file of them cannot be read.
    /// </summary>
    public int UsesOf(int entry) => _unreadable.Count > 0 ? int.MaxValue / 2 : TriggerStrings().Count(each => each.Number == entry);

    /// <summary>
    /// How many places besides the objects' values name an entry of the map's strings, as its info does for the map's own name; more than
    /// there can be while one of the files cannot be read.
    /// </summary>
    /// <param name="entry">The entry's number.</param>
    /// <param name="copies">
    /// Whether the script counts also in a map with triggers. It has each text of those again, and each name of a player.
    /// </param>
    public int UsesElsewhere(int entry, bool copies)
    {
        try
        {
            return (SoundNames(entry) ? 1 : 0) + OtherTexts.Concat(copies || _map.Now(Triggers) == null ? Scripts : [])
                .Where(name => _map.Store.IsArchive || !name.Contains('\\'))
                .Select(_map.Now).OfType<byte[]>()
                .Sum(bytes => MapStrings.EntriesIn(bytes).Count(each => each == entry));
        }
        catch (RefusedException)
        {
            // One that another program holds.
            return int.MaxValue / 2;
        }
    }

    // Whether a sound has an entry of the map's strings for its dialogue or its speaker. Sounds store those as numbers in war3map.w3s
    // rather than as TRIGSTR_n text. True while that file cannot be read.
    private bool SoundNames(int number)
    {
        if (_map.Now(MapSounds.FileName) is not { } bytes)
        {
            return false;
        }

        try
        {
            using var stream = new MemoryStream(bytes, writable: false);
            using var reader = new BinaryReader(stream);
            var file = reader.ReadMapSounds();
            return file.FormatVersion >= MapSoundsFormatVersion.v2
                && file.Sounds.Any(sound => sound.DialogueTextKey == number || sound.DialogueSpeakerNameKey == number);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return true;
        }
    }

    // Every modification of the map's object files that refers to an entry of the strings file, with the entry's number.
    private List<(int Number, FieldMod Mod)> TriggerStrings() =>
    [
        .. from file in _kinds.Values.SelectMany(files => files.Files)
           from entry in file.Original.Concat(file.Custom)
           from mod in entry.Mods
           let number = mod.Value is FieldValue.Text text ? WtsFile.TriggerString(text.Value) : null
           where number != null
           select (number.Value, mod),
    ];

    // Writes the value into the field's file (skin or main), and takes one out of the other file, where a map from before the skin
    // files has it and which it hides.
    private void WriteMod(Edit edit, FieldTarget target, FieldValue value)
    {
        WriteOwnMod(edit, target, value);
        RemoveMod(edit, target, !target.Field.Skin);
    }

    // Writes the value into the field's file, making the file and the object's entry when they are missing. A
    // modification already there is changed in place and keeps its data pointer; a new one is added at the end and takes the
    // field's. The steps work on that modification itself, so undo and redo keep the record's order.
    private void WriteOwnMod(Edit edit, FieldTarget target, FieldValue value)
    {
        var skin = target.Field.Skin;
        if (target.Found?.Entry(skin)?.Last(target.Field.Id, target.Level) is { } existing)
        {
            PutValue(edit, existing, value);
            return;
        }

        var entry = EntryFor(edit, FileFor(edit, target.Kind, skin), target);
        var pointer = Kinds.HasLevels(target.Kind) ? target.Field.Pointer : 0;
        var mod = entry.Set(target.Field.Id, target.Level, pointer, value);
        var index = IndexOf(entry.Mods, mod);
        edit.Did(() => entry.Insert(index, mod), () => entry.Remove(mod));
    }

    private static void PutValue(Edit edit, FieldMod mod, FieldValue value)
    {
        var before = mod.Value;
        if (before != value)
        {
            mod.Value = value;
            edit.Did(() => mod.Value = value, () => mod.Value = before);
        }
    }

    // Removes the map's modification of the field at the level from both files.
    private void RemoveMods(Edit edit, FieldTarget target)
    {
        RemoveMod(edit, target, skin: false);
        RemoveMod(edit, target, skin: true);
    }

    // Removes it from one file, all of them should the file hold several: another one would count again.
    private void RemoveMod(Edit edit, FieldTarget target, bool skin)
    {
        foreach (var entry in target.Found is { } found ? EntriesOf(target.Kind, found, skin) : [])
        {
            while (entry.Last(target.Field.Id, target.Level) is { } mod)
            {
                RemoveMod(edit, target.Kind, skin, entry, mod);
            }
        }
    }

    // All the entries of an object in a file, of which the first counts: one that another program wrote can have several.
    private List<ObjectEntry> EntriesOf(ObjectKind kind, MapObject found, bool skin) => _kinds[kind].File(skin) is not { } file ? []
        : found.Custom ? [.. file.Custom.Where(entry => entry.Id == found.Id)]
        : [.. file.Original.Where(entry => entry.BaseId == found.Id)];

    // Removes a modification from an object's entry in a file. A change to a standard object that is left with no modifications goes
    // too. The undo puts that very modification back where it was, so the record keeps its order and a second one of the field is
    // left as it is.
    private void RemoveMod(Edit edit, ObjectKind kind, bool skin, ObjectEntry entry, FieldMod mod)
    {
        var at = IndexOf(entry.Mods, mod);
        entry.Remove(mod);
        edit.Did(() => entry.Remove(mod), () => entry.Insert(at, mod));

        if (entry.Id == "" && entry.Mods.Count == 0)
        {
            var file = _kinds[kind].File(skin)!;
            var index = IndexOf(file.Original, entry);
            file.Remove(entry);
            edit.Did(() => file.Remove(entry), () => file.Insert(index, entry));
        }
    }

    // The kind's main or skin file; an empty one is made when the map has none.
    private ObjectFile FileFor(Edit edit, ObjectKind kind, bool skin)
    {
        var files = _kinds[kind];
        if (files.File(skin) is { } file)
        {
            return file;
        }

        var made = ObjectFile.Empty(kind);
        files.SetFile(skin, made);
        edit.Did(() => files.SetFile(skin, made), () => files.SetFile(skin, null));
        return made;
    }

    // The object's entry in a file; one with no modifications is added at the end when the file has none.
    private static ObjectEntry EntryFor(Edit edit, ObjectFile file, FieldTarget target)
    {
        var custom = target.Found is { Custom: true };
        var entries = custom ? file.Custom : file.Original;
        if (entries.FirstOrDefault(entry => (custom ? entry.Id : entry.BaseId) == target.Id) is { } found)
        {
            return found;
        }

        return Added(edit, file, custom ? file.AddCustom(target.Found!.BaseId, target.Id) : file.AddOriginal(target.Id));
    }

    // An entry that was just added at the end of its table.
    private static ObjectEntry Added(Edit edit, ObjectFile file, ObjectEntry entry)
    {
        var index = IndexOf(entry.Id == "" ? file.Original : file.Custom, entry);
        edit.Did(() => file.Insert(index, entry), () => file.Remove(entry));
        return entry;
    }

    // Where an entry or a modification is in its list, by reference.
    private static int IndexOf<T>(IReadOnlyList<T> items, T item)
        where T : class
    {
        for (var i = 0; i < items.Count; i++)
        {
            if (ReferenceEquals(items[i], item))
            {
                return i;
            }
        }

        throw new ArgumentException("The item is not in the list.", nameof(item));
    }

    /// <summary>A field of an object at a level, checked for an edit.</summary>
    private sealed record FieldTarget(
        ObjectKind Kind, FieldInfo Field, int Level, string Id, StandardObject Standard, MapObject? Found);
}
