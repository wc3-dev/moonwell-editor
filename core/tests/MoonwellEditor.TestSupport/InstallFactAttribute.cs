using Moonwell.GameData;
using Xunit;

namespace MoonwellEditor.TestSupport;

/// <summary>
/// A fact that reads the Warcraft III install on this computer (MOONWELL_WAR3, else the usual folder): reported as skipped
/// where there is none.
/// </summary>
public sealed class InstallFactAttribute : FactAttribute
{
    /// <summary>Skips the fact, naming the places looked in, when no install is found.</summary>
    public InstallFactAttribute() => Skip = Missing.Install;
}

/// <summary>As <see cref="InstallFactAttribute"/>, for a theory.</summary>
public sealed class InstallTheoryAttribute : TheoryAttribute
{
    /// <summary>Skips the theory, naming the places looked in, when no install is found.</summary>
    public InstallTheoryAttribute() => Skip = Missing.Install;
}

file static class Missing
{
    /// <summary>Why a test that needs the install is skipped; null when there is one.</summary>
    public static string? Install { get; } = GameInstall.Find() != null
        ? null
        : $"No Warcraft III install in {string.Join(", ", GameInstall.Places())}; set {GameInstall.Variable} to run it";
}
