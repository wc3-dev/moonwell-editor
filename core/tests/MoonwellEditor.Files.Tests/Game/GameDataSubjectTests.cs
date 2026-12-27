using MoonwellEditor.Bridge;
using MoonwellEditor.Files.Game;

namespace MoonwellEditor.Files.Tests;

/// <summary>Which data is in use while the game's folder changes.</summary>
public sealed class GameDataSubjectTests : IDisposable
{
    private readonly GameAssets _assets = new(() => null);
    private readonly Dictionary<string, TaskCompletionSource<LoadedGame>> _loads = [];
    private readonly GameDataSubject _game;
    private int _replaced;

    public GameDataSubjectTests()
    {
        _game = new GameDataSubject(folder => _loads[folder].Task.GetAwaiter().GetResult(), _assets);
        _game.Replaced += () => _replaced++;
    }

    public void Dispose() => _assets.Dispose();

    [Fact]
    public async Task The_data_in_use_stays_until_another_folder_has_loaded_and_for_good_when_that_fails()
    {
        var first = Load("first");
        Assert.Equal(new GameDataState("first", false, null, null, 1), _game.State);
        Assert.Equal(GameDataError.GameDataLoading, Assert.Throws<RefusedException>(_game.Need).Code);
        var data = await Ends(first);
        Assert.Equal(new GameDataState("first", true, null, null, 2, data.GameVersion), _game.State);
        Assert.Same(data, _game.Need());

        var wrong = Load("wrong");
        Assert.Equal(new GameDataState("first", true, "wrong", null, 3, data.GameVersion), _game.State);
        Assert.Same(data, _game.Need());
        wrong.SetException(new IOException("No game here."));
        await _game.Loading;
        Assert.Equal(new GameDataState("first", true, "wrong", "No game here.", 4, data.GameVersion), _game.State);
        Assert.Same(data, _game.Need());
        Assert.Equal(0, _replaced);

        var other = await Ends(Load("other"));
        Assert.Equal(new GameDataState("other", true, null, null, 6, other.GameVersion), _game.State);
        Assert.Same(other, _game.Need());
        Assert.Equal(1, _replaced);
    }

    [Fact]
    public async Task Without_any_data_a_folder_that_fails_is_the_one_that_is_named()
    {
        Load("wrong").SetException(new IOException("No game here."));
        await _game.Loading;

        Assert.Equal(new GameDataState("wrong", false, null, "No game here.", 2), _game.State);
        Assert.Equal(GameDataError.GameDataFailed, Assert.Throws<RefusedException>(_game.Need).Code);

        Load("other");
        Assert.Equal(new GameDataState("other", false, null, null, 3), _game.State);
    }

    private TaskCompletionSource<LoadedGame> Load(string folder)
    {
        var load = _loads[folder] = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _game.Load(folder);
        return load;
    }

    private async Task<GameData> Ends(TaskCompletionSource<LoadedGame> load)
    {
        var data = GameData.FromExport(Fixtures.PathOf("mini-export/war3.w3mod"));
        load.SetResult(new LoadedGame(data, null));
        await _game.Loading;
        return data;
    }
}
