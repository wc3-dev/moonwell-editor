namespace MoonwellEditor.App;

/// <summary>
/// The origins of the window's own pages: only they may use the bridge and be gone to. An origin is an address's scheme,
/// host and port, the case of the host aside.
/// </summary>
internal sealed class PageOrigins
{
    private readonly HashSet<string> _origins = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Adds the origin of a page's address; one that cannot be read adds nothing.</summary>
    public void Add(string address)
    {
        if (Of(address) is { } origin)
        {
            _origins.Add(origin);
        }
    }

    /// <summary>True when an address is on one of the origins; one that cannot be read is on none.</summary>
    public bool Contains(string address) => Of(address) is { } origin && _origins.Contains(origin);

    private static string? Of(string address) =>
        Uri.TryCreate(address, UriKind.Absolute, out var uri) ? uri.GetLeftPart(UriPartial.Authority) : null;
}
