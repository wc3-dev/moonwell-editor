using Moonwell.MapFiles;
using MoonwellEditor.TerrainRules;

namespace MoonwellEditor.Light;

/// <summary>A light the map can have of its own. It never changes: an edit makes another one.</summary>
/// <param name="On">Whether the map has it instead of the tileset's.</param>
/// <param name="Path">The path of its model in the map; empty for none so far.</param>
/// <param name="Model">
/// Its model. One that was turned off keeps it, to be there when it is turned on again. Null for none, or when the map does not have it
/// or it cannot be read.
/// </param>
/// <param name="Before">
/// What there was in place of one that was turned on and is the tileset's still; null for any other. Nothing is lost with such a one.
/// </param>
internal sealed record OwnLight(bool On, string Path, byte[]? Model, OwnLight? Before = null)
{
    /// <summary>None so far.</summary>
    public static readonly OwnLight None = new(false, "", null);

    /// <summary>Whether the map is the same with another one in its place.</summary>
    public bool IsSame(OwnLight other) => On == other.On && Path == other.Path && SameModel(other);

    /// <summary>Whether both have the same model.</summary>
    public bool SameModel(OwnLight other) => Model.AsSpan().SequenceEqual(other.Model);
}

/// <summary>The lights a map has of its own, as its file <c>war3map.w3l</c> names them. They never change.</summary>
internal sealed record MapLights(OwnLight Terrain, OwnLight Units)
{
    /// <summary>Those of a map with none.</summary>
    public static readonly MapLights None = new(OwnLight.None, OwnLight.None);

    /// <summary>Both.</summary>
    public IReadOnlyList<OwnLight> All => [Terrain, Units];

    /// <summary>Reads them.</summary>
    /// <param name="bytes">The map's file; null when it has none.</param>
    /// <param name="modelAt">Gives a model of the map by its path; null when it has none, or none that can be read.</param>
    /// <exception cref="LightFileException">The file is of another version, or none.</exception>
    public static MapLights Read(byte[]? bytes, Func<string, byte[]?> modelAt)
    {
        if (bytes == null)
        {
            return None;
        }

        var file = LightFile.Read(bytes);
        OwnLight Light(bool on, string path) => new(on, path, path.Length > 0 ? modelAt(path) : null);
        return new MapLights(
            Light(file.TerrainCustomLightOn, file.TerrainModelPath), Light(file.UnitCustomLightOn, file.UnitModelPath));
    }

    /// <summary>The one of a kind.</summary>
    public OwnLight Of(LightKind kind) => kind == LightKind.Terrain ? Terrain : Units;

    /// <summary>Those with another one of a kind.</summary>
    public MapLights With(LightKind kind, OwnLight light) =>
        kind == LightKind.Terrain ? this with { Terrain = light } : this with { Units = light };

    /// <summary>The file that names them, also one that is off.</summary>
    /// <param name="file">The map's file as it is; null for none.</param>
    /// <param name="edited">Whether they are others than those the map had.</param>
    public byte[] FileFrom(byte[]? file, bool edited)
    {
        var made = file == null ? LightFile.Empty() : LightFile.Read(file);
        if (Terrain.On != made.TerrainCustomLightOn)
        {
            made.TerrainCustomLightValue = Terrain.On ? 1 : 0;
        }

        if (Units.On != made.UnitCustomLightOn)
        {
            made.UnitCustomLightValue = Units.On ? 1 : 0;
        }

        made.TerrainModelPath = Terrain.Path;
        made.UnitModelPath = Units.Path;

        // World Editor's Both edits the two as one, and copies the units' over the terrain's: it must not once they differ.
        if (edited && !(Terrain.On && Units.On && Terrain.SameModel(Units)))
        {
            made.SingleLightValue = 0;
        }

        return made.ToBytes();
    }
}
