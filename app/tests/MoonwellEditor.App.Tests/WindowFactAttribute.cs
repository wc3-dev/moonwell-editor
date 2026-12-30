using Microsoft.Web.WebView2.Core;

namespace MoonwellEditor.App.Tests;

/// <summary>
/// A fact with a page in a real WebView2, on a window's thread (see <see cref="Desk"/>): reported as skipped on a computer
/// without it.
/// </summary>
public sealed class WindowFactAttribute : FactAttribute
{
    public WindowFactAttribute()
    {
        try
        {
            CoreWebView2Environment.GetAvailableBrowserVersionString();
        }
        catch (WebView2RuntimeNotFoundException)
        {
            Skip = "This computer has no WebView2 runtime";
        }
    }
}
