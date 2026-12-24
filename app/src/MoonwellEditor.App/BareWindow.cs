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

    private Color _border = Color.Black;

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
            // Windows takes the frame and the bar off the window's rectangle, whose second number is its top. The page starts
            // at the top all the same, or where the screen does: a maximized window's frame is beyond the screen's edge.
            var top = Marshal.ReadInt32(m.LParam, sizeof(int));
            base.WndProc(ref m);
            Marshal.WriteInt32(m.LParam, sizeof(int), IsZoomed(Handle) ? top + HeightOfFrame() : top);
            m.Result = 0;
            return;
        }

        base.WndProc(ref m);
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

    private int HeightOfFrame()
    {
        var dpi = GetDpiForWindow(Handle);
        return GetSystemMetricsForDpi(FrameHeight, dpi) + GetSystemMetricsForDpi(FramePadding, dpi);
    }

    // A Windows without the attribute answers with an error, and nothing changes.
    private void Set(int attribute, int value) => _ = DwmSetWindowAttribute(Handle, attribute, ref value, sizeof(int));

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(nint window, int attribute, ref int value, int size);

    [DllImport("user32.dll")]
    private static extern bool IsZoomed(nint window);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint window);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetricsForDpi(int index, uint dpi);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
}
