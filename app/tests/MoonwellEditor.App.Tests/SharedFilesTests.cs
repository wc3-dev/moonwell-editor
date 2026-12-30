namespace MoonwellEditor.App.Tests;

/// <summary>Validating incoming shared-file requests from the page.</summary>
public sealed class SharedFilesTests
{
    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"files":"nope"}""")]
    [InlineData("""{"files":[123]}""")]
    [InlineData("""{"files":[["7","/x"]]}""")]
    [InlineData("""{"files":[[7,123]]}""")]
    [InlineData("""{"files":[[7]]}""")]
    [InlineData("""{"files":[[7.5,"/x"]]}""")]
    public void Malformed_requests_are_ignored_without_throwing(string message)
    {
        var asked = 0;
        var files = new SharedFiles(null!, _ => throw new InvalidOperationException(), _ =>
        {
            asked++;
            return Task.FromResult<MoonwellEditor.Bridge.PageFile?>(null);
        });
        try
        {
            files.Ask(message);
            Assert.Equal(0, asked);
        }
        finally
        {
            files.Stop();
        }
    }
}
