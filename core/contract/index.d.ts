// Written by tools/MoonwellEditor.Contract of moonwell-editor-core from its C# types. Do not edit it.

/** Each subject's messages. On the wire a message is named by both: `objects.tree`. */
export type Bridge = {
  /** The game's standard data, loaded in the background from the Warcraft III folder. A map can be opened once it is there. */
  gameData: {
    commands: {
      choose: { args: Record<string, never>; answer: GameDataState };
      state: { args: Record<string, never>; answer: GameDataState };
    };
    tells: Record<never, never>;
    events: {
      changed: GameDataState;
    };
    files: Record<never, never>;
    errors: GameDataError | DialogError;
  };
  /** The game's and the open map's pictures and models, which the page loads by address. */
  assets: {
    commands: Record<never, never>;
    tells: Record<never, never>;
    events: Record<never, never>;
    files: {
      file: FileArgs;
      icon: IconArgs;
    };
    errors: never;
  };
  /** The open map itself: opening, saving, undo and redo. What is in the map belongs to the other subjects. */
  map: {
    commands: {
      ask: { args: AskArgs; answer: string | null };
      current: { args: Record<string, never>; answer: CurrentMap | null };
      open: { args: OpenArgs; answer: MapInfo };
      redo: { args: Record<string, never>; answer: boolean };
      reload: { args: ReloadArgs; answer: MapInfo };
      save: { args: Record<string, never>; answer: SaveReport };
      startup: { args: Record<string, never>; answer: string | null };
      undo: { args: Record<string, never>; answer: boolean };
    };
    tells: Record<never, never>;
    events: {
      changed: MapState;
    };
    files: Record<never, never>;
    errors: MapError | DialogError;
  };
  /** The open map's objects, of the seven kinds. */
  objects: {
    commands: {
      object: { args: ObjectArgs; answer: ObjectView };
      set: { args: SetArgs; answer: null };
      tree: { args: KindArgs; answer: TreeEntry[] };
    };
    tells: Record<never, never>;
    events: Record<never, never>;
    files: Record<never, never>;
    errors: ObjectsError;
  };
  /** The open map's terrain and the things placed on it, as the map view draws them. */
  terrain: {
    commands: {
      scene: { args: ViewArgs; answer: Scene };
      things: { args: ViewArgs; answer: PlacedThing[] };
    };
    tells: Record<never, never>;
    events: Record<never, never>;
    files: {
      ground: GroundArgs;
      pathing: Record<string, never>;
    };
    errors: never;
  };
};

/** Every code a message can be refused with. */
export type ErrorCode = MessageError | Bridge[keyof Bridge]["errors"];

/** What both sides know about the game's players. A player is given by a number from 0, for player 1. */
export declare const playerRules: {
  /** The colours of players 1 to 24, 0xRRGGBB, as the game's own maps have them on their minimaps and, within a step, its team colour pictures. */
  readonly colors: readonly number[];
  /** The colour of the players after those, the neutral ones. */
  readonly neutralColor: number;
  /** The player who owns the hostile creeps. */
  readonly neutralHostile: number;
  /** The player who owns the critters, shops and mines. */
  readonly neutralPassive: number;
};

/** What both sides know about objects. */
export declare const objectRules: {
  /** The kinds of object, in the order of World Editor's tabs. */
  readonly kinds: readonly Kind[];
};

/** How `/terrain/ground` lays its bytes out, for both sides. */
export declare const groundRules: {
  /** How far apart two corners of the ground are. */
  readonly tileSize: number;
  /** How many layers of texture each tile has room for. */
  readonly layers: number;
  /** The texture's and the piece's number of a layer that is not there. */
  readonly noLayer: number;
  /** The flag of a tile whose ground is drawn. Without it a cliff's model covers the tile, whose one layer, if any, is its blight. */
  readonly drawn: number;
  /** The flag of a tile outside the playable area or on the boundary, by its bottom left corner. */
  readonly outside: number;
  /** The flag of a tile that is a ramp's own ground. */
  readonly rampGround: number;
  /** The flag of a tile with water. */
  readonly wet: number;
  /** The flag of a tile whose water at the bottom left corner is deep enough for the shore's foam. Those of the bottom right, the top left and the top right corner follow, each twice the one before. A tile the game gives no foam has none. */
  readonly foam: number;
  /** How many quarters a tile's baked shadow has each way. */
  readonly quartersAcross: number;
};

