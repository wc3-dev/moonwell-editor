using MoonwellEditor.Core;
using MoonwellEditor.DevHost;

if (Options.Read(args) is not { } options)
{
    Console.Error.WriteLine(Options.Usage);
    return 2;
}

using var sample = options.Sample ? new SampleMap() : null;
using var core = new EditorCore(new EditorHost
{
    SettingsFolder = options.Settings ?? sample?.Settings ?? EditorHost.UsersSettings(),
    Map = options.Map ?? sample?.Map,
    GameFolder = options.Game,
    GameExport = sample?.GameExport,
});
DevelopmentHost host;
try
{
    host = await DevelopmentHost.Start(core, options.Page, options.Port);
}
catch (IOException exception)
{
    Console.Error.WriteLine(exception.Message);
    return 1;
}

await using var running = host;
Console.WriteLine($"The core is at {host.Address}, for the page at {options.Page}. Ctrl C stops it.");
var stop = new TaskCompletionSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    stop.TrySetResult();
};
_ = core.Start();
await stop.Task;
return 0;
