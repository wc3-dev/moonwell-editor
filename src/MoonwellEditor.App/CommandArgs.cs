using System.Text.Json;
using System.Text.Json.Serialization;
using MoonwellEditor.Files;
using MoonwellEditor.Map;
using MoonwellEditor.Model;

namespace MoonwellEditor.App;

/// <summary>A kind of object.</summary>
/// <param name="Kind">The kind.</param>
public sealed record KindArgs(ObjectKind Kind);

/// <summary>An object.</summary>
/// <param name="Kind">Its kind.</param>
/// <param name="Id">Its id.</param>
public sealed record ObjectArgs(ObjectKind Kind, string Id);

/// <summary>One field of an object at a level.</summary>
/// <param name="Kind">The object's kind.</param>
/// <param name="Id">The object's id.</param>
/// <param name="Field">The field's id.</param>
/// <param name="Level">The level, from 1, for a per-level field; 0 for any other.</param>
public sealed record FieldArgs(ObjectKind Kind, string Id, string Field, int Level);

/// <summary>A field to set, typed as text.</summary>
/// <param name="Kind">The object's kind.</param>
/// <param name="Id">The object's id.</param>
/// <param name="Field">The field's id.</param>
/// <param name="Level">The level, from 1, for a per-level field; 0 for any other.</param>
/// <param name="Value">The value, as it was typed.</param>
public sealed record SetFieldArgs(ObjectKind Kind, string Id, string Field, int Level, string Value);

/// <summary>A custom object to make, based on a standard one.</summary>
/// <param name="Kind">Its kind.</param>
/// <param name="BaseId">The standard object it is based on.</param>
/// <param name="Id">Its id; left out or null for the next free one.</param>
public sealed record CreateObjectArgs(ObjectKind Kind, string BaseId, string? Id = null);

/// <summary>A custom object to make as a copy of another.</summary>
/// <param name="Kind">Its kind.</param>
/// <param name="FromId">The object it copies.</param>
/// <param name="Id">Its id; left out or null for the next free one.</param>
public sealed record CopyObjectArgs(ObjectKind Kind, string FromId, string? Id = null);

/// <summary>The object a new id would be based on, or a copy made of.</summary>
/// <param name="Kind">Its kind.</param>
/// <param name="BaseId">The standard object, or the custom object copied.</param>
public sealed record NextIdArgs(ObjectKind Kind, string BaseId);

/// <summary>A map to open.</summary>
/// <param name="Path">A map folder or an archive file; left out or null for the user to pick one.</param>
/// <param name="Archive">With no path: true asks for an archive, false for a folder.</param>
/// <param name="Discard">True lets the app drop unsaved edits: the user chose Discard (or saved).</param>
public sealed record OpenMapArgs(string? Path = null, bool Archive = false, bool Discard = false);

/// <summary>How to read the map again.</summary>
/// <param name="Discard">True lets the app drop unsaved edits.</param>
public sealed record ReloadArgs(bool Discard = false);

/// <summary>A search.</summary>
/// <param name="Query">What was typed.</param>
/// <param name="Limit">The most hits to give.</param>
public sealed record SearchArgs(string Query, int Limit);

/// <summary>The table's rows to give.</summary>
/// <param name="Kind">The kind.</param>
/// <param name="Ids">The objects, in the order of the rows.</param>
/// <param name="Columns">The columns, in order.</param>
public sealed record TableArgs(ObjectKind Kind, IReadOnlyList<string> Ids, IReadOnlyList<Column> Columns);

/// <summary>Cells to set as one edit.</summary>
/// <param name="Kind">The kind.</param>
/// <param name="Edits">The cells.</param>
public sealed record SetCellsArgs(ObjectKind Kind, IReadOnlyList<CellEdit> Edits);

/// <summary>The window frame's colours, each <c>#rrggbb</c>.</summary>
/// <param name="Surface">The title bar's.</param>
/// <param name="Border">The border's.</param>
public sealed record FrameColorsArgs(string Surface, string Border);