/** What the bits of a cell in `/terrain/pathing` say, for both sides. */
export declare const pathingRules: {
  /** A cell's side. */
  readonly cellSize: number;
  /** Units cannot walk here. */
  readonly notWalkable: number;
  /** Units cannot fly here. */
  readonly notFlyable: number;
  /** Buildings cannot stand here. */
  readonly notBuildable: number;
  /** Ships cannot float here. */
  readonly notFloatable: number;
};

/** What `map.ask` takes. */
export type AskArgs = {
  /** True to ask for an archive, false for a folder. */
  archive: boolean;
};

/** What game file a field names. */
export type AssetKind = "icon" | "model" | "texture";

/** A camera, as the view draws and picks it. */
export type CameraMark = {
  /** Its name. */
  name: string;
  /** The name triggers use for it, `gg_cam_Intro`. */
  ref: string;
  /** The x it looks at. */
  x: number;
  /** The y it looks at. */
  y: number;
  /** Its height offset. */
  z: number;
  /** Its rotation in degrees. */
  rotation: number;
  /** Its angle of attack in degrees. */
  angleOfAttack: number;
  /** Its distance from what it looks at. */
  distance: number;
  /** Its field of view in degrees. */
  fieldOfView: number;
  /** Its roll in degrees. */
  roll: number;
  /** How far it sees. */
  farZ: number;
  /** How near it sees. */
  nearZ: number;
  /** Its pitch about itself, in degrees. */
  localPitch: number;
  /** Its yaw about itself, in degrees. */
  localYaw: number;
  /** Its roll about itself, in degrees. */
  localRoll: number;
};

/** One link of an object's chain. */
export type ChainLink = {
  /** What the link is called (`Unit`, `Paladin`). */
  name: string;
  /** The object's id, or "" for a link that is not an object (the kind, a hero, a building). */
  id: string;
};

/** A cliff or ramp model on a tile. */
export type CliffPiece = {
  /** The tile's column (its bottom-left corner's). */
  column: number;
  /** The tile's row. */
  row: number;
  /** The model's game path, `Doodads\Terrain\Cliffs\CliffsBAAA0.mdx`. */
  model: string;
  /** The cliff type's number in the map's list, which picks its texture. */
  cliffType: number;
  /** The height of the tile's lowest cliff level: `(level − 2) × 128`. */
  baseZ: number;
  /** How many tiles it lies over to the right: 2 for a ramp's side that climbs that way. */
  across: number;
  /** How many tiles it lies over upward. */
  up: number;
};

/** The open map and where it stands, for a page that was loaded again. */
export type CurrentMap = {
  /** The open map, as `map.open` gave it. */
  map: MapInfo;
  /** Where it stands. */
  state: MapState;
};

/** Why a message that asks the user for a path is refused. */
export type DialogError = "noDialogs";

/** The kind of value a field holds. */
export type FieldType = "int" | "float" | "bool" | "string" | "objectList" | "objectRef" | "choice";

