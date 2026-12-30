using System.Globalization;
using System.Runtime.InteropServices;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Objects;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain;

/// <summary>
/// What the types of the things on a map look like in a graphics mode, and what of the game's files they name: each looked up
/// once, so one of these holds as long as the map's objects stay as they are.
/// </summary>
/// <param name="objects">The map's objects.</param>
/// <param name="game">The game's files.</param>
/// <param name="mode">The graphics mode the map is shown in.</param>
/// <param name="tileset">The letter of the map's tileset; null without a ground.</param>
internal sealed class TypeLooks(ObjectsPart objects, IGameFiles game, GraphicsMode mode, string? tileset)
{
    private readonly Dictionary<(ObjectKind Kind, string Id), TypeLook?> _types = [];
    private readonly Dictionary<string, string> _models = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Rgba?> _pictures = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Footprint?> _footprints = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, GroundPicture?> _under = new(StringComparer.Ordinal);

    /// <summary>The map's objects.</summary>
    public ObjectsPart Objects { get; } = objects;

    /// <summary>The game's files.</summary>
    public IGameFiles Game { get; } = game;

    /// <summary>The graphics mode.</summary>
    public GraphicsMode Mode { get; } = mode;

    /// <summary>The look of a type; null when neither the map nor the game has it.</summary>
    public TypeLook? Find(ObjectKind kind, string id)
    {
        if (!_types.TryGetValue((kind, id), out var look))
        {
            look = _types[(kind, id)] = Objects.Find(kind, id) is { } type ? new TypeLook(type, Mode) : null;
        }

        return look;
    }

    /// <summary>
    /// The model of a doodad's or destructable's variation, or the one without a number where the mode does not have it (seen in
    /// 3.0.1, in Classic, on the wheat and the city wall's end).
    /// </summary>
    public string? ModelOf(TypeLook? look, string prefix, int variation)
    {
        if (look?.Model(prefix + "fil", prefix + "var", variation) is not { } model)
        {
            return null;
        }

        if (!_models.TryGetValue(model, out var found))
        {
            found = look.Model(prefix + "fil") is { } plain && plain != model && !Has(model) && Has(plain) ? plain : model;
            _models[model] = found;
        }

        return found;
    }

    /// <summary>Whether the mode has the HD or the Classic version of a texture given without its extension.</summary>
    public bool HasTexture(string stem) => Has(TerrainTextures.HdOrClassic(Game, stem, Mode, tileset));

    /// <summary>
    /// The pathing texture a field of a type names; null for a type with none, which the game leaves where it is asked to stand
    /// (a destructable to a quarter, too little to draw).
    /// </summary>
    public Footprint? FootprintOf(TypeLook? type, string field)
    {
        return type?.Text(field) is { Length: > 0 } path && path is not ("_" or "none") ? FootprintAt(path) : null;
    }

    /// <summary>
    /// The way a doodad or destructable faces whatever its file says (seen in the game, 2026-10-27), in radians: null for a type
    /// without such a facing, and for one without a pathing texture (seen in 3.0.1 on seven destructables and a doodad).
    /// </summary>
    public float? FixedFacingOf(DoodadData placed)
    {
        var id = placed.TypeId.ToRawcode();
        var (kind, prefix) = Find(ObjectKind.Destructable, id) != null ? (ObjectKind.Destructable, "b") : (ObjectKind.Doodad, "d");
        var type = Find(kind, id);
        var look = placed.SkinId == 0 ? type : Find(kind, placed.SkinId.ToRawcode()) ?? type;
        return look?.Number(prefix + "fxr", -1f) is >= 0f and var degrees && FootprintOf(type, prefix + "ptx") != null
            ? degrees * MathF.PI / 180f
            : null;
    }

    /// <summary>The pathing texture at a path; null for none.</summary>
    public Footprint? FootprintAt(string path)
    {
        if (!_footprints.TryGetValue(path, out var footprint))
        {
            footprint = _footprints[path] = PictureAt(path) is { } picture
                ? new Footprint(picture, picture.Width == picture.Height && OneColor(picture))
                : null;
        }

        return footprint;
    }

    /// <summary>The picture at a path, the map's own before the game's; null for none.</summary>
    public Rgba? PictureAt(string path)
    {
        if (!_pictures.TryGetValue(path, out var picture))
        {
            picture = _pictures[path] = Game.File(path, GraphicsMode.Sd) is { } bytes ? Textures.Decode(bytes) : null;
        }

        return picture;
    }

    /// <summary>The picture a building's type lays on the ground, from its row in the game's table; null for none.</summary>
    public GroundPicture? UnderOf(TypeLook look)
    {
        if (look.Text("uubs") is not { Length: > 0 } id || id == "_")
        {
            return null;
        }

        if (!_under.TryGetValue(id, out var picture))
        {
            var row = (Game.Table("Splats/UberSplatData.slk") ?? []).FirstOrDefault(row => row.Id == id)?.Columns;
            if (row != null && row.GetValueOrDefault("file") is { Length: > 0 } file)
            {
                picture = new GroundPicture(
                    TerrainTextures.HdOrClassic(Game, row.GetValueOrDefault("Dir", "") + "\\" + file, Mode, tileset),
                    float.TryParse(row.GetValueOrDefault("Scale"), CultureInfo.InvariantCulture, out var half) ? half : 0f);
            }

            _under[id] = picture;
        }

        return picture;
    }

    private bool Has(string path) => Game.Has(path, Mode, tileset);

    private static bool OneColor(Rgba picture)
    {
        var pixels = MemoryMarshal.Cast<byte, uint>(picture.Pixels);
        return !pixels.ContainsAnyExcept(pixels[0]);
    }
}

/// <summary>A type's pathing texture, a pixel a cell of 32.</summary>
/// <param name="Picture">The texture.</param>
/// <param name="Even">Whether it is a square of one colour, alike however it is turned.</param>
internal sealed record Footprint(Rgba Picture, bool Even)
{
    private readonly Lazy<Body?> _body = new(() => BodyOf(Picture));

    /// <summary>The room it takes up; null for none.</summary>
    public Body? Body => _body.Value;

    /// <summary>Cells along its width.</summary>
    public int Width => Picture.Width;

    /// <summary>Cells along its height.</summary>
    public int Height => Picture.Height;

    // A pixel is red where nothing walks, green where nothing flies and blue where nothing is built.
    private static Body? BodyOf(Rgba picture)
    {
        var cells = string.Concat(
            from up in Enumerable.Range(0, picture.Height)
            from across in Enumerable.Range(0, picture.Width)
            let pixel = (((picture.Height - 1 - up) * picture.Width) + across) * 4
            let bits = (picture.Pixels[pixel] > 127 ? Body.NoWalking : 0) | (picture.Pixels[pixel + 1] > 127 ? Body.NoFlying : 0)
            select bits != 0 ? bits : picture.Pixels[pixel + 2] > 127 ? 1 : 0);
        return cells.All(cell => cell == '0') ? null : new Body(0, false, picture.Width, picture.Height, cells);
    }
}
