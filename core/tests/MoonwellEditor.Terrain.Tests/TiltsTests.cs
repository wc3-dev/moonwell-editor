using System.Numerics;
using MoonwellEditor.Bridge;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain.Tests;

public sealed class TiltsTests
{
    private const float Quarter = MathF.PI / 2;

    // Which way it faces, then its angles after a turn about the line to the east or to the north.
    [Theory]
    [InlineData(0, TurnAxis.North, 0, 0.5f, 0)]
    [InlineData(0, TurnAxis.East, 0, 0, 0.5f)]
    [InlineData(Quarter, TurnAxis.East, Quarter, -0.5f, 0)]
    [InlineData(Quarter, TurnAxis.North, Quarter, 0, 0.5f)]
    public void Something_level_leans_over_the_side_that_the_line_lies_on(
        float facing, TurnAxis about, float turned, float pitch, float roll)
    {
        var tilted = Tilts.Tilted(facing, 0, 0, about, 0.5f);

        Assert.Equal((turned, pitch, roll), (Round(tilted.Facing), Round(tilted.Pitch), Round(tilted.Roll)));
    }

    [Fact]
    public void A_turn_there_and_back_leaves_it_as_it_was()
    {
        var there = Tilts.Tilted(0.7f, 0.3f, -0.4f, TurnAxis.East, 1.1f);
        var back = Tilts.Tilted(there.Facing, there.Pitch, there.Roll, TurnAxis.East, -1.1f);

        Assert.Equal((0.7f, 0.3f, -0.4f), (Round(back.Facing), Round(back.Pitch), Round(back.Roll)));
    }

    [Fact]
    public void The_turn_is_the_one_of_the_map_whichever_way_it_leans()
    {
        var (facing, pitch, roll) = Tilts.Tilted(0.7f, 0.3f, -0.4f, TurnAxis.North, 0.9f);

        var expected = Points(0.7f, 0.3f, -0.4f).Select(point => Vector3.Transform(point, Matrix4x4.CreateRotationY(0.9f)));
        Assert.All(expected.Zip(Points(facing, pitch, roll)), pair => Assert.True(Vector3.Distance(pair.First, pair.Second) < 1e-3f));

        static IEnumerable<Vector3> Points(float facing, float pitch, float roll)
        {
            var turn = Matrix4x4.CreateRotationX(roll) * Matrix4x4.CreateRotationY(pitch) * Matrix4x4.CreateRotationZ(facing);
            return [Vector3.Transform(Vector3.UnitX, turn), Vector3.Transform(Vector3.UnitY, turn), Vector3.Transform(Vector3.UnitZ, turn)];
        }
    }

    [InstallFact]
    public void A_doodad_is_tilted_and_a_unit_stays_as_it_is()
    {
        using var made = new MadeMap();
        made.Put(Grids.Flat(33, 33));
        made.Put(Doodad());
        var doodad = Assert.Single(made.Terrain.State.Things.All).Key;
        var unit = made.Terrain.Do(edit => ThingEdits.Place(edit, new PlaceArgs(ThingKind.Unit, "hfoo", 0, [new PlaceSpot(2048, 2048)])))[0];

        made.Terrain.Do(edit => ThingEdits.Turn(edit, new TurnArgs([doodad, unit], 30, false, TurnAxis.North)));

        var thing = (DoodadData)made.Terrain.State.Need(doodad);
        Assert.Equal((0f, 0f, Round(-MathF.PI / 6)), (Round(thing.Rotation), Round(thing.Pitch), Round(thing.Roll))); // such a tree faces south
        Assert.True(made.Terrain.Drawn(GraphicsMode.Sd).Scene.Tilts);
        made.Map.Save();
        Assert.True(made.Map.Undo());
        Assert.Equal(0, ((DoodadData)made.Terrain.State.Need(doodad)).Pitch);
    }

    [InstallTheory]
    [InlineData(Arrangement.MirrorX)]
    [InlineData(Arrangement.MirrorY)]
    public void Something_that_leans_is_mirrored_with_the_way_it_leans(Arrangement how)
    {
        using var made = new MadeMap();
        made.Put(Grids.Flat(33, 33));
        var doodad = Doodad();
        (doodad.Rotation, doodad.Pitch, doodad.Roll) = (0.7f, 0.3f, -0.4f);
        made.Put(doodad);
        var number = Assert.Single(made.Terrain.State.Things.All).Key;
        var clip = TerrainClip.Of(made.Terrain.State, new CopyThingsArgs([number])).Arranged(how);

        made.Terrain.Do(edit => ThingEdits.Arrange(edit, new ArrangeArgs([number], how)));
        var pasted = made.Terrain.Do(edit => clip.Paste(edit, new PasteArgs(2048, 2048, new PasteParts(false, false, false, false, true))))[0];

        // Its front and its top are where a mirror has them.
        var mirror = how == Arrangement.MirrorX ? new Vector3(-1, 1, 1) : new Vector3(1, -1, 1);
        foreach (var each in new[] { number, pasted }.Select(at => (DoodadData)made.Terrain.State.Need(at)))
        {
            Near(mirror * Vector3.Transform(Vector3.UnitX, Turn(0.7f, 0.3f, -0.4f)), Vector3.Transform(Vector3.UnitX, Turn(each.Rotation, each.Pitch, each.Roll)));
            Near(mirror * Vector3.Transform(Vector3.UnitZ, Turn(0.7f, 0.3f, -0.4f)), Vector3.Transform(Vector3.UnitZ, Turn(each.Rotation, each.Pitch, each.Roll)));
        }

        static Matrix4x4 Turn(float facing, float pitch, float roll) =>
            Matrix4x4.CreateRotationX(roll) * Matrix4x4.CreateRotationY(pitch) * Matrix4x4.CreateRotationZ(facing);
        static void Near(Vector3 expected, Vector3 actual) => Assert.True(Vector3.Distance(expected, actual) < 1e-3f, $"{expected}, not {actual}");
    }

    [InstallFact]
    public void An_older_map_has_no_room_for_a_tilt()
    {
        using var made = new MadeMap();
        made.Put(Grids.Flat(33, 33));
        var file = new MapDoodads(MapWidgetsFormatVersion.v8, MapWidgetsSubVersion.v11, true);
        file.Doodads.Add(Doodad());
        made.Put(file);
        var number = Assert.Single(made.Terrain.State.Things.All).Key;

        var refused = Assert.Throws<RefusedException>(() =>
            made.Terrain.Do(edit => ThingEdits.Turn(edit, new TurnArgs([number], 30, false, TurnAxis.East))));

        Assert.Equal(TerrainError.TerrainFile, refused.Code);
        Assert.False(made.Terrain.Drawn(GraphicsMode.Sd).Scene.Tilts);
    }

    private static DoodadData Doodad() => new()
    {
        TypeId = "LTlt".FromRawcode(),
        SkinId = "LTlt".FromRawcode(),
        Position = new Vector3(1024, 1024, 0),
        Scale = Vector3.One,
        State = DoodadState.Normal,
        Life = 100,
        MapItemTableId = -1,
    };

    private static float Round(float angle) => MathF.Round(angle, 3) is var near && near == MathF.Round(Quarter, 3) ? Quarter : near;
}
