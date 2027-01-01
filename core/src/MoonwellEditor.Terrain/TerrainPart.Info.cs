using MoonwellEditor.Files;
using MoonwellEditor.Session;
using War3Net.Build.Extensions;
using MapInfo = War3Net.Build.Info.MapInfo;

namespace MoonwellEditor.Terrain;

/// <content>The map's info for the map's settings, which are most of it.</content>
public sealed partial class TerrainPart
{
    /// <summary>
    /// The map's info as it is now, which is not to be changed (<see cref="EditInfo"/>); null when there is none that can be read.
    /// </summary>
    public MapInfo? Info => InfoNow();

    /// <summary>
    /// Why it cannot be edited; null when it can. Like the info itself, it does not take the rest of the terrain.
    /// </summary>
    public string? InfoProblem =>
        _files.IsValueCreated ? ReadOnly(MapInfo.FileName)
        : _map.Store.WriteProblem(MapInfo.FileName) ?? (Info is { } info && !FileBytes.Same(BytesOf(info), _map.Store.Read(MapInfo.FileName))
            ? Texts.Get("terrain.notExact", ("name", MapInfo.FileName))
            : null);

    /// <summary>Whether it is another one than on disk.</summary>
    public bool InfoDiffers => _held && _outputs.Value.InfoDiffers();

    /// <summary>
    /// Changes the map's info. A player who is new gets a start location on the map; one who goes leaves theirs there, as in World Editor.
    /// </summary>
    /// <param name="change">
    /// Is given a copy to change, and the edit, for what else belongs to it. An info that is the same after it is left as it was.
    /// </param>
    /// <param name="joins">What it has in common with the edits it goes on with (see <see cref="OpenMap.Do"/>).</param>
    /// <exception cref="Bridge.RefusedException">
    /// <see cref="MapError.ChangedOnDisk"/>: the terrain is another one on disk than the one that shows;
    /// <see cref="TerrainError.NoInfo"/> or <see cref="TerrainError.TerrainFile"/>: the info cannot be edited; else what
    /// <paramref name="change"/> refuses.
    /// </exception>
    public void EditInfo(Action<Edit, MapInfo> change, object? joins = null)
    {
        Hold();
        _map.Do(
            this,
            edit =>
            {
                var before = State.NeedInfo();
                var bytes = BytesOf(before);
                var info = ReadInfo(bytes);
                change(edit, info);
                if (FileBytes.Same(BytesOf(info), bytes))
                {
                    return;
                }

                Join(edit, terrain =>
                {
                    terrain.SetInfo(info);
                    StartLocations.Add(terrain, info.Players.Select(player => player.Id).Except(before.Players.Select(player => player.Id)));
                });
                var after = State.NeedInfo();
                _map.SetOptions(edit, melee => MapOptions.Of(_map.Store, before, melee), melee => MapOptions.Of(_map.Store, after, melee));
                _map.SetName(edit, after.MapName ?? "");
            },
            joins);
    }

    /// <summary>An info that is the same and can be changed.</summary>
    public static MapInfo CopyOf(MapInfo info) => ReadInfo(BytesOf(info));

    private static MapInfo ReadInfo(byte[] bytes)
    {
        using var reader = new BinaryReader(new MemoryStream(bytes));
        return reader.ReadMapInfo();
    }

    private static byte[] BytesOf(MapInfo info)
    {
        var bytes = new MemoryStream();
        using (var writer = new BinaryWriter(bytes))
        {
            writer.Write(info);
        }

        return bytes.ToArray();
    }
}
