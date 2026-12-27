using System.Numerics;
using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using War3Net.Build.Widget;

namespace MoonwellEditor.Terrain;

/// <summary>
/// How doodads and destructables tilt. The game turns one to its facing, then about its own y by its pitch, then about its own x by
/// its roll.
/// </summary>
internal static class Tilts
{
    /// <summary>Tilts doodads and destructables about a line of the map, each where it stands.</summary>
    /// <exception cref="RefusedException"><see cref="TerrainError.TerrainFile"/>: the map's file has no room for it.</exception>
    public static void Tilt(TerrainEdit edit, IReadOnlyList<int> numbers, TurnAxis about, float by)
    {
        if (!edit.State.Tilts)
        {
            throw new RefusedException(TerrainError.TerrainFile, Texts.Get("terrain.noTilt"));
        }

        // A type can have a facing of its own, whatever the file's is.
        var drawn = new PlacedThings(edit.State.LooksIn(GraphicsMode.Sd), null, null);
        ThingEdits.Each(edit, numbers.Where(number => edit.Thing(number) is DoodadData), thing =>
        {
            var doodad = (DoodadData)thing;
            var facing = drawn.Of(0, doodad).Facing;
            var tilted = Tilted(facing, doodad.Pitch, doodad.Roll, about, by);
            doodad.Rotation = Arrangements.Turned(doodad.Rotation + tilted.Facing - facing);
            (doodad.Pitch, doodad.Roll) = (tilted.Pitch, tilted.Roll);
        });
    }

    /// <summary>Has a thing that is mirrored lean over its other side. How far it leans forward or back goes with its facing.</summary>
    public static void Mirror(WidgetData thing)
    {
        if (thing is DoodadData doodad)
        {
            doodad.Roll = -doodad.Roll;
        }
    }

    /// <summary>The three angles of a thing once it is turned about the line to the east or to the north, in radians.</summary>
    public static (float Facing, float Pitch, float Roll) Tilted(float facing, float pitch, float roll, TurnAxis about, float by)
    {
        // Where its own axes point. Row vectors: the first turn is the leftmost.
        var turned = Matrix4x4.CreateRotationX(roll) * Matrix4x4.CreateRotationY(pitch) * Matrix4x4.CreateRotationZ(facing)
            * (about == TurnAxis.East ? Matrix4x4.CreateRotationX(by) : Matrix4x4.CreateRotationY(by));
        var (ahead, aside, over) = (
            new Vector3(turned.M11, turned.M12, turned.M13), new Vector3(turned.M21, turned.M22, turned.M23), turned.M33);
        var level = MathF.Sqrt((ahead.X * ahead.X) + (ahead.Y * ahead.Y));
        var newPitch = MathF.Atan2(-ahead.Z, level);

        // Pointing straight up or down, it can have its turn as facing or as roll: as facing.
        return level < 1e-4f
            ? (MathF.Atan2(-aside.X, aside.Y), newPitch, 0f)
            : (MathF.Atan2(ahead.Y, ahead.X), newPitch, MathF.Atan2(aside.Z, over));
    }
}
