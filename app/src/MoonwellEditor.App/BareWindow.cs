using System.Runtime.InteropServices;

namespace MoonwellEditor.App;

/// <summary>
/// A window without a title bar: the page draws its own, thin, as Windows draws a maximized window's (mdlsvensson, 2026-10-27).
/// Windows draws the bar of a window that is not maximized 8 px taller and cannot make it thinner. So this window keeps its
/// frame (the edges that resize it, snapping, the shadow and the round corners) but not its bar, whose place the page takes.
/// The page marks its own bar as a drag region, which WebView2 has the window treat as its bar: it is dragged and snapped by
/// it, maximized by a double click, and shows its menu on a right click.
/// </summary>
internal class BareWindow : Form
{
    private const int CalcSizeMessage = 0x0083; // WM_NCCALCSIZE
    private const int HitTestMessage = 0x0084; // WM_NCHITTEST
    private const int MovedMessage = 0x0047; // WM_WINDOWPOSCHANGED

    // What a point of the window can be.
    private const int ClientArea = 1; // HTCLIENT
    private const int Bar = 2; // HTCAPTION
    private const int TopEdge = 12; // HTTOP
    private const int TopLeftCorner = 13; // HTTOPLEFT
    private const int TopRightCorner = 14; // HTTOPRIGHT

    // How far the top edge and its corners reach into the page, before the screen's scaling.
    private const int EdgeHeight = 4;
    private const int CornerWidth = 16;

    private const int UseDarkMode = 20; // DWMWA_USE_IMMERSIVE_DARK_MODE
    private const int EdgeColor = 34; // DWMWA_BORDER_COLOR
    private const int FrameHeight = 33; // SM_CYFRAME
    private const int FramePadding = 92; // SM_CXPADDEDBORDER
    private const uint OnlyTheFrame = 0x0001 | 0x0002 | 0x0004 | 0x0020; // SWP_NOSIZE, _NOMOVE, _NOZORDER, _FRAMECHANGED
    private const uint HiddenBarAt = 11; // ABM_GETAUTOHIDEBAREX

    // How many of the screen's pixels are left to a taskbar that hides itself, as Chromium does.
    private const int HiddenBarWidth = 2;

    private Color _border = Color.Black;

    // Whether the window was minimized or maximized when Windows moved it last.
    private bool _away;

    /// <summary>Gives the window's edge a colour. Windows 10 keeps its own.</summary>
    public void SetBorder(Color color)
    {
        _border = color;
        if (IsHandleCreated)
        {
            Set(EdgeColor, color.R | color.G << 8 | color.B << 16);
        }
    }

    /// <inheritdoc/>
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Set(UseDarkMode, 1);
        SetBorder(_border);
        // Windows has worked out the window's areas already, with a bar.
        SetWindowPos(Handle, 0, 0, 0, 0, 0, OnlyTheFrame);
    }

    /// <inheritdoc/>
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == CalcSizeMessage && m.WParam != 0)
        {
            // Windows takes the frame and the bar off the window's rectangle. The page starts at the top all the same, or where
            // the screen does: a maximized window's frame is beyond the screen's edge.
            var top = Marshal.PtrToStructure<Edges>(m.LParam).Top;
            base.WndProc(ref m);
            var page = Marshal.PtrToStructure<Edges>(m.LParam) with { Top = top };
            Marshal.StructureToPtr(IsZoomed(Handle) ? Maximized(page) : page, m.LParam, false);
            m.Result = 0;
            return;
        }

        // Before Windows 11, WinForms gives a window that was minimized or maximized a size of its own as it comes back: one with
        // room for the bar. Windows' own is right.
        var right = Rectangle.Empty;
        if (m.Msg == MovedMessage)
        {
            var away = IsIconic(Handle) || IsZoomed(Handle);
            if (_away && !away && GetWindowRect(Handle, out var edges))
            {
                right = Rectangle.FromLTRB(edges.Left, edges.Top, edges.Right, edges.Bottom);
            }

            _away = away;
        }

        base.WndProc(ref m);
        if (!right.IsEmpty)
        {
            Bounds = right;
        }

        if (m.Msg == HitTestMessage && m.Result is ClientArea or Bar && WindowState != FormWindowState.Maximized)
        {
            var point = PointToClient(new Point(unchecked((short)m.LParam), unchecked((short)(m.LParam >> 16))));
            if (point.Y < LogicalToDeviceUnits(EdgeHeight))
            {
                var corner = LogicalToDeviceUnits(CornerWidth);
                m.Result = point.X < corner ? TopLeftCorner : point.X >= ClientSize.Width - corner ? TopRightCorner : TopEdge;
            }
        }
    }

    // A maximized window's page. Windows takes one that covers the whole screen for a program in full screen, and then a
    // taskbar that hides itself never comes up. So the page ends a little before the edge where there is one.
    private Edges Maximized(Edges page)
    {
        page.Top += HeightOfFrame();
        var screen = Screen.FromRectangle(Rectangle.FromLTRB(page.Left, page.Top, page.Right, page.Bottom)).Bounds;
        int Left(uint edge, bool reached) => reached && HidesBar(edge, screen) ? HiddenBarWidth : 0;
        return new Edges(
            page.Left + Left(0, page.Left <= screen.Left),
            page.Top + Left(1, page.Top <= screen.Top),
            page.Right - Left(2, page.Right >= screen.Right),
            page.Bottom - Left(3, page.Bottom >= screen.Bottom));
    }

    // Whether a taskbar hides at an edge of a screen: 0 for the left one, 1 for the top, 2 for the right, 3 for the bottom.
    private static bool HidesBar(uint edge, Rectangle screen)
    {
        var bar = new AppBar
        {
            Size = Marshal.SizeOf<AppBar>(), Edge = edge, Screen = new Edges(screen.Left, screen.Top, screen.Right, screen.Bottom),
        };
        return SHAppBarMessage(HiddenBarAt, ref bar) != 0;
    }

    private int HeightOfFrame()
    {
        var dpi = GetDpiForWindow(Handle);
        return GetSystemMetricsForDpi(FrameHeight, dpi) + GetSystemMetricsForDpi(FramePadding, dpi);
    }

    // A Windows without the attribute answers with an error, and nothing changes.
    private void Set(int attribute, int value) => _ = DwmSetWindowAttribute(Handle, attribute, ref value, sizeof(int));

    [DllImport("shell32.dll")]
    private static extern nint SHAppBarMessage(uint message, ref AppBar bar);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);

    [DllImport("user32.dll")]
    private static extern bool IsZoomed(nint window);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(nint window);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(nint window, out Edges edges);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint window);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetricsForDpi(int index, uint dpi);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    // RECT
    [StructLayout(LayoutKind.Sequential)]
    private record struct Edges(int Left, int Top, int Right, int Bottom);

    // APPBARDATA
    [StructLayout(LayoutKind.Sequential)]
    private struct AppBar
    {
        public int Size;
        public nint Window;
        public uint Message;
        public uint Edge;
        public Edges Screen;
        public nint More;
    }
}
