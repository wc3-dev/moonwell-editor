using System.Numerics;
using System.Text;
using System.Text.Json;
using MoonwellEditor.Light;
using MoonwellEditor.TerrainRules;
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
        map.Stroke(GroundTool.Raise, new Brush(BrushShape.Circle, 3, 16), map.At(column, row));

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

    private sealed class BrokenFiles : IGameFiles
    {
        public byte[]? File(string path, GraphicsMode mode, string? tileset = null) => throw new InvalidOperationException();

        public bool Has(string path, GraphicsMode mode, string? tileset = null) => throw new InvalidOperationException();

        public bool IsMaps(string path) => throw new InvalidOperationException();

        public IReadOnlyList<string> List(string folder, string extension, GraphicsMode mode) => throw new InvalidOperationException();

        public IReadOnlyList<Moonwell.GameData.MetaRow>? Table(string path) => throw new InvalidOperationException();
    }
}
