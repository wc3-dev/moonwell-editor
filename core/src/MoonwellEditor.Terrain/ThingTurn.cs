using System.Numerics;

namespace MoonwellEditor.Terrain;

/// <summary>A turn of things about a line up through their middle, or a mirror there.</summary>
/// <param name="How">The quarter turn or the mirror; null for a turn by any angle.</param>
/// <param name="Angle">That angle, counter-clockwise in radians.</param>
internal readonly record struct ThingTurn(Arrangement? How, float Angle)
{
    // A turn that differs from a quarter by less than this many degrees is one: the page tells it with the digits that it has.
    private const float Exact = 0.01f;

    /// <summary>Whether what lay then stands upright, and the other way round.</summary>
    public bool IsQuarter => How is Arrangement.Left or Arrangement.Right;

    /// <summary>Whether it is a mirror, and no turn.</summary>
    public bool Mirrors => How?.Mirrors() == true;

    /// <summary>A turn or mirror of the menu.</summary>
    public static ThingTurn Of(Arrangement how) => new(how, 0f);

    /// <summary>A turn by an angle in degrees, counter-clockwise.</summary>
    public static ThingTurn By(float degrees)
    {
        var turned = Arrangements.Turned(degrees * ThingEdits.Degree) / ThingEdits.Degree;
        return MathF.Abs(turned - 90f) < Exact ? Of(Arrangement.Left)
            : MathF.Abs(turned - 270f) < Exact ? Of(Arrangement.Right)
            : new ThingTurn(null, MathF.Abs(turned - 180f) < Exact ? MathF.PI : degrees * ThingEdits.Degree);
    }

    /// <summary>Where something is from the middle afterwards.</summary>
    public Vector2 Of(Vector2 away) => How is { } how ? Arrangements.Of(away, how)
        : Angle == MathF.PI ? -away
        : Vector2.Transform(away, Matrix3x2.CreateRotation(Angle));

    /// <summary>Which way something points afterwards.</summary>
    public Vector3 Of(Vector3 way) => new(Of(new Vector2(way.X, way.Y)), way.Z);

    /// <summary>Which way something faces afterwards, in radians.</summary>
    public float Of(float facing) => How is { } how ? Arrangements.Of(facing, how) : Arrangements.Turned(facing + Angle);
}
