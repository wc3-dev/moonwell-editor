namespace MoonwellEditor.Campaigns;

/// <summary>Why a message about a campaign is refused, besides for what an imported file is refused for.</summary>
public enum CampaignError
{
    /// <summary>What is open is no campaign, or one whose own file cannot be read or written.</summary>
    NoCampaign,

    /// <summary>The campaign has no such map.</summary>
    NoCampaignMap,

    /// <summary>The campaign has no such button.</summary>
    NoButton,

    /// <summary>The file is no map, or one that cannot be read.</summary>
    NotMap,

    /// <summary>The map is open beside the campaign, which is then not to be taken from it.</summary>
    MapIsOpen,
}
