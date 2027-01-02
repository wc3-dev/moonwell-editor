namespace MoonwellEditor.App.Tests;

/// <summary>A computer without WebView2.</summary>
public sealed class NoBrowserTests
{
    [WindowFact]
    public Task The_user_is_told_what_is_missing_and_where_it_is() => Desk.Test(async desk =>
    {
        // There is none in an empty folder. The variable that names one is nothing to a program that an administrator starts, as on GitHub.
        var none = Directory.CreateDirectory(Path.Combine(desk.Source.Folder, "none")).FullName;
        using var page = new PageView(desk.Source with { Browser = none }, _ => Task.FromResult<Bridge.PageFile?>(null));

        var exception = await Assert.ThrowsAsync<NotSupportedException>(page.Start);

        Assert.StartsWith("The editor needs WebView2, which this computer does not have. Get it at https://", exception.Message);
    });
}
