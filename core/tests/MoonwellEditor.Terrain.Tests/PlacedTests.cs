using System.Globalization;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using War3Net.Build.Environment;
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
        var scene = terrain.Drawn(GraphicsMode.Sd).Scene;
        var made = terrain.Things(GraphicsMode.Sd).Select(thing => thing.Ref)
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
            var things = map.Part<TerrainPart>().Things(mode);

            // A model the map's own data names may be missing (Forgotten Hollow's 3DPoint.mdl); a standard one may not, though
            // some are only in another mode's files (its spiderwebs in Definitive Edition's).
            var missing = things.DistinctBy(thing => (thing.Kind, thing.TypeId, thing.Model))
                .Where(thing => !Found(thing.Model) && !OwnModel(thing)).Select(thing => thing.Model).ToList();
            output.WriteLine($"{mode}: {things.Count} things, {things.Count(thing => thing.Model == ThingRules.UnknownModel)} without a model"
                + (missing.Count > 0 ? "; missing " + string.Join(", ", missing.Take(10)) : ""));
            Assert.NotEmpty(things);
            Assert.Empty(missing);
        }

        // The game's file, or the map's import (named .mdl in object data, kept as .mdx).
        bool Found(string model) => Enum.GetValues<GraphicsMode>().Any(mode => TestGame.Files.File(model, mode) != null)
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

    [Fact]
    public void A_unit_whose_type_allows_no_other_colour_has_its_owners()
    {
        using var made = new MadeMap(TestGame.Export);
        var creep = Unit("hfoo");
        creep.OwnerId = 24;
        creep.CustomPlayerColorId = 3;
        made.Put(creep);

        var thing = Assert.Single(Plain(made));

        Assert.Equal((24, 24), (thing.Player, thing.Owner));
    }

    [Fact]
    public void A_type_that_is_not_there_or_picked_by_chance_has_World_Editors_model()
    {
        using var made = new MadeMap(TestGame.Export);
        made.Put(Unit("X000"), Unit("uDNR"), Unit("bDNR"), Item("iDNR"));
        made.Put(Doodad("D0ZZ"));

        var things = Plain(made);

        var (unknown, random) = (ThingRules.UnknownModel, EditorModels.Random);
        Assert.Equal([unknown, unknown, random, random, random], things.Select(thing => thing.Model));
        Assert.Equal([1f, 1f, 2.5f, 5f, 1.5f], things.Select(thing => thing.ScaleX));
        Assert.Equal([0f, 0f, 72f, 144f, 72f], things.Select(thing => thing.Circle));
        Assert.Equal(["D0ZZ", "X000", "Random Unit", "Random Building", "Random Item"], things.Select(thing => thing.Name));
        Assert.Equal(
            [ThingKind.Doodad, ThingKind.Unit, ThingKind.Unit, ThingKind.Unit, ThingKind.Item], things.Select(thing => thing.Kind));
        Assert.Equal([1, 2, 3, 4, 5], things.Select(thing => thing.Number));
        Assert.Null(things[0].Ref);
    }

    [InstallTheory]
    [InlineData(GraphicsMode.Sd)]
    [InlineData(GraphicsMode.Hd)]
    [InlineData(GraphicsMode.De)]
    public void The_game_has_World_Editors_models(GraphicsMode mode) =>
        Assert.All([EditorModels.StartLocation, ThingRules.UnknownModel, EditorModels.Random], model => Assert.True(TestGame.Files.Has(model, mode)));

    [InstallFact]
    public void A_type_without_a_model_has_World_Editors_and_no_shadow()
    {
        using var made = new MadeMap();
        made.Put(Unit("hfoo"), Item("iDNR"));
        Assert.NotNull(made.Things()[0].Shadow);

        made.Objects.Set(ObjectKind.Unit, "hfoo", [new NewValue("umdl", 0, "")]);
        var things = made.Things();

        Assert.Equal([ThingRules.UnknownModel, EditorModels.Random], things.Select(thing => thing.Model));
        Assert.All(things, thing => Assert.Null(thing.Shadow));
    }

    // A unit's selection scale counts times 72, and a doodad's and a destructable's size times how large they stand.
    [InstallTheory]
    [InlineData(ObjectKind.Unit, "hfoo", "ussc", 2.5f, 180f)]
    [InlineData(ObjectKind.Item, "ratf", "issc", 90f, 90f)]
    [InlineData(ObjectKind.Destructable, "LTcr", "bsel", 100f, 150f)]
    [InlineData(ObjectKind.Doodad, "LOca", "dsel", 100f, 168f)] // kept at 1.4 and drawn 1.2 times as large
    public void A_selection_circle_is_as_large_as_the_type_says(ObjectKind kind, string type, string field, float size, float expected)
    {
        using var made = new MadeMap();
        if (kind is ObjectKind.Unit or ObjectKind.Item)
        {
            made.Put(kind == ObjectKind.Item ? Item(type) : Unit(type));
        }
        else
        {
            var placed = Doodad(type);
            placed.Scale = new Vector3(1f, 1.5f, 2f);
            made.Put(placed);
        }

        made.Objects.Set(kind, type, [new NewValue(field, 0, size.ToString(CultureInfo.InvariantCulture))]);

        Assert.Equal(expected, Assert.Single(made.Things()).Circle, 3);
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
        Assert.Equal(EditorModels.StartLocation, thing.Model);
        Assert.Equal((2, 2), (thing.Owner, thing.Player));
        Assert.Null(thing.Ref);
    }

    [InstallFact]
    public void An_unsaved_change_of_a_types_model_shows()
    {
        using var made = new MadeMap(fixture: "we-3.0");
        made.Put(Unit("h000"));
        var before = Assert.Single(made.Things());

        made.Objects.Set(ObjectKind.Unit, "h000", [new NewValue("umdl", 0, @"war3mapImported\Box.mdx")]);
        var after = Assert.Single(made.Things());

        Assert.NotEqual(ThingRules.UnknownModel, before.Model);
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

    // Where CreateDestructable put them (2026-10-27 and 2026-11-02): YT16 (fixed 0) goes 32 from 0 along x, and below 0 that
    // is west. LT06 (fixed 90, the same texture) is the other way round. The trees and the crate are of a map's file and as
    // placed as usual, in state 2 and 6 (measured in 3.0.1).
    [InstallTheory]
    [InlineData("YT16", -1536f, 0f, -1568f, 0f, 0)]
    [InlineData("YT16", 1536f, 0f, 1568f, 0f, 0)]
    [InlineData("YT16", 2600f, 1200f, 2592f, 1152f, 0)]
    [InlineData("YT16", 2600f, -1200f, 2592f, -1152f, 0)]
    [InlineData("LT06", 100f, 100f, 64f, 96f, 0)]
    [InlineData("LT06", -100f, -100f, -64f, -96f, 0)]
    [InlineData("LTlt", -4470f, -2870f, -4416f, -2816f, 2)]
    [InlineData("LTcr", 1753f, -2535f, 1728f, -2496f, 6)]
    [InlineData("LTlt", 2295f, -2825f, 2240f, -2816f, 6)]
    public void A_destructable_goes_on_the_grid_toward_0(string type, float x, float y, float atX, float atY, int state)
    {
        using var made = new MadeMap();
        var placed = Doodad(type);
        (placed.Position, placed.State) = (new Vector3(x, y, 0), (DoodadState)state);
        made.Put(placed);

        var bridge = Assert.Single(made.Things());

        Assert.Equal((atX, atY), (bridge.X, bridge.Y));
    }

    // Where the game put those the file has solid only in part (state 3 and 7; measured in 3.0.1): on the nearest place of
    // the same grid. A bridge at 0 stood at 32 (2026-10-27).
    [InstallTheory]
    [InlineData("LTlt", -1462f, -2870f, -1472f, -2880f)]
    [InlineData("YT16", 0f, 0f, 32f, 0f)]
    [InlineData("ATg1", 1208f, 845f, 1216f, 832f)]
    [InlineData("ATg3", 2759.8f, 845f, 2752f, 832f)]
    [InlineData("BTtw", 2537.7f, -7222.9f, 2560f, -7232f)]
    [InlineData("CTtr", -2981.7f, -4009.6f, -3008f, -4032f)]
    [InlineData("ZTd1", 5577.1f, 5653f, 5568f, 5632f)]
    public void A_destructable_of_state_3_goes_on_the_nearest_place_of_the_grid(string type, float x, float y, float atX, float atY)
    {
        using var made = new MadeMap();
        var placed = Doodad(type);
        (placed.Position, placed.State) = (new Vector3(x, y, 0), DoodadState.Normal | DoodadState.NonSolidVisible);
        made.Put(placed);

        var thing = Assert.Single(made.Things());

        Assert.Equal((atX, atY), (thing.X, thing.Y));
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

    // Seen in 3.0.1: Classic has one model of the wheat's five without a number, and of the city wall's end only that.
    [InstallTheory]
    [InlineData("LPwh", 0, GraphicsMode.Sd, "Wheat0.mdl")]
    [InlineData("LPwh", 3, GraphicsMode.Sd, "Wheat.mdl")]
    [InlineData("LPwh", 3, GraphicsMode.De, "Wheat3.mdl")]
    [InlineData("YSw5", 1, GraphicsMode.Sd, "CityWallEndcap.mdl")]
    [InlineData("LOlp", 4, GraphicsMode.Sd, "LanternPost4.mdl")] // there is none without a number either
    public void A_variation_the_mode_does_not_have_is_the_plain_model(string type, int variation, GraphicsMode mode, string model)
    {
        using var made = new MadeMap();
        var placed = Doodad(type);
        placed.Variation = variation;
        made.Put(placed);

        Assert.EndsWith(model, Assert.Single(made.Things(mode)).Model, StringComparison.OrdinalIgnoreCase);
    }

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
    public void A_destructable_without_life_is_dead_and_a_doodad_never()
    {
        using var made = new MadeMap();
        var (stump, tree, rock) = (Doodad("LTlt"), Doodad("LTlt"), Doodad("LRrk"));
        (stump.Life, tree.Life, rock.Life) = (0, 1, 0);
        made.Put(stump, tree, rock);

        Assert.Equal([true, false, false], made.Things().Select(thing => thing.Dead));
    }

    [Fact]
    public void A_doodad_tilts_as_its_file_says()
    {
        using var made = new MadeMap(TestGame.Export);
        var placed = Doodad("LRrk");
        (placed.Roll, placed.Pitch) = (0.25f, -0.5f);
        made.Put(placed);

        var thing = Assert.Single(Plain(made));

        Assert.Equal((0.25f, -0.5f), (thing.Roll, thing.Pitch));
    }

    // Measured in 3.0.1 on every doodad type: the file's scale kept between the type's least and most, times its default
    // scale in the mode shown (HellscreamThrone 0.95 and 1.35, CauldronWithHeads 1.2, a fence kept at 1.2).
    [InstallTheory]
    [InlineData("BOth", 0.95f, GraphicsMode.Sd, 0.95f * 0.95f)]
    [InlineData("BOth", 0.95f, GraphicsMode.Hd, 0.95f * 1.35f)]
    [InlineData("BOth", 0.95f, GraphicsMode.De, 0.95f * 1.35f)]
    [InlineData("LOca", 1.2f, GraphicsMode.De, 1.2f * 1.2f)]
    [InlineData("LOca", 3f, GraphicsMode.De, 1.4f * 1.2f)]
    [InlineData("VOfs", 1f, GraphicsMode.De, 1.2f)]
    public void A_doodad_is_as_large_as_its_type_makes_it(string type, float placed, GraphicsMode mode, float expected)
    {
        using var made = new MadeMap();
        var doodad = Doodad(type);
        doodad.Scale = new Vector3(placed);
        made.Put(doodad);

        var thing = Assert.Single(made.Things(mode));

        Assert.Equal(expected, thing.ScaleX, 4);
        Assert.Equal((thing.ScaleX, thing.ScaleX), (thing.ScaleY, thing.ScaleZ));
        Assert.Equal(placed, thing.Scale);
    }

    // The page makes the selection circle of a doodad without a size of its own as large as in Classic.
    [InstallTheory]
    [InlineData("BOth", GraphicsMode.Sd, 0.95f)]
    [InlineData("BOth", GraphicsMode.De, 1.35f)]
    [InlineData("LOca", GraphicsMode.De, 1.2f)]
    public void A_doodad_says_how_large_its_type_makes_it_in_Classic_too(string type, GraphicsMode mode, float own)
    {
        using var made = new MadeMap();
        made.Put(Doodad(type));

        var scales = Assert.Single(made.Things(mode)).Limits?.Scales;
        var classic = Assert.Single(made.Things(GraphicsMode.Sd)).Limits?.Scales;

        Assert.Equal(own, scales?.Own);
        Assert.Equal(classic?.Own, scales?.Classic);
    }

    // Seen in 3.0.1 on a gate whose type is 0.9 at the least and at the most.
    [InstallTheory]
    [InlineData(DoodadState.Normal, 0.7f)]
    [InlineData(DoodadState.Normal | DoodadState.WithZ, 0.7f)]
    [InlineData(DoodadState.Normal | DoodadState.NonSolidVisible, 0.9f)]
    public void A_destructable_is_as_large_as_the_file_says_but_for_one_made_like_a_doodad(DoodadState state, float expected)
    {
        using var made = new MadeMap();
        var gate = Doodad("DTg1");
        (gate.Scale, gate.State) = (new Vector3(0.7f), state);
        made.Put(gate);

        Assert.Equal(expected, Assert.Single(made.Things()).ScaleX, 4);
    }

    // Seen in 3.0.1 on crates, barrels, mushroom trees and gates, some and all of whose colours were changed. World Editor's
    // script gives those it makes, which have neither of the state's first two flags, their type's whole tint.
    [InstallTheory]
    [InlineData(DoodadState.Normal, 0xFFFFFF)]
    [InlineData(DoodadState.Normal | DoodadState.WithZ, 0xFFFFFF)]
    [InlineData(DoodadState.Normal | DoodadState.NonSolidVisible, 0xC8FF96)]
    [InlineData(DoodadState.NonSolidInvisible, 0xC8FF96)]
    public void A_standard_destructable_has_no_tint_that_the_map_gives_only_in_part(DoodadState state, int expected)
    {
        using var made = new MadeMap(fixture: "we-3.0");
        var (tree, custom) = (Doodad("GTsh"), Doodad("B000"));
        tree.State = custom.State = state;
        made.Put(tree, custom);
        foreach (var type in new[] { "GTsh", "B000" })
        {
            made.Objects.Set(ObjectKind.Destructable, type, [new NewValue("bvcr", 0, "200")]);
            made.Objects.Set(ObjectKind.Destructable, type, [new NewValue("bvcb", 0, "150")]);
        }

        Assert.Equal([expected, 0xC8FF96], made.Things().Select(thing => thing.Tint));

        made.Objects.Set(ObjectKind.Destructable, "GTsh", [new NewValue("bvcg", 0, "250")]);

        Assert.Equal(0xC8FA96, made.Things()[0].Tint);
    }

    // Measured in 3.0.1: a pathing texture 2 cells across (a brazier's) puts the doodad in the middle of a 64 square, one
    // of 4 (a rock's) on its corner, whichever is nearest; a doodad without one stands where the file says (a rug).
    [InstallTheory]
    [InlineData("LObz", -379.3f, 7626f, -352f, 7648f)]
    [InlineData("LRrk", -5419.4f, 7614.6f, -5440f, 7616f)]
    [InlineData("LRrk", 3042f, 7235f, 3072f, 7232f)]
    [InlineData("GLap", 1832f, 4421f, 1856f, 4448f)]
    [InlineData("LOcp", 1832f, 4421f, 1832f, 4421f)]
    public void A_doodad_with_a_pathing_texture_stands_on_the_games_grid(string type, float x, float y, float atX, float atY)
    {
        using var made = new MadeMap();
        var placed = Doodad(type);
        (placed.Position, placed.Rotation) = (new Vector3(x, y, 0), 3 * MathF.PI / 2);
        made.Put(placed);

        var thing = Assert.Single(made.Things());

        Assert.Equal((atX, atY), (thing.X, thing.Y));
    }

    // Seen in 3.0.1 on doodads at seven facings: one whose pathing texture is a square of one colour (a brazier's, a rock's)
    // faces as its file says; any other, a round one too, is turned to the nearest quarter, as its texture is.
    [InstallTheory]
    [InlineData("LObz", 40f, 40f)]
    [InlineData("AOks", 230f, 230f)]
    [InlineData("LOcp", 50f, 50f)]
    [InlineData("LSgr", 40f, 0f)]
    [InlineData("LSgr", 50f, 90f)]
    [InlineData("LSgr", 160f, 180f)]
    [InlineData("LSgr", 300f, 270f)]
    [InlineData("AOla", 230f, 270f)]
    [InlineData("ASv0", 100f, 90f)]
    [InlineData("AOgs", 20f, 0f)]
    [InlineData("LTs1", 20f, 225f)] // a ramp of a fixed facing keeps that
    [InlineData("Volc", 270f, 270f)] // a fixed facing, 0, does not count without a pathing texture
    [InlineData("OZfc", 90f, 90f)] // nor does a doodad's, 270
    public void A_doodad_whose_pathing_texture_cannot_turn_faces_the_nearest_quarter(string type, float placed, float expected)
    {
        using var made = new MadeMap();
        var doodad = Doodad(type);
        doodad.Rotation = placed * MathF.PI / 180f;
        made.Put(doodad);

        var thing = Assert.Single(made.Things());
        Assert.Equal(expected * MathF.PI / 180f, thing.Facing, 4);
        // The page turns it on from what its file says.
        Assert.Equal(expected == placed ? null : doodad.Rotation, thing.FileFacing);
    }

    [InstallFact]
    public void A_doodad_and_a_destructable_have_the_team_colour_their_type_says()
    {
        using var made = new MadeMap();
        made.Put(Doodad("LOcp"), Doodad("LTlt"));

        var things = made.Things();

        Assert.Equal([24, 24], things.Select(thing => thing.Player));
        Assert.Equal([-1, -1], things.Select(thing => thing.Owner));
    }

    [InstallFact]
    public void Units_stand_on_the_ground_plus_their_fly_height()
    {
        using var made = new MadeMap();
        made.Put(Raised(1));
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
        made.Put(Unit("hfoo"), Unit("hgry"), Unit("htow"), Unit("etol"));

        var things = made.Things();

        var footman = things[0].Shadow;
        Assert.NotNull(footman);
        Assert.Equal(@"ReplaceableTextures\Shadows\" + Text(made, ObjectKind.Unit, "hfoo", "ushu") + ".blp", footman.Texture);
        Assert.Equal(Number(made, ObjectKind.Unit, "hfoo", "ushx"), footman.X);
        Assert.Equal(Number(made, ObjectKind.Unit, "hfoo", "ushy"), footman.Y);
        Assert.Equal(Number(made, ObjectKind.Unit, "hfoo", "ushw"), footman.Width);
        Assert.Equal(Number(made, ObjectKind.Unit, "hfoo", "ushh"), footman.Height);
        Assert.True(footman.OnWater);
        Assert.NotEqual(footman.Texture, things[1].Shadow?.Texture); // the gryphon rider's is a flyer's
        Assert.Null(things[2].Shadow); // a town hall's shadow is baked into the map
        Assert.Null(things[3].Shadow); // and so is a Tree of Life's, though it has one for when it walks
    }

    // Measured in 3.0.1 on every building: on the grid by its pathing texture, toward 0. A unit stands where it is placed.
    [InstallTheory]
    [InlineData("hatw", -6444f, 7587.7f, -6400f, 7552f)]
    [InlineData("nefm", -6426f, 7161.3f, -6432f, 7136f)]
    [InlineData("oalt", -5454.3f, 7180.5f, -5472f, 7200f)]
    [InlineData("ndrk", 7220.4f, 5114.5f, 7168f, 5056f)]
    [InlineData("hfoo", -6444f, 7587.7f, -6444f, 7587.7f)]
    public void A_building_stands_on_the_games_grid(string type, float x, float y, float atX, float atY)
    {
        using var made = new MadeMap();
        var placed = Unit(type);
        placed.Position = new Vector3(x, y, 0);
        made.Put(placed);

        var building = Assert.Single(made.Things());

        Assert.Equal((atX, atY), (building.X, building.Y));
    }

    // Seen in 3.0.1 on a slope: without the state's flag for it the file's z does not count.
    [InstallFact]
    public void A_doodad_stands_on_the_ground_unless_its_state_says_the_file_has_its_height()
    {
        using var made = new MadeMap();
        made.Put(Raised(1));
        var (rock, high, crate) = (Doodad("LRrk"), Doodad("LRrk"), Doodad("LTcr"));
        foreach (var each in new[] { rock, high, crate })
        {
            each.Position = new Vector3(64, 64, 300);
        }

        high.State |= DoodadState.WithZ;
        made.Put(rock, high, crate);

        Assert.Equal([128f, 300f, 128f], made.Things().Select(thing => thing.Z));
    }

    // Seen in 3.0.1 on maps with trees on blight.
    [InstallTheory]
    [InlineData("LTlt", GraphicsMode.Sd, @"ReplaceableTextures\LordaeronTree\LordaeronSummerTree")]
    [InlineData("LTlt", GraphicsMode.De, @"ReplaceableTextures\LordaeronTree\LordaeronSummerTree")]
    [InlineData("NTtw", GraphicsMode.De, @"ReplaceableTextures\NorthrendTree\NorthTree")]
    public void A_tree_on_blight_has_its_texture_for_it(string type, GraphicsMode mode, string texture)
    {
        using var made = new MadeMap();
        var terrain = Grids.Flat(3, 3);
        terrain.At(1, 1).IsBlighted = true;
        made.Put(terrain);
        var (on, off) = (Doodad(type), Doodad(type));
        (on.Position, off.Position) = (new Vector3(128, 128, 0), new Vector3(192, 128, 0));
        made.Put(on, off);

        Assert.Equal([texture + "Blight", texture], made.Things(mode).Select(thing => thing.Texture));
    }

    // Seen in 3.0.1 in deep water: ships, hovering units and lily pads at its surface, flyers as high above it as above
    // ground, and the others, a naga too, on the ground below.
    [InstallTheory]
    [InlineData("hbot", true)]
    [InlineData("uban", true)]
    [InlineData("hgry", true)]
    [InlineData("hfoo", false)]
    [InlineData("nmyr", false)]
    [InlineData("AWlp", true)]
    [InlineData("LRrk", false)]
    public void What_floats_or_flies_goes_by_the_waters_surface(string type, bool surface)
    {
        using var made = new MadeMap();
        var terrain = Grids.Flat(2, 2);
        foreach (var corner in terrain.TerrainTiles)
        {
            (corner.IsWater, corner.WaterHeight) = (true, 2);
        }

        made.Put(terrain);
        var unit = char.IsLower(type[0]);
        if (unit)
        {
            made.Put(Unit(type));
        }
        else
        {
            var doodad = Doodad(type);
            doodad.Position = new Vector3(64, 64, 0);
            made.Put(doodad);
        }

        var thing = Assert.Single(made.Things());

        var above = unit ? Number(made, ObjectKind.Unit, type, "umvh") : 0f;
        Assert.Equal((surface ? 256f - 89.6f : 0f) + above, thing.Z, 2);
    }

    // Seen in 3.0.1 on a naga and a turtle in water 38 to 166 deep: they swim at its surface where the pathing has ships only,
    // and walk on the ground below where it lets units walk, or nothing float.
    [InstallTheory]
    [InlineData("nmyr", PathingType.Walk | PathingType.Build, true)]
    [InlineData("nmyr", PathingType.Build, false)]
    [InlineData("nmyr", PathingType.Walk | PathingType.Build | PathingType.Water, false)]
    [InlineData("hfoo", PathingType.Walk | PathingType.Build, false)]
    public void A_naga_swims_where_only_ships_go(string type, PathingType cell, bool swims)
    {
        using var made = new MadeMap();
        var terrain = Grids.Flat(2, 2);
        foreach (var corner in terrain.TerrainTiles)
        {
            (corner.IsWater, corner.WaterHeight) = (true, 1);
        }

        made.Put(terrain);
        made.Put(new MapPathingMap(MapPathingMapFormatVersion.v0) { Width = 4, Height = 4, Cells = [.. Enumerable.Repeat(cell, 16)] });
        made.Put(Unit(type));

        var thing = Assert.Single(made.Things());

        Assert.Equal(swims ? 128f - 89.6f : 0f, thing.Z, 2);
        Assert.Equal(swims ? "swim" : "", thing.Animation);
    }

    // The page goes by these, so that a thing shows where it will stand before it is placed.
    [InstallTheory]
    [InlineData("hbot", Floating.Always)]
    [InlineData("hgry", Floating.Always)]
    [InlineData("nmyr", Floating.WhereShipsGo)]
    [InlineData("hfoo", Floating.Never)]
    [InlineData("AWlp", Floating.Always)]
    [InlineData("LRrk", Floating.Never)]
    public void A_thing_says_whether_it_stands_on_the_water(string type, Floating floats)
    {
        using var made = new MadeMap();
        if (char.IsLower(type[0]))
        {
            made.Put(Unit(type));
        }
        else
        {
            var high = Doodad(type);
            high.State |= DoodadState.WithZ;
            made.Put(Doodad(type), high);
        }

        var things = made.Things();

        Assert.Equal(floats, things[0].Limits?.Floats ?? Floating.Never);
        Assert.All(things.Skip(1), high => Assert.Equal(Floating.Never, high.Limits?.Floats ?? Floating.Never)); // its file has its height
    }

    [InstallTheory]
    [InlineData("hmtt", false, 45f, 45f)]
    [InlineData("hfoo", false, 10f, 10f)]
    [InlineData("htow", true, 0f, 0f)]
    public void A_unit_says_how_it_stands_on_a_slope(string type, bool highest, float pitch, float roll)
    {
        using var made = new MadeMap();
        made.Put(Unit(type));

        var footing = Assert.Single(made.Things()).Limits!.Footing!;

        Assert.Equal(Number(made, ObjectKind.Unit, type, "uerd"), footing.Reach);
        Assert.Equal(
            (highest, pitch, roll),
            (footing.Highest, MathF.Round(footing.MostPitch * 180f / MathF.PI), MathF.Round(footing.MostRoll * 180f / MathF.PI)));
    }

    // The ground climbs 64 in 128 to the east, 26.6 degrees. Seen in 3.0.1: a siege engine lies on a slope, a footman leans no
    // further than the 10 degrees of its type, and a town hall stands upright.
    [InstallTheory]
    [InlineData("hmtt", 0f, -26.565f, 0f)]
    [InlineData("hmtt", 90f, 0f, -26.565f)]
    [InlineData("hmtt", 180f, 26.565f, 0f)]
    [InlineData("hmtt", 270f, 0f, 26.565f)]
    [InlineData("hfoo", 0f, -10f, 0f)]
    [InlineData("hfoo", 90f, 0f, -10f)]
    [InlineData("htow", 0f, 0f, 0f)]
    public void A_unit_leans_with_the_ground_as_far_as_its_type_does(string type, float facing, float pitch, float roll)
    {
        using var made = new MadeMap();
        made.Put(Climbing());
        var placed = Unit(type);
        (placed.Position, placed.Rotation) = (new Vector3(1024, 1024, 0), facing * MathF.PI / 180f);
        made.Put(placed);

        var unit = Assert.Single(made.Things());

        Assert.Equal(pitch, unit.Pitch * 180f / MathF.PI, 1);
        Assert.Equal(roll, unit.Roll * 180f / MathF.PI, 1);
    }

    // Measured in 3.0.1 on a slope of 17 degrees: a farm and a town hall, which sample the ground at 4 points 50 away, stood 15.3
    // higher than the ground in their middle, a siege engine and a footman on it.
    [InstallTheory]
    [InlineData("htow", 25f)]
    [InlineData("ncop", 25f)]
    [InlineData("hmtt", 0f)]
    [InlineData("hfoo", 0f)]
    public void A_building_stands_as_high_as_the_ground_around_it(string type, float above)
    {
        using var made = new MadeMap();
        made.Put(Climbing());
        var placed = Unit(type);
        placed.Position = new Vector3(1024, 1024, 0);
        made.Put(placed);

        var unit = Assert.Single(made.Things());

        Assert.Equal((unit.X / 2f) + above, unit.Z, 1);
    }

    [InstallFact]
    public void A_building_has_its_upgrades_animation_and_other_units_the_plain_one()
    {
        using var made = new MadeMap();
        made.Put(Unit("htow"), Unit("hkee"), Unit("hcas"));

        Assert.Equal(["", "upgrade first", "upgrade second"], made.Things().Select(thing => thing.Animation));
    }

    // Seen in 3.0.1: a burrowed crypt fiend is a mound and a gargoyle in stone form a statue, but a demon hunter in
    // its demon's type a demon hunter.
    [InstallFact]
    public void A_unit_that_an_ability_of_its_own_turns_others_into_stands_in_its_other_form()
    {
        using var made = new MadeMap();
        made.Put(Unit("ucry"), Unit("ucrm"), Unit("ugar"), Unit("ugrm"), Unit("Edmm"));

        // The last has a word of its own, which no model knows.
        Assert.Equal(["", "alternate", "", "alternate", "alternateex"], made.Things().Select(thing => thing.Animation));
    }

    // Seen in 3.0.1: a Tree of Ages and an Ancient of War placed in World Editor stand in the ground, not on their legs.
    [InstallFact]
    public void An_ancient_stands_rooted_as_long_as_its_type_can_root()
    {
        using var made = new MadeMap();
        made.Put(Unit("eaom"), Unit("etoa"), Unit("etrp"), Unit("eate"));

        Assert.Equal(["alternate", "upgrade first alternate", "alternate", ""], made.Things().Select(thing => thing.Animation));

        made.Objects.Set(ObjectKind.Unit, "eaom", [new NewValue("uabi", 0, "Aeat")]);

        Assert.Equal("", made.Things()[0].Animation);
    }

    // World Editor writes it into the map's script, whoever owns the unit (seen on all 743 such units of the game's own maps).
    [InstallFact]
    public void A_type_with_a_team_color_of_its_own_has_it_unless_it_lets_the_unit_be_given_another()
    {
        using var made = new MadeMap();
        var (tavern, camp, given, footman, gate) = (Unit("ntav"), Unit("nmr3"), Unit("ntav"), Unit("hfoo"), Unit("nwgt"));
        tavern.OwnerId = camp.OwnerId = given.OwnerId = footman.OwnerId = gate.OwnerId = 27;
        given.CustomPlayerColorId = gate.CustomPlayerColorId = 5;
        made.Put(tavern, camp, given, footman, gate);

        var things = made.Things();

        Assert.Equal([0, 1, 0, 27, 5], things.Select(thing => thing.Player));
        Assert.Contains(ThingValue.Color, made.Terrain.Shared([things[4].Number]).Has);
        Assert.DoesNotContain(ThingValue.Color, made.Terrain.Shared([things[2].Number, things[3].Number]).Has);
        Assert.All(things, thing => Assert.Equal(27, thing.Owner));

        made.Objects.Set(ObjectKind.Unit, "hfoo", [new NewValue("utco", 0, "3")]);

        Assert.Equal(3, made.Things()[3].Player);
    }

    // World Editor writes that into the script too.
    [InstallFact]
    public void An_item_has_its_types_team_colour_and_one_picked_by_chance_none()
    {
        using var made = new MadeMap();
        made.Put(Item("ratf"), Item("iDNR"));

        Assert.Equal([24, -1], made.Things().Select(thing => thing.Player));
    }

    // The picture's own row is in Splats\UberSplatData.slk; its Reforged versions are in the tilesets' files alone.
    [InstallTheory]
    [InlineData("hhou", GraphicsMode.Sd, @"ReplaceableTextures\Splats\HumanUberSplat.blp", 110f)]
    [InlineData("hhou", GraphicsMode.De, @"ReplaceableTextures\Splats\HumanUberSplat_diffuse.blp", 110f)]
    [InlineData("htow", GraphicsMode.De, @"ReplaceableTextures\Splats\HumanTownHallUberSplat_diffuse.blp", 230f)]
    public void A_building_lays_its_types_picture_on_the_ground(string type, GraphicsMode mode, string texture, float half)
    {
        using var made = new MadeMap();
        made.Put(Grids.Flat(2, 2));
        made.Put(Unit(type), Unit("hfoo"));

        var things = made.Things(mode);

        Assert.Equal(new GroundPicture(texture, half), things[0].Under);
        Assert.Null(things[1].Under);
    }

    [InstallFact]
    public void An_item_has_the_shadow_all_items_have()
    {
        using var made = new MadeMap();
        made.Put(Item("ratf"));

        var shadow = new UnitShadow(@"ReplaceableTextures\Shadows\Shadow.blp", 50, 50, 120, 120, OnWater: false);
        Assert.Equal(shadow, Assert.Single(made.Things()).Shadow);
    }

    // A name World Editor's script gives a placed thing: assigned something other than nil or null (the map's own code may
    // name things the map does not have, as Forgotten Hollow's elevator regions, checked for nil).
    [GeneratedRegex(@"\b(gg_(?:unit|item|dest|rct|cam)_\w+)\s*=\s*(?!nil\b|null\b)")]
    private static partial Regex Names();

    // The things without the install's files.
    private static IReadOnlyList<PlacedThing> Plain(MadeMap made)
    {
        made.GameFiles = new NoGameFiles();
        return made.Things();
    }

    private static string Text(MadeMap made, ObjectKind kind, string id, string field) =>
        made.Objects.Object(kind, id).Fields.First(each => each.Id == field).Value;

    private static float Number(MadeMap made, ObjectKind kind, string id, string field) =>
        float.Parse(Text(made, kind, id, field), CultureInfo.InvariantCulture);

    // One tile of flat ground at a height, in tiles.
    private static MapEnvironment Raised(float height)
    {
        var terrain = Grids.Flat(2, 2);
        foreach (var corner in terrain.TerrainTiles)
        {
            corner.Height = height;
        }

        return terrain;
    }

    // 16 by 16 tiles of ground that climbs 64 a tile to the east.
    private static MapEnvironment Climbing()
    {
        var terrain = Grids.Flat(17, 17);
        for (var corner = 0; corner < terrain.TerrainTiles.Count; corner++)
        {
            terrain.TerrainTiles[corner].Height = corner % 17 / 2f;
        }

        return terrain;
    }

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
