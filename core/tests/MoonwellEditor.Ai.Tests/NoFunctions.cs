namespace MoonwellEditor.Ai.Tests;

/// <summary>A list of functions with none in it, for AIs without conditions: it needs no install.</summary>
internal static class NoFunctions
{
    /// <summary>The list.</summary>
    public static TriggerCatalog Catalog { get; } = TriggerCatalog.ForAi(_ => "[TriggerCategories]\n"u8.ToArray());
}
