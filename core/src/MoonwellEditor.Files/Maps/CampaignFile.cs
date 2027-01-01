using System.Text;
using War3Net.Build.Extensions;
using War3Net.Build.Info;

namespace MoonwellEditor.Files;

/// <summary>What a campaign is besides its maps' files and its data: its name, its screen, its buttons and the order of its maps.</summary>
public static class CampaignFile
{
    /// <summary>The file's name.</summary>
    public const string FileName = CampaignInfo.FileName;

    /// <summary>The format that World Editor 3.0.1 writes.</summary>
    public const CampaignInfoFormatVersion Newest = CampaignInfoFormatVersion.v3;

    // World Editor's own number in 3.0.1.
    private const int EditorVersion = 7003;

    /// <summary>What a file has in it; null for one that cannot be read, or not be written back as it was.</summary>
    public static CampaignInfo? Read(byte[]? bytes)
    {
        if (bytes == null)
        {
            return null;
        }

        try
        {
            using var reader = new BinaryReader(new MemoryStream(bytes));
            var info = reader.ReadCampaignInfo();
            return Bytes(info).AsSpan().SequenceEqual(bytes) ? info : null;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            return null;
        }
    }

    /// <summary>
    /// A campaign's name as its file writes it, and whether it is of The Frozen Throne, which all are that World Editor has made since
    /// then; null for one that cannot be read.
    /// </summary>
    internal static (string Name, bool Expansion)? HeaderOf(IMapStore campaign) =>
        MissingFiles.OrNull(() => campaign.Read(FileName)) is { } bytes && Read(bytes) is { } info ? (info.CampaignName, true) : null;

    /// <summary>
    /// Writes a new campaign, with no maps, as World Editor makes one. It replaces an archive that is there; what fails leaves nothing
    /// behind.
    /// </summary>
    /// <exception cref="IOException">It cannot be written.</exception>
    /// <exception cref="UnauthorizedAccessException">It may not be.</exception>
    public static void Make(string path)
    {
        // World Editor counts them from 1.
        var texts = new List<string>();
        string Put(string text)
        {
            texts.Add(text);
            return $"TRIGSTR_{texts.Count:000}";
        }

        var info = new CampaignInfo(Newest)
        {
            CampaignVersion = 1,
            EditorVersion = EditorVersion,
            CampaignName = Put(Texts.Get("campaign.defaultName")),
            CampaignDifficulty = Put(Texts.Get("campaign.defaultDifficulty")),
            CampaignDescription = Put(Texts.Get("campaign.defaultDescription")),
            CampaignAuthor = Put(Texts.Get("campaign.defaultAuthor")),
            CampaignBackgroundNumber = -1,
            BackgroundScreenPath = "",
            MinimapPath = "",
            AmbientSoundNumber = -1,
            AmbientSoundPath = "",
            FogStyle = FogStyle.Unspecified,
        };
        var strings = string.Concat(texts.Select((text, at) => $"STRING {at + 1}\r\n{{\r\n{text}\r\n}}\r\n\r\n"));
        MapCopy.Create(
            new Dictionary<string, byte[]> { [FileName] = Bytes(info), ["war3campaign.wts"] = [.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(strings)] },
            path);
    }

    /// <summary>The file for what is in it.</summary>
    public static byte[] Bytes(CampaignInfo info)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write(info);
        }

        return stream.ToArray();
    }
}
