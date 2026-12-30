namespace MoonwellEditor.Ai;

/// <summary>The lists of an AI.</summary>
public enum AiList
{
    /// <summary>What it builds.</summary>
    Builds,

    /// <summary>What its workers harvest.</summary>
    Harvests,

    /// <summary>What it attacks.</summary>
    Targets,

    /// <summary>The groups that attack.</summary>
    Groups,

    /// <summary>The units of one group.</summary>
    Units,

    /// <summary>The attacks.</summary>
    Waves,

    /// <summary>The conditions with a name.</summary>
    Conditions,
}

/// <summary>A list of an AI.</summary>
/// <param name="List">Which one.</param>
/// <param name="Group">The place of the group whose units it has, for <see cref="AiList.Units"/>.</param>
public sealed record AiPlace(AiList List, int Group = 0);
