using System.Runtime.InteropServices;

namespace MoonwellEditor.App.Tests;

/// <summary>The window's frame, without a page.</summary>
public sealed class BareWindowTests
{
    private const int ClientArea = 1;
    private const int TopEdge = 12;
    private const int TopLeftCorner = 13;
    private const int TopRightCorner = 14;

    [Fact]
    public Task The_page_takes_the_place_of_the_title_bar_and_the_other_edges_stay() => Desk.Test(_ =>
    {
        using var window = Desk.Show(new Window());

        var page = window.RectangleToScreen(window.ClientRectangle);
        Assert.Equal(window.Top, page.Top);
        Assert.True(page.Left > window.Left && page.Right < window.Right && page.Bottom < window.Bottom);
        return Task.CompletedTask;
    });

    [Fact]
    public Task The_first_pixels_of_the_page_resize_the_window() => Desk.Test(_ =>
    {
        using var window = Desk.Show(new Window());
        var (right, edge) = (window.ClientSize.Width - 1, window.LogicalToDeviceUnits(4));

        Assert.Equal(TopEdge, window.At(right / 2, 0));
        Assert.Equal(TopEdge, window.At(right / 2, edge - 1));
        Assert.Equal(ClientArea, window.At(right / 2, edge));
        Assert.Equal(TopLeftCorner, window.At(0, 0));
        Assert.Equal(TopRightCorner, window.At(right, 0));
        Assert.Equal(ClientArea, window.At(0, edge));
        return Task.CompletedTask;
    });

    [Fact]
    public Task Maximized_it_starts_where_the_screen_does_and_has_no_edges() => Desk.Test(_ =>
    {
        using var window = Desk.Show(new Window());
        var before = window.Bounds;

        window.WindowState = FormWindowState.Maximized;
        var (room, page) = (Screen.FromControl(window).WorkingArea, window.RectangleToScreen(window.ClientRectangle));
        Assert.Equal(room.Location, page.Location);
        Assert.InRange(room.Right - page.Right, 0, 2); // where this computer's taskbar may hide
        Assert.InRange(room.Bottom - page.Bottom, 0, 2);
        Assert.Equal(ClientArea, window.At(window.ClientSize.Width / 2, 0));

        window.WindowState = FormWindowState.Normal;
        Assert.Equal(before, window.Bounds);
        return Task.CompletedTask;
    });

    [Fact]
    public Task It_comes_back_at_the_size_it_had() => Desk.Test(_ =>
    {
        using var window = Desk.Show(new Window());
        var before = window.Bounds;
        foreach (var state in new[] { FormWindowState.Minimized, FormWindowState.Maximized, FormWindowState.Minimized })
        {
            window.WindowState = state;
            window.ComeBackTaller();
            Assert.Equal(before, window.Bounds);
        }

        return Task.CompletedTask;
    });

    [TaskbarFact]
    public Task Maximized_it_leaves_a_taskbar_that_hides_itself_the_edge_it_comes_up_at() => Desk.Test(_ =>
    {
        using var window = Desk.Show(new Window());
        Rectangle PageMaximized()
        {
            window.WindowState = FormWindowState.Normal;
            window.WindowState = FormWindowState.Maximized;
            return window.RectangleToScreen(window.ClientRectangle);
        }

        // A bar of the test's own stands in for the taskbar, at the left edge.
        var without = PageMaximized();
        using (new HiddenBar(Screen.FromControl(window)))
        {
            Assert.Equal(Rectangle.FromLTRB(without.Left + 2, without.Top, without.Right, without.Bottom), PageMaximized());
        }

        Assert.Equal(without, PageMaximized());
        return Task.CompletedTask;
    });

    private sealed class Window : BareWindow
    {
        private bool _grows;

        public Window()
        {
            Opacity = 0;
            ClientSize = new Size(640, 400);
        }

        /// <summary>
        /// Has the window come back, and get taller by a bar with that. WinForms makes it so before Windows 11, and this stands in
        /// for it on a newer one.
        /// </summary>
        public void ComeBackTaller()
        {
            _grows = true;
            WindowState = FormWindowState.Normal;
            _grows = false;
        }

        protected override bool ShowWithoutActivation => true;

        protected override CreateParams CreateParams
        {
            get
            {
                var style = base.CreateParams;
                style.ExStyle |= Desk.Aside;
                return style;
            }
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (_grows && WindowState == FormWindowState.Normal)
            {
                _grows = false;
                Height += 31;
            }
        }

        /// <summary>What Windows takes a point of the page for.</summary>
        public nint At(int x, int y)
        {
            const int hitTest = 0x0084;
            var point = PointToScreen(new Point(x, y));
            return SendMessage(Handle, hitTest, 0, point.Y << 16 | point.X & 0xffff);
        }

        [DllImport("user32.dll")]
        private static extern nint SendMessage(nint window, int message, nint w, nint l);
    }

    /// <summary>What Windows takes for a taskbar that hides itself at the left edge of a screen, and nobody sees.</summary>
    private sealed class HiddenBar : IDisposable
    {
        private const uint SetHiddenBar = 12; // ABM_SETAUTOHIDEBAREX
        private readonly Form _window = new();
        private Data _data;

        public HiddenBar(Screen screen)
        {
            var edges = screen.Bounds;
            _data = new Data
            {
                Size = Marshal.SizeOf<Data>(), Window = _window.Handle,
                Left = edges.Left, Top = edges.Top, Right = edges.Right, Bottom = edges.Bottom, More = 1,
            };
            Assert.NotEqual(0, SHAppBarMessage(SetHiddenBar, ref _data));
        }

        public void Dispose()
        {
            _data.More = 0;
            SHAppBarMessage(SetHiddenBar, ref _data);
            _window.Dispose();
        }

        [DllImport("shell32.dll")]
        private static extern nint SHAppBarMessage(uint message, ref Data data);

        [StructLayout(LayoutKind.Sequential)]
        private struct Data
        {
            public int Size;
            public nint Window;
            public uint Message;
            public uint Edge;
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
            public nint More;
        }
    }

    /// <summary>A fact that needs Windows' taskbar, which knows the bars that hide: skipped on a desktop without it.</summary>
    private sealed class TaskbarFactAttribute : FactAttribute
    {
        public TaskbarFactAttribute() => Skip = FindWindow("Shell_TrayWnd", null) == 0 ? "This desktop has no taskbar" : null;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern nint FindWindow(string type, string? title);
    }
}
