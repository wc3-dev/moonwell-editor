using System.Text.RegularExpressions;
using Moonwell.GameData;
using War3Net.Build.Environment;
using War3Net.Build.Widget;

namespace MoonwellEditor.Terrain.Tests;

/// <summary>
/// The fixtures' small export with the fields for pathing textures, own facings and scales too, and a pathing texture of each size
/// that is asked for by its name (PathTextures\8x6Default.tga), all of it blocked, or with "Unbuildable" in its name only for buildings.
/// </summary>
internal sealed class SmallGame : IGameFiles
{
    private static readonly Lazy<GameData> Data = new(Make);

    /// <summary>A flat map of 64 by 64 tiles from 0, 0, with nothing on it. Its files have room for a tilt.</summary>
    public static MadeMap Map()
    {
        var made = new MadeMap(Data.Value) { GameFiles = new SmallGame() };
        made.Put(Grids.Flat(65, 65));
        made.Put(new MapPathingMap(MapPathingMapFormatVersion.v0) { Width = 256, Height = 256, Cells = [.. new PathingType[256 * 256]] });
        made.Put(new MapDoodads(MapWidgetsFormatVersion.v12, MapWidgetsSubVersion.v11, true));
        return made;
    }

    public byte[]? File(string path, GraphicsMode mode, string? tileset = null)
    {
        var size = Regex.Match(path, @"^PathTextures\\(\d+)x(\d+)", RegexOptions.IgnoreCase);
        byte others = path.Contains("Unbuildable", StringComparison.Ordinal) ? byte.MinValue : byte.MaxValue;
        return size.Success ? Tga(byte.Parse(size.Groups[1].Value), byte.Parse(size.Groups[2].Value)) : null;

        // Blue, green and red.
        byte[] Tga(byte width, byte height) =>
        [
            0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, width, 0, height, 0, 24, 0,
            .. Enumerable.Repeat<byte[]>([byte.MaxValue, others, others], width * height).SelectMany(pixel => pixel),
        ];
    }

    public bool Has(string path, GraphicsMode mode, string? tileset = null) => File(path, mode) != null;

    public bool IsMaps(string path) => false;

    public IReadOnlyList<string> List(string folder, string extension, GraphicsMode mode) => [];

    public IReadOnlyList<MetaRow>? Table(string path) => null;

    private static GameData Make()
    {
        var export = new ExportCopy(); // read when it is asked for, so it stays
        Add("units/destructablemetadata.slk",
            "bptx pathTex DestructableData pathingTexture", "bptd pathTexDeath DestructableData pathingTexture", "bfxr fixedRot Profile real",
            "bwal walkable DestructableData bool");
        Add("doodads/doodadmetadata.slk",
            "dptx pathTex DoodadData pathingTexture", "dmis minScale Profile real", "dmas maxScale Profile real");
        Add("units/unitmetadata.slk", "upat pathTex UnitData pathingTexture", "ubdg isbldg UnitBalance bool");
        return export.Data;

        // Each new row is the table's last one with another id, name, table and type.
        void Add(string table, params string[] fields) => export.Change(table, text =>
        {
            var lines = text.ReplaceLineEndings("\n").TrimEnd().Split('\n')[..^1]; // without the line that ends it
            var last = lines[Array.FindLastIndex(lines, line => line.StartsWith("C;X1;", StringComparison.Ordinal))..];
            var type = lines.First(line => line.EndsWith("K\"type\"", StringComparison.Ordinal)).Split(';')[1];
            return string.Join("\n", [.. lines, .. fields.SelectMany((field, at) => last.Select(line =>
                Array.IndexOf(["X1", "X2", "X3", type], line.Split(';')[1]) is >= 0 and var cell
                    ? $"C;{line.Split(';')[1]};Y{100 + at};K\"{field.Split(' ')[cell]}\""
                    : line)), "E", ""]);
        });
    }
}
