using System.Diagnostics;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using MoonwellEditor.Files;

namespace MoonwellEditor.App.Tests;

/// <summary>
/// What a test with a window works with: a small page of its own in place of the editor's, and folders that go when the test
/// ends. The windows are off the screen and never take the focus.
/// </summary>
internal sealed class Desk : IDisposable
{
    // It keeps what it hears. When the user closes the window it asks for what atClose says, by default what the editor's page
    // asks for when nothing keeps the window open.
    private const string Page = """
        <!doctype html>
        <title>A page</title>
        <script>
          const heard = [];
          let atClose = ["window.hold", "window.closeNow"];
          const send = (text) => chrome.webview.postMessage(text);
          const ask = (id, command, args = {}) => send(JSON.stringify({ id, command, args }));
          const messages = () => heard.map((text) => JSON.parse(text));
          const answer = (id) => messages().find((message) => message.id === id);
          const told = (event) => messages().filter((message) => message.event === event);
          chrome.webview.addEventListener("message", ({ data }) => {
            heard.push(data);
            if (data.includes('"window.closing"')) atClose.forEach((command, at) => ask(1000 + at, command));
          });
        </script>
        """;

    private readonly string _folder =
        Path.Combine(Path.GetTempPath(), "MoonwellEditor.Tests", "app", Guid.NewGuid().ToString("N"));

    private Desk()
    {
        // A folder that the computer names goes before the one each window is given.
        Environment.SetEnvironmentVariable("WEBVIEW2_USER_DATA_FOLDER", null);
        Source = new PageSource { Folder = Path.Combine(_folder, "page"), BrowserData = Path.Combine(_folder, "browser") };
        Directory.CreateDirectory(Source.Folder);
        File.WriteAllText(Path.Combine(Source.Folder, "index.html"), Page);
    }

    public PageSource Source { get; }

    /// <summary>The settings of the test's editor. It is not made yet.</summary>
    public string Settings => Path.Combine(_folder, "settings");

    /// <summary>The folder of the log of the test's editor. It is not made before something goes wrong.</summary>
    public string Log => Path.Combine(_folder, "log");

    /// <summary>Runs a test on a thread of its own that a window can live on.</summary>
    public static async Task Test(Func<Desk, Task> test)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            var context = new WindowsFormsSynchronizationContext();
            SynchronizationContext.SetSynchronizationContext(context);
            context.Post(async _ =>
            {
                try
                {
                    using var desk = new Desk();
                    await test(desk);
                    done.SetResult();
                }
                catch (Exception exception)
                {
                    done.SetException(exception);
                }

                // What still waits, such as a delay of the window's, comes back to nobody. It would end the whole run otherwise.
                context.Dispose();
                Application.ExitThread();
            }, null);
            Application.Run();
        })
        {
            IsBackground = true,
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        await done.Task.WaitAsync(TimeSpan.FromSeconds(180));
    }

    /// <summary>
    /// The styles (<see cref="CreateParams.ExStyle"/>) of a window that never takes the focus or a click, even where it is on
    /// the screen because it is maximized. It must be transparent then too.
    /// </summary>
    public const int Aside = 0x08000000 | 0x00000020; // WS_EX_NOACTIVATE, WS_EX_TRANSPARENT

    /// <summary>Shows a window off the screen.</summary>
    public static T Show<T>(T window)
        where T : Form
    {
        window.StartPosition = FormStartPosition.Manual;
        window.Location = new Point(-20000, -20000);
        window.ShowInTaskbar = false;
        window.Show();
        return window;
    }

    /// <summary>Whether something lies over the WebView2 of a page.</summary>
    public static bool IsCovered(PageView page) =>
        page.GetChildAtPoint(new Point(9, 9), GetChildAtPointSkip.Invisible) is not WebView2;

    /// <summary>What a script gives, as JSON; null while there is no page to run it in.</summary>
    public static async Task<string?> Run(PageView page, string script)
    {
        try
        {
            return page.Browser is { } browser ? await browser.ExecuteScriptAsync(script) : null;
        }
        catch (Exception exception) when (exception is InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            // Its process has just ended.
            return null;
        }
    }

    /// <summary>Waits until a script gives true in the page.</summary>
    public static Task Until(PageView page, string script) => Until(async () => await Run(page, script) == "true", script);

    /// <param name="seconds">How long that may take at most.</param>
    public static async Task Until(Func<Task<bool>> test, string what, int seconds = 20)
    {
        var clock = Stopwatch.StartNew();
        while (!await test())
        {
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(seconds), $"Waited in vain: {what}");
            await Task.Delay(20);
        }
    }

    /// <summary>A copy of the small map in the core's fixtures.</summary>
    public string CopyOfMap()
    {
        var map = Path.Combine(_folder, "Sample");
        Directory.CreateDirectory(map);
        foreach (var file in Directory.EnumerateFiles(FixtureOf("war3map.w3u"), "war3map*"))
        {
            File.Copy(file, Path.Combine(map, Path.GetFileName(file)));
        }

        return map;
    }

    /// <summary>A copy of a map with a script, whose placed units cannot be read.</summary>
    public string CopyOfMapWithoutUnits()
    {
        const string archive = "ObjectEditorTest.w3x";
        const string units = "war3mapUnits.doo";
        var map = Path.Combine(_folder, archive);
        File.Copy(Path.Combine(FixtureOf(archive), archive), map);
        MapStore.Open(map).Write([(units, MapStore.Open(map).Read(units)![..^3])]);
        return map;
    }

    /// <summary>The folder of the fixtures that has a file or folder of this name.</summary>
    public static string FixtureOf(string name) => Path.GetDirectoryName(
        Directory.EnumerateFileSystemEntries(Path.Combine(AppContext.BaseDirectory, "fixtures"), name, SearchOption.AllDirectories).First())!;

    public void Dispose()
    {
        // The browser lets go of its files a moment after its window closed; what it still holds stays in the temporary folder.
        try
        {
            Directory.Delete(_folder, true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
