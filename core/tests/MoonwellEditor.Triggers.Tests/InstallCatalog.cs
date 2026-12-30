using System.Text;
using MoonwellEditor.Files.Game;
using MoonwellEditor.MapScript;

namespace MoonwellEditor.Triggers.Tests;

/// <summary>The trigger functions of the install on this computer, read once, for an <see cref="InstallFactAttribute"/>.</summary>
internal static class InstallCatalog
{
    private static readonly Lazy<TriggerCatalog> Read = new(() => new TriggerCatalog(File));

    /// <summary>The catalogue.</summary>
    public static TriggerCatalog Catalog => Read.Value;

    /// <summary>A file of the game.</summary>
    public static byte[]? File(string path) => TestGame.Files.File(path, GraphicsMode.Sd);
}

/// <summary>Trigger functions as a test writes them, which need no install.</summary>
internal static class MadeCatalog
{
    /// <summary>
    /// The catalogue of a game whose <c>UI\TriggerData.txt</c> has this text, and whose <c>common.j</c> has the other.
    /// </summary>
    public static TriggerCatalog Of(string list, string library = "") => new(path => path switch
    {
        @"UI\TriggerData.txt" => Encoding.UTF8.GetBytes(list),
        @"scripts\common.j" when library.Length > 0 => Encoding.UTF8.GetBytes(library),
        _ => null,
    });
}

/// <summary>A map with nothing on it that has a name.</summary>
internal sealed class NoNames : IMapNames
{
    public IReadOnlyList<MapThing> Things => [];

    public string? ObjectName(ObjectKind kind, string id) => null;

    public string Text(string text) => text;
}
