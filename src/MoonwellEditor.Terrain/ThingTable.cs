using System.Text.Json;
using MoonwellEditor.Bridge;

namespace MoonwellEditor.Terrain;

/// <summary>
/// All placed things, in less room than one by one: a map has many thousands, and most of what one has others have too. So that
/// is there once, and the rest by columns, each with a value a thing. A map's 14,000 trees and doodads took 5.5 MB one by one,
/// and longer to cross the bridge than to be worked out (measured 2026-12-26).
/// </summary>
/// <param name="Looks">What the things have that others can have too, each once.</param>
/// <param name="Look">Where in <paramref name="Looks"/> each thing's is.</param>
/// <param name="Number">The things' numbers, <see cref="PlacedThing.Number"/>.</param>
/// <param name="Ref">The names triggers use for them; empty for one without.</param>
/// <param name="X">Where they stand.</param>
/// <param name="Y">Where they stand.</param>
/// <param name="Z">Where they stand.</param>
/// <param name="Facing">Their facings.</param>
/// <param name="ScaleX">Their scales along x.</param>
/// <param name="ScaleY">Their scales along y.</param>
/// <param name="ScaleZ">Their scales along z.</param>
/// <param name="Roll">How far they are turned about their own x.</param>
/// <param name="Pitch">How far they are turned about their own y.</param>
/// <param name="Circle">How far their selection circles are across.</param>
/// <param name="Scale">The scales the map has for them.</param>
/// <param name="FileFacing">The facings the map has for them; <paramref name="Facing"/> again for one without.</param>
public sealed record ThingTable(
    IReadOnlyList<ThingLook> Looks,
    IReadOnlyList<int> Look,
    IReadOnlyList<int> Number,
    IReadOnlyList<string> Ref,
    IReadOnlyList<float> X,
    IReadOnlyList<float> Y,
    IReadOnlyList<float> Z,
    IReadOnlyList<float> Facing,
    IReadOnlyList<float> ScaleX,
    IReadOnlyList<float> ScaleY,
    IReadOnlyList<float> ScaleZ,
    IReadOnlyList<float> Roll,
    IReadOnlyList<float> Pitch,
    IReadOnlyList<float> Circle,
    IReadOnlyList<float> Scale,
    IReadOnlyList<float> FileFacing)
{
    /// <summary>The table of some things, in their order.</summary>
    public static ThingTable Of(IReadOnlyList<PlacedThing> things)
    {
        var looks = new Dictionary<ThingLook, int>();
        var look = new int[things.Count];
        for (var i = 0; i < look.Length; i++)
        {
            var own = ThingLook.Of(things[i]);
            if (!looks.TryGetValue(own, out look[i]))
            {
                look[i] = looks.Count;
                looks.Add(own, look[i]);
            }
        }

        // They were added in the order of their places, which a dictionary that nothing is taken from keeps.
        return new ThingTable(
            [.. looks.Keys],
            look,
            Column(thing => thing.Number),
            Column(thing => thing.Ref ?? ""),
            Column(thing => thing.X),
            Column(thing => thing.Y),
            Column(thing => thing.Z),
            Column(thing => thing.Facing),
            Column(thing => thing.ScaleX),
            Column(thing => thing.ScaleY),
            Column(thing => thing.ScaleZ),
            Column(thing => thing.Roll),
            Column(thing => thing.Pitch),
            Column(thing => thing.Circle),
            Column(thing => thing.Scale),
            Column(thing => thing.FileFacing ?? thing.Facing));

        T[] Column<T>(Func<PlacedThing, T> value)
        {
            var column = new T[things.Count];
            for (var i = 0; i < column.Length; i++)
            {
                column[i] = value(things[i]);
            }

            return column;
        }
    }

    /// <summary>The same as <c>terrain.things</c> answers, as the bytes of its JSON.</summary>
    internal byte[] ToBytes() => JsonSerializer.SerializeToUtf8Bytes(this, BridgeJson.Answers);
}

/// <summary>What a placed thing has that others can have too: <see cref="PlacedThing"/> says what each is.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="TypeId">Its type's id.</param>
/// <param name="Name">Its type's name.</param>
/// <param name="Model">Its model's path.</param>
/// <param name="Texture">The texture its model's replaceable texture takes; null for none.</param>
/// <param name="Player">The player whose colour its team colour takes; -1 for none.</param>
/// <param name="Owner">The player who owns it; -1 for none.</param>
/// <param name="Tint">Its tint, 0xRRGGBB.</param>
/// <param name="Variation">Which of its model's shapes it is.</param>
/// <param name="Shadow">Its shadow image in Classic; null for none.</param>
/// <param name="Dead">Whether it is a destructable placed dead.</param>
/// <param name="Animation">The words its animations have in their names beside <c>stand</c>.</param>
/// <param name="Under">The picture it lays on the ground under it; null for none.</param>
/// <param name="Body">The room it takes up; null for none.</param>
/// <param name="Limits">What its type keeps it to; null when that is nothing.</param>
public sealed record ThingLook(
    ThingKind Kind,
    string TypeId,
    string Name,
    string Model,
    string? Texture,
    int Player,
    int Owner,
    int Tint,
    int Variation,
    UnitShadow? Shadow,
    bool Dead,
    string Animation,
    GroundPicture? Under,
    Body? Body,
    TypeLimits? Limits)
{
    internal static ThingLook Of(PlacedThing thing) => new(
        thing.Kind,
        thing.TypeId,
        thing.Name,
        thing.Model,
        thing.Texture,
        thing.Player,
        thing.Owner,
        thing.Tint,
        thing.Variation,
        thing.Shadow,
        thing.Dead,
        thing.Animation,
        thing.Under,
        thing.Body,
        thing.Limits);
}
