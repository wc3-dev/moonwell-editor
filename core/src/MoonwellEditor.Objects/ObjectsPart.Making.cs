using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Session;

namespace MoonwellEditor.Objects;

/// <summary>New, copied and deleted objects.</summary>
public sealed partial class ObjectsPart
{
    /// <summary>
    /// Makes a custom object based on a standard one, with no modifications. As World Editor writes it, it is in the main and
    /// in the skin file.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <param name="baseId">The standard object.</param>
    /// <param name="id">The new object's id; null for World Editor's next free one (<see cref="NextId"/>).</param>
    /// <returns>The new object's id.</returns>
    /// <exception cref="RefusedException">An <see cref="ObjectsError"/>.</exception>
    public string Create(ObjectKind kind, string baseId, string? id = null)
    {
        if (_game.Kind(kind).Object(baseId) == null)
        {
            throw new RefusedException(
                ObjectsError.NoObject, Texts.Get("error.noStandardObject", ("kind", Kinds.Key(kind)), ("id", baseId)));
        }

        return Make(kind, null, baseId, id ?? NextId(kind, baseId));
    }

    /// <summary>
    /// Makes a custom object as a copy of another: of a custom object, or of a standard one with the map's changes to it. A
    /// <c>TRIGSTR_n</c> is copied as the text it stands for, so the copy has a text of its own.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <param name="from">The object to copy.</param>
    /// <param name="id">The new object's id; null for World Editor's next free one (<see cref="NextId"/>).</param>
    /// <returns>The new object's id.</returns>
    /// <exception cref="RefusedException">An <see cref="ObjectsError"/>.</exception>
    public string Copy(ObjectKind kind, string from, string? id = null)
    {
        var (found, _) = Locate(kind, from);
        return Make(kind, found, found is { Custom: true } ? found.BaseId : from, id ?? NextId(kind, from));
    }

    /// <summary>
    /// Makes a custom object as a copy of one of another map: of a custom object, or of a standard one with that map's changes to it. It
    /// keeps its id where this map has none by that.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <param name="other">The other map's objects.</param>
    /// <param name="from">The object to copy.</param>
    /// <returns>The new object's id.</returns>
    /// <exception cref="RefusedException">An <see cref="ObjectsError"/>.</exception>
    public string Take(ObjectKind kind, ObjectsPart other, string from)
    {
        var (found, _) = other.Locate(kind, from);
        var (baseId, own) = found is { Custom: true } ? (found.BaseId, true) : (from, false);
        if (_game.Kind(kind).Object(baseId) == null)
        {
            throw new RefusedException(
                ObjectsError.NoObject, Texts.Get("error.noStandardObject", ("kind", Kinds.Key(kind)), ("id", baseId)));
        }

        var id = own && ObjectIds.IsValid(from) && !IdsOf(kind).Contains(from) ? from : NextId(kind, baseId);
        return Make(kind, found, baseId, id, other);
    }

    /// <summary>Deletes a custom object.</summary>
    /// <exception cref="RefusedException">An <see cref="ObjectsError"/>.</exception>
    public void Delete(ObjectKind kind, string id)
    {
        if (Locate(kind, id).Found is not { Custom: true } found)
        {
            throw new RefusedException(
                ObjectsError.NoObject, Texts.Get("error.notCustom", ("id", id), ("kind", Kinds.Key(kind))));
        }

        RefuseReadOnly(kind, found);
        if (IsOfCampaign(kind, found))
        {
            throw new RefusedException(ObjectsError.OfCampaign, Texts.Get("campaign.object", ("id", id)));
        }

        _map.Do(this, edit =>
        {
            foreach (var file in _kinds[kind].Files)
            {
                foreach (var entry in file.Custom.Where(entry => entry.Id == id).ToList())
                {
                    var index = IndexOf(file.Custom, entry);
                    file.Remove(entry);
                    edit.Did(() => file.Remove(entry), () => file.Insert(index, entry));
                }
            }
        }, about: new EditedObject(kind, id));
    }

    /// <summary>
    /// World Editor's next free id for a new object. A unit has the first letter of the one it is made from, by which it is a hero or not:
    /// so have those of the maps of the install.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <param name="from">The object the new one is based on, or copied from.</param>
    /// <exception cref="RefusedException">An <see cref="ObjectsError"/>.</exception>
    public string NextId(ObjectKind kind, string from)
    {
        Locate(kind, from);
        var letter = kind == ObjectKind.Unit && char.IsAsciiLetter(from[0]) ? from[0] : ObjectIds.Letter(kind, from);
        return ObjectIds.Next(letter, IdsOf(kind).Contains)
            ?? throw new RefusedException(
                ObjectsError.IdTaken, Texts.Get("error.idsUsedUp", ("first", $"{letter}000"), ("last", $"{letter}ZZZ")));
    }

    // Makes a custom object in both files, with copies of the modifications of another when there is one, which can be another map's.
    private string Make(ObjectKind kind, MapObject? from, string baseId, string id, ObjectsPart? of = null)
    {
        RefuseReadOnly(kind, of == null ? from : null);
        if (!ObjectIds.IsValid(id))
        {
            throw new RefusedException(ObjectsError.IdInvalid, Texts.Get("error.idInvalid", ("id", id)));
        }

        if (IdsOf(kind).Contains(id))
        {
            throw new RefusedException(
                ObjectsError.IdTaken, Texts.Get("error.idTaken", ("id", id), ("kind", Kinds.Key(kind))));
        }

        _map.Do(this, edit =>
        {
            foreach (var skin in new[] { false, true })
            {
                var file = FileFor(edit, kind, skin);
                var entry = Added(edit, file, file.AddCustom(baseId, id));

                // Of several for one field and level the last counts, as everywhere: each goes in over the one before.
                foreach (var mod in from?.Entry(skin)?.Mods ?? [])
                {
                    // The entry is this edit's alone, so what goes into it needs no steps of its own.
                    entry.Set(mod.Field, mod.Level, mod.Pointer, (of ?? this).Inline(mod.Value));
                }
            }
        }, about: new EditedObject(kind, id));
        return id;
    }

    // The ids that are taken: those of the kind's standard objects, the ones World Editor does not list too, and of the map's. Doodads
    // and destructables share theirs (ObjectRules.SharedIds).
    private HashSet<string> IdsOf(ObjectKind kind) =>
        (ObjectRules.SharedIds.Contains(kind) ? ObjectRules.SharedIds : [kind])
        .SelectMany(each => _game.Kind(each).Objects.Select(standard => standard.Id).Concat(_kinds[each].Customs().Select(custom => custom.Id)))
        .ToHashSet(StringComparer.Ordinal);

    private void RefuseReadOnly(ObjectKind kind, MapObject? found)
    {
        if (_kinds[kind].ReadOnly(found) is { } reason)
        {
            throw new RefusedException(ObjectsError.ReadOnly, reason);
        }
    }

    private FieldValue Inline(FieldValue value) =>
        value is FieldValue.Text text ? new FieldValue.Text(_map.Strings.Shown(text.Value)) : value;
}
