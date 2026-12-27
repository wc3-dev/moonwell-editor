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

    // The core waits for its answer, and a window that is to close waits for the core.
    [Fact]
    public async Task One_that_is_open_can_be_closed_as_if_the_user_had()
    {
        var shown = new TaskCompletionSource<(Form Window, Dialogs Dialogs)>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            Assert.True(SetThreadDesktop(CreateDesktop("MoonwellEditor.Tests", null, 0, 0, 0x10000000, 0))); // GENERIC_ALL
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

        window.Invoke(window.Close);
        Assert.True(thread.Join(Soon));
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern nint CreateDesktop(string name, string? device, nint mode, int flags, uint access, nint attributes);

    [DllImport("user32.dll")]
    private static extern bool SetThreadDesktop(nint desktop);
}
