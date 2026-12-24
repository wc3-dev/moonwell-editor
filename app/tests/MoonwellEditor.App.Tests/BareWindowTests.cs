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
        Assert.Equal(Screen.FromControl(window).WorkingArea, window.RectangleToScreen(window.ClientRectangle));
        Assert.Equal(ClientArea, window.At(window.ClientSize.Width / 2, 0));

        window.WindowState = FormWindowState.Normal;
        Assert.Equal(before, window.Bounds);
        return Task.CompletedTask;
    });

    private sealed class Window : BareWindow
    {
        public Window()
        {
            Opacity = 0;
            ClientSize = new Size(640, 400);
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
}
