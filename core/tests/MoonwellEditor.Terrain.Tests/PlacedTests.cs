using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;
using Xunit.Abstractions;

namespace MoonwellEditor.Terrain.Tests;

public sealed partial class PlacedTests(ITestOutputHelper output)
{
    [InstallTheory]
    [InlineData(InstallMaps.WarChasers, "war3map.j")]
    [InlineData(InstallMaps.ForgottenHollow, "war3map.lua")]
    public void Every_name_in_World_Editors_script_is_made(string name, string script)
    {
        var map = MadeMap.OfInstall(name);
        var terrain = map.Part<TerrainPart>();
        var (scene, _) = terrain.Scene(TestGame.Files, GraphicsMode.Sd);
        var made = terrain.Things(TestGame.Files, GraphicsMode.Sd).Select(thing => thing.Ref)
            .Concat(scene.Regions.Select(region => region.Ref))
            .Concat(scene.Cameras.Select(camera => camera.Ref))
            .ToHashSet();
        var named = Names().Matches(Encoding.UTF8.GetString(map.Store.Read(script)!))
            .Select(match => match.Groups[1].Value).Distinct().ToList();

        output.WriteLine($"{named.Count} names in the script, {made.Count} made");
        Assert.NotEmpty(named);
        var unmade = named.Where(each => !made.Contains(each)).ToList();
        Assert.True(unmade.Count == 0, "Not made: " + string.Join(", ", unmade.Take(20)));
    }

    [InstallTheory]
    [InlineData(InstallMaps.LostTemple)]
    [InlineData(InstallMaps.Stromguarde)]
    [InlineData(InstallMaps.EkrezemsMaze)]
    [InlineData(InstallMaps.WarChasers)]
    [InlineData(InstallMaps.ForgottenHollow)]
    public void Every_placed_thing_finds_its_model(string name)
    {
        var map = MadeMap.OfInstall(name);
        foreach (var mode in new[] { GraphicsMode.Sd, GraphicsMode.Hd })
        {
            var things = map.Part<TerrainPart>().Things(TestGame.Files, mode);

            // A model the map's own data names may be missing (Forgotten Hollow's 3DPoint.mdl); a standard one may not.
            var missing = things.Where(thing => thing.Model != null).DistinctBy(thing => (thing.Kind, thing.TypeId, thing.Model))
                .Where(thing => !Found(thing.Model!, mode) && !OwnModel(thing)).Select(thing => thing.Model!).ToList();
            output.WriteLine($"{mode}: {things.Count} things, {things.Count(thing => thing.Model == null)} markers"
                + (missing.Count > 0 ? "; missing " + string.Join(", ", missing.Take(10)) : ""));
            Assert.NotEmpty(things);
            Assert.Empty(missing);
        }

        // The game's file, or the map's import (named .mdl in object data, kept as .mdx).
        bool Found(string model, GraphicsMode mode) => TestGame.Files.File(model, mode) != null
            || map.Store.ReadImport(model) != null || map.Store.ReadImport(Path.ChangeExtension(model, ".mdx")) != null;

        bool OwnModel(PlacedThing thing)
        {
            var (kind, field) = thing.Kind switch
            {
                ThingKind.Item => (ObjectKind.Item, "ifil"),
                ThingKind.Destructable => (ObjectKind.Destructable, "bfil"),
                ThingKind.Doodad => (ObjectKind.Doodad, "dfil"),
                _ => (ObjectKind.Unit, "umdl"),
            };
            return map.Part<ObjectsPart>().Find(kind, thing.TypeId)?.Fields.Any(each => each.Id == field && each.Changed) == true;
        }
    }

    [Theory]
    [InlineData(@"Doodads\Rock.mdl", 1, 0, @"Doodads\Rock.mdl")]
    [InlineData(@"Doodads\Rock.Mdx", 1, 0, @"Doodads\Rock.Mdx")]
    [InlineData(@"Doodads\Rock.mDl", 3, 2, @"Doodads\Rock2.mDl")]
    [InlineData(@"Doodads\Rock", 3, 2, @"Doodads\Rock2.mdl")]
    public void A_model_takes_its_variation_before_any_case_of_its_extension(string path, int count, int variation, string model) =>
        Assert.Equal(model, TypeLook.VariationOf(path, count, variation));