/** One field of one object at one level, with its value. */
export type FieldView = {
  /** The field id (`uhpm`). */
  id: string;
  /** World Editor's English label. */
  label: string;
  /** The metadata's category (`stats`). */
  category: string;
  /** World Editor's sort key within the category. */
  sort: string;
  /** The kind of value. */
  type: FieldType;
  /** For a `choice` field, the key of its list of values; null for other types. */
  choice: string | null;
  /** For an `objectList` or `objectRef` field, what it holds; null for other types. */
  listOf: ListOf | null;
  /** The level (variation for a doodad), from 1, for a per-level field; 0 for any other field. */
  level: number;
  /** The value shown: the map's when it changes the field, else Base. A `TRIGSTR_n` text shows the strings file's text; a real number is written as `float.ToString("R", CultureInfo.InvariantCulture)` writes it. */
  value: string;
  /** The standard value: a standard object's own, a custom object's standard base's (never the map's change to the base). Empty when there is none. */
  base: string;
  /** True when the map has a modification of the field at this level. */
  changed: boolean;
  /** True when the field is kept in the skin file. */
  skin: boolean;
  /** What is wrong with the map's value by World Editor's limits (`Above World Editor's limit of 500000.`), several joined by a space; null when nothing is or the map does not change the field. */
  warning: string | null;
  /** The standard values per graphics mode when they differ; null when they do not. */
  modes: Partial<Record<GraphicsMode, string>> | null;
  /** What game file the field names; null for none. */
  asset: AssetKind | null;
  /** The metadata's type as written (`model`, `soundLabel`), which says how World Editor shows the field; null when not known. */
  meta: string | null;
  /** An ability's data field letter as a number (`DataA` is 1), which its tooltips name it by (`<AHbz,DataA1>`); 0 for any other field. */
  data: number;
  /** The most characters World Editor's box takes for the text (a tooltip's 2048, an extended tooltip's 8191); null for none. */
  maxLength: number | null;
};

/** What `/assets/file` takes: any file of the map or the game, which it gives as it is. */
export type FileArgs = {
  /** Its path as object data writes it (`units\human\Footman\Footman.mdl`). */
  path: string;
  /** The graphics mode it is shown in. */
  mode?: GraphicsMode;
  /** The letter of the tileset it is shown on, which has some files of its own; none for the plain file. */
  tileset?: string | null;
};

/** Why what needs the game's data is refused. */
export type GameDataError = "gameDataMissing" | "gameDataLoading" | "gameDataFailed";

/** Where the game's data stands. */
export type GameDataState = {
  /** The folder it is read from; null when none is chosen or found. */
  folder: string | null;
  /** True once it is there for what needs it. */
  loaded: boolean;
  /** Why it could not be loaded; null when it was, or while it loads. */
  error: string | null;
  /** Goes up with every change, so the page can drop a state older than the one it has. */
  version: number;
  /** The game's version once loaded (`3.0.1.24371`); null before. */
  game: string | null;
};

/** A graphics mode of the game, which has files and some values of its own. */
export type GraphicsMode = "sd" | "hd" | "de";

/** What `/terrain/ground` takes: a scene's ground, as long as it is one of the last few asked for. */
export type GroundArgs = {
  /** The scene's `ground`. */
  number: number;
};

/** A picture that lies on the ground, whatever its shape, with its middle under what it belongs to. */
export type GroundPicture = {
  /** The picture's path; outside Classic its `_diffuse` file, which has two more beside it, if there is one. */
  texture: string;
  /** How far it reaches each way from its middle. */
  half: number;
};

/** The map's HD water settings (World Editor's Map Options), which Reforged and Definitive Edition draw water by. */
export type HdWater = {
  /** How much of its own colour it has at the shore, 0 to 1. */
  minOpacity: number;
  /** How much in the deep, 0 to 1. */
  maxOpacity: number;
  /** How much of the sky it mirrors, 0 to 1. */
  reflectivity: number;
  /** How much light of its own it gives, 0 to 1. */
  emissivity: number;
  /** How deep it is where its edge ends, in parts of the depth the game counts by. */
  edgeSoftness: number;
  /** How strong its waves' slopes are, 0 to 1. */
  waves: number;
  /** How bright the sky it mirrors is, 0 to 1. */
  mirror: number;
  /** How far its waves lift its surface, in world units. */
  rise: number;
  /** Its colour instead of its picture's, 0xRRGGBB; null for the picture's. */
  color: number | null;
};

