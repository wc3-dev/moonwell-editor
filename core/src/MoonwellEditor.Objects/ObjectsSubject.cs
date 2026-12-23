using MoonwellEditor.Bridge;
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
        Command.Do<SetArgs>("set", args => Objects.Set(args.Kind, args.Id, args.Field, args.Level, args.Value)),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<Type> Errors => [typeof(ObjectsError)];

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
}

/// <summary>A kind of object.</summary>
/// <param name="Kind">The kind.</param>
public sealed record KindArgs(ObjectKind Kind);

/// <summary>An object.</summary>
/// <param name="Kind">Its kind.</param>
/// <param name="Id">Its id.</param>
public sealed record ObjectArgs(ObjectKind Kind, string Id);

/// <summary>A field of an object and its new value.</summary>
/// <param name="Kind">The object's kind.</param>
/// <param name="Id">The object's id.</param>
/// <param name="Field">The field's id.</param>
/// <param name="Level">The level, from 1, for a field of each level; 0 for any other.</param>
/// <param name="Value">The value, as the user typed it.</param>
public sealed record SetArgs(ObjectKind Kind, string Id, string Field, int Level, string Value);
