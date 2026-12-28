using Moonwell.GameData;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Files.Sounds;

namespace MoonwellEditor.Files.Tests;

/// <summary>Loading the game's sound tables after a transient read failure.</summary>
public sealed class GameSoundsTests
{
    [Fact]
    public void A_failed_read_is_tried_again_instead_of_being_kept_for_good()
    {
        var game = new FlakyGame();
        var sounds = new GameSounds(game);

        Assert.Throws<IOException>(() => sounds.All);
        Assert.Equal(1, game.Calls);

        game.Fail = false;
        Assert.False(sounds.HasLabels);
        Assert.Empty(sounds.All);
        Assert.True(game.Calls > 1);

        // Once loaded cleanly, tables are not read again.
        var afterLoad = game.Calls;
        Assert.Empty(sounds.All);
        Assert.Equal(afterLoad, game.Calls);
    }

    private sealed class FlakyGame : IGameFiles
    {
        public bool Fail { get; set; } = true;

        public int Calls { get; private set; }

        public byte[]? File(string path, GraphicsMode mode, string? tileset = null) => null;

        public bool Has(string path, GraphicsMode mode, string? tileset = null) => false;

        public bool IsMaps(string path) => false;

        public IReadOnlyList<string> List(string folder, string extension, GraphicsMode mode) => [];

        public IReadOnlyList<MetaRow>? Table(string path)
        {
            Calls++;
            if (Fail)
            {
                throw new IOException("disk temporarily unavailable");
            }

            return null;
        }
    }
}
