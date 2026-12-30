using MoonwellEditor.Bridge;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Session;

namespace MoonwellEditor.Objects;

/// <summary>The open map's objects, of the seven kinds.</summary>
public sealed class ObjectsSubject(MapSubject map) : Subject("objects")
{
    /// <inheritdoc/>
    public override IReadOnlyList<Command> Commands =>
    [
        Command.Of<KindArgs, IReadOnlyList<TreeEntry>>("tree", args => Objects.Tree(args.Kind)),
        Command.Of<ObjectArgs, ObjectView>("object", args => Objects.Object(args.Kind, args.Id)),
        Command.Do<SetArgs>("set", args => Objects.Set(args.Kind, args.Id, args.Values)),
        Command.Of<ObjectArgs, int>("reset", args => Objects.Reset(args.Kind, args.Id)),
        Command.Of<CreateArgs, string>("create", args => Objects.Create(args.Kind, args.BaseId, args.Id)),
        Command.Of<CopyArgs, string>("copy", args => Objects.Copy(args.Kind, args.From, args.Id)),
        Command.Of<ObjectArgs, string>("nextId", args => Objects.NextId(args.Kind, args.Id)),
        Command.Do<ObjectArgs>("delete", args => Objects.Delete(args.Kind, args.Id)),
        Command.Of<ObjectArgs, IReadOnlyList<ObjectUser>>("usedBy", args => Objects.UsedBy(args.Kind, args.Id)),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Errors => [typeof(ObjectsError), typeof(MapError)];

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Rules => [typeof(ObjectRules)];

    private ObjectsPart Objects => map.Need().Part<ObjectsPart>();
}

/// <summary>What both sides know about objects.</summary>
public static class ObjectRules
{
    /// <summary>The kinds of object, in the order of World Editor's tabs.</summary>
    public static IReadOnlyList<ObjectKind> Kinds { get; } =
    [
        ObjectKind.Unit, ObjectKind.Item, ObjectKind.Destructable, ObjectKind.Doodad, ObjectKind.Ability, ObjectKind.Buff,
        ObjectKind.Upgrade,
    ];

    /// <summary>
    /// The fields an object's name is in, in the order they are looked at: the first with a text is its name. A buff's name in
    /// the game is its tooltip.
    /// </summary>
    public static IReadOnlyDictionary<ObjectKind, IReadOnlyList<string>> NameFields { get; } =
        new Dictionary<ObjectKind, IReadOnlyList<string>>
        {
            [ObjectKind.Unit] = ["unam"],
            [ObjectKind.Item] = ["unam"],
            [ObjectKind.Destructable] = ["bnam"],
            [ObjectKind.Doodad] = ["dnam"],
            [ObjectKind.Ability] = ["anam"],
            [ObjectKind.Buff] = ["ftip", "fnam"],
            [ObjectKind.Upgrade] = ["gnam"],
        };

    /// <summary>
    /// The most levels an object can be given, or variations for a doodad. World Editor has no such limit, but an answer has
    /// every field at every level, and of a map with more only so many show. The most seen in a map is 1000.
    /// </summary>
    public static int MostLevels => 2000;

    /// <summary>The kinds of the objects that a list or a reference holds.</summary>
    public static IReadOnlyDictionary<ListOf, IReadOnlyList<ObjectKind>> ListKinds { get; } =
        new Dictionary<ListOf, IReadOnlyList<ObjectKind>>
        {
            [ListOf.Ability] = [ObjectKind.Ability],
            [ListOf.Unit] = [ObjectKind.Unit],
            [ListOf.Item] = [ObjectKind.Item],
            [ListOf.Upgrade] = [ObjectKind.Upgrade],
            [ListOf.Buff] = [ObjectKind.Buff],
            [ListOf.Object] = [ObjectKind.Unit, ObjectKind.Upgrade],
        };

    /// <summary>
    /// The kinds that share their ids: a map has its placed doodads and destructables in one list, with nothing but the id to tell
    /// which of the two one is.
    /// </summary>
    public static IReadOnlyList<ObjectKind> SharedIds { get; } = [ObjectKind.Doodad, ObjectKind.Destructable];

    /// <summary>
    /// The ids a new object can have, as a regular expression that means the same in C# and JavaScript: four characters from
    /// <c>!</c> to <c>~</c>, none of them a comma, as the game splits a list of objects at it (mdlsvensson, 2026-10-29).
    /// </summary>
    public static string Id => @"^[\x21-\x2B\x2D-\x7E]{4}(?![\s\S])";
}

/// <summary>A kind of object.</summary>
/// <param name="Kind">The kind.</param>
public sealed record KindArgs(ObjectKind Kind);

/// <summary>An object.</summary>
/// <param name="Kind">Its kind.</param>
/// <param name="Id">Its id.</param>
public sealed record ObjectArgs(ObjectKind Kind, string Id);

/// <summary>New values of an object's fields, set as one edit.</summary>
/// <param name="Kind">The object's kind.</param>
/// <param name="Id">The object's id.</param>
/// <param name="Values">The values. When one is refused, none is set.</param>
public sealed record SetArgs(ObjectKind Kind, string Id, IReadOnlyList<NewValue> Values);

/// <summary>A field's new value.</summary>
/// <param name="Field">The field's id.</param>
/// <param name="Level">The level, from 1, for a field of each level; 0 for any other.</param>
/// <param name="Value">The value, as the user typed it; null to put the standard value back.</param>
public sealed record NewValue(string Field, int Level, string? Value);

/// <summary>A new custom object.</summary>
/// <param name="Kind">Its kind.</param>
/// <param name="BaseId">The standard object it is based on.</param>
/// <param name="Id">Its id; null for the next free one.</param>
public sealed record CreateArgs(ObjectKind Kind, string BaseId, string? Id);

/// <summary>A new custom object that is a copy of another object.</summary>
/// <param name="Kind">Its kind.</param>
/// <param name="From">The object to copy, custom or standard.</param>
/// <param name="Id">Its id; null for the next free one.</param>
public sealed record CopyArgs(ObjectKind Kind, string From, string? Id);
