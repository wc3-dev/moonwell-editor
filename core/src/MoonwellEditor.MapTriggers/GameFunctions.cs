using MoonwellEditor.Files.Game;
using MoonwellEditor.Triggers;

namespace MoonwellEditor.MapTriggers;

/// <summary>The game's list of trigger functions, read when it is first asked for, and again for another game.</summary>
/// <param name="game">Gives the game's data, or refuses while there is none.</param>
/// <param name="read">Gives a file of the game by its path; null when the game has none.</param>
public sealed class GameFunctions(Func<GameData> game, Func<string, byte[]?> read)
{
    private (GameData Game, TriggerCatalog Catalog)? _known;

    /// <summary>The list.</summary>
    /// <exception cref="Bridge.RefusedException">
    /// <see cref="TriggersError.NoCatalog"/>, or a <see cref="GameDataError"/>.
    /// </exception>
    public TriggerCatalog Need()
    {
        var now = game();
        if (_known is not { } known || known.Game != now)
        {
            _known = known = (now, new TriggerCatalog(read));
        }

        return known.Catalog;
    }
}
