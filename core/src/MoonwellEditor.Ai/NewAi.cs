using MoonwellEditor.Triggers;

namespace MoonwellEditor.Ai;

/// <summary>
/// What a new AI starts with, for each race: what World Editor 3.0.1 gives one, in files that it saved. Those go back as they are,
/// so a new AI is the same as World Editor's.
/// </summary>
internal static class NewAi
{
    /// <summary>A new AI of a race.</summary>
    /// <param name="race">The race.</param>
    /// <param name="catalog">The functions that conditions can have.</param>
    public static AiData Of(AiRace race, TriggerCatalog catalog)
    {
        using var file = typeof(NewAi).Assembly.GetManifestResourceStream($"New.{race}{AiFile.Extension}")!;
        using var bytes = new MemoryStream();
        file.CopyTo(bytes);
        return AiFile.Read(bytes.ToArray(), catalog);
    }
}
