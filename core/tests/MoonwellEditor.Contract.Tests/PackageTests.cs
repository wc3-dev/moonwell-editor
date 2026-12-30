using System.Text.RegularExpressions;

namespace MoonwellEditor.Contract.Tests;

public sealed class PackageTests
{
    [Fact]
    public async Task The_committed_package_is_up_to_date()
    {
        var root = Repository.Root();
        var folder = Path.Combine(root, "contract");

        var made = await Package.Make(root);

        Assert.Equal(made.Keys.Order(StringComparer.Ordinal), Package.Written(folder).Order(StringComparer.Ordinal));
        foreach (var (name, text) in made)
        {
            Assert.True(
                File.ReadAllText(Path.Combine(folder, name)) == text,
                $"contract/{name} is out of date: run dotnet run --project tools/MoonwellEditor.Contract");
        }
    }

    [Fact]
    public async Task Nothing_of_this_computer_is_in_it()
    {
        var made = await Package.Make(Repository.Root());

        foreach (var (name, text) in made)
        {
            // The docs' decisions name who made them, and when.
            var plain = Regex.Replace(text, @"\(\w+, \d{4}-\d{2}-\d{2}\)", "");
            Assert.DoesNotContain(Environment.UserName, plain, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("\r", text);
            Assert.False(text.Contains("AppData") || text.Contains("Temp"), name);
        }
    }

    [Fact]
    public async Task It_comes_out_the_same_each_time()
    {
        var root = Repository.Root();

        Assert.Equal(await Package.Make(root), await Package.Make(root));
    }
}
