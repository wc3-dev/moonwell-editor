namespace MoonwellEditor.App.Tests;

/// <summary>A computer without WebView2. It changes a variable of the whole process, so it runs alone.</summary>
[Collection("Alone")]
public sealed class NoBrowserTests
{
    // WebView2 looks for its programs in the folder that this names, and nowhere else.
    private const string Variable = "WEBVIEW2_BROWSER_EXECUTABLE_FOLDER";

    [WindowFact]
    public async Task The_user_is_told_what_is_missing_and_where_it_is()
    {
        var empty = Directory.CreateTempSubdirectory("MoonwellEditor.Tests");
        Environment.SetEnvironmentVariable(Variable, empty.FullName);
        try
        {
            await Desk.Test(async desk =>
            {
                using var page = new PageView(desk.Source, _ => Task.FromResult<Bridge.PageFile?>(null), PageView.BrowserVersion);

                var exception = await Assert.ThrowsAsync<NotSupportedException>(page.Start);

                Assert.StartsWith("The editor needs WebView2, which this computer does not have. Get it at https://", exception.Message);
            });
        }
        finally
        {
            Environment.SetEnvironmentVariable(Variable, null);
            empty.Delete();
        }
    }
}