/** What `/assets/icon` takes: any texture, which it gives as PNG. */
export type IconArgs = {
  /** Its path as object data writes it (`ReplaceableTextures\CommandButtons\BTNFootman.blp`). */
  path: string;
  /** The graphics mode it is shown in. */
  mode?: GraphicsMode;
};

export type Kind = "unit" | "item" | "destructable" | "doodad" | "ability" | "buff" | "upgrade";

/** A kind of object. */
export type KindArgs = {
  /** The kind. */
  kind: Kind;
};

/** What an object list or reference holds. */
export type ListOf = "ability" | "unit" | "item" | "upgrade" | "buff" | "object";

/** How much of the map is played on, as `war3map.w3i` has it. */
export type MapBounds = {
  /** The playable area. */
  playable: MapRect;
  /** Where the camera's target keeps to. */
  camera: MapRect;
};

/** Why a message about the open map is refused. */
export type MapError = "noMap" | "unsaved" | "changedOnDisk" | "mapFile";

/** The map's fog, as its info has it. */
export type MapFog = {
  /** 0 linear, 1 exponential, 2 exponential squared, 3 by height, 4 and 5 the two exponential ones between the start and the end. */
  style: number;
  /** How far away it begins. */
  start: number;
  /** How far away it is at its thickest. */
  end: number;
  /** How dense it is, for the exponential styles. */
  density: number;
  /** Its colour, 0xRRGGBB. */
  color: number;
  /** The height the fog by height begins at; it thickens downwards. */
  heightStart: number;
  /** The height from which down it is at its thickest. */
  heightEnd: number;
  /** How far away the linear fog that the one by height has with it begins. */
  linearStart: number;
  /** How far away that one is at its thickest. */
  linearEnd: number;
  /** How thick the fog gets at most, 0 to 1; Classic does not go by it. */
  most: number;
};

/** The map that was opened or read again. */
export type MapInfo = {
  /** The map folder's name, or the archive's file name (`Arena.w3x`). */
  name: string;
  /** The map folder's or the archive file's full path. */
  path: string;
  /** True for an archive (`.w3x`, `.w3m`), false for a folder. */
  archive: boolean;
  /** The map's name from its info file (Scenario > Map Properties); null when it has none. */
  title: string | null;
  /** What was wrong with its files. */
  problems: string[];
};

/** A rectangle in the game's coordinates. */
export type MapRect = {
  /** Its left edge. */
  left: number;
  /** Its bottom edge. */
  bottom: number;
  /** Its right edge. */
  right: number;
  /** Its top edge. */
  top: number;
};

/** Where the open map stands. */
export type MapState = {
  /** True when there are edits that are not saved. */
  dirty: boolean;
  /** True when there is an edit to undo. */
  canUndo: boolean;
  /** True when there is an undone edit to make again. */
  canRedo: boolean;
  /** Each subject's part of the map, by the subject's name (`objects`). */
  parts: Record<string, PartState>;
};

/** What any message can fail with, whatever its subject. */
export type MessageError = "unknownMessage" | "badRequest" | "failed";

/** An object. */
export type ObjectArgs = {
  /** Its kind. */
  kind: Kind;
  /** Its id. */
  id: string;
};

/** One object with every field that applies to it, resolved against the map and the standard data. */
export type ObjectView = {
  /** The kind. */
  kind: Kind;
  /** The object's id. */
  id: string;
  /** For a custom object, the standard object it is based on; null for a standard object. */
  baseId: string | null;
  /** The name: the map's when it changes the name, else the standard one. */
  name: string;
  /** Where the object comes from, broadest first: the kind (`Unit`), for a hero or a building that type, the standard object, and for a custom object the object itself. A link that is not an object has the id "". */
  chain: ChainLink[];
  /** The number of levels (variations for a doodad): the map's level count when it changes it, else the standard one; 0 for kinds without levels. */
  levels: number;
  /** Why the object cannot be edited; null when it can. */
  readOnly: string | null;
  /** The fields, in the kind's field order; a per-level field once for each level. */
  fields: FieldView[];
};

