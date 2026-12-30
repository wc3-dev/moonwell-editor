using System.Collections.Immutable;

namespace MoonwellEditor.Ai;

/// <summary>Something that can be done to lines of a list, whatever the lines are.</summary>
/// <param name="Indexes">The places of the lines.</param>
internal abstract record ListChange(IReadOnlyCollection<int> Indexes)
{
    /// <summary>Does it.</summary>
    /// <exception cref="Bridge.RefusedException"><see cref="AiError.NoLine"/>.</exception>
    public ImmutableList<T> Of<T>(ImmutableList<T> list)
    {
        foreach (var index in Indexes)
        {
            AiEdits.Line(index, list.Count);
        }

        return Make(list);
    }

    protected abstract ImmutableList<T> Make<T>(ImmutableList<T> list);
}

/// <summary>Takes the lines out.</summary>
internal sealed record Without(IReadOnlyCollection<int> Indexes) : ListChange(Indexes)
{
    protected override ImmutableList<T> Make<T>(ImmutableList<T> list) =>
        [.. list.Index().Where(line => !Indexes.Contains(line.Index)).Select(line => line.Item)];
}

/// <summary>Puts copies of the lines after the last of them.</summary>
internal sealed record Copied(IReadOnlyCollection<int> Indexes) : ListChange(Indexes)
{
    protected override ImmutableList<T> Make<T>(ImmutableList<T> list) => Indexes.Count == 0
        ? list
        : list.InsertRange(Indexes.Max() + 1, Indexes.Distinct().Order().Select(index => list[index]));
}

/// <summary>Puts the lines together before another one, in the order they have.</summary>
/// <param name="Indexes">The places of the lines.</param>
/// <param name="To">The place they go to, counted with the lines where they are now.</param>
internal sealed record Moved(IReadOnlyCollection<int> Indexes, int To) : ListChange(Indexes)
{
    protected override ImmutableList<T> Make<T>(ImmutableList<T> list)
    {
        AiEdits.Line(To, list.Count + 1);
        var (moved, before, after) = (new List<T>(), new List<T>(), new List<T>());
        foreach (var (index, line) in list.Index())
        {
            (Indexes.Contains(index) ? moved : index < To ? before : after).Add(line);
        }

        return [.. before, .. moved, .. after];
    }
}
