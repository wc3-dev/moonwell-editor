using System.Numerics;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using War3Net.Build.Widget;

namespace MoonwellEditor.Terrain;

/// <summary>
/// How doodads and destructables tilt. The game turns one to its facing, then about its own y by its pitch, then about its own x by
/// its roll.
/// </summary>
internal static class Tilts
{
    // How near two ways, each one long, count as the same.
    private const float Near = 1e-4f;

    /// <summary>Tilts doodads and destructables about a line of the map, each where it stands.</summary>
    /// <exception cref="RefusedException"><see cref="TerrainError.TerrainFile"/>: the map's file has no room for it.</exception>
    public static void Tilt(TerrainEdit edit, IReadOnlyList<int> numbers, TurnAxis about, float by)
    {
        if (!edit.State.Tilts)
        {
            throw new RefusedException(TerrainError.TerrainFile, Texts.Get("terrain.noTilt"));
        }

        var types = edit.State.Placing;
        ThingEdits.Each(edit, numbers.Where(number => edit.Thing(number) is DoodadData), thing =>
        {
            var doodad = (DoodadData)thing;
            var facing = types.Faced(doodad);
            if (types.TurningOf(doodad) == Turning.Freely)
            {
                (doodad.Rotation, doodad.Pitch, doodad.Roll) = Tilted(facing, doodad.Pitch, doodad.Roll, about, by);
                doodad.Rotation = Arrangements.Turned(doodad.Rotation);
            }
            else
            {
                Point(doodad, facing, Vector3.Transform(TopOf(facing, doodad.Pitch, doodad.Roll), TurnAbout(about, by)));
            }
        });
    }

    /// <summary>
    /// Turns or mirrors a thing where it stands, with the way it leans. One whose type keeps it from facing the new way leans the way that
    /// is asked for all the same. One that never turns keeps the facing its file has, so that an edit which does nothing leaves nothing.
    /// </summary>
    public static void Follow(WidgetData thing, ThingTypes types, ThingTurn turn)
    {
        var rotation = thing is DoodadData still && types.TurningOf(still) == Turning.Never ? thing.Rotation : turn.Of(thing.Rotation);
        if (thing is not DoodadData doodad || !Leans(doodad))
        {
            thing.Rotation = rotation;
            return;
        }

        var top = turn.Of(TopOf(types.Faced(doodad), doodad.Pitch, doodad.Roll));
        Turn(doodad, turn);
        doodad.Rotation = rotation;
        Point(doodad, types.Faced(doodad), top);
    }

    /// <summary>
    /// Turns or mirrors the angles of a doodad or destructable by themselves: it leans as asked for when it can face the new way
    /// (<see cref="Point"/> sees to the rest).
    /// </summary>
    public static void Turn(DoodadData doodad, ThingTurn turn)
    {
        doodad.Rotation = turn.Of(doodad.Rotation);
        doodad.Roll = turn.Mirrors ? -doodad.Roll : doodad.Roll;
    }

    /// <summary>Whether a doodad or destructable leans at all.</summary>
    public static bool Leans(DoodadData doodad) => (doodad.Pitch, doodad.Roll) != (0f, 0f);

    /// <summary>Where the top of a thing with some angles points: to the east, to the north and up.</summary>
    public static Vector3 TopOf(float facing, float pitch, float roll) =>
        Vector3.Transform(Vector3.UnitZ, Matrix4x4.CreateRotationX(roll) * Matrix4x4.CreateRotationY(pitch) * Matrix4x4.CreateRotationZ(facing));

    /// <summary>
    /// Has the top of a doodad or destructable point some way while it goes on facing the way it does. Of the two leans that do so it takes
    /// the one nearer to how it leans.
    /// </summary>
    /// <param name="doodad">The thing.</param>
    /// <param name="facing">The way it faces as it is drawn.</param>
    /// <param name="top">Where its top is to point.</param>
    public static void Point(DoodadData doodad, float facing, Vector3 top)
    {
        if (Vector3.Distance(TopOf(facing, doodad.Pitch, doodad.Roll), top) < Near)
        {
            return;
        }

        var way = Vector3.Transform(top, Matrix4x4.CreateRotationZ(-facing));
        var roll = MathF.Asin(Math.Clamp(-way.Y, -1f, 1f));
        var pitch = MathF.Sqrt((way.X * way.X) + (way.Z * way.Z)) < Near ? doodad.Pitch : MathF.Atan2(way.X, way.Z);
        var (one, other) = ((Pitch: pitch, Roll: roll), (Pitch: Within(pitch + MathF.PI), Roll: Within(MathF.PI - roll)));
        (doodad.Pitch, doodad.Roll) = From(one) <= From(other) ? one : other;

        float From((float Pitch, float Roll) lean) =>
            MathF.Abs(Within(lean.Pitch - doodad.Pitch)) + MathF.Abs(Within(lean.Roll - doodad.Roll));

        // An angle from -π to π.
        static float Within(float angle) => MathF.IEEERemainder(angle, MathF.Tau);
    }

    /// <summary>The three angles of a thing once it is turned about the line to the east or to the north, in radians.</summary>
    public static (float Facing, float Pitch, float Roll) Tilted(float facing, float pitch, float roll, TurnAxis about, float by)
    {
        // Where its own axes point. Row vectors: the first turn is the leftmost.
        var turned = Matrix4x4.CreateRotationX(roll) * Matrix4x4.CreateRotationY(pitch) * Matrix4x4.CreateRotationZ(facing) * TurnAbout(about, by);
        var (ahead, aside, over) = (
            new Vector3(turned.M11, turned.M12, turned.M13), new Vector3(turned.M21, turned.M22, turned.M23), turned.M33);
        var level = MathF.Sqrt((ahead.X * ahead.X) + (ahead.Y * ahead.Y));
        var newPitch = MathF.Atan2(-ahead.Z, level);

        // Pointing straight up or down, it can have its turn as facing or as roll: as facing.
        return level < Near
            ? (MathF.Atan2(-aside.X, aside.Y), newPitch, 0f)
            : (MathF.Atan2(ahead.Y, ahead.X), newPitch, MathF.Atan2(aside.Z, over));
    }

    private static Matrix4x4 TurnAbout(TurnAxis about, float by) =>
        about == TurnAxis.East ? Matrix4x4.CreateRotationX(by) : Matrix4x4.CreateRotationY(by);
}