    [Fact]
    public void A_unit_keeps_its_owner_beside_the_colour_it_takes()
    {
        using var made = new MadeMap(TestGame.Export);
        var creep = Unit("hfoo");
        creep.OwnerId = 24;
        creep.CustomPlayerColorId = 3;
        made.Put(creep);

        var thing = Assert.Single(Plain(made));

        Assert.Equal(3, thing.Player);
        Assert.Equal(24, thing.Owner);
    }

    [Fact]
    public void A_type_the_map_no_longer_has_is_a_marker()
    {
        using var made = new MadeMap(TestGame.Export);
        made.Put(Unit("X000"), Unit("uDNR"), Item("iDNR"));
        made.Put(Doodad("D0ZZ"));

        var things = Plain(made);

        Assert.All(things, thing => Assert.Null(thing.Model));
        Assert.Equal(["D0ZZ", "X000", "Random Unit", "Random Item"], things.Select(thing => thing.Name));
        Assert.Equal([ThingKind.Doodad, ThingKind.Unit, ThingKind.Unit, ThingKind.Item], things.Select(thing => thing.Kind));
        Assert.Equal([1, 2, 3, 4], things.Select(thing => thing.Number));
        Assert.Null(things[0].Ref);
    }

    [Fact]
    public void A_start_location_says_whose_it_is()
    {
        using var made = new MadeMap(TestGame.Export);
        var start = Unit("sloc");
        start.OwnerId = 2;
        made.Put(start);

        var thing = Assert.Single(Plain(made));

        Assert.Equal(ThingKind.StartLocation, thing.Kind);
        Assert.Equal("Player 3's start location", thing.Name);
        Assert.Equal(2, thing.Owner);
        Assert.Null(thing.Ref);
    }

    [InstallFact]
    public void An_unsaved_change_of_a_types_model_shows()
    {
        using var made = new MadeMap(fixture: "we-3.0");
        made.Put(Unit("h000"));
        var before = Assert.Single(made.Things());

        made.Objects.Set(ObjectKind.Unit, "h000", "umdl", 0, @"war3mapImported\Box.mdx");
        var after = Assert.Single(made.Things());

        Assert.NotNull(before.Model);
        Assert.Equal(@"war3mapImported\Box.mdx", after.Model);
        Assert.Equal("gg_unit_h000_0001", after.Ref);
        made.Map.Undo();
        Assert.Equal(before, Assert.Single(made.Things()));
    }

    [InstallFact]
    public void A_fixed_rotation_bridge_stands_where_the_game_puts_it()
    {
        using var made = new MadeMap();
        var placed = Doodad("YT16");
        placed.Rotation = MathF.PI / 2;
        made.Put(placed);
        var turned = Number(made, ObjectKind.Destructable, "YT16", "bfxr");

        var bridge = Assert.Single(made.Things());

        Assert.Equal(ThingKind.Destructable, bridge.Kind);
        Assert.Equal(32f, bridge.X);
        Assert.Equal(0f, bridge.Y);
        Assert.Equal(turned * MathF.PI / 180f, bridge.Facing, 4);
        Assert.Equal("gg_dest_YT16_0001", bridge.Ref);
    }

    // Where the game put them (2026-10-27 and 2026-11-02): YT16 (fixed 0) goes 32 from 0 along x, and below 0 that is west.
    // LT06 (fixed 90, the same texture) is the other way round.
    [InstallTheory]
    [InlineData("YT16", -1536f, 0f, -1568f, 0f)]
    [InlineData("YT16", 1536f, 0f, 1568f, 0f)]
    [InlineData("YT16", 2600f, 1200f, 2592f, 1152f)]
    [InlineData("YT16", 2600f, -1200f, 2592f, -1152f)]
    [InlineData("LT06", 100f, 100f, 64f, 96f)]
    [InlineData("LT06", -100f, -100f, -64f, -96f)]
    public void A_fixed_rotation_bridge_goes_on_the_games_grid(string type, float x, float y, float atX, float atY)
    {
        using var made = new MadeMap();
        var placed = Doodad(type);
        placed.Position = new Vector3(x, y, 0);
        made.Put(placed);

        var bridge = Assert.Single(made.Things());

        Assert.Equal((atX, atY), (bridge.X, bridge.Y));
    }

