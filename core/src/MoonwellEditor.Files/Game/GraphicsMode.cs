using MoonwellEditor.Bridge;

namespace MoonwellEditor.Files.Game;

/// <summary>A graphics mode of the game, which has files and some values of its own.</summary>
public enum GraphicsMode
{
    /// <summary>Classic.</summary>
    Sd,

    /// <summary>Reforged.</summary>
    Hd,

    /// <summary>Definitive Edition.</summary>
    De,
}

/// <summary>The graphics modes as Moonwell's reader and the bridge name them.</summary>
internal static class GraphicsModeKeys
{
    /// <summary>The mode's key: <c>sd</c>, <c>hd</c> or <c>de</c>.</summary>
    public static string Key(this GraphicsMode mode) => CamelCaseEnums.NameOf(mode);
}
