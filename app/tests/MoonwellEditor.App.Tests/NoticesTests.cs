using System.Text.Json;

namespace MoonwellEditor.App.Tests;

public sealed class NoticesTests
{
    [Fact]
    public void Every_package_in_the_program_has_its_licence_with_it()
    {
        var notices = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "THIRD-PARTY-NOTICES.txt"));
        using var program = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "MoonwellEditor.deps.json")));
        var packages = program.RootElement.GetProperty("libraries").EnumerateObject()
            .Where(library => library.Value.GetProperty("type").GetString() == "package")
            .Select(library => library.Name.Replace('/', ' '))
            .ToList();

        Assert.NotEmpty(packages);
        Assert.All(packages, package => Assert.Contains(notices, line => line.StartsWith($"{package} (", StringComparison.Ordinal)));
        Assert.True(File.Exists(Path.Combine(AppContext.BaseDirectory, "LICENSE.txt")));
    }
}