/** Why a message about the map's objects is refused. */
export type ObjectsError = "noObject" | "noField" | "notNumber" | "badValue" | "badText" | "readOnly";

/** What `map.open` takes. */
export type OpenArgs = {
  /** The map: a folder, a Moonwell project's folder, or an archive file. */
  path: string;
  /** True to drop the open map's unsaved edits. */
  discard?: boolean;
};

/** Where one subject's part of the open map stands. */
export type PartState = {
  /** Goes up with every change to it, an undo's and a redo's too, and is never one a part had before, whatever map was open: a page that shows it reads it again when this is another one than it read. */
  version: number;
  /** How many of its things (objects) differ from the map as opened or last saved. */
  changes: number;
};

/** A thing placed on the map, as the view draws and picks it. */
export type PlacedThing = {
  /** Its number, from 1, in the order of the list: the doodad file's, then the unit file's. */
  number: number;
  /** What it is. */
  kind: ThingKind;
  /** Its type's id, `hfoo`. */
  typeId: string;
  /** Its type's name; its id when neither the map nor the game has such a type. */
  name: string;
  /** The name triggers use for it, `gg_unit_hfoo_0001`; null for a doodad and a start location. */
  ref: string | null;
  /** Where it stands. */
  x: number;
  /** Where it stands. */
  y: number;
  /** Where it stands: on the ground or, if it floats, on the water, plus a unit's fly height; a doodad or destructable at its file's z where its state says so. */
  z: number;
  /** Its facing in radians, counter-clockwise from east. */
  facing: number;
  /** Its scale along x. */
  scaleX: number;
  /** Its scale along y. */
  scaleY: number;
  /** Its scale along z. */
  scaleZ: number;
  /** Its model's path, as object data writes it; null for a marker (no such type, or one with no model). */
  model: string | null;
  /** The texture its model's replaceable texture takes (a tree's); null for none. */
  texture: string | null;
  /** The player whose colour its team colour takes, 0 for player 1; -1 for none. */
  player: number;
  /** The player who owns it, 0 for player 1; -1 for none. */
  owner: number;
  /** Its tint, 0xRRGGBB. */
  tint: number;
  /** Which of its model's shapes it is. */
  variation: number;
  /** A unit's or an item's shadow image in Classic; null for none (those of buildings, gates and trees are in the scene's ground). */
  shadow: UnitShadow | null;
  /** Whether it is a destructable placed dead, a tree's stump. */
  dead: boolean;
  /** How far it is turned about its own x, in radians: a doodad as its file says, a unit with the ground. */
  roll: number;
  /** How far it is turned about its own y, in radians: a doodad as its file says, a unit with the ground. */
  pitch: number;
  /** The words its animations have in their names beside `stand`, `upgrade first` for a keep; empty for a plain one. */
  animation: string;
  /** The picture a building lays on the ground under it; null for none. */
  under: GroundPicture | null;
};

/** A region, as the view draws and picks it. */
export type RegionMark = {
  /** Its name. */
  name: string;
  /** The name triggers use for it, `gg_rct_Spawn`. */
  ref: string;
  /** Its left edge. */
  left: number;
  /** Its bottom edge. */
  bottom: number;
  /** Its right edge. */
  right: number;
  /** Its top edge. */
  top: number;
  /** Its colour, 0xRRGGBB. */
  color: number;
  /** Its creation number, which a waygate names. */
  creation: number;
  /** Its weather effect's id, `RAhr`; empty for none. */
  weather: string;
  /** The name of its ambient sound, one of the map's sounds; empty for none. */
  sound: string;
};

/** What `map.reload` takes. */
export type ReloadArgs = {
  /** True to drop its unsaved edits. */
  discard?: boolean;
};

