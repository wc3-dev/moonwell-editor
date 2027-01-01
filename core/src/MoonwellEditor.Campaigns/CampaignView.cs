using MoonwellEditor.Files.Game;
using MoonwellEditor.MapSettings;
using MoonwellEditor.Objects;

namespace MoonwellEditor.Campaigns;

/// <summary>The open campaign as the page shows it.</summary>
/// <param name="ReadOnly">Why none of it can be edited; null when it can.</param>
/// <param name="General">Its texts and its picture, each a field as an object has them, without levels.</param>
/// <param name="Screen">
/// The screen that its buttons are on, likewise. What counts for nothing as it is is left out, such as the color of a fog that is off.
/// </param>
/// <param name="Choices">The lists that these are chosen from, by the keys of the fields.</param>
/// <param name="Facts">What else there is to know, which nobody can change.</param>
/// <param name="Buttons">Its buttons, in the order the players see them.</param>
/// <param name="Maps">Its maps, in their order.</param>
public sealed record CampaignView(
    string? ReadOnly,
    IReadOnlyList<FieldView> General,
    IReadOnlyList<FieldView> Screen,
    IReadOnlyDictionary<string, ChoiceList> Choices,
    IReadOnlyList<Fact> Facts,
    IReadOnlyList<ButtonView> Buttons,
    IReadOnlyList<CampaignMapView> Maps);

/// <summary>A button of the campaign's screen, which opens a map.</summary>
/// <param name="Chapter">The line above its title.</param>
/// <param name="Title">Its title.</param>
/// <param name="Map">The name of the map; empty for none.</param>
/// <param name="Visible">Whether it is there from the start. A map's triggers can show any other later on.</param>
/// <param name="Cinematic">Whether it shows as a cinematic.</param>
/// <param name="Missing">Whether the campaign does not have the map, so that the button does nothing.</param>
public sealed record ButtonView(string Chapter, string Title, string Map, bool Visible, bool Cinematic, bool Missing);

/// <summary>A map of the campaign.</summary>
/// <param name="Name">Its name in the campaign.</param>
/// <param name="Path">What <c>map.open</c> takes for it, once the campaign is saved with it.</param>
/// <param name="Size">Its size in bytes; null when the campaign only lists it.</param>
/// <param name="Buttons">How many buttons open it. Without any, only another map can.</param>
public sealed record CampaignMapView(string Name, string Path, long? Size, int Buttons);
