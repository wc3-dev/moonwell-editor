using MoonwellEditor.Files.Game;

namespace MoonwellEditor.Objects;

/// <summary>Which objects name which.</summary>
public sealed partial class ObjectsPart
{
    private readonly Lazy<StandardUsers> _standardUsers;

    /// <summary>
    /// Every object, of any kind, whose view shows an object in one of its fields: an object list or reference that holds it, as a
    /// unit's abilities, a building's trained units, an ability's buffs and a requirement do. The map's custom objects and its
    /// changes to standard ones count as they are now. In the order of the kinds, the standard objects the map leaves alone first.
    /// </summary>
    public IReadOnlyList<ObjectUser> UsedBy(ObjectKind kind, string id)
    {
        var users = new List<ObjectUser>();
        foreach (var each in ObjectRules.Kinds)
        {
            var resolver = ResolverOf(each);
            // A custom object hides the standard one that has its id.
            var ofMap = _kinds[each].Customs().Concat(_kinds[each].Originals()).DistinctBy(found => found.Id).ToList();
            var ids = ofMap.Select(found => found.Id).ToHashSet(StringComparer.Ordinal);
            foreach (var (user, fields) in _standardUsers.Value.Of(each, kind, id))
            {
                if (!ids.Contains(user) && StandardOf(each, user) is { } standard && Exists(standard))
                {
                    users.Add(new ObjectUser(each, user, resolver.Name(standard, null, user), resolver.Suffix(standard, null), fields));
                }
            }

            foreach (var found in ofMap)
            {
                var standard = StandardOf(each, found.BaseId);
                if (!found.Custom && standard != null && !Exists(standard))
                {
                    continue;
                }

                var fields = resolver.Lists(found.Id, standard, found)
                    .Where(list => ObjectRules.ListKinds[list.Of].Contains(kind) && Ids(list.Value).Contains(id))
                    .Select(list => list.Label)
                    .Distinct()
                    .ToList();
                if (fields.Count > 0)
                {
                    users.Add(new ObjectUser(
                        each, found.Id, resolver.Name(standard, found, found.Id), resolver.Suffix(standard, found), fields));
                }
            }
        }

        return users;
    }

    // The ids in a list's value.
    private static string[] Ids(string value) =>
        value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    /// <summary>
    /// For each object, the standard objects whose standard values name it, and in which fields: the values of the tables that the
    /// map's game data option reads.
    /// </summary>
    private sealed class StandardUsers
    {
        // By the object named and the kind of those that name it, these in the tree's order.
        private readonly Dictionary<(ObjectKind Kind, string Id, ObjectKind By), OrderedDictionary<string, List<string>>> _users = [];

        public StandardUsers(GameData game, Func<ObjectKind, Resolver> resolverOf)
        {
            foreach (var kind in ObjectRules.Kinds)
            {
                var resolver = resolverOf(kind);
                foreach (var standard in Folders.Sorted(kind, game.Kind(kind).Objects))
                {
                    foreach (var (label, of, value) in resolver.Lists(standard.Id, standard, null))
                    {
                        foreach (var id in Ids(value))
                        {
                            foreach (var named in ObjectRules.ListKinds[of])
                            {
                                Add((named, id, kind), standard.Id, label);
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
/// <param name="Suffix">World Editor's suffix, by which those of one name are told apart; empty for none.</param>
/// <param name="Fields">The labels of the fields that name the other object, once each, in the order of the fields.</param>
public sealed record ObjectUser(ObjectKind Kind, string Id, string Name, string Suffix, IReadOnlyList<string> Fields);