/** What a save did. */
export type SaveReport = {
  /** The files written, by name (`war3map.w3u`), in the order written; empty when none changed. */
  written: string[];
  /** The backup folder: for a folder map it holds the previous bytes of the files written, for an archive the whole previous archive (`<archive name>.bak`, so the game's map list does not show it). Empty when there is none: nothing was written, or only files a folder map did not have. */
  backup: string;
  /** What the user should know about a save that worked; empty for nothing. */
  note: string;
};

/** What the map view draws in a graphics mode, but for the placed things (`terrain.things`) and the ground's corners and tiles, which go as bytes. */
export type Scene = {
  /** The mode it is drawn in: the one asked for, or another when the map does not have that. */
  mode: GraphicsMode;
  /** The number `/terrain/ground` gives this scene's ground by. */
  ground: number;
  /** Corners a row; 0 when the map has no terrain. */
  columns: number;
  /** Rows of corners. */
  rows: number;
  /** The x of the first column. */
  left: number;
  /** The y of the first row. */
  bottom: number;
  /** The tileset's letter, `L`. */
  tileset: string;
  /** The ground textures, in the order the tiles' layers count them. */
  textures: TerrainTexture[];
  /** Each cliff type's texture, in the order the cliff pieces count them. */
  cliffTextures: string[];
  /** The cliff and ramp models. */
  cliffs: CliffPiece[];
  /** How the water looks. */
  water: WaterLook;
  /** The lights at noon. */
  lights: SceneLights;
  /** The regions. */
  regions: RegionMark[];
  /** The cameras. */
  cameras: CameraMark[];
  /** What of the map's files could not be read. */
  problems: string[];
  /** How much of the map is played on; null without its info. */
  bounds: MapBounds | null;
  /** The map's fog; null when it has none. */
  fog: MapFog | null;
  /** Whether what lies outside the playable area shows faintly in Reforged and Definitive Edition, as where the map's options have masked areas partially visible; else it is black there. */
  faintOutside: boolean;
};

/** One of the tileset's lights at noon. */
export type SceneLight = {
  /** The direction toward the light, a unit vector (x east, y north, z up). */
  toward: number[];
  /** The light's colour times its intensity: red, green and blue. */
  color: number[];
  /** The light's ambient intensity: in white in Classic, in its ambient colour in HD and Definitive Edition. */
  ambient: number[];
  /** How strongly the sky lights what the sun does not, in HD and Definitive Edition; 0 in Classic. */
  sky: number;
};

/** The tileset's lights at noon, as World Editor shows the map (its lighting set to Noon). */
export type SceneLights = {
  /** The terrain's light, for the ground and the cliffs. */
  terrain: SceneLight;
  /** The units' light, for every placed thing's model. */
  units: SceneLight;
  /** For HD and Definitive Edition, the environment map's path; empty in Classic, or without one. */
  sky: string;
  /** The one the water mirrors. */
  waterSky: string;
};

/** A field of an object and its new value. */
export type SetArgs = {
  /** The object's kind. */
  kind: Kind;
  /** The object's id. */
  id: string;
  /** The field's id. */
  field: string;
  /** The level, from 1, for a field of each level; 0 for any other. */
  level: number;
  /** The value, as the user typed it. */
  value: string;
};

/** The models the game lays along the water's shore, particle emitters all, and their picture. */
export type ShoreLook = {
  /** The model for a tile the shore runs straight through (`shoreSFile`). */
  straight: string;
  /** The model for a corner of water between land (`shoreICFile`). */
  inside: string;
  /** The model for a corner of land between water (`shoreOCFile`). */
  outside: string;
  /** The tileset's own picture for their particles, in its module of the game's files; empty for the one they name. */
  texture: string;
};

/** A ground texture: a sheet of 4 by 4 pieces, 8 by 4 when it has variations. */
export type TerrainTexture = {
  /** Its id in `TerrainArt\Terrain.slk`, `Ldrt`; `blight` for the blight. */
  tileId: string;
  /** Its game path, `TerrainArt\LordaeronSummer\Lords_Dirt.blp`. */
  path: string;
  /** Whether the sheet is twice as wide as it is high: 8 by 4 pieces, the right half variations. */
  extended: boolean;
};

