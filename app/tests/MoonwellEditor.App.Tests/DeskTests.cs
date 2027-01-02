namespace MoonwellEditor.App.Tests;

/// <summary>What the tests' own windows work with. It changes a variable of the whole process, so it runs alone.</summary>
[Collection("Alone")]
public sealed class DeskTests
{
    private const string Variable = "WEBVIEW2_USER_DATA_FOLDER";

    // All would share one browser otherwise, whose processes some tests end on purpose.
    [WindowFact]
    public async Task Each_window_has_a_browser_of_its_own_whatever_folder_the_computer_names()
    {
        var before = Environment.GetEnvironmentVariable(Variable);
        Environment.SetEnvironmentVariable(Variable, Path.Combine(Path.GetTempPath(), "MoonwellEditor.Tests", "app", "named"));
        try
        {
            await Desk.Test(async desk =>
            {
                using var page = new PageView(desk.Source, _ => Task.FromResult<Bridge.PageFile?>(null)) { Dock = DockStyle.Fill };
                using var window = new Aside { Opacity = 0 };
                window.Controls.Add(page);
                Desk.Show(window);
                await page.Start();

                Assert.StartsWith(desk.Source.BrowserData, page.Browser!.Environment.UserDataFolder, StringComparison.OrdinalIgnoreCase);
            });
        }
        finally
        {
            Environment.SetEnvironmentVariable(Variable, before);
        }
    }

    private sealed class Aside : Form
    {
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
    }
}
