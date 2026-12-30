using System.Globalization;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Objects;

namespace MoonwellEditor.Terrain;

/// <summary>What a type of object looks like on the map in a graphics mode, from its fields.</summary>
internal sealed class TypeLook
{
    private const int White = 0xFFFFFF;

    private readonly GraphicsMode _mode;
    private readonly bool _standard;
    private readonly Dictionary<(string Id, int Level), FieldView> _fields = [];

    /// <summary>The look of a type.</summary>
    /// <param name="type">The type, with the map's changes to it.</param>
    /// <param name="mode">The mode it is shown in.</param>
    public TypeLook(ObjectView type, GraphicsMode mode)
    {
        Name = type.Name;
        _mode = mode;
        _standard = type.BaseId == null;
        foreach (var field in type.Fields)
        {
            _fields.TryAdd((field.Id, field.Level), field);

            // A field without levels, or whatever level is there, answers for a level the type does not have.
            _fields.TryAdd((field.Id, 0), field);
        }
    }

    /// <summary>The type's name.</summary>
    public string Name { get; }

    /// <summary>
    /// A field's value at a level (0 for a field without levels): the map's own when it changes the field, else the standard value of
    /// the mode the type is shown in, or of <paramref name="mode"/>; null when the type has no such field.
    /// </summary>
    public string? Text(string field, int level = 0, GraphicsMode? mode = null)
    {
        if ((_fields.GetValueOrDefault((field, level)) ?? _fields.GetValueOrDefault((field, 0))) is not { } found)
        {
            return null;
        }

        return !found.Changed && found.Modes?.TryGetValue(mode ?? _mode, out var standard) == true ? standard.Value : found.Value;
    }

    /// <summary>A field's value as the script has it, whatever mode the map is shown in; null when the type has no such field.</summary>
    public string? Scripted(string field) => _fields.GetValueOrDefault((field, 0))?.Value;

    /// <summary>A field's value as a number.</summary>
    public float Number(string field, float fallback, int level = 0, GraphicsMode? mode = null) =>
        float.TryParse(Text(field, level, mode), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : fallback;

    /// <summary>The colour three fields give, 0xRRGGBB; white for those the type does not have.</summary>
    public int Tint(string red, string green, string blue, int level = 0)
    {
        int Part(string field) => Math.Clamp((int)Number(field, 255f, level), 0, 255);
        return (Part(red) << 16) | (Part(green) << 8) | Part(blue);
    }

    /// <summary>Whether the map changes some of these fields of a standard type but not all of them.</summary>
    public bool ChangedInPart(params string[] fields)
    {
        var changed = fields.Count(field => _fields.GetValueOrDefault((field, 0))?.Changed == true);
        return _standard && changed > 0 && changed < fields.Length;
    }

    /// <summary>The same for a type that may not be there.</summary>
    public static int TintOf(TypeLook? look, string red, string green, string blue, int level = 0) =>
        look?.Tint(red, green, blue, level) ?? White;

    /// <summary>
    /// The model a field names: with more than one variation in <paramref name="variations"/>, the variation's number before
    /// the extension (checked against the install's files on five maps). Null when the type has none.
    /// </summary>
    public string? Model(string field, string? variations = null, int variation = 0)
    {
        var path = Text(field);
        return string.IsNullOrWhiteSpace(path)
            ? null
            : ModelVariations.PathOf(path, variations == null ? 1 : (int)Number(variations, 1f), variation);
    }
}