/// <summary>A scale for the page.</summary>
/// <param name="Percent">The scale, in percent: one of <see cref="Commands.UiScales"/>.</param>
public sealed record UiScaleArgs(int Percent);

/// <summary>What the icon and model pickers list.</summary>
[JsonConverter(typeof(CamelCaseEnum<AssetListKind>))]
public enum AssetListKind
{
    /// <summary>The game's icons.</summary>
    Icon,

    /// <summary>The game's models.</summary>
    Model,
}

/// <summary>The game's files for a picker.</summary>
/// <param name="Kind">Icons or models.</param>
/// <param name="Mode">The graphics mode: <c>sd</c>, <c>hd</c> or <c>de</c>.</param>
public sealed record AssetListArgs(AssetListKind Kind, string Mode = "de");

/// <summary>The map view's scene to build.</summary>
/// <param name="Mode">The graphics mode: <c>sd</c>, <c>hd</c> or <c>de</c>.</param>
public sealed record MapSceneArgs(string Mode = "de");

/// <summary>One step of a ground brush's stroke in the Terrain Editor.</summary>
/// <param name="Tool">What the brush does.</param>
/// <param name="Points">Where it is used, each an x and a y, in the order the mouse passed them.</param>
/// <param name="Shape">The brush's outline.</param>
/// <param name="Size">How many corners across the brush is, 1 to 8.</param>
/// <param name="Strength">How far a raise, a lower or noise moves the ground in the middle at each point, in game units.</param>
/// <param name="Tile">The tile the corners get, by its id (<c>Ldrt</c>); null to leave their tiles.</param>
/// <param name="First">True for a stroke's first step: the one before it, if still open, is closed.</param>
/// <param name="Mode">The graphics mode the map view draws in: <c>sd</c>, <c>hd</c> or <c>de</c>.</param>
/// <param name="CliffType">The cliff type a cliff tool gives: its number in the map's list.</param>
/// <param name="KeepWater">Whether a cliff tool leaves the water as it is.</param>
public sealed record TerrainStrokeArgs(
    GroundTool Tool,
    IReadOnlyList<float[]> Points,
    BrushShape Shape,
    int Size,
    float Strength,
    string? Tile,
    bool First,
    string Mode = "de",
    int CliffType = 0,
    bool KeepWater = false);

/// <summary>Things to place in the Terrain Editor.</summary>
/// <param name="Kind">What kind of thing.</param>
/// <param name="TypeId">Its type's id, <c>hfoo</c>.</param>
/// <param name="Spots">Where one goes each, and how it stands there.</param>
/// <param name="Owner">The player a unit belongs to: 0 for player 1, 24 Neutral Hostile, 27 Neutral Passive.</param>
public sealed record PlaceArgs(PlaceKind Kind, string TypeId, IReadOnlyList<PlaceSpot> Spots, int Owner = 0);

/// <summary>A type of thing to place, which the page asks about.</summary>
/// <param name="Kind">What kind of thing.</param>
/// <param name="TypeId">Its type's id, <c>hfoo</c>.</param>
/// <param name="Mode">The graphics mode the map view draws in.</param>
/// <param name="Owner">The player a unit would belong to, for its colour.</param>
public sealed record PlaceTypeArgs(PlaceKind Kind, string TypeId, string Mode, int Owner = 0);

/// <summary>Where placed things move to.</summary>
/// <param name="Spots">Each thing's number (see <c>terrainThings</c>) and where it goes.</param>
public sealed record MoveArgs(IReadOnlyList<ThingSpot> Spots);

