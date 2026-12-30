using System.Numerics;

namespace MoonwellEditor.Terrain;

/// <summary>How several things, or what was copied, are turned or mirrored about their middle.</summary>
public enum Arrangement
{
    /// <summary>A quarter turn counter-clockwise.</summary>
    Left,

    /// <summary>A quarter turn clockwise.</summary>
    Right,

    /// <summary>East and west change places.</summary>
    MirrorX,

    /// <summary>North and south change places.</summary>
    MirrorY,
}

/// <summary>Where things are after they are turned or mirrored.</summary>
internal static class Arrangements
{
    /// <summary>Where something is from the middle afterwards.</summary>
    public static Vector2 Of(Vector2 away, Arrangement how) => how switch
    {
        Arrangement.Left => new Vector2(-away.Y, away.X),
        Arrangement.Right => new Vector2(away.Y, -away.X),
        Arrangement.MirrorX => new Vector2(-away.X, away.Y),
        _ => new Vector2(away.X, -away.Y),
    };

    /// <summary>Which way something faces afterwards, in radians.</summary>
    public static float Of(float facing, Arrangement how) => Turned(how switch
    {
        Arrangement.Left => facing + (MathF.PI / 2f),
        Arrangement.Right => facing - (MathF.PI / 2f),
        Arrangement.MirrorX => MathF.PI - facing,
        _ => -facing,
    });

    /// <summary>Whether it is a mirror, and no turn.</summary>
    public static bool Mirrors(this Arrangement how) => how is Arrangement.MirrorX or Arrangement.MirrorY;

    /// <summary>An angle in radians from 0 to 2π, as the files hold them.</summary>
    public static float Turned(float angle)
    {
        var turned = angle % MathF.Tau;
        return turned < 0 ? turned + MathF.Tau : turned;
    }
}
