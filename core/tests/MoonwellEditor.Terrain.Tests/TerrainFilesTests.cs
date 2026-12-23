using System.Text;

namespace MoonwellEditor.Terrain.Tests;

public sealed class TerrainFilesTests
{
    [InstallFact]
    public void Lost_Temple_reads_every_file()
    {
        var files = TerrainFiles.Read(InstallMaps.Open(InstallMaps.LostTemple));

        Assert.Equal(160u, files.Terrain!.Width); // War3Net counts tiles: 161 corners a row
        Assert.Equal(160u, files.Terrain.Height);
        Assert.NotNull(files.Doodads);
        Assert.NotNull(files.Units);
        Assert.NotNull(files.Info);
        Assert.Equal(160u * 4, files.Pathing!.Width); // four cells a tile
        Assert.Equal(160 * 4 * 160 * 4, files.Shadows!.Length); // a byte a quarter tile
        Assert.Contains(files.Shadows, value => value == 255);
        Assert.Empty(files.Problems);
    }

    [Fact]
    public void A_missing_file_means_none_of_that_kind()
    {
        var files = TerrainFiles.Read(new Store([]));

        Assert.Null(files.Terrain);
        Assert.Null(files.Doodads);
        Assert.Null(files.Units);
        Assert.Null(files.Regions);
        Assert.Null(files.Cameras);
        Assert.Null(files.Info);
        Assert.Null(files.Pathing);
        Assert.Null(files.Shadows);
        Assert.Empty(files.Problems);
    }

    [Fact]
    public void An_unreadable_file_is_a_problem()
    {
        var files = TerrainFiles.Read(new Store(new() { ["war3mapUnits.doo"] = new byte[10], ["war3map.shd"] = [255] }));

        Assert.Null(files.Units);
        Assert.Contains("war3mapUnits.doo", Assert.Single(files.Problems));
        Assert.Equal([255], files.Shadows!);
    }

    [Fact]
    public void A_file_the_archive_cannot_give_is_a_problem()
    {
        // A protected map: the entry is there, but cannot be read out of the archive.
        var files = TerrainFiles.Read(new Store(new() { ["war3mapUnits.doo"] = null, ["war3map.shd"] = [255] }));

        Assert.Null(files.Units);
        Assert.Contains("war3mapUnits.doo", Assert.Single(files.Problems));
        Assert.NotNull(files.Shadows);
    }

    // A map with these files; one that is null cannot be read. Nothing may write to it.
    private sealed class Store(Dictionary<string, byte[]?> files) : IMapStore
    {
        public string Path => "Map";

        public bool IsArchive => true;

        public byte[]? Read(string name) => !files.TryGetValue(name, out var bytes) ? null
            : bytes ?? throw new MapArchiveException(Path, Encoding.UTF8.GetString("bad compression"u8));

        public string? WriteProblem(string name) => null;

        public void Write(IReadOnlyList<(string Name, byte[]? Bytes)> changes, string? stamp = null) =>
            throw new InvalidOperationException("Reading the terrain wrote to the map.");

        public string Stamp(string name) => "";
    }
}
