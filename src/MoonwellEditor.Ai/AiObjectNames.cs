using MoonwellEditor.Files;
using War3Net.Build.Extensions;
using War3Net.Build.Object;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Ai;

/// <summary>The names in the object data that an AI outside a map can have of its own.</summary>
internal static class AiObjectNames
{
    /// <summary>The names of its custom units, upgrades and abilities, by their ids; none when it has no such data or it is broken.</summary>
    /// <param name="ai">The AI.</param>
    /// <param name="baseName">What the game calls an object that others are based on; null when it has none of that id.</param>
    public static IReadOnlyDictionary<string, string> Of(AiData ai, Func<ObjectKind, string, string?> baseName)
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        if (ai.Objects is not { } objects)
        {
            return names;
        }

        try
        {
            using var reader = new BinaryReader(new MemoryStream([.. objects.Data]));
            var data = reader.ReadObjectData();
            foreach (var unit in data.UnitData?.NewUnits ?? [])
            {
                Add(ObjectKind.Unit, unit.OldId, unit.NewId, unit.Modifications.FirstOrDefault(change => Is(change.Id, "unam"))?.Value);
            }

            // Those of an upgrade and an ability are by levels. The first is what they are called, as in the map's own data.
            foreach (var upgrade in data.UpgradeData?.NewUpgrades ?? [])
            {
                Add(ObjectKind.Upgrade, upgrade.OldId, upgrade.NewId, First(upgrade.Modifications, "gnam"));
            }

            foreach (var ability in data.AbilityData?.NewAbilities ?? [])
            {
                Add(ObjectKind.Ability, ability.OldId, ability.NewId, First(ability.Modifications, "anam"));
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // War3Net throws whatever a broken file makes it throw. Its objects then show by their ids.
        }

        return names;

        static bool Is(int id, string field) => id.ToRawcode() == field;

        static object? First(IEnumerable<LevelObjectDataModification> changes, string field) =>
            changes.FirstOrDefault(change => Is(change.Id, field) && change.Level <= 1)?.Value;

        // The data have only what is another than the base has.
        void Add(ObjectKind kind, int baseId, int id, object? own)
        {
            if ((own is string { Length: > 0 } name ? name : baseName(kind, baseId.ToRawcode())) is { } shown)
            {
                names[id.ToRawcode()] = shown;
            }
        }
    }
}