    // A tree's texture is 4 cells across, a barrel's 2 (seen in the game, 2026-11-08).
    [Theory]
    [InlineData(-10f, 4, 0f)]
    [InlineData(100.6f, 4, 64f)]
    [InlineData(-200.9f, 4, -192f)]
    [InlineData(-96f, 4, -64f)]
    [InlineData(-10f, 2, -32f)]
    [InlineData(100.6f, 2, 96f)]
    [InlineData(-200.9f, 2, -224f)]
    [InlineData(-96f, 2, -96f)]
    [InlineData(0f, 2, 32f)]
    public void A_place_goes_on_the_grid_the_game_uses(float at, int cells, float expected) =>
        Assert.Equal(expected, PlacedThings.OnGrid(at, cells));

    [Fact]
    public void A_thing_keeps_its_variation()
    {
        using var made = new MadeMap(TestGame.Export);
        var placed = Doodad("NTtw");
        placed.Variation = 3;
        made.Put(placed);

        Assert.Equal(3, Assert.Single(Plain(made)).Variation);
    }

    [InstallFact]
    public void Units_stand_on_the_ground_plus_their_fly_height()
    {
        using var made = new MadeMap();
        var terrain = Grids.Flat(2, 2);
        foreach (var corner in terrain.TerrainTiles)
        {
            corner.Height = 1;
        }

        made.Put(terrain);
        made.Put(Unit("hgry"));
        var flyHeight = Number(made, ObjectKind.Unit, "hgry", "umvh");

        var gryphon = Assert.Single(made.Things());

        Assert.True(flyHeight > 0);
        Assert.Equal(128f + flyHeight, gryphon.Z, 3);
    }

    [InstallFact]
    public void A_unit_has_its_types_shadow_image_and_a_building_none()
    {
        using var made = new MadeMap();
        made.Put(Unit("hfoo"), Unit("hgry"), Unit("htow"));

        var things = made.Things();

        var footman = things[0].Shadow;
        Assert.NotNull(footman);
        Assert.Equal(@"ReplaceableTextures\Shadows\" + Text(made, ObjectKind.Unit, "hfoo", "ushu") + ".blp", footman.Texture);
        Assert.Equal(Number(made, ObjectKind.Unit, "hfoo", "ushx"), footman.X);
        Assert.Equal(Number(made, ObjectKind.Unit, "hfoo", "ushy"), footman.Y);
        Assert.Equal(Number(made, ObjectKind.Unit, "hfoo", "ushw"), footman.Width);
        Assert.Equal(Number(made, ObjectKind.Unit, "hfoo", "ushh"), footman.Height);
        Assert.NotEqual(footman.Texture, things[1].Shadow?.Texture); // the gryphon rider's is a flyer's
        Assert.Null(things[2].Shadow); // a town hall's shadow is baked into the map
    }

    // A name World Editor's script gives a placed thing: assigned something other than nil or null (the map's own code may
    // name things the map does not have, as Forgotten Hollow's elevator regions, checked for nil).
    [GeneratedRegex(@"\b(gg_(?:unit|item|dest|rct|cam)_\w+)\s*=\s*(?!nil\b|null\b)")]
    private static partial Regex Names();

    // The things without the install's files.
    private static IReadOnlyList<PlacedThing> Plain(MadeMap made) => made.Terrain.Things(new NoGameFiles(), GraphicsMode.Sd);

    private static string Text(MadeMap made, ObjectKind kind, string id, string field) =>
        made.Objects.Object(kind, id).Fields.First(each => each.Id == field).Value;

    private static float Number(MadeMap made, ObjectKind kind, string id, string field) =>
        float.Parse(Text(made, kind, id, field), CultureInfo.InvariantCulture);

    private static UnitData Unit(string id) => new()
    {
        TypeId = id.FromRawcode(),
        SkinId = id.FromRawcode(),
        Position = new Vector3(64, 64, 0),
        Scale = Vector3.One,
        OwnerId = 0,
        HeroLevel = 1,
    };

    private static UnitData Item(string id)
    {
        var item = Unit(id);
        item.HeroLevel = 0;
        return item;
    }

    private static DoodadData Doodad(string id) => new()
    {
        TypeId = id.FromRawcode(),
        SkinId = id.FromRawcode(),
        Scale = Vector3.One,
        State = DoodadState.Normal,
    };
}
