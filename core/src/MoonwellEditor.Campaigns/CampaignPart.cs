using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Session;
using War3Net.Build.Info;

namespace MoonwellEditor.Campaigns;

/// <summary>
/// What a campaign that is open as a map has in a file of its own: its texts, its screen with the buttons, and the order of its maps. The
/// maps themselves are among its imported files. Of any other map it has nothing.
/// </summary>
/// <param name="map">The open map or campaign.</param>
/// <param name="game">The game's data, which has the lists of screens and sounds.</param>
public sealed class CampaignPart(OpenMap map, GameData game) : IMapPart
{
    // Why the file could not be read, and whether only another program had it just then.
    private string? _unreadable;
    private bool _unread;
    private HeldValue<InfoFile>? _file;

    /// <inheritdoc/>
    public string Name => "campaign";

    /// <summary>None: the page says why a campaign cannot be edited (<see cref="CampaignView.ReadOnly"/>).</summary>
    public IReadOnlyList<string> Problems => [];

    /// <summary>What is in the file now, which is not to be changed; null when there is none that can be read.</summary>
    internal CampaignInfo? Info => !map.Store.IsCampaign ? null : File.Now.Info;

    /// <summary>The game's data.</summary>
    internal GameData Game => game;

    /// <summary>Why nothing of it can be edited, for the user; null when it can.</summary>
    internal string? Problem => !map.Store.IsCampaign ? Texts.Get("campaign.none")
        : Info == null ? _unreadable ?? Texts.Get("campaign.unreadable", ("name", CampaignFile.FileName))
        : map.Store.WriteProblem(CampaignFile.FileName);

    private HeldValue<InfoFile> File => _file ??= new HeldValue<InfoFile>(map, this, ReadFile, RefuseChanged, () => _unread);

    /// <inheritdoc/>
    public int Changes() => _file is { IsHeld: true } file && !file.Now.Equals(file.Saved) ? 1 : 0;

    /// <summary>Counts the campaign's version up with each save that changes it, as World Editor does.</summary>
    /// <inheritdoc/>
    public void Write(SaveFiles save)
    {
        if (_file is { IsHeld: true } file && !file.Now.Equals(file.Saved) && file.Now.Bytes is { } bytes)
        {
            save.Put(CampaignFile.FileName, bytes);
        }
    }

    /// <inheritdoc/>
    public void Saved() => _file?.KeepSaved();

    /// <inheritdoc/>
    byte[]? IMapPart.Now(string name) =>
        _file is { IsHeld: true } file && name.Equals(CampaignFile.FileName, StringComparison.OrdinalIgnoreCase) ? file.Now.Bytes : null;

    /// <inheritdoc/>
    public bool MissedUses => _unread;

    /// <inheritdoc/>
    public IEnumerable<FileUse> FileUses() => Info is not { } info ? [] :
        from use in new[]
        {
            (Path: info.CampaignFlags.HasFlag(CampaignFlags.UseMapMinimap) ? "" : info.MinimapPath, Field: Texts.Get("campaign.image")),
            (Path: info.BackgroundScreenPath, Field: Texts.Get("campaign.background")),
            (Path: info.AmbientSoundPath, Field: Texts.Get("campaign.sound")),
        }
        where use.Path.Length > 0
        select new FileUse(FileUser.Screen, use.Path, Texts.Get("campaign.screen"), use.Field) { Follows = Problem == null };

    /// <summary>Follows its pictures and sounds, and its maps, whose buttons go on opening them.</summary>
    /// <inheritdoc/>
    public void FollowFiles(Edit edit, FileChanges files)
    {
        if (!files.Moved || Problem != null)
        {
            return;
        }

        var after = File.Now.With(info =>
        {
            info.MinimapPath = Moved(info.MinimapPath, AssetKind.Texture);
            info.BackgroundScreenPath = Moved(info.BackgroundScreenPath, AssetKind.Model);
            info.AmbientSoundPath = Moved(info.AmbientSoundPath, null);
            foreach (var button in info.MapButtons)
            {
                button.MapFilePath = Moved(button.MapFilePath, null);
            }

            foreach (var one in info.Maps)
            {
                one.MapFilePath = Moved(one.MapFilePath, null);
            }
        });
        if (after.Equals(File.Now))
        {
            return;
        }

        try
        {
            File.Hold();
        }
        catch (RefusedException)
        {
            // They stay, and what the user is told names them.
            return;
        }

        File.Put(edit, after);
        edit.Touch(this);

        string Moved(string path, AssetKind? asset) => path.Length == 0 ? path : files.Renamed(path, asset) ?? path;
    }

    /// <summary>Changes the campaign.</summary>
    /// <param name="change">Is given a copy of what is in the file to change, and the edit, for what else belongs to it.</param>
    /// <exception cref="RefusedException">
    /// <see cref="CampaignError.NoCampaign"/>, <see cref="MapError.ChangedOnDisk"/>, or what <paramref name="change"/> refuses.
    /// </exception>
    internal void Edit(Action<Edit, CampaignInfo> change)
    {
        Need();
        File.Do((edit, file) => file.With(info =>
        {
            change(edit, info);
            map.SetName(edit, info.CampaignName);
        }));
    }

    /// <summary>What is in the file.</summary>
    /// <exception cref="RefusedException"><see cref="CampaignError.NoCampaign"/>: it cannot be edited.</exception>
    internal CampaignInfo Need() => Problem is { } problem ? throw new RefusedException(CampaignError.NoCampaign, problem) : Info!;

    private void RefuseChanged()
    {
        if (!FileBytes.Same(map.Read(CampaignFile.FileName), File.Saved.Bytes))
        {
            throw new RefusedException(MapError.ChangedOnDisk, Texts.Get("mapSettings.changedOnDisk", ("name", CampaignFile.FileName)));
        }
    }

    private InfoFile ReadFile()
    {
        (_unreadable, _unread) = (null, false);
        try
        {
            return new InfoFile(map.Store.Read(CampaignFile.FileName));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or MapArchiveException)
        {
            (_unreadable, _unread) = (exception.Message, exception is not MapArchiveException);
            return new InfoFile(null);
        }
    }

    /// <summary>The file, which never changes: an edit makes another one.</summary>
    private sealed class InfoFile(byte[]? bytes)
    {
        private readonly Lazy<CampaignInfo?> _info = new(() => CampaignFile.Read(bytes));

        public byte[]? Bytes => bytes;

        public CampaignInfo? Info => _info.Value;

        public InfoFile With(Action<CampaignInfo> change)
        {
            var info = CampaignFile.Read(bytes)!;
            change(info);
            return new InfoFile(CampaignFile.Bytes(info));
        }

        public override bool Equals(object? other) => other is InfoFile file && FileBytes.Same(file.Bytes, bytes);

        public override int GetHashCode() => bytes?.Length ?? 0;
    }
}
