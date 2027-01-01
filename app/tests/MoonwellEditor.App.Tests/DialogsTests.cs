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

    // The kind of a map can change with it, and the name goes by the one picked last.
    [Theory]
    [InlineData(true, false, ".w3m", "New.w3m")]
    [InlineData(true, false, ".w3x", "New.w3x")]
    [InlineData(true, null, ".w3m", "New.w3x")]
    [InlineData(false, null, ".w3m", "New.w3m")]
    [InlineData(false, null, ".w3x", "New.w3x")]
    [InlineData(false, true, ".w3m", "New.w3x")]
    [InlineData(false, null, ".w3n", "New.w3n")]
    public async Task A_new_map_without_an_extension_gets_that_of_the_one_it_is_like(bool isFolder, bool? toFolder, string extension, string name)
    {
        var folder = Directory.CreateTempSubdirectory("MoonwellEditor.Tests");
        await Unseen(async (window, dialogs) =>
        {
            var like = new MapPlace(Path.Combine(folder.FullName, "New"), isFolder);
            var answer = Task.Run(() => dialogs.AskNewMap("A new map", like, extension));
            var clock = Stopwatch.StartNew();
            while (!answer.IsCompleted)
            {
                Assert.True(clock.Elapsed < Soon, "The dialog stays open.");
                await Task.Delay(300);
                window.Invoke(() => OpenDialogs().ForEach(each => Save(each, toFolder)));
            }

            Assert.Equal(new MapPlace(Path.Combine(folder.FullName, name), toFolder ?? isFolder), await answer);
        });
        folder.Delete(true);
    }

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
            if (IsWindowVisible(found) && ClassOf(found) == "#32770")
            {
                open.Add(found);
            }

            return true;
        }, 0);
        return open;
    }

    // Picks a kind, if any, in a dialog that asks for a new map, and then presses "Save" when it is called again.
    private static void Save(nint dialog, bool? toFolder)
    {
        const uint selected = 0x0147; // CB_GETCURSEL
        const uint select = 0x014E; // CB_SETCURSEL
        const uint command = 0x0111; // WM_COMMAND
        const nint changed = 1 << 16; // CBN_SELCHANGE
        const nint closed = 8 << 16; // CBN_CLOSEUP
        const nint ok = 1; // IDOK
        nint kinds = 0;
        EnumChildWindows(dialog, (found, _) =>
        {
            kinds = ClassOf(found) == "ComboBox" ? found : kinds;
            return true;
        }, 0);
        if (kinds != 0 && toFolder is { } folder && SendMessage(kinds, selected, 0, 0) != (folder ? 1 : 0))
        {
            SendMessage(kinds, select, folder ? 1 : 0, 0);
            SendMessage(GetParent(kinds), command, changed, kinds);
            SendMessage(GetParent(kinds), command, closed, kinds);
        }
        else if (kinds != 0)
        {
            PostMessage(dialog, command, ok, 0);
        }
    }

    private static string ClassOf(nint window)
    {
        var name = new char[64];
        return new string(name, 0, GetClassName(window, name, name.Length));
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

    [DllImport("user32.dll")]
    private static extern bool EnumChildWindows(nint window, Found found, nint given);

    [DllImport("user32.dll")]
    private static extern nint GetParent(nint window);

    [DllImport("user32.dll")]
    private static extern nint SendMessage(nint window, uint message, nint w, nint l);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(nint window, char[] name, int most);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint window);

    [DllImport("user32.dll")]
    private static extern bool PostMessage(nint window, uint message, nint w, nint l);
}
