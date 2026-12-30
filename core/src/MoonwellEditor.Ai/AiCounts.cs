namespace MoonwellEditor.Ai;

/// <summary>How many of its type each line of the building list asks for.</summary>
internal static class AiCounts
{
    /// <summary>
    /// The numbers, by the lines: one more than the lines before have in the same town, or in all towns for a line that is for any. An
    /// expansion counts as a town hall too.
    /// </summary>
    public static IReadOnlyList<int> Of(AiData ai)
    {
        var towns = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        return [.. ai.Builds.Select(build =>
        {
            var code = build.Kind == AiBuildKind.Expansion ? ai.Hall : build.Code;
            if (!towns.TryGetValue(code, out var before))
            {
                towns[code] = before = [];
            }

            before.Add(build.Town);
            return build.Town is < AiTowns.Main and > AiTowns.FirstMine ? before.Count : before.Count(town => town == build.Town);
        })];
    }
}
