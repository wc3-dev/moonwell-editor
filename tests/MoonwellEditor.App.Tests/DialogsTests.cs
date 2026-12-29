using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using MoonwellEditor.Files;

namespace MoonwellEditor.App.Tests;

/// <summary>The system's dialogs, on a desktop of the test's own that nobody sees.</summary>
public sealed class DialogsTests
{
    private static readonly TimeSpan Soon = TimeSpan.FromSeconds(20);

    [Theory]
    [InlineData(@"C:\Maps\Arena.w3x", @"C:\Maps", "Arena.w3x")]
    [InlineData(@"C:\Maps\Arena.w3x\", @"C:\Maps", "Arena.w3x")]
    [InlineData(null, "", "")]
    public void A_new_map_goes_beside_the_one_it_is_like(string? map, string folder, string name) =>
        Assert.Equal((folder, name), Dialogs.PartsOf(map));

    [Theory]
    [InlineData(@"C:\Maps\Arena.w3m", "w3m")]
    [InlineData(@"C:\Maps\Arena.W3M\", "w3m")]
    [InlineData(@"C:\Maps\Arena.w3x", "w3x")]
    [InlineData(@"C:\Maps\Arena v1.2", "w3x")]
    [InlineData(null, "w3x")]
    public void A_new_map_without_an_extension_gets_that_of_the_one_it_is_like(string? map, string extension) =>
        Assert.Equal(extension, Dialogs.ExtensionLike(map));

    // The core waits for its answer, and a window that is to close waits for the core.
    [Fact]
    public Task One_that_is_open_can_be_closed_as_if_the_user_had() => Unseen(async (window, dialogs) =>
    {
        window.Invoke(dialogs.Cancel); // with none open the window stays

        foreach (var ask in new Func<object?>[]
        {
            () => dialogs.AskFolder("A folder"), () => dialogs.AskArchive("A map"), () => dialogs.AskNewMap("A new map", new MapPlace(@"C:\Arena.w3x", false)),
        })
        {
            var answer = Task.Run(ask);
            for (var tries = 0; !answer.IsCompleted; tries++)
            {
                Assert.True(tries < 100, "The dialog stays open.");
                await Task.Delay(100);
                window.Invoke(dialogs.Cancel);
            }

            Assert.Null(await answer);
        }
    });

    // The question is a dialog too, and the one that asks it takes nothing before it is answered.
    [Fact]
    public async Task One_that_asks_whether_to_replace_a_file_is_closed_with_its_question()
    {
        var file = Path.GetTempFileName();
        await Unseen(async (window, dialogs) =>
        {
            var answer = Task.Run(() => dialogs.AskNewFile("A file", file, [".tmp"]));
            var clock = Stopwatch.StartNew();
            while (window.Invoke(OpenDialogs) is var open && open.Count < 2)
            {
                Assert.True(clock.Elapsed < Soon, "There is no question.");
                open.ForEach(each => PostMessage(each, 0x0111, 1, 0)); // WM_COMMAND, IDOK: its button "Save"
                await Task.Delay(300);
            }

            window.Invoke(dialogs.Cancel);

            Assert.Null(await answer.WaitAsync(Soon));
        });
        File.Delete(file);
    }

    [Fact]
    public async Task Ask_new_file_handles_an_empty_extension_list_and_returns_null_once_disposed()
    {
        await Unseen(async (window, dialogs) =>
        {
            var answer = Task.Run(() => dialogs.AskNewFile("A file", "note", []));
            for (var tries = 0; !answer.IsCompleted; tries++)
            {
                Assert.True(tries < 100, "The dialog stays open.");
                await Task.Delay(100);
                window.Invoke(dialogs.Cancel);
            }

            Assert.Null(await answer);
        });

        using var disposed = new Form();
        disposed.Dispose();
        var after = new Dialogs(disposed);
        Assert.Null(after.AskFolder("A folder"));
    }

    /// <summary>Runs a test with a window on a desktop of its own.</summary>
    private static async Task Unseen(Func<Form, Dialogs, Task> test)
    {
        var shown = new TaskCompletionSource<(Form Window, Dialogs Dialogs)>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var other = new FirstThread();
        var thread = new Thread(() =>
        {
            if (!SetThreadDesktop(CreateDesktop("MoonwellEditor.Tests", null, 0, 0, 0x10000000, 0))) // GENERIC_ALL
            {
                // One that is thrown here would end the whole run.
                shown.SetException(new Win32Exception());
                return;
            }

            using var window = new Form();
            window.Shown += (_, _) => shown.SetResult((window, new Dialogs(window)));
            Application.Run(window);
        })
        {
            IsBackground = true,
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        var (window, dialogs) = await shown.Task.WaitAsync(Soon);
        await test(window, dialogs);

        window.Invoke(window.Close);
        Assert.True(thread.Join(Soon));
    }

    // The system's dialogs that are open on this thread.
    private static List<nint> OpenDialogs()
    {
        var open = new List<nint>();
        EnumThreadWindows(GetCurrentThreadId(), (found, _) =>
        {
            var name = new char[16];
            if (IsWindowVisible(found) && new string(name, 0, GetClassName(found, name, name.Length)) == "#32770")
            {
                open.Add(found);
            }

            return true;
        }, 0);
        return open;
    }

    private delegate bool Found(nint window, nint given);

    /// <summary>
    /// A thread that stands in for the first one with an apartment of its own (STA) in the process. Windows keeps such a thread on
    /// the desktop it is on (error 170), so the test's must not be the first, as it is when it runs alone or before all others.
    /// </summary>
    private sealed class FirstThread : IDisposable
    {
        private readonly ManualResetEventSlim _over = new();

        public FirstThread()
        {
            var runs = new ManualResetEventSlim();
            var thread = new Thread(() =>
            {
                runs.Set();
                _over.Wait();
            })
            {
                IsBackground = true,
            };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            runs.Wait();
        }

        public void Dispose() => _over.Set();
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint CreateDesktop(string name, string? device, nint mode, int flags, uint access, nint attributes);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetThreadDesktop(nint desktop);

    [DllImport("user32.dll")]
    private static extern bool EnumThreadWindows(uint thread, Found found, nint given);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(nint window, char[] name, int most);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint window);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(nint window, uint message, nint w, nint l);
}
