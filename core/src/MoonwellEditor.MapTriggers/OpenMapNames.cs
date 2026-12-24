using MoonwellEditor.MapScript;
using MoonwellEditor.Objects;
using MoonwellEditor.Session;
using MoonwellEditor.Triggers;
using War3Net.Build.Audio;
using War3Net.Build.Environment;
using War3Net.Build.Extensions;

namespace MoonwellEditor.MapTriggers;

/// <summary>What triggers show of the open map, as it is while one answer is made.</summary>
internal sealed class OpenMapNames(OpenMap map) : IMapNames
{
    private readonly Dictionary<(ObjectKind Kind, string Id), string?> _objects = [];
    private IReadOnlyList<MapThing>? _things;

    /// <inheritdoc/>
    public IReadOnlyList<MapThing> Things => _things ??=
    [
        .. In(MapRegions.FileName, reader => reader.ReadMapRegions().Regions
            .Select(region => new MapThing("rect", TriggerNames.Region(region.Name), region.Name))),
        .. In(MapCameras.FileName, reader => reader.ReadMapCameras().Cameras
            .Select(camera => new MapThing("camerasetup", TriggerNames.Camera(camera.Name), camera.Name))),
        .. In(MapSounds.FileName, reader => reader.ReadMapSounds().Sounds
            .Select(sound => new MapThing(
                sound.Flags.HasFlag(SoundFlags.Music) ? MapThing.Music : "sound",
                sound.Name,
                sound.Name.Replace("gg_snd_", "", StringComparison.Ordinal)))),
    ];

    /// <inheritdoc/>
    public string? ObjectName(ObjectKind kind, string id)
    {
        if (!_objects.TryGetValue((kind, id), out var name))
        {
            _objects[(kind, id)] = name = map.Part<ObjectsPart>().Find(kind, id)?.Name;
        }

        return name;
    }

    /// <inheritdoc/>
    public string Text(string text) => map.Strings.Shown(text);

    // A file that cannot be read has nothing to offer; what names something in it still shows.
    private List<MapThing> In(string file, Func<BinaryReader, IEnumerable<MapThing>> read)
    {
        try
        {
            if (map.Now(file) is { } bytes)
            {
                using var reader = new BinaryReader(new MemoryStream(bytes));
                return [.. read(reader)];
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // War3Net throws whatever a broken file makes it throw.
        }

        return [];
    }
}
