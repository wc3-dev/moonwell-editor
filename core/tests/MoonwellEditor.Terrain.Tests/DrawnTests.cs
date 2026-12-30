using System.Numerics;
using System.Text;
using System.Text.Json;
using MoonwellEditor.Light;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Environment;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain.Tests;

/// <summary>What a map is drawn from, which is made once and again only when the map is another one.</summary>
public sealed class DrawnTests
{
    [InstallFact]
    public async Task It_is_made_once_for_each_mode_until_the_map_is_edited()
    {
        using var map = new EditedMap(InstallMaps.LostTemple);
        map.Terrain.DrawAhead(GraphicsMode.De);
        var made = map.Terrain.Drawn(GraphicsMode.De);
        var classic = map.Terrain.Drawn(GraphicsMode.Sd);
        Assert.Same(made, map.Terrain.Drawn(GraphicsMode.De));
        Assert.Same(classic, map.Terrain.Drawn(GraphicsMode.Sd));
        Assert.Equal((GraphicsMode.De, GraphicsMode.Sd), (made.Scene.Mode, classic.Scene.Mode));
        Assert.Equal(ThingTable.Of(map.Terrain.Things(GraphicsMode.De)).ToBytes(), await made.Things);

        var (column, row) = map.Land(3);
        map.Stroke(GroundTool.Raise, new Brush(BrushShape.Circle, 3, 1), map.At(column, row));

        var raised = map.Terrain.Drawn(GraphicsMode.De);
        Assert.NotEqual(made.Ground, raised.Ground);
        Assert.Equal(1, raised.Scene.Number - made.Scene.Number);
        Assert.True(map.Map.Undo());
        Assert.Equal(made.Ground, map.Terrain.Drawn(GraphicsMode.De).Ground);

        // A thing is on none of the ground, but among the things.
        var number = map.Place(ThingKind.Unit, "hfoo", 0, 0, overlap: true);
        Assert.Contains($",{number}]", Encoding.UTF8.GetString(await map.Terrain.Drawn(GraphicsMode.De).Things));
    }

    // Another object can have another model, and another text another name.
    [InstallFact]
    public async Task Another_object_or_text_makes_it_anew()
    {
        using var made = new MadeMap();
        made.Put(Grids.Flat(9, 9));
        var footman = "hfoo".FromRawcode();
        made.Put(new UnitData { TypeId = footman, SkinId = footman, Scale = Vector3.One, HeroLevel = 1 });
        Assert.Contains("Footman.mdl", await Things());

        made.Objects.Set(ObjectKind.Unit, "hfoo", [new NewValue("umdl", 0, "")]);

        Assert.DoesNotContain("Footman.mdl", await Things());
        Assert.Contains(JsonEncodedText.Encode(ThingRules.UnknownModel).ToString(), await Things());

        async Task<string> Things() => Encoding.UTF8.GetString(await made.Terrain.Drawn(GraphicsMode.Sd).Things);
    }

    [InstallFact]
    public void Another_text_for_a_types_name_shows()
    {
        using var made = new MadeMap();
        made.Put(Grids.Flat(9, 9));
        made.Put("war3map.wts", Encoding.UTF8.GetBytes("STRING 1\r\n{\r\nGuard\r\n}\r\n"));
        var footman = "hfoo".FromRawcode();
        made.Put(new UnitData { TypeId = footman, SkinId = footman, Scale = Vector3.One, HeroLevel = 1 });
        made.Objects.Set(ObjectKind.Unit, "hfoo", [new NewValue("unam", 0, "TRIGSTR_001")]);
        Assert.Equal("Guard", Assert.Single(made.Things()).Name);

        made.Map.Do(made.Map.Strings, edit => Assert.True(made.Map.Strings.Set(edit, 1, "Sentry")));

        Assert.Equal("Sentry", Assert.Single(made.Things()).Name);
        Assert.True(made.Map.Undo());
        Assert.Equal("Guard", Assert.Single(made.Things()).Name);
    }

