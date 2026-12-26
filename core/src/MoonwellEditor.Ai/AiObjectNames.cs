using MoonwellEditor.Files;
using War3Net.Build.Extensions;
using War3Net.Build.Object;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Ai;

/// <summary>The names in the object data that an AI outside a map can have of its own.</summary>
internal static class AiObjectNames
{
    private static readonly string[] NameFields = ["unam", "gnam", "anam"];

    /// <summary>The names of its custom units, upgrades and abilities, by their ids; none when it has no such data or it is broken.</summary>
    public static IReadOnlyDictionary<string, string> Of(AiData ai)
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
            Add(data.UnitData?.NewUnits.Select(unit => (unit.NewId, unit.Modifications.Select(change => (change.Id, change.Value)))));
            Add(data.UpgradeData?.NewUpgrades.Select(upgrade => (upgrade.NewId, upgrade.Modifications.Select(change => (change.Id, change.Value)))));
            Add(data.AbilityData?.NewAbilities.Select(ability => (ability.NewId, ability.Modifications.Select(change => (change.Id, change.Value)))));
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // War3Net throws whatever a broken file makes it throw. Its objects then show by their ids.
        }

        return names;

        void Add(IEnumerable<(int Id, IEnumerable<(int Id, object Value)> Changes)>? made)
        {
            foreach (var (id, changes) in made ?? [])
            {
                if (changes.FirstOrDefault(change => NameFields.Contains(change.Id.ToRawcode())).Value is string name)
                {
                    names[id.ToRawcode()] = name;
                }
            }
        }
    }
}
