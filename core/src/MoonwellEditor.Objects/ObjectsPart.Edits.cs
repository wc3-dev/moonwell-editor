using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Session;

namespace MoonwellEditor.Objects;

/// <summary>The edits. Each changes the files in place, as steps that can be undone and redone.</summary>
public sealed partial class ObjectsPart
{
    /// <summary>
    /// Sets a field of an object at a level (0 for a field without levels; a doodad's variation, from 1). The value (see
    /// <see cref="FieldValues.Parse"/>) goes to the skin file when the game keeps the field there, else to the main file. A
    /// value equal to the standard one removes the map's modification instead, unless the standard value differs between
    /// graphics modes. Text whose modification holds <c>TRIGSTR_n</c> changes that entry of <c>war3map.wts</c> and keeps the
    /// reference, unless another modification of the map refers to the same entry (or the map has an object file War3Net
    /// cannot read, which might): then the new text is written inline, so the other field keeps its text.
    /// </summary>
    /// <exception cref="RefusedException">An <see cref="ObjectsError"/>.</exception>
    public void Set(ObjectKind kind, string id, string field, int level, string value)
    {
        var target = Target(kind, id, field, level);
        var parsed = FieldValues.Parse(_game, target.Field, value);
        _map.Do(this, edit =>
        {
            var key = Resolver.Key(target.Field, level);
            var standard = ResolverOf(kind).StandardValue(target.Field, level, target.Standard);
            if (!target.Standard.Modes.ContainsKey(key) && FieldValues.IsStandard(_game, target.Field, parsed, standard))
            {
                RemoveMods(edit, target);
            }
            else if (!SetTriggerString(edit, target, parsed))
            {
                WriteMod(edit, target, parsed);
            }
        });
    }

    // The object and field an edit is about, checked: the object exists, the field applies to it at that level, and the
    // object can be edited.
    private FieldTarget Target(ObjectKind kind, string id, string field, int level)
    {
        var data = _game.Kind(kind);
        var (found, standard) = Locate(kind, id);
        var info = data.Field(field);
        if (info == null || standard == null || !data.Applies(info, standard))
        {
            throw new RefusedException(
                ObjectsError.NoField, Texts.Get("error.noField", ("kind", Kinds.Key(kind)), ("id", id), ("field", field)));
        }

        var levels = info.PerLevel ? ResolverOf(kind).Levels(standard, found) : 0;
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

        return _kinds[kind].ReadOnly(found) is { } reason
            ? throw new RefusedException(ObjectsError.ReadOnly, reason)
            : new FieldTarget(kind, _kinds[kind], info, level, id, standard, found);
    }

    // When the value shown is a TRIGSTR_n text the strings file has, and no other modification refers to that entry, sets
    // the entry to the new text and returns true; the modification keeps the reference. Else returns false, and the value is
    // to be written inline.
    private bool SetTriggerString(Edit edit, FieldTarget target, FieldValue value)
    {
        // The value shown is the field's own file's, else the other file's.
        var (field, skin) = (target.Field, target.Field.Skin);
        var shown = target.Found?.Entry(skin)?.Find(field.Id, target.Level)
            ?? target.Found?.Entry(!skin)?.Find(field.Id, target.Level);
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

        // An entry another modification also shows is not changed under it.
        if (_unreadable || Shared(number, shown))
        {
            return false;
        }

        return _map.Strings.Set(edit, number, text.Value)
            ? true
            : throw new RefusedException(ObjectsError.BadText, Texts.Get("error.badString", ("name", reference.Value)));
    }

    // Whether a modification other than own, in any object file of the map, refers to an entry of the strings file.
    private bool Shared(int number, FieldMod own) =>
        _kinds.Values
            .SelectMany(files => files.Files)
            .SelectMany(file => file.Original.Concat(file.Custom))
            .SelectMany(entry => entry.Mods)
            .Any(mod => !ReferenceEquals(mod, own)
                && mod.Value is FieldValue.Text text
                && WtsFile.TriggerString(text.Value) == number);

    // Writes the value into the field's file (skin or main), making the file and the object's entry when they are missing. A
    // modification already there is changed in place and keeps its data pointer; a new one is added at the end and takes the
    // field's. The steps work on that modification itself, so undo and redo keep the record's order.
    private static void WriteMod(Edit edit, FieldTarget target, FieldValue value)
    {
        var skin = target.Field.Skin;
        if (target.Found?.Entry(skin)?.Find(target.Field.Id, target.Level) is { } existing)
        {
            var before = existing.Value;
            if (before != value)
            {
                existing.Value = value;
                edit.Did(() => existing.Value = value, () => existing.Value = before);
            }

            return;
        }

        var entry = EntryFor(edit, FileFor(edit, target, skin), target);
        var pointer = Kinds.HasLevels(target.Kind) ? target.Field.Pointer : 0;
        var mod = entry.Set(target.Field.Id, target.Level, pointer, value);
        var index = IndexOf(entry.Mods, mod);
        edit.Did(() => entry.Insert(index, mod), () => entry.Remove(mod));
    }

    // Removes the map's modification of the field at the level from both files (the first one, should a file hold two). A
    // change to a standard object that is left with no modifications goes too. The undo puts that very modification back
    // where it was, so the record keeps its order and a second one of the field is left as it is.
    private static void RemoveMods(Edit edit, FieldTarget target)
    {
        foreach (var skin in new[] { false, true })
        {
            if (target.Found?.Entry(skin) is not { } entry || entry.Find(target.Field.Id, target.Level) is not { } mod)
            {
                continue;
            }

            var at = IndexOf(entry.Mods, mod);
            entry.Remove(mod);
            edit.Did(() => entry.Remove(mod), () => entry.Insert(at, mod));

            if (entry.Id == "" && entry.Mods.Count == 0)
            {
                var file = target.Files.File(skin)!;
                var index = IndexOf(file.Original, entry);
                file.Remove(entry);
                edit.Did(() => file.Remove(entry), () => file.Insert(index, entry));
            }
        }
    }

    // The kind's main or skin file; an empty one is made when the map has none.
    private static ObjectFile FileFor(Edit edit, FieldTarget target, bool skin)
    {
        var files = target.Files;
        if (files.File(skin) is { } file)
        {
            return file;
        }

        var made = ObjectFile.Empty(target.Kind);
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

        var added = custom ? file.AddCustom(target.Found!.BaseId, target.Id) : file.AddOriginal(target.Id);
        var index = IndexOf(custom ? file.Custom : file.Original, added);
        edit.Did(() => file.Insert(index, added), () => file.Remove(added));
        return added;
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
        ObjectKind Kind, KindFiles Files, FieldInfo Field, int Level, string Id, StandardObject Standard, MapObject? Found);
}
