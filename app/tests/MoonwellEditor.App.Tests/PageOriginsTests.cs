namespace MoonwellEditor.App.Tests;

public sealed class PageOriginsTests
{
    [Fact]
    public void The_window_s_own_pages_are_its_origins()
    {
        var origins = new PageOrigins();
        origins.Add("https://app.moonwelleditor/");
        origins.Add("http://localhost:5173/");

        Assert.True(origins.Contains("https://app.moonwelleditor/index.html"));
        Assert.True(origins.Contains("https://APP.moonwelleditor/assets/x.js"));
        Assert.True(origins.Contains("http://localhost:5173/src/main.ts"));
        Assert.False(origins.Contains("http://app.moonwelleditor/")); // another scheme
        Assert.False(origins.Contains("https://app.moonwelleditor:8443/")); // another port
        Assert.False(origins.Contains("https://example.com/"));
        Assert.False(origins.Contains("http://localhost:5174/"));
        Assert.False(origins.Contains(""));
        Assert.False(origins.Contains("not an address"));
    }

    [Fact]
    public void An_address_that_cannot_be_read_adds_no_origin()
    {
        var origins = new PageOrigins();
        origins.Add("not an address");
        origins.Add("");

        Assert.False(origins.Contains("not an address"));
        Assert.False(origins.Contains(""));
    }
}
