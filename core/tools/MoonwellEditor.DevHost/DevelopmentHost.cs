using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MoonwellEditor.Core;

namespace MoonwellEditor.DevHost;

/// <summary>
/// Serves a core to pages on this computer: the messages over a WebSocket at <c>/bridge</c>, the files at their addresses
/// (<c>/assets/icon?path=...</c>). The bridge can write files, so it answers only the page's own origin, as the window does:
/// any web page can reach a port of this computer.
/// </summary>
public sealed class DevelopmentHost : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly EditorCore _core;
    private readonly string _page;

    private DevelopmentHost(EditorCore core, string page, int port)
    {
        _core = core;
        _page = page;
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(kestrel =>
        {
            // Both of localhost's addresses, as Windows tries the other one first; a free port can only be asked for on one.
            if (port == 0)
            {
                kestrel.Listen(IPAddress.Loopback, 0);
            }
            else
            {
                kestrel.ListenLocalhost(port);
            }
        });
        _app = builder.Build();
        _app.UseWebSockets();
        _app.Run(Answer);
    }

    /// <summary>The address it listens at (<c>http://localhost:5174</c>).</summary>
    public string Address { get; private set; } = "";

    /// <summary>Starts a host.</summary>
    /// <param name="core">The core; the caller starts and disposes it.</param>
    /// <param name="page">The page's origin (<c>http://localhost:5173</c>), the only one answered.</param>
    /// <param name="port">The port; 0 for a free one.</param>
    /// <exception cref="IOException">The port is taken.</exception>
    public static async Task<DevelopmentHost> Start(EditorCore core, string page, int port)
    {
        var host = new DevelopmentHost(core, page, port);
        await host._app.StartAsync();
        var server = host._app.Services.GetRequiredService<IServer>();
        host.Address = server.Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        return host;
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private async Task Answer(HttpContext context)
    {
        if (!Allowed(context.Request))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        if (context.Request.Path == "/bridge")
        {
            await Talk(context);
            return;
        }

        context.Response.Headers.AccessControlAllowOrigin = _page;
        if (HttpMethods.IsGet(context.Request.Method)
            && await _core.File(context.Request.Path, context.Request.QueryString.Value ?? "") is { } file)
        {
            context.Response.ContentType = file.Type;
            context.Response.Headers.CacheControl = "no-store";
            await context.Response.Body.WriteAsync(file.Bytes, context.RequestAborted);
            return;
        }

        context.Response.StatusCode = StatusCodes.Status404NotFound;
    }

    private async Task Talk(HttpContext context)
    {
        // A browser always names the origin of a page that opens a WebSocket.
        if (!context.WebSockets.IsWebSocketRequest || context.Request.Headers.Origin != _page)
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        using var socket = await context.WebSockets.AcceptWebSocketAsync();
        await new PageConnection(_core, socket).Run(_app.Lifetime.ApplicationStopping);
    }

    // The name asked for must be this computer's own: another name can be made to lead here (DNS rebinding). An image has no
    // origin, but a browser says whether it comes from a page of another site.
    private bool Allowed(HttpRequest request)
    {
        var origin = request.Headers.Origin;
        var site = request.Headers["Sec-Fetch-Site"];
        return request.Host.Host is "localhost" or "127.0.0.1"
            && (origin.Count == 0 || origin == _page)
            && (site.Count == 0 || site == "same-site" || site == "same-origin");
    }
}
