using System.Text.RegularExpressions;
using Moonwell.GameData;

namespace MoonwellEditor.Terrain.Tests;

/// <summary>
/// The small export with fields that the game has and it lacks, two pathing textures on which nothing walks and nothing is built,
/// and what other files a test gives.
/// </summary>
internal sealed class GrownGame(params (string Path, byte[] Bytes)[] files) : IGameFiles
{
    public static readonly GameData Data = GameData.FromExport(Grow());

    public byte[]? File(string path, GraphicsMode mode, string? tileset = null) => path switch
    {
        @"PathTextures\4x4.tga" => Square(4),
        @"PathTextures\8x8.tga" => Square(8),
        _ => files.FirstOrDefault(file => file.Path == path).Bytes,
    };

    public bool Has(string path, GraphicsMode mode, string? tileset = null) => File(path, mode) != null;

    public bool IsMaps(string path) => false;

    public IReadOnlyList<string> List(string folder, string extension, GraphicsMode mode) => [];

    public IReadOnlyList<MetaRow>? Table(string path) => null;

    // A TGA of 24 bits a pixel, all of them magenta.
    private static byte[] Square(byte size) =>
        [0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, size, 0, size, 0, 24, 0, .. Enumerable.Range(0, size * size * 3).Select(at => (byte)(at % 3 == 1 ? 0 : 255))];

    private static string Grow()
    {
        var to = Path.Combine(Path.GetTempPath(), "MoonwellEditor.Tests", "grown", Guid.NewGuid().ToString("N"));
        foreach (var file in Directory.GetFiles(Fixtures.PathOf("mini-export"), "*", SearchOption.AllDirectories))
        {
            var copy = Path.Combine(to, Path.GetRelativePath(Fixtures.PathOf("mini-export"), file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            System.IO.File.Copy(file, copy);
        }

        // Each field's ID, name, table and type; the columns are those of the table's type and of what it is for.
        Add("doodads/doodadmetadata.slk", 9, [14], "dptx pathTex DoodadData pathingTexture");
        Add("units/destructablemetadata.slk", 8, [13],
            "bptx pathTex DestructableData pathingTexture", "bwal walkable DestructableData bool", "bshd shadow DestructableData string");
        Add("units/unitmetadata.slk", 8, [13, 18, 19], "umvt movetp UnitData moveType", "unbm nbmmIcon UnitUI bool");
        return Path.Combine(to, "war3.w3mod");

        void Add(string table, int type, int[] ones, params string[] fields)
        {
            var path = Path.Combine(to, "war3.w3mod", table);
            var text = System.IO.File.ReadAllText(path).Replace("\r", "").TrimEnd();
            var rows = int.Parse(Regex.Match(text, @"^B;X\d+;Y(\d+)", RegexOptions.Multiline).Groups[1].Value);
            var more = fields.Select(field => field.Split(' ')).SelectMany((field, at) => (string[])
            [
                $"C;X1;Y{rows + 1 + at};K\"{field[0]}\"", $"C;X2;K\"{field[1]}\"", $"C;X3;K\"{field[2]}\"", "C;X4;K0",
                $"C;X{type};K\"{field[3]}\"", .. ones.Select(column => $"C;X{column};K1"),
            ]);
            text = Regex.Replace(text, @"^(B;X\d+;Y)\d+", $"${{1}}{rows + fields.Length}", RegexOptions.Multiline);
            System.IO.File.WriteAllText(path, $"{text[..^1]}{string.Join("\n", more)}\nE\n");
        }
    }
}
