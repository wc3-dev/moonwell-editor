using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using MoonwellEditor.Bridge;
using MoonwellEditor.Settings;

namespace MoonwellEditor.Core;

/// <summary>
/// Whether there is a newer version of the editor than this one. GitHub is asked for the latest release, once a day at most and unless the
/// settings say no, and is told nothing of the user or the computer. Nothing is downloaded: the page says what there is, and where.
/// </summary>
public sealed partial class UpdatesSubject : Subject
{
    // In state.json, by when GitHub was asked last, what it said, and which version the user wants to hear no more of.
    private const string Key = "updates";
    private const string Asked = "asked";
    private const string Latest = "latest";
    private const string Dismissed = "dismissed";

    private static readonly TimeSpan Day = TimeSpan.FromDays(1);

    private readonly SettingsFolder _settings;
    private readonly Version? _own;
    private readonly Uri? _address;
    private readonly Event<NewVersion> _found = new("found");

    /// <summary>Makes the subject.</summary>
    /// <param name="settings">Says whether to ask, and keeps what is known.</param>
    /// <param name="version">The program's version.</param>
    /// <param name="address">Where the latest release is asked for (<see cref="OfGitHub"/>); null for nowhere.</param>
    public UpdatesSubject(SettingsFolder settings, string version, Uri? address)
        : base("updates")
    {
        _settings = settings;
        _own = VersionIn(version);
        _address = address;
    }

    /// <summary>Where GitHub says which release of the editor is the latest.</summary>
    public static Uri OfGitHub { get; } = new("https://api.github.com/repos/wc3-dev/moonwell-editor/releases/latest");

    /// <inheritdoc/>
    public override bool TouchesMap => false;

    /// <inheritdoc/>
    public override IReadOnlyList<Command> Commands =>
    [
        Command.OfNullable("look", Look),
        Command.Do<DismissVersionArgs>("dismiss", Dismiss),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<Event> Events => [_found];

    // What is known by now. What GitHub says is told later, as it can take its time.
    private NewVersion? Look()
    {
        if (_address == null || !_settings.ChecksForUpdates)
        {
            return null;
        }

        if (IsDue())
        {
            _ = Task.Run(() => Ask(_address));
        }

        return Newer();
    }

    // It counts as asked from here on, so that a request that fails is that day's too. Where that cannot be kept, nothing is asked.
    private bool IsDue()
    {
        try
        {
            return _settings.TakeTurn(Key, Asked, Day);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    // Whatever fails is no matter of the user's: the editor does without, and asks again another day.
    private async Task Ask(Uri address)
    {
        try
        {
            if (await LatestAt(address) is not { } latest)
            {
                return;
            }

            _settings.SetState(Key, JsonSerializer.SerializeToElement(latest.ToString()), Latest);
            if (Newer() is { } newer)
            {
                _found.Send(newer);
            }
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException or JsonException or IOException or UnauthorizedAccessException)
        {
        }
    }

    private static async Task<Version?> LatestAt(Uri address)
    {
        using var handler = new SocketsHttpHandler { UseCookies = false, AllowAutoRedirect = false };
        using var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 1 << 20 };
        // GitHub answers nobody without a name.
        http.DefaultRequestHeaders.UserAgent.ParseAdd("MoonwellEditor");
        using var answer = await http.GetAsync(address);
        if (answer.StatusCode != HttpStatusCode.OK)
        {
            return null;
        }

        using var release = JsonDocument.Parse(await answer.Content.ReadAsByteArrayAsync());
        return release.RootElement is { ValueKind: JsonValueKind.Object } root
            && root.TryGetProperty("tag_name", out var tag)
            && tag is { ValueKind: JsonValueKind.String }
            && tag.GetString() is ['v', .. var version]
                ? VersionIn(version)
                : null;
    }

    // The newest version known, if it is newer than this one and than the one that the user has dismissed.
    private NewVersion? Newer() =>
        Kept(Latest) is { } latest && latest > _own && !(latest <= Kept(Dismissed)) ? new NewVersion(latest.ToString(), PageOf(latest)) : null;

    private void Dismiss(DismissVersionArgs args)
    {
        if (VersionIn(args.Version) is not { } version)
        {
            throw new ArgumentException($"{args.Version} is no version of the editor.");
        }

        try
        {
            _settings.SetState(Key, JsonSerializer.SerializeToElement(version.ToString()), Dismissed);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // It shows once more at the next start.
        }
    }

    private Version? Kept(string name) =>
        _settings.StateOf(Key, name) is { ValueKind: JsonValueKind.String } text ? VersionIn(text.GetString()!) : null;

    // Made of the version's numbers alone, so it is a page of the editor's whatever GitHub answered.
    private static string PageOf(Version version) => $"https://github.com/wc3-dev/moonwell-editor/releases/tag/v{version}";

    private static Version? VersionIn(string text) => Numbers().IsMatch(text) ? Version.Parse(text) : null;

    [GeneratedRegex(@"^[0-9]{1,5}\.[0-9]{1,5}\.[0-9]{1,5}\z")]
    private static partial Regex Numbers();
}

/// <summary>A version of the editor that is newer than this one.</summary>
/// <param name="Version">It, such as <c>1.2.3</c>.</param>
/// <param name="Page">The address of its page on GitHub, where the user can get it.</param>
public sealed record NewVersion(string Version, string Page);

/// <summary>What <c>updates.dismiss</c> takes.</summary>
/// <param name="Version">The version that the user wants to hear no more of; a newer one is told of again.</param>
public sealed record DismissVersionArgs(string Version);
