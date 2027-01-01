using System.Numerics;
using System.Text;
using War3Net.Build.Extensions;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;
using MapInfo = War3Net.Build.Info.MapInfo;
using MapInfoFormatVersion = War3Net.Build.Info.MapInfoFormatVersion;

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

    // In the file it is a byte of its own, as it is no letter in UTF-8 with those after it.
    [Fact]
    public void An_id_can_begin_with_any_byte()
    {
        const string Type = "\u00E4bcd";
        using var map = new MadeMap(TestGame.Export, "small-terrain") { GameFiles = new NoGameFiles() };
        map.Put(new UnitData { TypeId = Type.FromRawcode(), Scale = Vector3.One, HeroLevel = 1, RandomData = new RandomUnitAny() });
        map.Put(new DoodadData { TypeId = Type.FromRawcode(), SkinId = Type.FromRawcode(), Scale = Vector3.One });

        Assert.Equal([Type, Type], map.Terrain.State.Things.All.Values.Select(thing => thing.TypeId.ToRawcode()));

        map.Terrain.Do(edit => ThingEdits.Place(edit, new PlaceArgs(ThingKind.Unit, "hfoo", 0, [new PlaceSpot(0, 0)], true)));
        map.Map.Save();
        var files = TerrainFiles.Read(MapStore.Open(map.Folder));
        Assert.Empty(files.Unreadable);
        Assert.Equal([Type, "hfoo"], files.Units!.Units.Select(unit => unit.TypeId.ToRawcode()));
        Assert.Equal(Type, Assert.Single(files.Doodads!.Doodads).TypeId.ToRawcode());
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

    // The game and World Editor crash on a map whose first doodad has no skin where they expect one, or the other way round.
    [Theory]
    [InlineData(25, null, 8, false)]
    [InlineData(31, null, 8, true)]
    [InlineData(39, null, 8, true)]
    [InlineData(28, true, 8, true)] // the units say so, whatever the info is
    [InlineData(31, false, 8, false)]
    [InlineData(25, false, 13, true)]
    [InlineData(39, true, 7, false)] // as protected maps have it
    public void What_is_placed_first_has_a_skin_where_the_maps_layout_has_them(int info, bool? units, int doodads, bool expected)
    {
        using var reader = new BinaryReader(File.OpenRead(Fixtures.PathOf("small-terrain/war3map.w3i")));
        var made = reader.ReadMapInfo();
        made.FormatVersion = (MapInfoFormatVersion)info;
        var files = new Dictionary<string, byte[]?>
        {
            [MapInfo.FileName] = Bytes(writer => writer.Write(made)),
            [MapDoodads.FileName] = Bytes(writer => writer.Write(
                new MapDoodads((MapWidgetsFormatVersion)doodads, MapWidgetsSubVersion.v11, useNewFormat: false))),
        };
        if (units is { } skins)
        {
            var file = new MapUnits(MapWidgetsFormatVersion.v8, MapWidgetsSubVersion.v11, skins);
            file.Units.Add(new UnitData { TypeId = "sloc".FromRawcode(), SkinId = "sloc".FromRawcode(), RandomData = new RandomUnitAny() });
            files[MapUnits.FileName] = Bytes(writer => writer.Write(file));
        }

        Assert.Equal(expected, TerrainFiles.Read(new Store(files)).Doodads!.UseNewFormat);
        Assert.True(TerrainFiles.Read(new Store([])).Skins);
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

    private static byte[] Bytes(Action<BinaryWriter> write)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream))
        {
            write(writer);
        }

        return stream.ToArray();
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