/** What kind of thing is placed. */
export type ThingKind = "unit" | "item" | "startLocation" | "destructable" | "doodad";

/** One object in a kind's tree: a custom object of the map, or one of the game's standard objects. */
export type TreeEntry = {
  /** The object's id (`h000`, `hfoo`). */
  id: string;
  /** For a custom object, the standard object it is based on; null for a standard object. */
  baseId: string | null;
  /** The name: the map's when it changes the name, else the standard one. */
  name: string;
  /** World Editor's suffix (`(Evil)`), resolved like the name; empty when it has none. */
  suffix: string;
  /** Where the object sits in the tree, as World Editor names its folders: for a custom object `Custom`, then the folders a standard object with its values sits in (`["Custom", "Human", "Melee", "Units"]`); for a standard unit its race, `Melee` or `Campaign`, then `Units`, `Buildings`, `Heroes` or `Special`; for an item its class, for a destructable or a doodad its category, for an ability its race then `Units`, `Heroes` or `Items`, for a buff its race then `Buffs` or `Effects`, for an upgrade its race (see `Folders`). */
  path: string[];
  /** True when the map has a modification of the object. */
  changed: boolean;
  /** The path of its icon (its Art - Icon field: the map's when it changes it, else the standard one); empty for a kind without icons (destructables, doodads) or none. */
  icon: string;
  /** The icon in each graphics mode when it differs by mode; null when it does not. */
  iconModes: Partial<Record<GraphicsMode, string>> | null;
  /** True for a standard object World Editor does not show; it is in the Hidden folder. */
  hidden: boolean;
};

/** A unit's shadow image, the picture Classic lays flat on the ground under it (`ushu`, `ushx`, `ushy`, `ushw`, `ushh`, `ushr`). */
export type UnitShadow = {
  /** The picture's path, `ReplaceableTextures\Shadows\Shadow.blp`. */
  texture: string;
  /** How far right of the picture's left edge the unit stands. */
  x: number;
  /** How far up from the picture's bottom edge the unit stands. */
  y: number;
  /** The picture's width. */
  width: number;
  /** The picture's height. */
  height: number;
  /** Whether it lies on the water over the ground too, as an item's does not (seen in 3.0.1). */
  onWater: boolean;
};

/** How the map is to be shown. */
export type ViewArgs = {
  /** The graphics mode chosen. */
  mode: GraphicsMode;
};

/** How the tileset's water looks, from `TerrainArt\Water.slk`, and the map's own settings for it. */
export type WaterLook = {
  /** The water texture's path without its frame number: `ReplaceableTextures\Water\Water`, or that in the tileset's own module of the game's files, `_Tilesets/I.w3mod:ReplaceableTextures\Water\Water`. */
  texture: string;
  /** How many frames the texture has (`Water00` to `Water44`). */
  frames: number;
  /** The shallowest water's colour, 0xAARRGGBB. */
  shallowMin: number;
  /** The colour where shallow water ends, 0xAARRGGBB. */
  shallowMax: number;
  /** The colour where deep water begins, 0xAARRGGBB. */
  deepMin: number;
  /** The deepest water's colour, 0xAARRGGBB. */
  deepMax: number;
  /** How many of its frames it plays a second (`texRate`). */
  rate: number;
  /** The foam along its shore; null without the models' names. */
  shore: ShoreLook | null;
  /** Whether Classic lights it (`lighting`): not Felwood's, Dungeon's and Underground's, which keep their colours. */
  lit: boolean;
  /** How Reforged and Definitive Edition draw it; null for their defaults. */
  hd: HdWater | null;
  /** The map's water colour, which tints those four, 0xAARRGGBB; white without one. */
  tint: number;
};
