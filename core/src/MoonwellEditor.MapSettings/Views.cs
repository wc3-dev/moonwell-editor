using MoonwellEditor.Files.Game;
using MoonwellEditor.Objects;

namespace MoonwellEditor.MapSettings;

/// <summary>The groups of settings that are single values.</summary>
public enum SettingSheet
{
    /// <summary>The map's name and description.</summary>
    Description,

    /// <summary>Its options, with its fog, weather, light, sound and camera.</summary>
    Options,

    /// <summary>The look of its water.</summary>
    Water,

    /// <summary>What the players see while it loads.</summary>
    LoadingScreen,

    /// <summary>How World Editor shows it.</summary>
    Preferences,

    /// <summary>How the finished picture is worked over.</summary>
    PostProcessing,

    /// <summary>The gameplay constants.</summary>
    Constants,

    /// <summary>The texts, pictures and sounds of the game's interface.</summary>
    Interface,
}

/// <summary>A group of settings as the page shows it.</summary>
/// <param name="ReadOnly">Why none of it can be edited; null when it can.</param>
/// <param name="Fields">
/// The settings, each a field as an object has them, without levels. Its category is what it is listed under, in the page's words. Those
/// that count for nothing in the map as it is are left out, such as the color of a fog that is off.
/// </param>
/// <param name="Choices">
/// The lists that they are chosen from which <c>gameData.choices</c> does not have, by the keys of the fields.
/// </param>
/// <param name="Facts">What else there is to know, which nobody can change.</param>
public sealed record SheetView(
    string? ReadOnly, IReadOnlyList<FieldView> Fields, IReadOnlyDictionary<string, ChoiceList> Choices, IReadOnlyList<Fact> Facts);

/// <summary>Something to know of the map.</summary>
/// <param name="Label">What it is.</param>
/// <param name="Value">What it is in this map.</param>
public sealed record Fact(string Label, string Value);
