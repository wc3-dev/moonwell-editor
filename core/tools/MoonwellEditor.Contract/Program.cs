using MoonwellEditor.Contract;

var root = Repository.Root();
var folder = Path.Combine(root, "contract");
var files = await Package.Make(root);
foreach (var (name, text) in files)
{
    var path = Path.Combine(folder, name);
    if (!File.Exists(path) || File.ReadAllText(path) != text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        Console.WriteLine($"Wrote contract/{name}");
    }
}

foreach (var name in Package.Written(folder).Where(name => !files.ContainsKey(name)))
{
    File.Delete(Path.Combine(folder, name));
    Console.WriteLine($"Deleted contract/{name}");
}