    [InstallFact]
    public void A_ground_texture_of_the_maps_own_is_looked_at_again()
    {
        using var made = new MadeMap();
        var terrain = Grids.Flat(9, 9);
        terrain.TerrainTypes.Add((TerrainType)"Ldrt".FromRawcode());
        made.Put(terrain);
        var (files, game) = (new ImportedFiles(), new OwnTexture());
        var map = new OpenMap(made.Map.Store, map =>
            [new ObjectsPart(map, TestGame.Install), map.Strings, files, new TerrainPart(map, game), new LightPart(map, game)]);
        var state = map.Part<TerrainPart>().State;
        Assert.False(state.TexturesIn(GraphicsMode.Sd).All[0].Extended);

        game.Width = 512;
        map.Do(files, edit => edit.Did(() => { }, () => { }));

        Assert.True(state.TexturesIn(GraphicsMode.Sd).All[0].Extended);
    }

    // Whether the map has a file says which model of a type shows.
    [InstallFact]
    public void Another_file_of_the_map_makes_it_anew()
    {
        using var made = new MadeMap();
        made.Put(Grids.Flat(9, 9));
        var files = new ImportedFiles();
        var map = new OpenMap(made.Map.Store, map =>
        [
            new ObjectsPart(map, TestGame.Install), map.Strings, files, new TerrainPart(map, TestGame.Files), new LightPart(map, TestGame.Files),
        ]);
        var (terrain, before) = (map.Part<TerrainPart>(), map.Part<TerrainPart>().Drawn(GraphicsMode.Sd));
        Assert.Same(before, terrain.Drawn(GraphicsMode.Sd));

        map.Do(files, edit => edit.Did(() => { }, () => { }));

        var after = terrain.Drawn(GraphicsMode.Sd);
        Assert.NotSame(before, after);
        map.Undo();
        Assert.NotSame(after, terrain.Drawn(GraphicsMode.Sd));
    }

    [Fact]
    public void What_cannot_be_drawn_is_told_only_when_it_is_asked_for()
    {
        using var made = new MadeMap(TestGame.Export) { GameFiles = new BrokenFiles() };
        made.Put(Grids.Flat(9, 9));

        made.Terrain.DrawAhead(GraphicsMode.De);

        Assert.Throws<InvalidOperationException>(() => made.Terrain.Drawn(GraphicsMode.De));
    }

    private sealed class ImportedFiles : IMapPart, IMapImports
    {
        public string Name => "imports";

        public IReadOnlyList<string> Problems => [];

        public int Changes() => 0;

        public void Write(SaveFiles save)
        {
        }

        public void Saved()
        {
        }

        public byte[]? ReadImport(string path) => null;
    }

    // The game's files, with a texture for every tile that is 256 high.
    private sealed class OwnTexture : IGameFiles
    {
        public int Width { get; set; } = 256;

        public byte[]? File(string path, GraphicsMode mode, string? tileset = null) =>
            path.StartsWith("TerrainArt", StringComparison.OrdinalIgnoreCase) && path.EndsWith(".blp", StringComparison.OrdinalIgnoreCase)
                ? [.. "BLP1"u8, .. new byte[8], .. BitConverter.GetBytes(Width), .. BitConverter.GetBytes(256)]
                : TestGame.Files.File(path, mode, tileset);

        public bool Has(string path, GraphicsMode mode, string? tileset = null) => TestGame.Files.Has(path, mode, tileset);

        public bool IsMaps(string path) => false;

        public IReadOnlyList<string> List(string folder, string extension, GraphicsMode mode) => TestGame.Files.List(folder, extension, mode);

        public IReadOnlyList<Moonwell.GameData.MetaRow>? Table(string path) => TestGame.Files.Table(path);
    }

    private sealed class BrokenFiles : IGameFiles
    {
        public byte[]? File(string path, GraphicsMode mode, string? tileset = null) => throw new InvalidOperationException();

        public bool Has(string path, GraphicsMode mode, string? tileset = null) => throw new InvalidOperationException();

        public bool IsMaps(string path) => throw new InvalidOperationException();

        public IReadOnlyList<string> List(string folder, string extension, GraphicsMode mode) => throw new InvalidOperationException();

        public IReadOnlyList<Moonwell.GameData.MetaRow>? Table(string path) => throw new InvalidOperationException();
    }
}
