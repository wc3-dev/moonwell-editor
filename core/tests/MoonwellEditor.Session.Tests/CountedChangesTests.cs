namespace MoonwellEditor.Session.Tests;

/// <summary>What a command does to one part does not make the open map count the others again.</summary>
public sealed class CountedChangesTests
{
    [Fact]
    public void A_step_of_a_brush_counts_only_the_part_it_changed()
    {
        using var files = TextMap.Folder("a", "b");
        var counted = 0;
        var map = new OpenMap(MapStore.Open(files.Map), map => [new CountedPart(map, "a", () => counted++), new TextPart(map, "b"), map.Strings]);
        map.State();
        counted = 0;

        for (var step = 0; step < 10; step++)
        {
            map.Do(map.Text("b"), edit => map.Text("b").Set(edit, "step " + step), 7);
            Assert.Equal((0, 1), (map.State().Parts["a"].Changes, map.State().Parts["b"].Changes));
        }

        Assert.Equal(0, counted);
    }

    [Fact]
    public void What_changed_is_counted_again()
    {
        using var files = TextMap.Folder("a");
        var map = TextMap.Open(files, "a");
        int Changes() => map.State().Parts["a"].Changes;

        Assert.Equal(0, Changes());
        map.Text("a").Set("new");
        Assert.Equal(1, Changes());
        map.Undo();
        Assert.Equal(0, Changes());
        map.Redo();
        Assert.Equal(1, Changes());
        map.Save();
        Assert.Equal(0, Changes());
        map.Undo();
        Assert.Equal(1, Changes());
    }

    /// <summary>A part that tells when its changes are counted; nothing edits it.</summary>
    private sealed class CountedPart(OpenMap map, string name, Action counted) : IMapPart
    {
        private readonly TextPart _part = new(map, name);

        public string Name => _part.Name;

        public IReadOnlyList<string> Problems => _part.Problems;

        public int Changes()
        {
            counted();
            return _part.Changes();
        }

        public void Write(SaveFiles save) => _part.Write(save);

        public void Saved() => _part.Saved();
    }
}