/// <summary>Placed things to change, by their numbers (see <c>terrainThings</c>), with what to change.</summary>
/// <param name="Numbers">The things' numbers, from 1.</param>
/// <param name="Degrees">How far a turn turns them, counter-clockwise, or the facing they take.</param>
/// <param name="Together">Whether a turn turns them about their middle, rather than each where it stands.</param>
/// <param name="ScaleX">The scale a resize gives doodads and destructables along x.</param>
/// <param name="ScaleY">The scale along y.</param>
/// <param name="ScaleZ">The scale along z.</param>
/// <param name="Times">Whether a resize multiplies the scale each has.</param>
/// <param name="By">How far a lift lifts doodads and destructables, in game units.</param>
/// <param name="Owner">The player units are given to.</param>
/// <param name="How">How an arrangement turns or mirrors them.</param>
public sealed record ThingsArgs(
    IReadOnlyList<int> Numbers,
    float Degrees = 0,
    bool Together = false,
    float ScaleX = 1,
    float ScaleY = 1,
    float ScaleZ = 1,
    bool Times = false,
    float By = 0,
    int Owner = 0,
    Arrangement How = Arrangement.Left);

/// <summary>A numbered thing, region or camera.</summary>
/// <param name="Number">Its number, from 1.</param>
public sealed record NumberArgs(int Number);

/// <summary>New properties for placed things.</summary>
/// <param name="Numbers">The things' numbers.</param>
/// <param name="Edit">What to change of them.</param>
public sealed record ThingEditArgs(IReadOnlyList<int> Numbers, ThingEdit Edit);

/// <summary>A type of thing to replace by another.</summary>
/// <param name="Kind">What kind of thing both are.</param>
/// <param name="From">The type's id.</param>
/// <param name="To">The id of the type that takes its place.</param>
/// <param name="Swap">Whether things of the second type become the first.</param>
/// <param name="Vary">Whether each gets a new variation by chance.</param>
/// <param name="Numbers">The things to look at; null for all.</param>
public sealed record ReplaceThingsArgs(
    PlaceKind Kind, string From, string To, bool Swap = false, bool Vary = false, IReadOnlyList<int>? Numbers = null);

/// <summary>What to copy in the Terrain Editor.</summary>
/// <param name="Numbers">The things' numbers.</param>
/// <param name="Area">The corners; null for things alone.</param>
public sealed record CopyArgs(IReadOnlyList<int> Numbers, CornerArea? Area = null);

/// <summary>How to turn or mirror what was copied.</summary>
/// <param name="How">How it is turned or mirrored.</param>
public sealed record ArrangeArgs(Arrangement How);

/// <summary>Where and what to paste of what was copied.</summary>
/// <param name="X">Where its middle goes.</param>
/// <param name="Y">Where its middle goes.</param>
/// <param name="Mode">The graphics mode the map view draws in.</param>
/// <param name="Parts">What of it to put down; null for all.</param>
public sealed record PasteArgs(float X, float Y, string Mode, PasteParts? Parts = null);

/// <summary>A tileset's letter.</summary>
/// <param name="Letter">The letter, <c>L</c>.</param>
public sealed record TilesetArgs(string Letter);

/// <summary>A new tileset for the map.</summary>
/// <param name="Edit">The tileset, its tiles and its cliff types.</param>
/// <param name="Mode">The graphics mode the map view draws in.</param>
public sealed record SetTilesetArgs(TilesetEdit Edit, string Mode);

/// <summary>A tile, or a cliff type, to replace by another.</summary>
/// <param name="Mode">The graphics mode the map view draws in.</param>
/// <param name="From">The tile's or cliff type's id.</param>
/// <param name="To">The id of the one that takes its place.</param>
/// <param name="Cliffs">Whether both are cliff types.</param>
/// <param name="Swap">Whether the second becomes the first.</param>
/// <param name="Area">The corners to look at; null for all.</param>
public sealed record ReplaceTilesArgs(
    string Mode, string From, string To, bool Cliffs = false, bool Swap = false, CornerArea? Area = null);

/// <summary>What the whole terrain's heights, cliff levels or ground variations become.</summary>
/// <param name="Mode">The graphics mode the map view draws in.</param>
/// <param name="Levels">How many cliff levels everything moves up; down when negative.</param>
/// <param name="Height">The height every corner gets over its cliff level, in game units.</param>
/// <param name="Noise">How far each corner then moves up or down by chance, at most.</param>
/// <param name="Area">The corners to change; null for all.</param>
public sealed record WholeArgs(string Mode, int Levels = 0, float Height = 0, float Noise = 0, CornerArea? Area = null);

