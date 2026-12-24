using MoonwellEditor.Files.Game;

namespace MoonwellEditor.Objects;

/// <summary>Which objects name which.</summary>
public sealed partial class ObjectsPart
{
    private readonly Lazy<StandardUsers> _standardUsers;

    /// <summary>
    /// Every object, of any kind, whose fields name an object: an object list or reference that holds it, as a unit's
    /// abilities, a building's trained units, an ability's buffs and a requirement do. The map's custom objects and its changes
    /// to standard ones count as they are now. In the order of the kinds, the standard objects the map leaves alone first.
    /// </summary>
    public IReadOnlyList<ObjectUser> UsedBy(ObjectKind kind, string id)
    {
        var users = new List<ObjectUser>();
        foreach (var each in ObjectRules.Kinds)
        {
            var data = _game.Kind(each);
            var originals = _kinds[each].Originals();
            var changed = originals.Select(original => original.Id).ToHashSet(StringComparer.Ordinal);
            foreach (var (user, fields) in _standardUsers.Value.Of(each, kind, id))
            {
                if (!changed.Contains(user) && data.Object(user) is { } standard && Exists(standard))
                {
                    users.Add(new ObjectUser(each, user, standard.Name, fields));
                }
            }

            foreach (var found in _kinds[each].Customs().Concat(originals))
            {
                var standard = data.Object(found.BaseId);
                if (!found.Custom && standard != null && !Exists(standard))
                {
                    continue;
                }

                var view = ResolverOf(each).View(found.Id, standard, found, null);
                var fields = view.Fields
                    .Where(field => field.ListOf is { } of && ObjectRules.ListKinds[of].Contains(kind) && Ids(field.Value).Contains(id))
                    .Select(field => field.Label)
                    .Distinct()
                    .ToList();
                if (fields.Count > 0)
                {
                    users.Add(new ObjectUser(each, found.Id, view.Name, fields));
                }
            }
        }

        return users;
    }

    // The ids in a list's value.
    private static string[] Ids(string value) =>
        value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    /// <summary>For each object, the standard objects whose standard values name it, and in which fields.</summary>
    private sealed class StandardUsers
    {
        // By the object named and the kind of those that name it, these in the tree's order.
        private readonly Dictionary<(ObjectKind Kind, string Id, ObjectKind By), OrderedDictionary<string, List<string>>> _users = [];

        public StandardUsers(GameData game)
        {
            foreach (var kind in ObjectRules.Kinds)
            {
                var data = game.Kind(kind);
                var lists = data.Fields.Where(field => field.ListOf != null).ToList();
                foreach (var standard in Folders.Sorted(kind, data.Objects))
                {
                    foreach (var field in lists.Where(field => data.Applies(field, standard)))
                    {
                        foreach (var id in Values(standard, field).SelectMany(Ids))
                        {
                            foreach (var named in ObjectRules.ListKinds[field.ListOf!.Value])
                            {
                                Add((named, id, kind), standard.Id, field.Label);
                            }
                        }
                    }
                }
            }
        }

        /// <summary>The standard objects of a kind that name an object, each with the labels of the fields that do.</summary>
        public IEnumerable<(string Id, IReadOnlyList<string> Fields)> Of(ObjectKind by, ObjectKind named, string id) =>
            _users.TryGetValue((named, id, by), out var users)
                ? users.Select(user => (user.Key, (IReadOnlyList<string>)user.Value))
                : [];

        private static IEnumerable<string> Values(StandardObject standard, FieldInfo field)
        {
            if (!field.PerLevel)
            {
                return standard.Values.TryGetValue(field.Id, out var value) ? [value] : [];
            }

            return Enumerable.Range(1, int.MaxValue)
                .Select(level => standard.Values.GetValueOrDefault(Resolver.Key(field, level)))
                .TakeWhile(value => value != null)
                .OfType<string>();
        }

        private void Add((ObjectKind, string, ObjectKind) named, string user, string label)
        {
            if (!_users.TryGetValue(named, out var users))
            {
                _users[named] = users = new OrderedDictionary<string, List<string>>(StringComparer.Ordinal);
            }

            if (!users.TryGetValue(user, out var fields))
            {
                users[user] = fields = [];
            }

            if (!fields.Contains(label))
            {
                fields.Add(label);
            }
        }
    }
}

/// <summary>An object whose fields name another one.</summary>
/// <param name="Kind">Its kind.</param>
/// <param name="Id">Its id.</param>
/// <param name="Name">Its name, as the tree shows it.</param>
/// <param name="Fields">The labels of the fields that name the other object, once each, in the order of the fields.</param>
public sealed record ObjectUser(ObjectKind Kind, string Id, string Name, IReadOnlyList<string> Fields);
