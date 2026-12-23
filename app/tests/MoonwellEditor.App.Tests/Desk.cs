using System.Diagnostics;
using Microsoft.Web.WebView2.Core;

namespace MoonwellEditor.App.Tests;

/// <summary>
/// What a test with a window works with: a small page of its own in place of the editor's, and folders that go when the test
/// ends. The windows are off the screen and never take the focus.
/// </summary>
internal sealed class Desk : IDisposable
{
    // It keeps what it hears, and sends what is typed when it is told that it goes, as the editor's page does.
    private const string Page = """
        <!doctype html>
        <title>A page</title>
        <script>
          const heard = [];
          let typed = null;
          const send = (text) => chrome.webview.postMessage(text);
          const ask = (id, command, args = {}) => send(JSON.stringify({ id, command, args }));
          const answer = (id) => heard.map((text) => JSON.parse(text)).find((message) => message.id === id);
          chrome.webview.addEventListener("message", (event) => heard.push(event.data));
          addEventListener("beforeunload", () => typed && send(typed));
        </script>
        """;

    private readonly string _folder =
        Path.Combine(Path.GetTempPath(), "MoonwellEditor.Tests", "app", Guid.NewGuid().ToString("N"));

    private Desk()
    {
        Source = new PageSource { Folder = Path.Combine(_folder, "page"), BrowserData = Path.Combine(_folder, "browser") };
        Directory.CreateDirectory(Source.Folder);
        File.WriteAllText(Path.Combine(Source.Folder, "index.html"), Page);
    }

    public PageSource Source { get; }

    /// <summary>Runs a test on a thread of its own that a window can live on.</summary>
    public static async Task Test(Func<Desk, Task> test)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            using var context = new WindowsFormsSynchronizationContext();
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

                Application.ExitThread();
            }, null);
            Application.Run();
        })
        {
            IsBackground = true,
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        await done.Task.WaitAsync(TimeSpan.FromSeconds(60));
    }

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

    public static async Task Until(Func<Task<bool>> test, string what)
    {
        var clock = Stopwatch.StartNew();
        while (!await test())
        {
            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(20), $"Waited in vain: {what}");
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