/// <summary>A new picture for the minimap.</summary>
/// <param name="Pixels">Its 256 rows of 256 pixels from the top, four bytes a pixel (red, green, blue, unused), as base64.</param>
public sealed record MinimapArgs(string Pixels);

/// <summary>A new size and playable area for the map.</summary>
/// <param name="Edit">The tiles added to each side and round the playable area.</param>
/// <param name="Mode">The graphics mode the map view draws in.</param>
public sealed record SetBoundsArgs(BoundsEdit Edit, string Mode);

/// <summary>A region to make or change in the Terrain Editor.</summary>
/// <param name="Number">The region's number, from 1; 0 for a new one.</param>
/// <param name="Left">Its left edge.</param>
/// <param name="Bottom">Its bottom edge.</param>
/// <param name="Right">Its right edge.</param>
/// <param name="Top">Its top edge.</param>
/// <param name="Name">Its name; null keeps it (a new one's own).</param>
/// <param name="Look">Its colour, weather and sound; null keeps them.</param>
public sealed record RegionArgs(
    int Number, float Left, float Bottom, float Right, float Top, string? Name = null, RegionLook? Look = null);

/// <summary>A camera to make or change in the Terrain Editor, in the game's terms.</summary>
/// <param name="Number">The camera's number, from 1; 0 for a new one.</param>
/// <param name="X">The x it looks at.</param>
/// <param name="Y">The y it looks at.</param>
/// <param name="Rotation">Which way it looks, in degrees counter-clockwise from east (90 looks north).</param>
/// <param name="AngleOfAttack">How it tilts, in degrees (304 looks 56 degrees down).</param>
/// <param name="Distance">How far it stands from what it looks at.</param>
/// <param name="Name">Its name; null keeps it (a new one's own).</param>
/// <param name="Lens">Its other values; null keeps them.</param>
public sealed record CameraArgs(
    int Number,
    float X,
    float Y,
    float Rotation,
    float AngleOfAttack,
    float Distance,
    string? Name = null,
    CameraLens? Lens = null);

/// <summary>A map's path.</summary>
/// <param name="Path">The map folder's or archive file's path.</param>
public sealed record PathArgs(string Path);

/// <summary>A shell to start.</summary>
/// <param name="Shell">The shell's id; one no longer on this PC, or "", runs the default.</param>
/// <param name="Columns">The terminal's width, in characters.</param>
/// <param name="Rows">The terminal's height, in lines.</param>
public sealed record TerminalStartArgs(string Shell, int Columns, int Rows);

/// <summary>What was typed in a shell.</summary>
/// <param name="Id">The shell's id.</param>
/// <param name="Text">The text.</param>
public sealed record TerminalWriteArgs(int Id, string Text);

/// <summary>A shell's new size.</summary>
/// <param name="Id">The shell's id.</param>
/// <param name="Columns">The terminal's width, in characters.</param>
/// <param name="Rows">The terminal's height, in lines.</param>
public sealed record TerminalResizeArgs(int Id, int Columns, int Rows);

/// <summary>A running shell.</summary>
/// <param name="Id">The shell's id.</param>
public sealed record TerminalIdArgs(int Id);

/// <summary>A file of the .moonwell folder to write.</summary>
/// <param name="File">Its place in the folder: <c>settings.json</c>, <c>hotkeys.json</c>, a theme or a schema.</param>
/// <param name="Text">Its new text.</param>
public sealed record WriteHomeArgs(string File, string Text);

/// <summary>A value for <c>state.json</c>.</summary>
/// <param name="Key">Its key.</param>
/// <param name="Value">The value, any JSON.</param>
public sealed record SetStateArgs(string Key, JsonElement Value);

/// <summary>The .moonwell folder, or a file in it, to open in the shell.</summary>
/// <param name="File">The file; left out or null for the folder.</param>
public sealed record OpenHomeArgs(string? File = null);
