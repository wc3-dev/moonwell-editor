using MoonwellEditor.Files.Game;

namespace MoonwellEditor.Triggers;

/// <summary>A list of the game's functions, read when it is first asked for, and again for another game.</summary>
/// <param name="game">Gives the game's data, or refuses while there is none.</param>
/// <param name="make">Reads the list.</param>
public sealed class GameFunctions(Func<GameData> game, Func<TriggerCatalog> make)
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
            _known = known = (now, make());
        }

        return known.Catalog;
    }
}
