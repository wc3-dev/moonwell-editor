using MoonwellEditor.Files;
using MoonwellEditor.Session;
using War3Net.Build.Common;
using War3Net.Build.Extensions;
using War3Net.Build.Info;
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

    /// <summary>Whether the map's settings in it are others than on disk: all of it but what is the terrain's own.</summary>
    public bool SettingsDiffer => InfoDiffers((now, saved) => WithTerrainOf(saved, now));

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

    /// <summary>
    /// Whether the file of an info ends after its forces, as that of a protected map does, where technology, upgrades, random groups and
    /// item tables would follow. War3Net writes it so again, without those that it was given since.
    /// </summary>
    public static bool EndsEarly(MapInfo info)
    {
        var more = CopyOf(info);
        more.UpgradeData.Add(new UpgradeData { Players = new Bitmask32(0) });
        return CopyOf(more).UpgradeData.Count == 0;
    }

    // Whether the info now is another one than that on disk once the one or the other has some of both.
    private bool InfoDiffers(Func<MapInfo, MapInfo, MapInfo> mixed) =>
        _held && State.Info is { } now && _savedInfo is { } saved && now != saved && !FileBytes.Same(BytesOf(now), BytesOf(mixed(now, saved)));

    // An info with what another one has of the terrain: its bounds, its tileset, its random groups and item tables, whether the map needs the
    // expansion, and where its players start, with the priorities that come of other places.
    private static MapInfo WithTerrainOf(MapInfo info, MapInfo other)
    {
        var mixed = CopyOf(info);
        (mixed.CameraBounds, mixed.CameraBoundsComplements) = (other.CameraBounds, other.CameraBoundsComplements);
        (mixed.PlayableMapAreaWidth, mixed.PlayableMapAreaHeight) = (other.PlayableMapAreaWidth, other.PlayableMapAreaHeight);
        mixed.Tileset = other.Tileset;
        mixed.MapFlags = (mixed.MapFlags & ~MapFlags.RequiresExpansion) | (other.MapFlags & MapFlags.RequiresExpansion);
        mixed.RandomItemTables!.Clear();
        mixed.RandomItemTables.AddRange(other.RandomItemTables!);
        mixed.RandomUnitTables!.Clear();
        mixed.RandomUnitTables.AddRange(other.RandomUnitTables!);
        var players = mixed.Players.Join(other.Players, player => player.Id, player => player.Id, (player, its) => (Player: player, Its: its)).ToList();
        if (!StartPriorities.AreOwn(info) && !StartPriorities.AreOwn(other) && players.Exists(each => each.Player.StartPosition != each.Its.StartPosition))
        {
            players.ForEach(each =>
                (each.Player.AllyLowPriorityFlags, each.Player.AllyHighPriorityFlags) = (each.Its.AllyLowPriorityFlags, each.Its.AllyHighPriorityFlags));
        }

        players.ForEach(each => each.Player.StartPosition = each.Its.StartPosition);

        return mixed;
    }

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
