// Written by tools/MoonwellEditor.Contract from its C# types. Do not edit it.

/** Each subject's messages. On the wire a message is named by both: `objects.tree`. */
export type Bridge = {
  /** The user's settings, hotkeys and themes, and what the editor remembers. The page reads and edits the files' texts itself, as it keeps their comments. */
  settings: {
    commands: {
      files: { args: Record<string, never>; answer: SettingsFiles };
      forgetMap: { args: ForgetMapArgs; answer: null };
      keep: { args: KeepArgs; answer: null };
      keepInList: { args: KeepInListArgs; answer: null };
      recentMaps: { args: Record<string, never>; answer: RecentMap[] };
      show: { args: ShowArgs; answer: null };
      write: { args: WriteArgs; answer: FileText | null };
    };
    tells: Record<never, never>;
    events: {
      changed: SettingsChange;
    };
    files: Record<never, never>;
    errors: SettingsError;
  };
  /** The window the page shows in, whose title bar the page draws, and the program it is of. In a browser there is no window: its state is null, and the page asks nothing of it. */
  window: {
    commands: {
      about: { args: Record<string, never>; answer: About };
      close: { args: Record<string, never>; answer: null };
      closeNow: { args: Record<string, never>; answer: null };
      colors: { args: WindowColors; answer: null };
      hold: { args: Record<string, never>; answer: boolean };
      maximize: { args: Record<string, never>; answer: null };
      minimize: { args: Record<string, never>; answer: null };
      painted: { args: Record<string, never>; answer: null };
      scale: { args: ScaleArgs; answer: null };
      showLog: { args: Record<string, never>; answer: null };
      state: { args: Record<string, never>; answer: WindowState | null };
    };
    tells: {
      fault: PageFault;
    };
    events: {
      changed: WindowState;
      closing: Record<string, never>;
    };
    files: Record<never, never>;
    errors: WindowError;
  };
  /** Whether there is a newer version of the editor than this one. GitHub is asked for the latest release, once a day at most and unless the settings say no, and is told nothing of the user or the computer. Nothing is downloaded: the page says what there is, and where. */
  updates: {
    commands: {
      dismiss: { args: DismissVersionArgs; answer: null };
      look: { args: Record<string, never>; answer: NewVersion | null };
    };
    tells: Record<never, never>;
    events: {
      found: NewVersion;
    };
    files: Record<never, never>;
    errors: never;
  };
  /** The game's standard data, loaded in the background from the Warcraft III folder. A map can be opened once it is there. While another folder loads, the data in use stays, and for good when that folder has none. */
  gameData: {
    commands: {
      choices: { args: Record<string, never>; answer: Record<string, ChoiceList> };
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
    commands: {
      list: { args: ListArgs; answer: string[] };
    };
    tells: Record<never, never>;
    events: {
      changed: ChangedFiles;
    };
    files: {
      file: FileArgs;
      icon: IconArgs;
    };
    errors: never;
  };
  /** The open map itself: opening, saving, undo and redo. What is in the map belongs to the other subjects. A campaign can be open beside a map, each with its own edits and undo history. One of the two is in front: that is the open map (MapSubject.Current) to every other subject, and the other one waits as it is until it comes to the front (MapSubject.Show). */
  map: {
    commands: {
      ask: { args: AskArgs; answer: string | null };
      close: { args: CloseArgs; answer: null };
      current: { args: Record<string, never>; answer: CurrentMap | null };
      open: { args: OpenArgs; answer: MapInfo };
      redo: { args: Record<string, never>; answer: boolean };
      reload: { args: ReloadArgs; answer: MapInfo };
      save: { args: Record<string, never>; answer: SaveReport };
      saveAs: { args: SaveAsArgs; answer: SavedAs | null };
      show: { args: ShowMapArgs; answer: ShownMap };
      startup: { args: Record<string, never>; answer: string | null };
      undo: { args: Record<string, never>; answer: boolean };
    };
    tells: Record<never, never>;
    events: {
      changed: MapState;
      otherGame: OtherGame;
    };
    files: Record<never, never>;
    errors: MapError | DialogError | GameDataError;
  };
  /** Makes new maps and campaigns. It does nothing to the open map: the page opens a new one with `map.open`, as any other. */
  newMap: {
    commands: {
      askPieces: { args: AskPiecesArgs; answer: string[] | null };
      campaign: { args: NewCampaignArgs; answer: string | null };
      composite: { args: CompositeMapArgs; answer: CompositeMap | null };
      make: { args: NewMapArgs; answer: string | null };
      piece: { args: PieceArgs; answer: PieceMap };
      tilesets: { args: ViewArgs; answer: NewTileset[] };
    };
    tells: Record<never, never>;
    events: Record<never, never>;
    files: Record<never, never>;
    errors: NewMapError | TerrainError | DialogError | MapError | GameDataError | ObjectsError | ImportsError;
  };
  /** The open map's objects, of the seven kinds. */
  objects: {
    commands: {
      copy: { args: CopyArgs; answer: string };
      create: { args: CreateArgs; answer: string };
      delete: { args: ObjectArgs; answer: null };
      nextId: { args: ObjectArgs; answer: string };
      object: { args: ObjectArgs; answer: ObjectView };
      reset: { args: ObjectArgs; answer: number };
      set: { args: SetArgs; answer: null };
      tree: { args: KindArgs; answer: TreeEntry[] };
      usedBy: { args: ObjectArgs; answer: ObjectUser[] };
    };
    tells: Record<never, never>;
    events: Record<never, never>;
    files: Record<never, never>;
    errors: ObjectsError | MapError;
  };
  /** The open map's terrain and the things placed on it: how the map view draws them, and what the user does to them. */
  terrain: {
    commands: {
      arrange: { args: ArrangeArgs; answer: null };
      arrangeClip: { args: ArrangeClipArgs; answer: null };
      changes: { args: ChangesArgs; answer: TerrainChanges };
      clip: { args: ViewArgs; answer: ClipView | null };
      composite: { args: CompositeOpenMapArgs; answer: string[] };
      convertedTileset: { args: TilesetArgs; answer: TilesetPlan };
      copy: { args: CopyThingsArgs; answer: null };
      duplicate: { args: DuplicateArgs; answer: number[] };
      keepMinimap: { args: SetMinimapArgs; answer: null };
      lift: { args: LiftArgs; answer: null };
      lights: { args: HourArgs; answer: SceneLights };
      minimapIsOld: { args: Record<string, never>; answer: boolean };
      move: { args: MoveArgs; answer: null };
      moveCliffs: { args: MoveCliffsArgs; answer: number };
      palette: { args: ViewArgs; answer: Palette };
      paste: { args: PasteArgs; answer: number[] };
      piece: { args: Record<string, never>; answer: PieceMap };
      place: { args: PlaceArgs; answer: number[] };
      placeType: { args: PlaceTypeArgs; answer: PlaceType };
      players: { args: Record<string, never>; answer: PlacePlayer[] };
      properties: { args: ThingsArgs; answer: SharedProperties };
      remove: { args: ThingsArgs; answer: null };
      removeMarks: { args: MarksArgs; answer: null };
      removePosition: { args: RemovePositionArgs; answer: null };
      replaceThings: { args: ReplaceThingsArgs; answer: number };
      replaceTiles: { args: ReplaceTilesArgs; answer: number };
      resetHeights: { args: ResetHeightsArgs; answer: number };
      resetVariations: { args: AreaArgs; answer: number };
      resize: { args: ResizeArgs; answer: null };
      scene: { args: ViewArgs; answer: Scene };
      setBounds: { args: SetBoundsArgs; answer: null };
      setCamera: { args: SetCameraArgs; answer: number };
      setMinimap: { args: SetMinimapArgs; answer: null };
      setProperties: { args: SetPropertiesArgs; answer: null };
      setRegion: { args: SetRegionArgs; answer: number };
      setRegions: { args: SetRegionsArgs; answer: null };
      setTables: { args: MapTables; answer: null };
      setTileset: { args: TilesetPlan; answer: null };
      settle: { args: SettleArgs; answer: null };
      sounds: { args: Record<string, never>; answer: string[] };
      stroke: { args: StrokeArgs; answer: number[] };
      tables: { args: Record<string, never>; answer: MapTables };
      things: { args: ViewArgs; answer: ThingTable };
      tileset: { args: ViewArgs; answer: TilesetView };
      turn: { args: TurnArgs; answer: null };
      weathers: { args: Record<string, never>; answer: WeatherKind[] };
    };
    tells: Record<never, never>;
    events: Record<never, never>;
    files: {
      ground: DrawingArgs;
      pathing: Record<string, never>;
      things: DrawingArgs;
    };
    errors: TerrainError | MapError | GameDataError | ObjectsError | ImportsError;
  };
  /** The open map's settings: all that World Editor has in its Scenario menu, and its gameplay constants, interface and post processing. The size and the bounds of the map are the terrain's (`terrain.bounds`). */
  mapSettings: {
    commands: {
      addForce: { args: Record<string, never>; answer: null };
      movePlayers: { args: MovePlayersArgs; answer: null };
      players: { args: Record<string, never>; answer: PlayersView };
      removeForce: { args: RemoveForceArgs; answer: null };
      reset: { args: SheetArgs; answer: null };
      resetTechnology: { args: ResetTechnologyArgs; answer: null };
      set: { args: SetSheetArgs; answer: null };
      setForce: { args: SetForceArgs; answer: null };
      setPlayers: { args: SetPlayersArgs; answer: null };
      setPriorities: { args: SetPrioritiesArgs; answer: null };
      setTech: { args: SetTechArgs; answer: null };
      setUpgrades: { args: SetUpgradesArgs; answer: null };
      sheet: { args: SheetArgs; answer: SheetView };
      technology: { args: Record<string, never>; answer: TechnologyView };
      useForces: { args: UseForcesArgs; answer: null };
    };
    tells: Record<never, never>;
    events: Record<never, never>;
    files: Record<never, never>;
    errors: MapSettingsError | TerrainError | ObjectsError | MapError;
  };
  /** The open campaign: what World Editor has on the pages General and Loading Screen of its Campaign Editor. Its objects, constants, texts and other files are those subjects' of a map. */
  campaign: {
    commands: {
      addButton: { args: AddButtonArgs; answer: number };
      addMaps: { args: AddMapsArgs; answer: AddedImports | null };
      exportMap: { args: MapFileArgs; answer: boolean };
      moveButton: { args: MoveButtonArgs; answer: null };
      moveMap: { args: MoveMapArgs; answer: null };
      removeButton: { args: ButtonArgs; answer: null };
      removeMap: { args: CampaignMapArgs; answer: null };
      renameMap: { args: RenameMapArgs; answer: null };
      replaceMap: { args: MapFileArgs; answer: boolean };
      set: { args: SetCampaignArgs; answer: null };
      setButton: { args: SetButtonArgs; answer: null };
      view: { args: Record<string, never>; answer: CampaignView };
    };
    tells: Record<never, never>;
    events: Record<never, never>;
    files: Record<never, never>;
    errors: CampaignError | MapSettingsError | ObjectsError | ImportsError | MapError | DialogError;
  };
  /** The open map's own lights of the day and the night, which World Editor makes in its Light Editor. How they light the map at an hour is for the terrain to say (`terrain.lights`). */
  light: {
    commands: {
      addPoint: { args: AddLightPointArgs; answer: number };
      copy: { args: CopyLightArgs; answer: null };
      export: { args: ExportLightArgs; answer: string | null };
      holdValue: { args: HoldLightArgs; answer: null };
      import: { args: ImportLightArgs; answer: null };
      lights: { args: ShownLightsArgs; answer: LightsView };
      removePoint: { args: RemoveLightPointArgs; answer: null };
      setPoint: { args: SetLightPointArgs; answer: null };
      start: { args: StartLightArgs; answer: null };
      stock: { args: ShownLightsArgs; answer: StockLight[] };
      turn: { args: TurnLightArgs; answer: null };
    };
    tells: Record<never, never>;
    events: Record<never, never>;
    files: Record<never, never>;
    errors: LightError | MapError | DialogError;
  };
  /** The files that the open map has besides its own, which World Editor shows in its Asset Manager: bringing them in, moving, replacing and removing them, and writing them out. */
  imports: {
    commands: {
      add: { args: AddImportsArgs; answer: AddedImports };
      choose: { args: ChooseImportsArgs; answer: ChosenFile[] | null };
      export: { args: ExportImportsArgs; answer: ExportedImports | null };
      list: { args: Record<string, never>; answer: ImportsView };
      move: { args: MoveImportsArgs; answer: MovedImports };
      remove: { args: ImportPathsArgs; answer: null };
      upload: { args: UploadArgs; answer: number };
      uses: { args: ImportPathsArgs; answer: ImportUses[] };
    };
    tells: Record<never, never>;
    events: Record<never, never>;
    files: Record<never, never>;
    errors: ImportsError | MapError | DialogError;
  };
  /** The open map's sounds and music, and the game's and the map's files that can become one. */
  sounds: {
    commands: {
      add: { args: AddSoundsArgs; answer: number[] };
      file: { args: SoundFileArgs; answer: SoundFileView };
      game: { args: Record<string, never>; answer: GameSound[] };
      list: { args: Record<string, never>; answer: SoundsView };
      remove: { args: SoundNumbersArgs; answer: null };
      rename: { args: RenameSoundArgs; answer: null };
      reset: { args: SoundNumbersArgs; answer: null };
      set: { args: SetSoundsArgs; answer: null };
    };
    tells: Record<never, never>;
    events: Record<never, never>;
    files: Record<never, never>;
    errors: SoundError | MapError;
  };
  /** The open map's triggers. */
  triggers: {
    commands: {
      add: { args: AddItemArgs; answer: number };
      addFunction: { args: AddFunctionArgs; answer: string };
      addVariable: { args: AddVariableArgs; answer: number };
      cards: { args: CategoryArgs; answer: CardView[] };
      catalog: { args: Record<string, never>; answer: CatalogView };
      changeFunction: { args: ChangeFunctionArgs; answer: string };
      choices: { args: FunctionArgs; answer: ParameterChoices };
      copyFunction: { args: FunctionArgs; answer: null };
      delete: { args: ItemArgs; answer: null };
      deleteFunction: { args: FunctionArgs; answer: null };
      emptiedByDelete: { args: ItemArgs; answer: string[] };
      emptiedBySetVariable: { args: SetVariableArgs; answer: string[] };
      enableFunction: { args: EnableFunctionArgs; answer: null };
      fillFunction: { args: FillFunctionArgs; answer: null };
      meanings: { args: MeaningsArgs; answer: Meaning[] };
      move: { args: MoveItemArgs; answer: null };
      moveFunction: { args: MoveFunctionArgs; answer: null };
      pasteFunction: { args: PasteFunctionArgs; answer: string };
      rename: { args: RenameItemArgs; answer: null };
      setCode: { args: SetCodeArgs; answer: null };
      setHeader: { args: SetHeaderArgs; answer: null };
      setOptions: { args: SetOptionsArgs; answer: null };
      setParameter: { args: SetParameterArgs; answer: null };
      setPoint: { args: SetPointArgs; answer: null };
      setVariable: { args: SetVariableArgs; answer: null };
      tree: { args: Record<string, never>; answer: TriggerTree };
      trigger: { args: ItemArgs; answer: TriggerView };
      uses: { args: UsesArgs; answer: TriggerUses };
    };
    tells: Record<never, never>;
    events: Record<never, never>;
    files: Record<never, never>;
    errors: TriggersError | MapError | GameDataError;
  };
  /** The AIs of computer players, which World Editor makes in its AI Editor: those in the open map, and files outside it that are edited and saved with it. */
  ai: {
    commands: {
      addBuild: { args: AiBuildArgs; answer: null };
      addCondition: { args: AiConditionArgs; answer: null };
      addGroup: { args: AiGroupArgs; answer: null };
      addHarvest: { args: AiHarvestArgs; answer: null };
      addTarget: { args: AiTargetArgs; answer: null };
      addToMap: { args: AddAiArgs; answer: string };
      addUnit: { args: AiUnitArgs; answer: null };
      addWave: { args: AiWaveArgs; answer: null };
      choices: { args: AiParameterArgs; answer: ParameterChoices };
      close: { args: CloseAiArgs; answer: null };
      copy: { args: CopyAiArgs; answer: string | null };
      create: { args: NewAiArgs; answer: string };
      duplicate: { args: AiLinesArgs; answer: null };
      exportScript: { args: CopyAiArgs; answer: string | null };
      functions: { args: Record<string, never>; answer: FunctionEntry[] };
      list: { args: Record<string, never>; answer: AiEntryView[] };
      move: { args: MoveAiLinesArgs; answer: null };
      open: { args: OpenAiArgs; answer: string | null };
      remove: { args: AiLinesArgs; answer: null };
      removeFromMap: { args: AiArgs; answer: null };
      sameSkills: { args: SameAiSkillsArgs; answer: null };
      script: { args: AiScriptArgs; answer: AiScriptTextView };
      scripts: { args: Record<string, never>; answer: string[] };
      setAttack: { args: AiAttackArgs; answer: null };
      setBuild: { args: AiBuildArgs; answer: null };
      setChance: { args: AiChanceArgs; answer: null };
      setConditionName: { args: NameAiConditionArgs; answer: null };
      setFunction: { args: AiFunctionArgs; answer: null };
      setGroupName: { args: NameAiGroupArgs; answer: null };
      setHarvest: { args: AiHarvestArgs; answer: null };
      setHero: { args: AiHeroArgs; answer: null };
      setName: { args: NameAiArgs; answer: null };
      setOption: { args: AiOptionArgs; answer: null };
      setParameter: { args: SetAiParameterArgs; answer: null };
      setPath: { args: MoveAiArgs; answer: string };
      setRace: { args: AiRaceArgs; answer: null };
      setRole: { args: AiRoleArgs; answer: null };
      setScript: { args: SetAiScriptArgs; answer: null };
      setSkill: { args: AiSkillArgs; answer: null };
      setTarget: { args: AiTargetArgs; answer: null };
      setUnit: { args: AiUnitArgs; answer: null };
      setWave: { args: AiWaveArgs; answer: null };
      setWhen: { args: AiWhenArgs; answer: null };
      types: { args: AiTypesArgs; answer: AiTypes };
      view: { args: AiArgs; answer: AiView };
      writeScript: { args: AiArgs; answer: null };
    };
    tells: Record<never, never>;
    events: Record<never, never>;
    files: Record<never, never>;
    errors: AiError | ImportsError | MapError | DialogError | TriggersError | GameDataError;
  };
  /** The shells of the terminal (mdlsvensson, 2026-11-01). Their messages have a line of their own: what is typed must not wait for a slow save. */
  terminal: {
    commands: {
      closeAll: { args: Record<string, never>; answer: null };
      shells: { args: Record<string, never>; answer: TerminalShell[] };
      start: { args: StartShellArgs; answer: TerminalStarted };
    };
    tells: {
      close: CloseShellArgs;
      resize: TerminalSizeArgs;
      write: TypedArgs;
    };
    events: {
      exit: TerminalExit;
      output: TerminalOutput;
    };
    files: Record<never, never>;
    errors: TerminalError;
  };
  /** Plays the open map in the game. The game gets a copy, with the edits that are not saved, so the map itself is not written. A copy is an archive in a short path besides: the game opens no map that is a folder, nor one whose path is long. */
  play: {
    commands: {
      start: { args: Record<string, never>; answer: PlayStarted };
      state: { args: Record<string, never>; answer: PlayState };
      stop: { args: Record<string, never>; answer: null };
    };
    tells: Record<never, never>;
    events: {
      changed: PlayState;
    };
    files: Record<never, never>;
    errors: PlayError | MapError;
  };
};

/** Every code a message can be refused with. */
export type ErrorCode = MessageError | Bridge[keyof Bridge]["errors"];

/** What the page and the core both know of the files in the `.moonwell` folder. */
export declare const settingsRules: {
  /** The files the page may write, by their place in the folder: a name is letters, digits, spaces, dots, dashes and underscores, so it cannot leave its folder. It is a regular expression that means the same in C# and JavaScript. */
  readonly writable: string;
  /** In `settings.json`, the Warcraft III folder; missing or null for the install found. */
  readonly gameFolder: string;
  /** In `settings.json`, whether the last map opens at start. */
  readonly reopenLastMap: string;
  /** In `settings.json`, whether the editor asks GitHub for a newer version of itself. */
  readonly checkForUpdates: string;
  /** In `settings.json`, the graphics mode maps are shown in: `sd`, `hd` or `de`. */
  readonly graphicsMode: string;
  /** The graphics mode when none is chosen. */
  readonly defaultGraphicsMode: string;
  /** In `settings.json`, the size of the whole page in percent, one of SettingsRules.Scales. */
  readonly scale: string;
  /** The sizes the page can have, in percent. */
  readonly scales: readonly number[];
  /** The size it has when none is chosen. */
  readonly defaultScale: number;
  /** In `state.json`, the theme the page showed last, `{ id, scheme, vars }`. Its `vars` are the page's CSS variables, two of which the window takes at the next start. */
  readonly lastTheme: string;
  /** The variable of WindowColors.Gutter. */
  readonly gutterVariable: string;
  /** The variable of WindowColors.Border. */
  readonly borderVariable: string;
  /** The colours of the default theme, for the first start. */
  readonly defaultColors: WindowColors;
};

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

/** What both sides know of a new map: what World Editor's dialog starts with, and the edge round its playable area, which is the same for every size (3.0.1). */
export declare const newMapRules: {
  /** The tiles a new map has each way, until another size is picked. */
  readonly size: number;
  /** The letter of its tileset, until another is picked. */
  readonly tileset: string;
  /** Its cliff level, until another is picked. */
  readonly cliffLevel: number;
  /** The highest cliff level it can have; the lowest is 0. */
  readonly highestCliffLevel: number;
  /** The tiles left of its playable area. */
  readonly marginLeft: number;
  /** The tiles right of its playable area. */
  readonly marginRight: number;
  /** The tiles below its playable area. */
  readonly marginBottom: number;
  /** The tiles above its playable area. */
  readonly marginTop: number;
};

/** What both sides know of a map that is pieced together, besides a new map's margins (NewMapRules). */
export declare const compositeMapRules: {
  /** Over how many tiles heights are blended until the user says something else. */
  readonly blend: number;
  /** Over how many the user can choose to. 0 leaves both sides as they are. */
  readonly blends: readonly number[];
};

/** What both sides know about objects. */
export declare const objectRules: {
  /** The kinds of object, in the order of World Editor's tabs. */
  readonly kinds: readonly Kind[];
  /** The fields an object's name is in, in the order they are looked at: the first with a text is its name. A buff's name in the game is its tooltip. */
  readonly nameFields: Partial<Record<Kind, string[]>>;
  /** The most levels an object can be given, or variations for a doodad. World Editor has no such limit, but an answer has every field at every level, and of a map with more only so many show. The most seen in a map is 1000. */
  readonly mostLevels: number;
  /** The kinds of the objects that a list or a reference holds. */
  readonly listKinds: Partial<Record<ListOf, Kind[]>>;
  /** The kinds that share their ids: a map has its placed doodads and destructables in one list, with nothing but the id to tell which of the two one is. */
  readonly sharedIds: readonly Kind[];
  /** The ids a new object can have, as a regular expression that means the same in C# and JavaScript: four characters from `!` to `~`, none of them a comma, as the game splits a list of objects at it (mdlsvensson, 2026-10-29). */
  readonly id: string;
};

/** How the bytes of the ground are laid out, for both sides. */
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
  /** The ground here is blighted. */
  readonly blighted: number;
  /** Ships cannot float here. */
  readonly notFloatable: number;
  /** What both walks and swims cannot go here. */
  readonly notSwimmable: number;
  /** A cliff is here. No cell has this bit: it follows from the others (TypeLimits.Bars). */
  readonly cliff: number;
  /** Water is here, shallow or deep. No cell has this bit either. */
  readonly water: number;
};

/** What both sides know of the things placed on a map. */
export declare const thingRules: {
  /** The type a player's start location is of. */
  readonly startLocation: string;
  /** The type that stands for a unit picked by chance when the game starts. */
  readonly randomUnit: string;
  /** The type that stands for a building picked by chance when the game starts. */
  readonly randomBuilding: string;
  /** The type that stands for an item picked by chance when the game starts. */
  readonly randomItem: string;
  /** The gold mine's type. */
  readonly goldMine: string;
  /** World Editor's model for a type that neither the map nor the game has and for one without a model: a checkered box. It stands see-through over a thing whose own model shows nothing, too. */
  readonly unknownModel: string;
  /** The least a doodad's or destructable's scale can be, along each axis. */
  readonly leastScale: number;
  /** The most it can be. */
  readonly mostScale: number;
  /** How far apart the places are that a type with a pathing texture keeps to. */
  readonly grid: number;
  /** The facing a new thing has, in degrees counter-clockwise from east. */
  readonly facing: number;
  /** How many items a unit can carry. */
  readonly itemSlots: number;
};

/** What both sides know of the tools for the terrain. */
export declare const toolRules: {
  /** The largest brush's size; the smallest is 1. */
  readonly largestBrush: number;
  /** The most tiles a map lists: what a corner's six bits count in the terrain file's version 12, which a map that lists more than the 16 of version 11 is saved as (one of the install's maps lists 38). */
  readonly mostTiles: number;
  /** The most cliff types a map lists: a corner has four bits for them, and 15 there means none. */
  readonly mostCliffTypes: number;
  /** The least tiles a map has each way. */
  readonly leastSize: number;
  /** The most tiles a map has each way. */
  readonly mostSize: number;
  /** A map's size goes in steps of so many tiles. */
  readonly sizeStep: number;
  /** The least tiles the playable area has each way, so that the camera's bounds, up to eight tiles less, still hold some. */
  readonly leastPlayable: number;
  /** The pixels of the minimap's picture each way. */
  readonly minimapSize: number;
  /** The edges of a region lie on a grid so far apart. */
  readonly regionGrid: number;
};

/** What both sides know of a map's players and forces. */
export declare const mapPlayerRules: {
  /** How many players a map can have, and how many forces. */
  readonly most: number;
  /** How many characters World Editor takes for a player's name. */
  readonly nameLength: number;
};

/** What the values of a light can be, as World Editor's Light Editor has it (3.0.1). */
export declare const lightRules: {
  /** How many hours a day has. */
  readonly hoursInDay: number;
  /** The highest intensity, of all three kinds. The lowest is 0. */
  readonly mostIntensity: number;
};

/** What the page needs to know of imported files. */
export declare const importRules: {
  /** The folders that have a place of their own in a map. One that is imported goes there and not into another folder: its files come from a map, or are laid out for one. */
  readonly roots: readonly string[];
  /** The languages that a file can be for. */
  readonly locales: readonly string[];
};

/** What the values of a sound can be, as World Editor's Sound Editor has it (3.0.1). */
export declare const soundRules: {
  /** The most characters a name can have, without what the script puts in front of it. */
  readonly mostName: number;
  /** The loudest a sound can be. The quietest is 0. */
  readonly mostVolume: number;
  /** The highest rate a sound can fade at. The lowest is 0. */
  readonly mostFade: number;
  /** The lowest pitch. */
  readonly leastPitch: number;
  /** The highest pitch. */
  readonly mostPitch: number;
  /** The largest distance. The smallest is 0. */
  readonly mostDistance: number;
  /** How many channels there are, by their numbers from 0 on. */
  readonly channels: number;
  /** What a sound's file can be called. The game goes by what is in it, so one kind can stand under the name of another. */
  readonly extensions: readonly string[];
  /** The effects. */
  readonly effects: readonly string[];
};

/** What the page has to know of an AI's numbers and codes. */
export declare const aiRules: {
  /** How many heroes an AI has. */
  readonly heroes: number;
  /** The highest level a hero has a skill chosen for. */
  readonly heroLevels: number;
  /** The first hero trained, as a type to build or to attack with. */
  readonly firstHero: string;
  /** The second hero trained. */
  readonly secondHero: string;
  /** The third hero trained. */
  readonly thirdHero: string;
  /** The town of a line that is for any town. */
  readonly anyTown: number;
  /** The main town. The expansions follow it. */
  readonly mainTown: number;
  /** The town of the first mine in use. The next mines go down from it. */
  readonly firstMine: number;
  /** The highest number of an expansion or a mine. */
  readonly mostTowns: number;
  /** What the workers of a line are for all of them. */
  readonly allWorkers: number;
  /** What they are for all that are in no attack. */
  readonly workersNotAttacking: number;
  /** What a number of units is for all of them. */
  readonly allUnits: number;
  /** What the minimum forces are for the first hero alone. */
  readonly firstHeroOnly: number;
  /** What the condition of a line is when it always counts. */
  readonly always: number;
  /** What it is for a line with a condition of its own. */
  readonly ownCondition: number;
  /** The highest number that a quantity, a strength or a number of workers can be. */
  readonly mostUnits: number;
  /** The highest number of seconds that a delay can be. */
  readonly mostSeconds: number;
};

/** The program's version and the versions of what it runs on. */
export type About = {
  /** The program's. */
  version: string;
  /** Of .NET. */
  dotNet: string;
  /** Of the WebView2 that shows the page; null when it is not known. */
  browser: string | null;
  /** Whether faults are written down, in a folder that `window.showLog` opens. */
  hasLog: boolean;
};

/** What `ai.addToMap` takes: an AI goes into the map as it is now, with the script made of it, and gives the id it has there. */
export type AddAiArgs = {
  /** The AI. */
  id: string;
  /** Its path in the map; null for one named after its file. */
  path?: string | null;
  /** Whether it takes the place of files that are there, which is refused otherwise. */
  replace?: boolean;
};

/** What `campaign.addButton` takes. It gives the button's place. */
export type AddButtonArgs = {
  /** The map that the button opens; null for the first that no button opens yet. */
  map?: string | null;
};

/** A new function, with what the game fills in for it. */
export type AddFunctionArgs = {
  /** The trigger's id. */
  trigger: number;
  /** Where it goes. */
  place: FunctionPlace;
  /** What it is. */
  kind: FunctionKind;
  /** Its name. */
  name: string;
  /** What its parameters hold, in their order; null for one that the game fills in. */
  values?: (GivenValue | null)[] | null;
  /** The first condition of an If. */
  test?: GivenFunction | null;
};

/** What `imports.add` takes. All of it is one edit. */
export type AddImportsArgs = {
  /** The files. */
  files: NewImport[];
  /** Whether they take the place of imported files with the same paths; one that may not is left out. */
  replace?: boolean;
};

/** A new category, trigger, script or comment, which gets the first free name of its kind. */
export type AddItemArgs = {
  /** What it is. */
  kind: TriggerItemKind;
  /** The id of the category it goes into, after what is there. */
  parent: number;
};

/** What `light.addPoint` takes. It gives the point's number: that of the one there, when there is one at that hour. */
export type AddLightPointArgs = {
  /** When. The point has the value the line has then. */
  hour: number;
  /** Which light. */
  kind: LightKind;
  /** Which of its lamps, by its place. */
  lamp: number;
  /** Which of the lamp's values. */
  quality: LightQuality;
};

/** What `campaign.addMaps` takes. All of it is one edit. */
export type AddMapsArgs = {
  /** The maps' paths on the computer; null to ask the user, where there is a window. */
  files?: string[] | null;
};

/** What `sounds.add` takes. It gives the numbers of the new sounds, in the order of their paths. */
export type AddSoundsArgs = {
  /** Paths of the game's sounds, or of files the map has. */
  paths: string[];
  /** Whether they become music, which plays over all else and which the script has as a text. */
  music: boolean;
};

/** A new variable. */
export type AddVariableArgs = {
  /** The id of the category it goes into. */
  parent: number;
  /** What it is; null for a whole number with the first free name. */
  variable?: VariableInput | null;
};

/** What came of `imports.add`. */
export type AddedImports = {
  /** The paths of the files that the map has now. */
  added: string[];
  /** The files that were left out. */
  left: LeftImport[];
};

/** What a message about one AI takes. */
export type AiArgs = {
  /** The AI's id (AiEntryView.Id). */
  id: string;
};

/** What `ai.setAttack` takes; what is null stays. */
export type AiAttackArgs = {
  /** How many of the last waves come again. */
  repeatedWaves?: number | null;
  /** The id of the group it waits for, or AiRules.FirstHeroOnly. */
  minimumForces?: number | null;
  /** How many seconds pass before the first wave. */
  initialDelay?: number | null;
  /** The AI. */
  id: string;
};

/** What `ai.addBuild` and `ai.setBuild` take. */
export type AiBuildArgs = {
  /** The place of the line, or the one a new line gets. */
  index: number;
  /** What it is. */
  line: AiBuildLine;
  /** The AI. */
  id: string;
};

/** What an entry of the building list makes. */
export type AiBuildKind = "unit" | "upgrade" | "expansion";

/** What a line of the building list is. */
export type AiBuildLine = {
  /** What it makes. */
  kind: AiBuildKind;
  /** The type of the unit, the building or the upgrade, or a hero of AiRules; empty for an expansion. */
  code: string;
  /** Where, as the numbers of AiRules have it. */
  town: number;
};

/** Something to build, train or research. */
export type AiBuildView = {
  /** What it is. */
  line: AiBuildLine;
  /** How many there are to be of it by then, where it is: one more than the lines before it ask for. For an upgrade, its level. */
  count: number;
  /** When it counts. */
  when: AiWhenView;
};

/** What `ai.setChance` takes. The other orders share what is left of the 100 times as they did. */
export type AiChanceArgs = {
  /** Which order of its heroes, by its place. */
  order: number;
  /** How often of 100 times it comes. */
  chance: number;
  /** The AI. */
  id: string;
};

/** What `ai.addCondition` takes: a condition with a free name, and the game's own values. */
export type AiConditionArgs = {
  /** The place it gets. */
  index: number;
  /** The name of one of `ai.functions`, which it asks; empty to ask nothing yet. */
  name: string;
  /** The AI. */
  id: string;
};

/** A condition with a name. */
export type AiConditionView = {
  /** Its number, by which lines name it. */
  id: number;
  /** Its name. */
  name: string;
  /** What it asks; null when it asks nothing yet, and so always holds. */
  asks: FunctionView | null;
  /** How many lines have it. */
  uses: number;
};

/** An AI of the map or of a file outside it, as the list of them shows it. */
export type AiEntryView = {
  /** What it goes by: its path, in the map or on the disk. */
  id: string;
  /** Its name; empty when it cannot be read. */
  name: string;
  /** Its race. */
  race: AiRace;
  /** Whether it is in the map. */
  inMap: boolean;
  /** Whether it has edits that are not saved. */
  changed: boolean;
  /** Why it cannot be read or edited; null when it can. */
  problem: string | null;
};

/** Why a message about an AI is refused. */
export type AiError = "noAi" | "aiUnreadable" | "aiUnsaved" | "aiOpen" | "aiNotWritten" | "noScript" | "noLine" | "badAiValue";

/** What `ai.setFunction` takes: a condition asks something else, with the game's own values. */
export type AiFunctionArgs = {
  /** The list of conditions, or the list of a line that has one of its own. */
  place: AiPlace;
  /** The place of the condition or the line. */
  index: number;
  /** The name of one of `ai.functions`; empty to ask nothing. */
  name: string;
  /** The AI. */
  id: string;
};

/** What `ai.addGroup` takes: a group with nothing in it. */
export type AiGroupArgs = {
  /** The place it gets. */
  index: number;
  /** The AI. */
  id: string;
};

/** Units that attack together. */
export type AiGroupView = {
  /** Its number, by which waves name it. */
  id: number;
  /** Its name. */
  name: string;
  /** What is in it. */
  units: AiUnitView[];
  /** How many waves are its. */
  waves: number;
};

/** What `ai.addHarvest` and `ai.setHarvest` take. */
export type AiHarvestArgs = {
  /** The place of the line, or the one a new line gets. */
  index: number;
  /** What it is. */
  line: AiHarvestLine;
  /** The AI. */
  id: string;
};

/** What a line of the harvesting list is. */
export type AiHarvestLine = {
  /** What the workers harvest. */
  resource: AiResource;
  /** Where, as the numbers of AiRules have it. */
  town: number;
  /** How many, or AiRules.AllWorkers or AiRules.WorkersNotAttacking. */
  workers: number;
};

/** Workers at a town. */
export type AiHarvestView = {
  /** What they do. */
  line: AiHarvestLine;
  /** When it counts. */
  when: AiWhenView;
};

/** What `ai.setHero` takes. A hero that the AI has already changes places with the one that goes; any other gets its skills in turn. */
export type AiHeroArgs = {
  /** Which of its heroes, by its place. */
  hero: number;
  /** The type of it; empty for none. */
  code: string;
  /** The AI. */
  id: string;
};

/** A hero. */
export type AiHeroView = {
  /** Its type; empty for none. */
  code: string;
  /** The abilities it can learn, for the page to choose from; its ultimate comes last. */
  abilities: string[];
  /** What it learns at each level when it is the first hero trained, the second and the third. */
  skills: string[][];
};

/** What `ai.remove` and `ai.duplicate` take. The waves of a group go with it. Copies come after the last of the lines. */
export type AiLinesArgs = {
  /** The list. */
  place: AiPlace;
  /** The places of the lines, each once. */
  indexes: number[];
  /** The AI. */
  id: string;
};

/** The lists of an AI. */
export type AiList = "builds" | "harvests" | "targets" | "groups" | "units" | "waves" | "conditions";

/** What `ai.setOption` takes. */
export type AiOptionArgs = {
  /** What it does or does not do. */
  option: AiOptions;
  /** Whether it does. */
  on: boolean;
  /** The AI. */
  id: string;
};

/** What an AI does and does not do, by World Editor's names for it. */
export type AiOptions = "melee" | "targetHeroes" | "repairStructures" | "heroesFlee" | "unitsFlee" | "groupsFlee" | "haveNoMercy" | "ignoreInjured" | "takeItems" | "slowHarvesting" | "allowHomeChanges" | "smartArtillery" | "removeInjuries" | "setPlayerName" | "randomPaths" | "defendUsers" | "buyItems";

/** An order the heroes can be trained in. */
export type AiOrderView = {
  /** Which hero comes first, second and third, by their places in AiView.Heroes. */
  heroes: number[];
  /** How often it comes, of 100 times. */
  chance: number;
};

/** What `ai.choices` takes: a parameter of a condition. */
export type AiParameterArgs = {
  /** The list of conditions, or the list of a line that has one of its own. */
  place: AiPlace;
  /** The place of the condition or the line. */
  index: number;
  /** Where the parameter is in it. */
  path: string;
  /** The AI. */
  id: string;
};

/** A list of an AI. */
export type AiPlace = {
  /** Which one. */
  list: AiList;
  /** The place of the group whose units it has, for AiList.Units. */
  group?: number;
};

/** The race of an AI, by its number in the file. */
export type AiRace = "custom" | "human" | "orc" | "undead" | "nightElf";

/** What `ai.setRace` takes. The AI starts over from what a new one of the race has, but for its name, options and conditions. */
export type AiRaceArgs = {
  /** Its race. */
  race: AiRace;
  /** The AI. */
  id: string;
};

/** What workers harvest. */
export type AiResource = "gold" | "lumber";

/** What the workers and the buildings of an AI are for. */
export type AiRole = "goldWorker" | "lumberWorker" | "hall" | "mine";

/** What `ai.setRole` takes, for an AI of a custom race. */
export type AiRoleArgs = {
  /** Which of its workers or buildings. */
  role: AiRole;
  /** The type of it; empty for none. */
  code: string;
  /** The AI. */
  id: string;
};

/** What `ai.script` takes. */
export type AiScriptArgs = {
  /** The path of a script in the map, as `ai.scripts` lists those that no AI is beside. */
  path: string;
};

/** What the script of an AI is. */
export type AiScriptState = "none" | "made" | "old" | "other";

/** An AI script in the map that no AI is beside, as somebody wrote it. */
export type AiScriptTextView = {
  /** Its path in the map. */
  path: string;
  /** Its text, in JASS whatever the map's own script is in. */
  text: string;
  /** Why it cannot be edited; null when it can. */
  problem: string | null;
};

/** The script of an AI in the map, which a trigger starts. */
export type AiScriptView = {
  /** Its path in the map: that of the AI, but for the extension. */
  path: string;
  /** Whether it is the one made of the AI. */
  state: AiScriptState;
  /** Why the AI as it is now can have none; null when it can. */
  problem: string | null;
};

/** What `ai.setSkill` takes. */
export type AiSkillArgs = {
  /** Which of its heroes, by its place. */
  hero: number;
  /** Whether that is for when it is trained first (0), second or third. */
  place: number;
  /** The level, from 0. */
  level: number;
  /** The ability it learns; empty for none. */
  code: string;
  /** The AI. */
  id: string;
};

/** What `ai.addTarget` and `ai.setTarget` take. */
export type AiTargetArgs = {
  /** The place of the line, or the one a new line gets. */
  index: number;
  /** What it is. */
  line: AiTargetLine;
  /** The AI. */
  id: string;
};

/** What an AI can attack. */
export type AiTargetKind = "alliance" | "expansion" | "majorAssault" | "enemyExpansion" | "anyTown" | "creepCamp" | "purchaseZeppelin";

/** What a line of the target list is. */
export type AiTargetLine = {
  /** What it is. */
  kind: AiTargetKind;
  /** The least strength of a creep camp; 0 for any other target, as the next two. */
  from: number;
  /** The most. */
  to: number;
  /** Whether it can have flying creeps. */
  flyers: boolean;
};

/** Something to attack. */
export type AiTargetView = {
  /** What it is. */
  line: AiTargetLine;
  /** When it counts. */
  when: AiWhenView;
};

/** What an AI of a race would build, train, research and attack with, for the page to offer first, by the types' ids. */
export type AiTypes = {
  /** Its heroes. */
  heroes: string[];
  /** Its other units. */
  units: string[];
  /** Its buildings. */
  buildings: string[];
  /** Its upgrades. */
  upgrades: string[];
};

/** What `ai.types` takes. */
export type AiTypesArgs = {
  /** The race of an AI. */
  race: AiRace;
};

/** What `ai.addUnit` and `ai.setUnit` take. */
export type AiUnitArgs = {
  /** The place of the group. */
  group: number;
  /** The place of the line in it, or the one a new line gets. */
  index: number;
  /** What it is. */
  line: AiUnitLine;
  /** The AI. */
  id: string;
};

/** What a line of a group is. */
export type AiUnitLine = {
  /** The type of the units, or a hero of AiRules. */
  code: string;
  /** How many there have to be. AiRules.AllUnits for all there are; Max then says how many of them stay at home, or is AiRules.AllUnits too. */
  min: number;
  /** How many there can be, or AiRules.AllUnits. */
  max: number;
};

/** Some units of a group. */
export type AiUnitView = {
  /** Which, and how many. */
  line: AiUnitLine;
  /** When they count. */
  when: AiWhenView;
};

/** An AI. */
export type AiView = {
  /** What the list of them shows of it. */
  entry: AiEntryView;
  /** Its script; null for an AI outside the map. */
  script: AiScriptView | null;
  /** What it does; an option that is not here it does not. */
  options: AiOptions[];
  /** The type that harvests gold; empty for none. */
  goldWorker: string;
  /** The type that harvests lumber. */
  lumberWorker: string;
  /** The type of a town hall, which an expansion is. */
  hall: string;
  /** The type on a gold mine that an expansion needs; the town hall for a race without. */
  mine: string;
  /** The conditions that its lines can name. */
  conditions: AiConditionView[];
  /** Its heroes, AiRules.Heroes of them. */
  heroes: AiHeroView[];
  /** In which orders they can be trained, and how often each comes. */
  orders: AiOrderView[];
  /** What it builds, trains and researches; what comes first matters most. */
  builds: AiBuildView[];
  /** What its workers harvest; what comes first matters most. */
  harvests: AiHarvestView[];
  /** What it attacks: the first there is. */
  targets: AiTargetView[];
  /** The groups that attack. */
  groups: AiGroupView[];
  /** The attacks, in order. */
  waves: AiWaveView[];
  /** How many of the last waves come again after the last one. */
  repeatedWaves: number;
  /** What has to be there before it attacks: the id of a group, or AiRules.FirstHeroOnly. */
  minimumForces: number;
  /** How many seconds pass before the first wave. */
  initialDelay: number;
  /** The names of the custom objects that only the AI knows, by their ids. */
  names: Record<string, string>;
};

/** What `ai.addWave` and `ai.setWave` take. */
export type AiWaveArgs = {
  /** The place of the wave, or the one a new wave gets. */
  index: number;
  /** What it is. */
  line: AiWaveLine;
  /** The AI. */
  id: string;
};

/** What a wave is. */
export type AiWaveLine = {
  /** The number of the group that attacks. */
  group: number;
  /** How many seconds pass before the next one. */
  delay: number;
};

/** An attack. */
export type AiWaveView = {
  /** Who, and what comes after. */
  line: AiWaveLine;
  /** Whether it comes again after the last one. */
  repeated: boolean;
};

/** What `ai.setWhen` takes. */
export type AiWhenArgs = {
  /** The list. */
  place: AiPlace;
  /** The place of the line in it. */
  index: number;
  /** The id of a condition with a name, AiRules.Always, or AiRules.OwnCondition: that one first asks what the line's condition asked before. */
  condition: number;
  /** The AI. */
  id: string;
};

/** When a line counts. */
export type AiWhenView = {
  /** The id of a condition with a name, or AiRules.Always or AiRules.OwnCondition. */
  condition: number;
  /** What the line's own condition asks; null when it asks nothing yet, and for any other. */
  asks: FunctionView | null;
};

/** Some of the map's corners, or all. */
export type AreaArgs = {
  /** Which; null for the whole map. */
  area?: CornerArea | null;
};

/** Things to turn or mirror about their middle. */
export type ArrangeArgs = {
  /** Their numbers. */
  numbers: number[];
  /** How. */
  how: Arrangement;
  /** Whether they may come to stand in others; else that is refused. */
  overlap?: boolean;
};

/** How to turn or mirror what was copied. */
export type ArrangeClipArgs = {
  /** How. */
  how: Arrangement;
};

/** How several things, or what was copied, are turned or mirrored about their middle. */
export type Arrangement = "left" | "right" | "mirrorX" | "mirrorY";

/** What `map.ask` takes. */
export type AskArgs = {
  /** What to ask for. */
  kind: MapKind;
};

/** Which maps to ask the user for. */
export type AskPiecesArgs = {
  /** True for a map that is a folder, false for archives. */
  folder?: boolean;
};

/** What game file a field names. */
export type AssetKind = "icon" | "model" | "texture";

/** A block of a function that holds others: the actions an If does. */
export type BlockView = {
  /** Its number. */
  branch: number;
  /** Its title (Then - Actions). */
  title: string;
  /** What it holds: conditions or actions. */
  kind: FunctionKind;
  /** The functions in it. */
  functions: FunctionView[];
};

/** The room a thing takes up, where World Editor puts nothing else that takes some: a building's, doodad's or destructable's pathing texture, or the circle of a unit or an item. In the 466 maps of the install (3.0.1, counted 2026-12-25 and 2026-12-30), but for what their makers put into each other on purpose, no two textures share a cell, no two circles on the ground and no two in the air are nearer than they reach, no circle on the ground has a cell of a texture in the square around it where nothing walks, and none in the air one of a doodad where nothing flies. Start locations and bridges stand anywhere. */
export type Body = {
  /** How far the circle reaches; 0 for a thing with a texture. */
  radius: number;
  /** Whether it is a unit that flies, over all but the others that do and doodads that nothing flies over. */
  air: boolean;
  /** The texture's cells of 32 from left to right, as it lies in its file; 0 for a circle. */
  across: number;
  /** Its cells from bottom to top. */
  up: number;
  /** A digit for each cell, row by row from the bottom left: 2 where nothing walks, 4 where nothing flies and 6 for both, 1 where only nothing is built, 0 for none of it. */
  cells: string;
};

/** A ground brush. */
export type Brush = {
  /** Its outline. */
  shape: BrushShape;
  /** 1 to 8, as World Editor's: 2 × size − 1 corners across. */
  size: number;
  /** How strong a raise, a lower or noise is: 1 for World Editor's, 2 for twice as strong. */
  strength: number;
};

/** A brush's outline. */
export type BrushShape = "circle" | "square" | "worldEditorCircle";

/** A button of the campaign. */
export type ButtonArgs = {
  /** Its place, from 0. */
  button: number;
};

/** A button of the campaign's screen, which opens a map. */
export type ButtonView = {
  /** The line above its title. */
  chapter: string;
  /** Its title. */
  title: string;
  /** The name of the map; empty for none. */
  map: string;
  /** Whether it is there from the start. A map's triggers can show any other later on. */
  visible: boolean;
  /** Whether it shows as a cinematic. */
  cinematic: boolean;
  /** Whether the campaign does not have the map, so that the button does nothing. */
  missing: boolean;
};

/** A camera, as the view draws and picks it. */
export type CameraMark = {
  /** Its number, which it keeps as long as the map is open. */
  number: number;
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

/** Why a message about a campaign is refused, besides for what an imported file is refused for. */
export type CampaignError = "noCampaign" | "noCampaignMap" | "noButton" | "notMap" | "mapIsOpen";

/** A map of the campaign. */
export type CampaignMapArgs = {
  /** Its name there. */
  map: string;
};

/** A map of the campaign. */
export type CampaignMapView = {
  /** Its name in the campaign. */
  name: string;
  /** What `map.open` takes for it, once the campaign is saved with it. */
  path: string;
  /** Its size in bytes; null when the campaign only lists it. */
  size: number | null;
  /** How many buttons open it. Without any, only another map can. */
  buttons: number;
};

/** The open campaign as the page shows it. */
export type CampaignView = {
  /** Why none of it can be edited; null when it can. */
  readOnly: string | null;
  /** Its texts and its picture, each a field as an object has them, without levels. */
  general: FieldView[];
  /** The screen that its buttons are on, likewise. What counts for nothing as it is is left out, such as the color of a fog that is off. */
  screen: FieldView[];
  /** The lists that these are chosen from, by the keys of the fields. */
  choices: Record<string, ChoiceList>;
  /** What else there is to know, which nobody can change. */
  facts: Fact[];
  /** Its buttons, in the order the players see them. */
  buttons: ButtonView[];
  /** Its maps, in their order. */
  maps: CampaignMapView[];
};

/** What is right in a category: one of its items, with all that it is. */
export type CardView = {
  /** The item's id. */
  id: number;
  /** What it is. */
  kind: TriggerItemKind;
  /** Its name. */
  name: string;
  /** A trigger, script or comment; null for the other kinds. */
  trigger: TriggerView | null;
  /** A variable; null for the other kinds. */
  variable: VariableView | null;
  /** How many items a category has in it, at any depth; 0 for the other kinds. */
  count: number;
};

/** What the page shows of the game's functions. */
export type CatalogView = {
  /** The categories. */
  categories: FunctionCategory[];
  /** The events, conditions and actions, each kind by their full titles. */
  functions: FunctionEntry[];
  /** The types a variable can have, in the order of World Editor's dialog. */
  variableTypes: VariableType[];
};

/** A category, whose cards are on one grid. */
export type CategoryArgs = {
  /** Its id; the map's own for what is in no category. */
  category: number;
};

/** One link of an object's chain. */
export type ChainLink = {
  /** What the link is called (`Unit`, `Paladin`). */
  name: string;
  /** The object's id, or "" for a link that is not an object (the kind, a hero, a building). */
  id: string;
};

/** A type of unit or item, and how likely it is. */
export type Chance = {
  /** The type's id; one that stands for an item of a level (`YkI1`) is picked further. Empty for none. */
  id: string;
  /** Its chance, in percent. */
  percent: number;
};

/** Another function in the place of one, with what the game fills in for it. What was in the old one goes. */
export type ChangeFunctionArgs = {
  /** The trigger's id. */
  trigger: number;
  /** The old one. */
  path: string;
  /** The new one's name. */
  name: string;
  /** What its parameters hold, in their order; null for one that the game fills in. */
  values?: (GivenValue | null)[] | null;
  /** The first condition of an If. */
  test?: GivenFunction | null;
};

/** Files of the open map that came, went or have something else in them, as after an import: what the page made of them is not right any more. It is told before `map.changed`. */
export type ChangedFiles = {
  /** Their paths as object data write them. */
  paths: string[];
};

/** What the page has drawn. */
export type ChangesArgs = {
  /** The number of the last change it has, from `terrain.scene` or `terrain.changes`. */
  since: number;
  /** The graphics mode chosen. */
  mode: GraphicsMode;
};

/** One of the things a parameter can be set to. */
export type Choice = {
  /** What the map's file then has. */
  value: string;
  /** Its name. */
  text: string;
};

/** One value of a ChoiceList. */
export type ChoiceEntry = {
  /** How the data and the object file spell it: `normal`, or for bits the flag's own value (`1`, `2`, `4`), which a field's number adds up. */
  value: string;
  /** World Editor's English label (`Normal`), or the value when the tables have none. */
  label: string;
  /** The other spellings the game's data uses for the value (`aliv` for `alive`); empty when none. */
  alternates: string[];
  /** The heading the value is listed under (a building's shadow under Buildings); null for none. */
  group: string | null;
  /** True for a bit World Editor does not list but the game's standard data uses (Extra Versions' 4): the editor does not offer or show it, and keeps it in a value that holds it (mdlsvensson, 2026-10-28). */
  hidden: boolean;
};

/** The values World Editor offers for one metadata type (`attackType`, `targetList`). */
export type ChoiceList = {
  /** True when a field holds any of the values (a comma list or bits), false for one. */
  flags: boolean;
  /** How an object file stores a field of the type: a whole number or text. */
  store: FieldStore;
  /** The values, in World Editor's order. */
  entries: ChoiceEntry[];
};

/** What `imports.choose` takes: what to look for on the computer. Nothing is imported yet. */
export type ChooseImportsArgs = {
  /** Whether to ask for a folder with all that is in it, else for files. */
  folder: boolean;
  /** The folder of the map the files go to (`war3mapImported`); empty for none. */
  into: string;
  /** The files and folders; null to ask the user, where there is a window. */
  paths?: string[] | null;
  /** What the files can be (`.wav`), when only some kinds are of use. Others are left out. */
  extensions?: string[] | null;
};

/** A file on the computer that can be imported. */
export type ChosenFile = {
  /** Its full path. */
  source: string;
  /** The path it gets in the map. */
  path: string;
};

/** A type of cliff. */
export type CliffKind = {
  /** Its id, `CLdi`. */
  id: string;
  /** Its name, from World Editor's strings. */
  name: string;
  /** Its texture's path, for a picture of it. */
  texture: string;
  /** The tile that the ground beside it shows, which a map with it lists too. */
  groundTile: string;
  /** The graphics modes that have its texture. */
  modes: GraphicsMode[];
};

/** The cliff and ramp models on some of the map's tiles, in place of those that were there. */
export type CliffPatch = {
  /** The first tile's column. */
  left: number;
  /** The first tile's row. */
  bottom: number;
  /** The last tile's column. */
  right: number;
  /** The last tile's row. */
  top: number;
  /** The models, each by its first tile. */
  pieces: CliffPiece[];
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

/** What was copied, for the page to show where a paste would put it. */
export type ClipView = {
  /** Columns of corners; 0 without ground. */
  columns: number;
  /** Rows of corners; 0 without ground. */
  rows: number;
  /** The things, about the copy's middle at 0, 0 and on a ground of height 0. */
  things: PlacedThing[];
};

/** What `ai.close` takes. */
export type CloseAiArgs = {
  /** The AI, which is in a file outside the map. */
  id: string;
  /** Whether edits that are not saved are dropped, which undo brings back. */
  discard?: boolean;
};

/** What `map.close` takes. */
export type CloseArgs = {
  /** True to drop its unsaved edits. */
  discard?: boolean;
};

/** What `terminal.close` takes. */
export type CloseShellArgs = {
  /** The shell that runs. */
  id: number;
};

/** The map that was pieced together. */
export type CompositeMap = {
  /** Its path. */
  path: string;
  /** What the user should know: what of the pieces is not in it as it was. */
  notes: string[];
};

/** A new map whose terrain is pieced together from others'. */
export type CompositeMapArgs = {
  /** The pieces. Where two overlap the later one shows. */
  pieces: MapPiece[];
  /** The letter of its tileset, which gives it its water and its light. It lists the tiles of all the pieces. */
  tileset: string;
  /** Whether the doodads and destructables come along. */
  doodads?: boolean;
  /** Over how many tiles on either side of a seam the heights go from one piece's to the other's. */
  blend?: number;
  /** Whether its script is Lua, else JASS. */
  lua?: boolean;
  /** Where its archive goes, with or without `.w3x`; null to ask the user in a dialog of the system's. */
  path?: string | null;
};

/** The terrain of other maps that makes the open one a composite map. */
export type CompositeOpenMapArgs = {
  /** The pieces. Each lies over the open map, and over those before it. */
  pieces: MapPiece[];
  /** Where the left edge of the open map's playable area is among them. */
  left: number;
  /** Where its bottom edge is. */
  bottom: number;
  /** Whether the doodads and destructables come along. */
  doodads?: boolean;
  /** Over how many tiles on either side of a seam the heights go from one piece's to the other's. */
  blend?: number;
};

/** What `ai.copy` and `ai.exportScript` take. The first saves an AI as it is now in another file, opens that and gives its id; the other gives the path of the script it wrote. One for the map's own folder goes into the map, as an edit, and has its path there. Both give null when the user picks no file. */
export type CopyAiArgs = {
  /** The AI. */
  id: string;
  /** The file it goes to; null to ask the user, where there is a window. */
  path?: string | null;
};

/** A new custom object that is a copy of another object. */
export type CopyArgs = {
  /** Its kind. */
  kind: Kind;
  /** The object to copy, custom or standard. */
  from: string;
  /** Its id; null for the next free one. */
  id: string | null;
};

/** What `light.copy` takes: the light that the other one becomes the same as. */
export type CopyLightArgs = {
  /** Which light. */
  from: LightKind;
};

/** What to copy. */
export type CopyThingsArgs = {
  /** The things, by their numbers. A start location is left out: a player has one. */
  numbers: number[];
  /** The piece of the ground; null for none. */
  area?: CornerArea | null;
};

/** A rectangle of corners, both ends in it. */
export type CornerArea = {
  /** The first corner's column. */
  left: number;
  /** The first corner's row. */
  bottom: number;
  /** The last corner's column. */
  right: number;
  /** The last corner's row. */
  top: number;
};

/** A new custom object. */
export type CreateArgs = {
  /** Its kind. */
  kind: Kind;
  /** The standard object it is based on. */
  baseId: string;
  /** Its id; null for the next free one. */
  id: string | null;
};

/** The open map and where it stands, for a page that was loaded again. */
export type CurrentMap = {
  /** The open map, as `map.open` gave it. */
  map: MapInfo;
  /** Where it stands. */
  state: MapState;
  /** What is open beside it; null for nothing, and where only the one is asked for. */
  beside: CurrentMap | null;
};

/** Why a message that asks the user for a path is refused. */
export type DialogError = "noDialogs";

/** What `updates.dismiss` takes. */
export type DismissVersionArgs = {
  /** The version that the user wants to hear no more of; a newer one is told of again. */
  version: string;
};

/** What `/terrain/ground` and `/terrain/things` take: a scene, as long as it is one of the last few asked for. The things are what `terrain.things` answers. */
export type DrawingArgs = {
  /** The scene's `ground`. */
  number: number;
};

/** A set of what a thing drops: the game drops one item of each. */
export type DropSet = {
  /** The items and their chances. */
  items: Chance[];
};

/** Things to have twice. */
export type DuplicateArgs = {
  /** Their numbers. A start location is left out: a player has one. */
  numbers: number[];
  /** How far from it the copy of each goes, in game units; one that would go off the map stops at its edge. */
  x?: number;
  /** The same to the north. */
  y?: number;
  /** The same up, for doodads and destructables, which then keep that height whatever the ground does. */
  z?: number;
  /** Whether the copies may stand in others; else that is refused, but for one that goes nowhere. */
  overlap?: boolean;
};

/** Whether a function counts. */
export type EnableFunctionArgs = {
  /** The trigger's id. */
  trigger: number;
  /** The function. */
  path: string;
  /** False to switch it off. */
  enabled: boolean;
};

/** What `imports.export` takes. One file goes to a file, and several to a folder, where they keep their paths in the map. */
export type ExportImportsArgs = {
  /** The files' paths in the map. */
  paths: string[];
  /** The file that one is written to, over one that is there. Null to ask the user, where there is a window. */
  file?: string | null;
  /** The folder that several go to, or one that keeps its path. A file that is there already stays. */
  folder?: string | null;
};

/** What `light.export` takes. */
export type ExportLightArgs = {
  /** Which light, the tileset's when the map has none of its own. */
  kind: LightKind;
  /** The graphics mode the map shows in. */
  mode: GraphicsMode;
  /** Where to, `.mdl` or `.mdx`; null to ask the user, where there is a window. */
  path?: string | null;
};

/** What came of `imports.export`. */
export type ExportedImports = {
  /** The file or the folder written to. */
  path: string;
  /** The files that were not written. */
  left: LeftImport[];
};

/** Something to know of the map. */
export type Fact = {
  /** What it is. */
  label: string;
  /** What it is in this map. */
  value: string;
};

/** How an object file stores a field's value. */
export type FieldStore = "int" | "real" | "unreal" | "string";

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
  /** The key of its list of values (`gameData.choices`): a `choice` field's, or that of a text World Editor offers a list for; null for none. */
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
  /** What is wrong with the map's value by World Editor's limits (`Above World Editor's limit of 500000.`), or that an object has more levels than show, several joined by a space; null when nothing is or the map does not change the field. */
  warning: string | null;
  /** The standard values per graphics mode when they differ; null when they do not. */
  modes: Partial<Record<GraphicsMode, ModeValue>> | null;
  /** What game file the field names; null for none. */
  asset: AssetKind | null;
  /** The metadata's type as written (`model`, `soundLabel`), which says how World Editor shows the field; null when not known. */
  meta: string | null;
  /** An ability's data field letter as a number (`DataA` is 1), which its tooltips name it by (`<AHbz,DataA1>`); 0 for any other field. */
  data: number;
  /** The most characters World Editor's box takes for the text (a tooltip's 2048, an extended tooltip's 8191); null for none. */
  maxLength: number | null;
  /** How World Editor shows the file that Value is: by the standard objects that have it ("Paladin, Admiral Proudmoore, ..."); null when no object does, or the field holds no file. */
  fileNames: string | null;
  /** The same for Base. */
  baseFileNames: string | null;
};

/** What `/assets/file` takes: any file of the map or the game, which it gives as it is. */
export type FileArgs = {
  /** Its path as object data writes it (`units\human\Footman\Footman.mdl`). */
  path: string;
  /** The graphics mode it is shown in. */
  mode?: GraphicsMode;
  /** The letter of the tileset it is shown on, which has some files of its own; none for the plain file. */
  tileset?: string | null;
  /** Leaves out the images of a DDS that are longer than this either way, so that the rest is there soon: its header stays as it is. */
  side?: number | null;
  /** Whether it is the map's file of exactly that path, and all of it, whatever the graphics mode shows in its place. */
  exact?: boolean;
};

/** What a file has in it. */
export type FileText = {
  /** Its text; null when there is no file. */
  text: string | null;
};

/** One place in the open map that names a file. */
export type FileUse = {
  /** What names it. */
  user: FileUser;
  /** The path as it is there. */
  file: string;
  /** What names it, for the user: an object's or a trigger's name, or another file's path. */
  name: string;
  /** Where in that, for the user; empty when there is no more to say. */
  field: string;
  /** An object's kind. */
  kind: Kind | null;
  /** An object's id, or the number of a trigger, a variable or a sound. */
  id: string | null;
  /** Whether what names the file follows it to another path (IMapPart.FollowFiles). A text that the user wrote, and a file that no part edits, stay as they are. */
  follows: boolean;
};

/** What names a file by its path. */
export type FileUser = "object" | "trigger" | "variable" | "script" | "sound" | "light" | "screen" | "file";

/** What some parameters of a function hold now. */
export type FillFunctionArgs = {
  /** The trigger's id. */
  trigger: number;
  /** The function. */
  path: string;
  /** What its parameters hold, in their order; null for one that stays as it is. */
  values: (GivenValue | null)[];
};

/** Which things stand on the water over the ground. */
export type Floating = "never" | "always" | "whereShipsGo";

/** How a unit stands on ground that is not level. */
export type Footing = {
  /** How far from its middle the ground counts, to the east, west, north and south. */
  reach: number;
  /** Whether it stands on the highest of those four points and the middle, and not on the middle. */
  highest: boolean;
  /** How far it leans with the ground to the front and the back at the most, in radians. */
  mostPitch: number;
  /** The same to its sides. */
  mostRoll: number;
};

/** What `settings.forgetMap` takes. */
export type ForgetMapArgs = {
  /** The map's path, as `settings.recentMaps` gave it. */
  path: string;
};

/** A function or a parameter of a trigger. */
export type FunctionArgs = {
  /** The trigger's id. */
  trigger: number;
  /** Where it is in the trigger. */
  path: string;
};

/** A category of functions. */
export type FunctionCategory = {
  /** Its key in the game's file (`TC_UNIT`). */
  key: string;
  /** Its name. */
  title: string;
  /** Its icon's path in the game. */
  icon: string;
  /** False when World Editor leaves its name out of a function's title. */
  shown: boolean;
};

/** A function that a parameter can be set to. */
export type FunctionChoice = {
  /** Its name in the map's file. */
  value: string;
  /** Its title after its category's. */
  text: string;
  /** Its sentence, with the names of its parameters: `Owner of [Unit]`. */
  reads: string;
  /** Whether it gives nothing here, as none of the trigger's events tells what it asks. */
  empty: boolean;
};

/** A function a trigger can have. */
export type FunctionEntry = {
  /** Its name. */
  name: string;
  /** What it is. */
  kind: FunctionKind;
  /** Its category's key; empty for none. */
  category: string;
  /** Its title after its category's: Unit - Create Units Facing Angle. */
  title: string;
  /** Its sentence. */
  sentence: SentencePart[];
  /** World Editor's hint; empty for none. */
  hint: string;
  /** Its place among those of its kind that are used most, from 0; null for any other. */
  often: number | null;
};

/** What a function of a trigger is. */
export type FunctionKind = "event" | "condition" | "action" | "call";

/** Where a function goes in a trigger. */
export type FunctionPlace = {
  /** The path of the function whose block it goes in; null for the trigger's own list. */
  parent?: string | null;
  /** The block's number; not looked at for the trigger's own list. */
  branch?: number;
  /** The path of the function there that it goes before; null for the last. */
  before?: string | null;
};

/** A function in a trigger. */
export type FunctionView = {
  /** Its number, which it keeps as long as the map is open: through edits, moves and undo. One that is changed for another is new. */
  id: number;
  /** What the messages about it call it, by its number: it is the same wherever edits and undo put the function. */
  path: string;
  /** Its name in the game's list. */
  name: string;
  /** What it is. */
  kind: FunctionKind;
  /** Its name in World Editor's lists. */
  title: string;
  /** Its category's key; empty for none. */
  category: string;
  /** False when it is switched off. */
  enabled: boolean;
  /** Its sentence. */
  sentence: TextPart[];
  /** Its blocks, for a function that holds others. */
  blocks: BlockView[];
};

/** Why what needs the game's data is refused. */
export type GameDataError = "gameDataMissing" | "gameDataLoading" | "gameDataFailed";

/** Where the game's data stands. */
export type GameDataState = {
  /** The folder it is read from; null when none is chosen or found. */
  folder: string | null;
  /** True once it is there for what needs it. */
  loaded: boolean;
  /** Another folder that was asked for while the data of Folder is there, which stays in use until that one has loaded. Null for none, and once it has. */
  next: string | null;
  /** Why the folder asked for last could not be loaded; null when it was, or while it loads. */
  error: string | null;
  /** Goes up with every change, so the page can drop a state older than the one it has. */
  version: number;
  /** The game's version once loaded (`3.0.1.24371`); null before. */
  game: string | null;
};

/** One of the game's own sound files. */
export type GameSound = {
  /** Its path, as World Editor writes it into a map. */
  path: string;
  /** The row of the game's sound tables it is played by, whose values it has; empty for none. */
  label: string;
  /** Whether it is music. */
  music: boolean;
};

/** A function with what its parameters are to hold. */
export type GivenFunction = {
  /** Its name. */
  name: string;
  /** What they hold, in their order; null for one that has the game's own value. */
  values: (GivenValue | null)[];
};

/** What a parameter is to hold, with what is in it. */
export type GivenValue = {
  /** What it holds. */
  kind: ParameterKind;
  /** The key of a named value, the name of a variable or function, or what was typed. */
  value: string;
  /** What the parameters of a function hold, in their order, each null for the game's own value; or the index of an array. Null for all as the game has them. */
  inside: (GivenValue | null)[] | null;
};

/** A graphics mode of the game, which has files and some values of its own. */
export type GraphicsMode = "sd" | "hd" | "de";

/** A picture that lies on the ground, whatever its shape, with its middle under what it belongs to. */
export type GroundPicture = {
  /** The picture's path; outside Classic its `_diffuse` file, which has two more beside it, if there is one. */
  texture: string;
  /** How far it reaches each way from its middle. */
  half: number;
};

/** A tile the ground can have. */
export type GroundTile = {
  /** Its id, `Ldrt`. */
  id: string;
  /** Its name, `Dirt`. */
  name: string;
  /** Its texture's path, for a picture of it. */
  texture: string;
  /** Whether the map lists it; one that it does not joins its list when it is painted. */
  inMap: boolean;
  /** The graphics modes that have its texture. */
  modes: GraphicsMode[];
  /** Whether a building can stand on it. */
  buildable: boolean;
};

/** What a ground brush does to the corners under it. */
export type GroundTool = "paint" | "raise" | "lower" | "plateau" | "smooth" | "roughen" | "noise" | "blight" | "blightRemove" | "boundary" | "boundaryRemove" | "cliffUpTwo" | "cliffUp" | "cliffDown" | "cliffDownTwo" | "cliffLevel" | "ramp" | "shallowWater" | "deepWater";

/** A line of a random group: what its positions are when it is picked. */
export type GroupLine = {
  /** Its chance, in percent. */
  percent: number;
  /** The type at each position; empty for none. */
  ids: string[];
};

/** What a position of a random group holds. */
export type GroupPosition = "unit" | "building" | "item";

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

/** An ability a placed unit has another way than its type does. */
export type HeldAbility = {
  /** The ability's id. */
  id: string;
  /** Whether its autocast is on. */
  autocast: boolean;
  /** Its level, for a hero's; 0 for one the hero has not learnt. */
  level: number;
};

/** An item a placed unit carries. */
export type HeldItem = {
  /** Its slot, from 0. */
  slot: number;
  /** The item's type. */
  id: string;
};

/** What `light.holdValue` takes: a value that is the same all day from now on. */
export type HoldLightArgs = {
  /** The hour whose value it has. */
  hour: number;
  /** Which light. */
  kind: LightKind;
  /** Which of its lamps, by its place. */
  lamp: number;
  /** Which of the lamp's values. */
  quality: LightQuality;
};

/** When the map is to be shown. */
export type HourArgs = {
  /** The graphics mode chosen. */
  mode: GraphicsMode;
  /** The hour of the game's day, 0 to 24. */
  hour: number;
};

/** What `/assets/icon` takes: any texture, which it gives as PNG. */
export type IconArgs = {
  /** Its path as object data writes it (`ReplaceableTextures\CommandButtons\BTNFootman.blp`). */
  path: string;
  /** The graphics mode it is shown in. */
  mode?: GraphicsMode;
  /** Whether it is the map's file of exactly that path, whatever the graphics mode shows in its place. */
  exact?: boolean;
};

/** What an imported file is, by its extension. */
export type ImportKind = "model" | "picture" | "sound" | "aiScript" | "aiData" | "text" | "preload" | "other";

/** What `light.import` takes. */
export type ImportLightArgs = {
  /** Which light becomes what the file has. */
  kind: LightKind;
  /** The file; null to ask the user, where there is a window. */
  path?: string | null;
};

/** The graphics modes the game shows an imported file in. */
export type ImportMode = "any" | "hd" | "de";

/** Imported files, by their paths in the map. */
export type ImportPathsArgs = {
  /** The paths. */
  paths: string[];
};

/** What names an imported file. */
export type ImportUses = {
  /** The file's path in the map. */
  path: string;
  /** What names it. */
  uses: FileUse[];
  /** Whether the game has a file of the same path, which this one takes the place of in the map. */
  ofGame: boolean;
};

/** A file that the map has besides its own. */
export type ImportedFile = {
  /** Its whole path in the map, which tells it from the others. */
  path: string;
  /** The path that object data name it by: the whole one without the folders for a mode, teenagers and a language. */
  name: string;
  /** The graphics mode it is for. */
  mode: ImportMode;
  /** Whether it is for the game's version for teenagers. */
  teen: boolean;
  /** The language it is for (`deDE`); empty for all. */
  locale: string;
  /** What it is. */
  kind: ImportKind;
  /** Its size in bytes; null when the map lists it and does not have it. */
  size: number | null;
};

/** Why a message about the map's imported files is refused. */
export type ImportsError = "listFile" | "badPath" | "pathTaken" | "noFile" | "disk";

/** The files the map has besides its own. */
export type ImportsView = {
  /** The files, sorted by their paths. */
  files: ImportedFile[];
  /** Why they cannot be edited, for the user; null when they can. */
  problem: string | null;
  /** The folder World Editor puts an imported file in, unless the user says otherwise. */
  folder: string;
};

/** An item of the tree. */
export type ItemArgs = {
  /** Its id. */
  id: number;
};

/** One of the map's item tables, which placed things can drop from. */
export type ItemTable = {
  /** Its number, which a thing's properties name. */
  number: number;
  /** Its name. */
  name: string;
  /** Its sets: the game drops one item of each. */
  sets: DropSet[];
};

/** What `settings.keep` takes, to remember for the next start. */
export type KeepArgs = {
  /** The key in `state.json`. */
  key: string;
  /** Its new value. */
  value: unknown;
  /** The keys to a value within that one, which is the one to change then; null for none. What else is there stays as it is in the file, where another editor may have changed it. */
  within?: string[] | null;
};

/** What `settings.keepInList` takes, to change one item of a list of texts and leave the others as the file has them. */
export type KeepInListArgs = {
  /** The key in `state.json`. */
  key: string;
  /** The keys to a list within that value; null when the value is the list. */
  within?: string[] | null;
  /** The text to take out; null for none. */
  remove?: string | null;
  /** The text to put in its place, or at the end when none is taken out, unless the list has it; null for none. */
  add?: string | null;
};

export type Kind = "unit" | "item" | "destructable" | "doodad" | "ability" | "buff" | "upgrade";

/** A kind of object. */
export type KindArgs = {
  /** The kind. */
  kind: Kind;
};

/** One lamp of a light. */
export type LampView = {
  /** Its name in the model, which is not always one for people: `Unit_Light|world_axis_pivot|Main_Key_Light`. */
  name: string;
  /** Its values, one of each LightQuality. */
  values: LightTimeline[];
};

/** A file that something was not done with. */
export type LeftImport = {
  /** Its path in the map. */
  path: string;
  /** Whether that is because the map has a file there already. */
  taken: boolean;
  /** Why, for the user. */
  reason: string;
};

/** Doodads and destructables to move up or down, which then keep that height whatever the ground does. */
export type LiftArgs = {
  /** Their numbers; units and items among them are left as they are. */
  numbers: number[];
  /** How far up, in game units; down when negative. */
  by: number;
};

/** Why a message about the map's lights is refused. */
export type LightError = "lightFile" | "noStock" | "off" | "noPoint" | "firstPoint" | "notALight" | "notExported";

/** What a day and night light lights. */
export type LightKind = "terrain" | "units";

/** A point of a value's line over the day. */
export type LightPoint = {
  /** Its hour, 0 to 24. */
  hour: number;
  /** The value then. */
  value: number[];
};

/** The values of a light that change over the day. */
export type LightQuality = "color" | "intensity" | "ambientColor" | "ambientIntensity" | "shadowIntensity" | "direction";

/** A value of a lamp over the day. Its numbers are red, green and blue from 0 to 1 for a colour, one number for a strength, and for the direction where the lamp stands in the sky seen from above: east and north from the middle, which is straight up, with the horizon 1 away (LightNumbers). */
export type LightTimeline = {
  /** Which it is. */
  quality: LightQuality;
  /** Its points by their hours, from midnight on. One alone is the value all day. */
  points: LightPoint[];
  /** The value at every quarter of an hour, the last one's midnight too, when it does not go straight from point to point; else null. */
  line: number[][] | null;
};

/** A light of a map. */
export type LightView = {
  /** Whether it is the map's own; else it is the tileset's, which cannot be changed. */
  own: boolean;
  /** Why the map's own cannot be shown or changed; empty when it can. */
  problem: string;
  /** What it is made of: one lamp, but for some of Reforged's, which have another for the edges. */
  lamps: LampView[];
};

/** The lights of a map: one for the ground and one for all that stands on it. */
export type LightsView = {
  /** The terrain's. */
  terrain: LightView;
  /** The units'. */
  units: LightView;
};

/** The game's files to pick from for a field. */
export type ListArgs = {
  /** What the field names. */
  kind: AssetKind;
  /** The graphics mode, as some have files of their own. */
  mode: GraphicsMode;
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

/** What a click on the map gives a parameter. */
export type MapClick = {
  /** What is clicked. */
  what: MapPick;
  /** The value, whose innermost one has an empty text: the thing's name in the script goes there, or for a typed value the id of its type. Null for a point of the ground (`setPoint`). */
  value: GivenValue | null;
  /** What it says, with `{name}` for what the thing is called. */
  text: string;
};

/** Why a message about the open map is refused. */
export type MapError = "noMap" | "unsaved" | "changedOnDisk" | "mapFile" | "placeTaken" | "outsideChanged" | "outsideFile" | "openBeside";

/** What `campaign.replaceMap` and `campaign.exportMap` take. They give whether the user chose a file. */
export type MapFileArgs = {
  /** The map's name in the campaign. */
  map: string;
  /** The file on the computer; null to ask the user, where there is a window. */
  file?: string | null;
};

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

/** One force. */
export type MapForce = {
  /** The name. */
  name: string;
  /** The numbers of the map's players in it. */
  players: number[];
  /** What they share. */
  shares: MapForceShare[];
};

/** What the forces of a map share among their players. */
export type MapForceShare = "allied" | "alliedVictory" | "vision" | "control" | "advancedControl";

/** The map that was opened or read again. What an edit can change of it is in MapState. */
export type MapInfo = {
  /** The map folder's name, or the archive's file name (`Arena.w3x`). */
  name: string;
  /** The map folder's or the archive file's full path. */
  path: string;
  /** True for an archive (`.w3x`, `.w3m`), false for a folder. */
  archive: boolean;
  /** True for a Frozen Throne map, false for a Reign of Chaos one; null when its info file does not say. */
  expansion: boolean | null;
  /** What was wrong with its files. */
  problems: string[];
  /** Whether it is a campaign (`.w3n`) and no map. */
  isCampaign: boolean;
  /** The path of the campaign that the map is in; null for a map of its own. */
  campaign: string | null;
};

/** What the user is asked for. */
export type MapKind = "folder" | "archive" | "campaign";

/** What a map's scripts are in. */
export type MapLanguage = "jass" | "lua";

/** The map's game data option, World Editor's Data Set and Data Version, and the tables the game reads under it (seen in the game, 2026-10-18). */
export type MapOptions = {
  /** World Editor's name for the data set: Default, Custom or Melee. */
  dataSet: string;
  /** World Editor's name for the data version: Reign of Chaos, Frozen Throne or Forsaken Kingdom. */
  dataVersion: string;
  /** The tables the game takes the standard values from: `base`, `custom_v0`, `custom_v1` or `melee_v0`. */
  values: string;
  /** The tables that decide which standard objects exist, named the same way. */
  objects: string;
};

/** What the user can point at on the map to fill a parameter. */
export type MapPick = "unit" | "item" | "destructable" | "region" | "camera" | "point";

/** A part of a map's terrain, and where it goes among the others of a new map. */
export type MapPiece = {
  /** The map's path. */
  path: string;
  /** Which part of the map, by its corners, before it is mirrored and turned. */
  part: CornerArea;
  /** Where the part's left edge goes, in tiles from any point that is the same for all pieces. */
  left: number;
  /** Where its bottom edge goes. */
  bottom: number;
  /** How many quarters it is turned counter-clockwise, 0 to 3, once it is mirrored. */
  turns?: number;
  /** Whether east and west change places. */
  mirrored?: boolean;
  /** How many cliff levels it goes up, its water with it; down when negative. */
  levels?: number;
  /** Whether the map's own files that it is shown with come along. Without them a doodad that needs one stays behind too. What holds for one piece of a map holds for all. */
  imports?: boolean;
};

/** One player. */
export type MapPlayer = {
  /** The number, from 0. */
  number: number;
  /** The name. One that the map has not has the name it would get. */
  name: string;
  /** Who plays it; none for one that the map has not. */
  controller: MapPlayerController;
  /** The race. */
  race: MapPlayerRace;
  /** Whether it always starts at its own start location. */
  fixedStart: boolean;
  /** What its interface looks like. */
  skin: MapPlayerSkin;
};

/** Who plays for a player. */
export type MapPlayerController = "none" | "user" | "computer" | "neutral" | "rescuable";

/** A player's race. */
export type MapPlayerRace = "selectable" | "human" | "orc" | "undead" | "nightElf";

/** The race that a player's interface looks like. */
export type MapPlayerSkin = "selected" | "human" | "orc" | "undead" | "nightElf" | "forsaken";

/** A point of the map, in the game's coordinates. */
export type MapPoint = {
  /** How far east. */
  x: number;
  /** How far north. */
  y: number;
};

/** How much a player is to start near another one, or far from an enemy, where the game places them. */
export type MapPriority = "none" | "low" | "high";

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

/** Why a message about the map's settings is refused, besides for what a value of an object is refused for. */
export type MapSettingsError = "noSetting" | "mapSettingsFile" | "ownScript";

/** Where the open map stands. */
export type MapState = {
  /** True when there are edits that are not saved. */
  dirty: boolean;
  /** True when there is an edit to undo. */
  canUndo: boolean;
  /** True when there is an undone edit to make again. */
  canRedo: boolean;
  /** The map's name from its info file (Scenario > Map Description); null when it has none. */
  title: string | null;
  /** Its game data option; null when its info file does not say. */
  options: MapOptions | null;
  /** Each subject's part of the map, by the subject's name (`objects`). */
  parts: Record<string, PartState>;
};

/** What the map has to pick from by chance, in `war3map.w3i`. */
export type MapTables = {
  /** Its item tables. */
  items: ItemTable[];
  /** Its random groups. */
  groups: RandomGroup[];
};

/** Regions and cameras. */
export type MarksArgs = {
  /** The regions' numbers. */
  regions: number[];
  /** The cameras' numbers. */
  cameras: number[];
};

/** What a line that the user types can mean: a new function, or other values for one that is there. */
export type Meaning = {
  /** What the function is. */
  kind: FunctionKind;
  /** Its name. */
  name: string;
  /** Its title. */
  title: string;
  /** Its category's key; empty for none. */
  category: string;
  /** Its sentence with those values; that of the condition when it is an If that asks one. */
  sentence: MeaningPart[];
  /** What its parameters hold, in their order; null for one that the line says nothing of. */
  values: (GivenValue | null)[];
  /** The first condition of an If; null for none. */
  test: GivenFunction | null;
  /** The words that mean nothing in it. */
  unused: string[];
  /** Whether it changes the function that is there; else it is a new one. */
  changes: boolean;
};

/** A piece of what a line means. */
export type MeaningPart = {
  /** The text shown. */
  text: string;
  /** Whether the line says it; false for a value that it says nothing of, and null for the function's own words. */
  said: boolean | null;
};

/** A line that the user types for a trigger. */
export type MeaningsArgs = {
  /** The trigger's id. */
  trigger: number;
  /** Where a new function goes. */
  place: FunctionPlace;
  /** What it is; null for an event, a condition or an action, which goes last in the trigger's list of its kind. */
  kind: FunctionKind | null;
  /** The line. */
  line: string;
  /** The function that the line changes; null for a new one. */
  changes?: string | null;
  /** Things on the map that the line names, by their names in the script. */
  pointed?: Choice[] | null;
};

/** What any message can fail with, whatever its subject. */
export type MessageError = "unknownMessage" | "badRequest" | "failed";

/** A field's standard value in one graphics mode. */
export type ModeValue = {
  /** The value. */
  value: string;
  /** How World Editor shows the file that it is (FieldView.FileNames). */
  fileNames: string | null;
};

/** What `ai.setPath` takes. The script of the AI goes with it, and the triggers that start it follow. It gives the new id. */
export type MoveAiArgs = {
  /** The AI, which is in the map. */
  id: string;
  /** Its path there. */
  path: string;
};

/** What `ai.move` takes: lines that go together to another place of their list. */
export type MoveAiLinesArgs = {
  /** The list. */
  place: AiPlace;
  /** The places of the lines. */
  indexes: number[];
  /** The place of the line they go before, or the number of lines for the end. */
  to: number;
  /** The AI. */
  id: string;
};

/** Things to move. */
export type MoveArgs = {
  /** Each with its new place; one asked off the map stops at its edge. */
  things: ThingSpot[];
  /** Whether they may come to stand in others; else that is refused. */
  overlap?: boolean;
};

/** What `campaign.moveButton` takes. */
export type MoveButtonArgs = {
  /** Its place, from 0. */
  button: number;
  /** Its place then. */
  to: number;
};

/** How far to move all cliff levels. */
export type MoveCliffsArgs = {
  /** How many levels up; down when negative. */
  by: number;
};

/** A function's new place. */
export type MoveFunctionArgs = {
  /** The id of the trigger it is in. */
  trigger: number;
  /** The function. */
  path: string;
  /** The id of the trigger it goes to, which can be the same. */
  target: number;
  /** Where it goes there. */
  place: FunctionPlace;
};

/** What `imports.move` takes. All of it is one edit; when one file cannot be moved, none is. What names a file follows it, but for the user's own texts and what is in other files. */
export type MoveImportsArgs = {
  /** The files. */
  files: MovedImport[];
};

/** An item's new place in the tree. */
export type MoveItemArgs = {
  /** Its id. */
  id: number;
  /** The id of the category it goes into. */
  parent: number;
  /** Its place among what is there, counted without itself. */
  index: number;
};

/** What `campaign.moveMap` takes. */
export type MoveMapArgs = {
  /** The map's name in the campaign. */
  map: string;
  /** Its place among the maps then, from 0. */
  to: number;
};

/** What `mapSettings.movePlayers` takes. */
export type MovePlayersArgs = {
  /** The players' numbers. */
  players: number[];
  /** The place of the force they go into. */
  force: number;
};

/** Where an imported file goes. What is null stays as it is. */
export type MovedImport = {
  /** Its path in the map. */
  path: string;
  /** The path that object data name it by. */
  name?: string | null;
  /** The graphics mode it is for. */
  mode?: ImportMode | null;
  /** Whether it is for the game's version for teenagers. */
  teen?: boolean | null;
  /** The language it is for; empty for all. */
  locale?: string | null;
};

/** What came of `imports.move`. */
export type MovedImports = {
  /** The new paths, in the order asked. */
  paths: string[];
  /** What names a file by a path that it does not have any more. */
  behind: FileUse[];
};

/** What `ai.setName` takes. */
export type NameAiArgs = {
  /** Its name. */
  name: string;
  /** The AI. */
  id: string;
};

/** What `ai.setConditionName` takes. */
export type NameAiConditionArgs = {
  /** The place of the condition. */
  index: number;
  /** Its name, which no other condition has. */
  name: string;
  /** The AI. */
  id: string;
};

/** What `ai.setGroupName` takes. */
export type NameAiGroupArgs = {
  /** The place of the group. */
  index: number;
  /** Its name. */
  name: string;
  /** The AI. */
  id: string;
};

/** What `ai.create` takes. It gives the id of the new AI, which is in the map. */
export type NewAiArgs = {
  /** The race it plays, which says what it starts with. */
  race: AiRace;
};

/** What `newMap.campaign` takes. It gives the path of the new campaign. */
export type NewCampaignArgs = {
  /** Where it goes, for a page with no window to ask in; null to ask the user. */
  path?: string | null;
};

/** A file to import: one on the computer, or one that the page sent. */
export type NewImport = {
  /** Its path in the map. */
  path: string;
  /** Its full path on the computer. */
  source?: string | null;
  /** The number that `imports.upload` gave it. */
  upload?: number | null;
};

/** A new map, as World Editor's dialog makes one. */
export type NewMapArgs = {
  /** How many tiles it is across. */
  width: number;
  /** How many tiles it is from the bottom to the top. */
  height: number;
  /** The letter of its tileset, whose own tiles and cliff types it lists. */
  tileset: string;
  /** The id of the tile that covers it, one of the tileset's own. */
  tile: string;
  /** The cliff level of its ground. */
  cliffLevel: number;
  /** The water on it. */
  water?: NewWater;
  /** Whether its ground is uneven. */
  randomHeights?: boolean;
  /** Whether its script is Lua, else JASS. */
  lua?: boolean;
  /** Where its archive goes, with or without `.w3x`; null to ask the user in a dialog of the system's. */
  path?: string | null;
};

/** Why no new map was made. */
export type NewMapError = "mapExists" | "notWritten";

/** A tileset a new map can have. */
export type NewTileset = {
  /** Its letter, `L`. */
  letter: string;
  /** Its name, `Lordaeron Summer`. */
  name: string;
  /** Its own tiles, one of which covers the map; World Editor takes the first until another is picked. */
  tiles: GroundTile[];
  /** The graphics modes that have its tiles' textures: four tilesets have none in Classic (3.0.1). */
  modes: GraphicsMode[];
};

/** A field's new value. */
export type NewValue = {
  /** The field's id. */
  field: string;
  /** The level, from 1, for a field of each level; 0 for any other. */
  level: number;
  /** The value, as the user typed it; null to put the standard value back. */
  value: string | null;
};

/** A version of the editor that is newer than this one. */
export type NewVersion = {
  /** It, such as `1.2.3`. */
  version: string;
  /** The address of its page on GitHub, where the user can get it. */
  page: string;
};

/** The water a new map is covered with. */
export type NewWater = "none" | "shallow" | "deep";

/** What there is to know of a number that a parameter holds. */
export type NumberRange = {
  /** Whether it is a whole number. */
  whole: boolean;
  /** Whether it is degrees round. */
  angle: boolean;
  /** The least it can be; null for no such. */
  least: number | null;
  /** The most it can be; null for no such. */
  most: number | null;
};

/** An object. */
export type ObjectArgs = {
  /** Its kind. */
  kind: Kind;
  /** Its id. */
  id: string;
};

/** An object whose fields name another one. */
export type ObjectUser = {
  /** Its kind. */
  kind: Kind;
  /** Its id. */
  id: string;
  /** Its name, as the tree shows it. */
  name: string;
  /** World Editor's suffix, by which those of one name are told apart; empty for none. */
  suffix: string;
  /** The labels of the fields that name the other object, once each, in the order of the fields. */
  fields: string[];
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
  /** The number of levels (variations for a doodad): the map's level count when it changes it, else the standard one, but no more than ObjectRules.MostLevels; 0 for kinds without levels. */
  levels: number;
  /** Why the object cannot be edited; null when it can. */
  readOnly: string | null;
  /** The fields, in the kind's field order; a per-level field once for each level. */
  fields: FieldView[];
  /** The numbers of an ability in the game's table that it has no field for, by what a tooltip calls them (`DataA1`); empty for any other object. */
  otherNumbers: Record<string, string>;
};

/** Why a message about the map's objects is refused. */
export type ObjectsError = "noObject" | "noField" | "notNumber" | "badValue" | "badText" | "readOnly" | "idInvalid" | "idTaken" | "ofCampaign";

/** What `ai.open` takes. It gives the AI's id, or null when the user picks no file. */
export type OpenAiArgs = {
  /** The file; null to ask the user, where there is a window. */
  path?: string | null;
};

/** What `map.open` takes. */
export type OpenArgs = {
  /** The map: a folder, a Moonwell project's folder, or an archive file, which can be a campaign's. */
  path: string;
  /** True to drop the unsaved edits of the one it takes the place of: the open map, or for a campaign the open campaign. */
  discard?: boolean;
};

/** The data of another game is in use, which the open map is to be read again for. */
export type OtherGame = {
  /** The map, once it was read again; null when it was not, as it has unsaved edits or cannot be read. It still has the data of the game before then. */
  map: CurrentMap | null;
};

/** What `window.fault` takes: something that went wrong in the page's own code, for the log. */
export type PageFault = {
  /** What the page was doing, or how it came out. */
  where: string;
  /** What went wrong, and where in the code. */
  text: string;
};

/** What the tools for the ground offer. */
export type Palette = {
  /** The tiles of the map's tileset, then the map's others. */
  tiles: GroundTile[];
  /** The map's cliff types, in its order: a tool names one by its place here, from 0. */
  cliffs: CliffKind[];
};

/** What a parameter can be set to. */
export type ParameterChoices = {
  /** The name of its type. */
  type: string;
  /** The values its type has names for. */
  presets: Choice[];
  /** The variables, and the things on the map. */
  variables: Choice[];
  /** The functions, by their titles. */
  functions: FunctionChoice[];
  /** Whether it takes a value that is typed in. */
  value: boolean;
  /** Whether that value can have several lines. */
  lines: boolean;
  /** The kind of the object whose id that value is; null for any other value. */
  object: Kind | null;
  /** The map's files whose path that value can be. */
  files: string[];
  /** The values made of what there is where it stands, the likeliest first. */
  ready: ReadyValue[];
  /** What each thing that is clicked on the map gives it. */
  clicks: MapClick[];
  /** What there is to know of a number; null for any other value. */
  number: NumberRange | null;
};

/** What a parameter holds. */
export type ParameterKind = "preset" | "variable" | "function" | "value" | "none";

/** A parameter of a function. */
export type ParameterView = {
  /** What the messages about it call it: the path of the function it is in, and its way in that. */
  path: string;
  /** What the sentence calls it (Time); empty for an array's index. */
  name: string;
  /** What it holds. */
  kind: ParameterKind;
  /** What the map's file has: a named value's key, a variable's or function's name, or what was typed. */
  value: string;
  /** What it holds, as shown. */
  text: string;
  /** A typed value as its box starts: not rounded, and a text of the strings file as that text. Else empty. */
  typed: string;
  /** The function it holds; null for the other kinds. */
  function: FunctionView | null;
  /** The index, when it holds an array; else null. */
  index: ParameterView | null;
};

/** Where one subject's part of the open map stands. */
export type PartState = {
  /** Goes up with every change to it, an undo's and a redo's too, and is never one a part had before, whatever map was open: a page that shows it reads it again when this is another one than it read. */
  version: number;
  /** How many of its things (objects) differ from the map as opened or last saved. */
  changes: number;
};

/** Where to put what was copied. */
export type PasteArgs = {
  /** Where its middle goes; with a piece of the ground, the nearest place that fits the corners. */
  x: number;
  /** Where its middle goes. */
  y: number;
  /** What of it to put there. */
  parts: PasteParts;
  /** Whether its things may stand in others; else those that would are left out. */
  overlap?: boolean;
};

/** A place for the function that was copied. */
export type PasteFunctionArgs = {
  /** The trigger's id. */
  trigger: number;
  /** Where it goes. */
  place: FunctionPlace;
};

/** What of a copy is put down. */
export type PasteParts = {
  /** The tiles, with their variations and blight. */
  tiles: boolean;
  /** The heights. */
  heights: boolean;
  /** The cliff levels, cliff types and ramps. */
  cliffs: boolean;
  /** The water. */
  water: boolean;
  /** The placed things. */
  things: boolean;
};

/** The pathing's cells of a part of the map. */
export type PathingPatch = {
  /** The first cell's column. */
  left: number;
  /** The first cell's row. */
  bottom: number;
  /** Cells a row. */
  columns: number;
  /** Rows of cells. */
  rows: number;
  /** The cells, a byte each, row by row from the bottom left (PathingRules). */
  cells: string;
};

/** What a unit, building or item picked by chance is picked from. */
export type PickFrom = "any" | "group" | "list";

/** A map to look at. */
export type PieceArgs = {
  /** Its path, as `map.open` takes it. */
  path: string;
};

/** A map whose terrain can be a piece of a new one. */
export type PieceMap = {
  /** Its full path. */
  path: string;
  /** The name of its folder or its archive, `Arena.w3x`. */
  name: string;
  /** What it is called in the game; empty without a name. */
  title: string;
  /** The letter of its tileset. */
  tileset: string;
  /** The tileset's name. */
  tilesetName: string;
  /** How many tiles it is across. */
  width: number;
  /** How many tiles it is from the bottom to the top. */
  height: number;
  /** Its playable area; all of it for a map that does not say. */
  playable: CornerArea;
  /** How many doodads and destructables are on it; null when its file of them cannot be read. */
  doodads: number | null;
  /** What it looks like from above, all of it, north at the top: a PNG. */
  picture: string;
  /** How many files of its own its ground, its doodads and its destructables are shown with. */
  imports: number;
  /** How many bytes those have. */
  importsSize: number;
};

/** Things to place. */
export type PlaceArgs = {
  /** What they are. */
  kind: ThingKind;
  /** Their type. */
  typeId: string;
  /** The player units belong to, from 0; an item's is the neutral one. */
  owner: number;
  /** Where they go; none is placed off the map. A player has one start location, so that one moves to the first. */
  spots: PlaceSpot[];
  /** Whether they may stand in others; else those that would are left out. */
  overlap?: boolean;
  /** The number of the drag that they are a part of, another one for each: its parts are one edit. Null for a part of none. */
  trail?: number | null;
};

/** A player a placed unit can belong to. */
export type PlacePlayer = {
  /** Its number, from 0 for player 1; `PlayerRules` has the neutral ones. */
  number: number;
  /** Its name: the map's, or the neutral player's. */
  name: string;
};

/** A place for a new thing, and how it stands there. */
export type PlaceSpot = {
  /** Where it goes. */
  x: number;
  /** Where it goes. */
  y: number;
  /** Its facing in degrees, counter-clockwise from east. */
  facing?: number;
  /** A doodad's or destructable's scale along x. */
  scaleX?: number;
  /** Its scale along y. */
  scaleY?: number;
  /** Its scale along z. */
  scaleZ?: number;
  /** Its variation, from 0; null for one by chance. */
  variation?: number | null;
};

/** What the page needs to show a type before it is placed, and to place it as World Editor would. */
export type PlaceType = {
  /** Its name. */
  name: string;
  /** The least scale it gets by chance. */
  leastScale: number;
  /** The most scale it gets by chance. */
  mostScale: number;
  /** The facing it always has, in degrees; -1 for none. */
  fixedFacing: number;
  /** Its pathing texture's cells along x, for which it keeps to a grid; 0 when it stands anywhere. */
  cellsX: number;
  /** The same along y. */
  cellsY: number;
  /** One of each of its variations as the view draws it, at 0, 0 on a ground of height 0. */
  samples: PlacedThing[];
};

/** A type to place. */
export type PlaceTypeArgs = {
  /** The graphics mode chosen. */
  mode: GraphicsMode;
  /** What it is. */
  kind: ThingKind;
  /** Its id. */
  typeId: string;
  /** The player whose colour a unit has. */
  owner: number;
};

/** A thing placed on the map, as the view draws and picks it. */
export type PlacedThing = {
  /** Its number, which it keeps as long as the map is open; at first from 1, the doodad file's things and then the unit file's. */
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
  /** Its model's path, as object data writes it; one of World Editor's own for a start location, a random type, a type that is not there and one without a model. */
  model: string;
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
  /** How far its selection circle is across; 0 for one the size of its model. */
  circle: number;
  /** The scale along x that the map has for a doodad or a destructable, of which its type can make another ScaleX. */
  scale: number;
  /** The facing that the map has for a doodad or a destructable which faces another way, in radians: its type's own, or the nearest quarter. Null for all others. */
  fileFacing: number | null;
  /** The room it takes up; null for a thing that others can stand in. */
  body: Body | null;
  /** What its type keeps it to; null when it stands anywhere, any way and as large as its file says. */
  limits: TypeLimits | null;
};

/** Why the map is not played. */
export type PlayError = "noGame" | "gameOpen" | "noCopy" | "notStarted";

/** A game that was started. */
export type PlayStarted = {
  /** What the user should know about the copy, as SaveReport.Note has it of a save; empty for nothing. */
  note: string;
};

/** Whether a game runs that the editor started. */
export type PlayState = {
  /** Whether it runs. */
  running: boolean;
  /** The exit code of one that ended by itself just now; null for any other. */
  code: number | null;
};

/** What changes of a player. Null for what stays as it is. */
export type PlayerChange = {
  /** The player's number. */
  number: number;
  /** The name. */
  name?: string | null;
  /** Who plays it. A map without the player gets it, and one with it loses it for none. */
  controller?: MapPlayerController | null;
  /** The race. */
  race?: MapPlayerRace | null;
  /** Whether it always starts at its own start location. */
  fixedStart?: boolean | null;
  /** What its interface looks like. */
  skin?: MapPlayerSkin | null;
};

/** The map's players and forces. */
export type PlayersView = {
  /** Why they cannot be edited; null when they can. */
  readOnly: string | null;
  /** Whether the map says who is in which force. Everyone is in the first one otherwise. */
  customForces: boolean;
  /** Whether nobody can change the players before the game, which the map can have with forces of its own only. */
  fixed: boolean;
  /** Every player that a map can have, by number, also those that this one has not. */
  players: MapPlayer[];
  /** The forces, one at least. */
  forces: MapForce[];
  /** Near whom each player is to start. */
  allyPriorities: StartPriority[];
  /** Far from whom. */
  enemyPriorities: StartPriority[];
};

/** One of the map's random groups: the game picks one line for all the things placed from it. */
export type RandomGroup = {
  /** Its number, which a thing's properties name. */
  number: number;
  /** Its name. */
  name: string;
  /** What each of its positions holds. */
  positions: GroupPosition[];
  /** Its lines. */
  lines: GroupLine[];
};

/** What a unit, building or item picked by chance turns into when the game starts. */
export type RandomPick = {
  /** What it is picked from. */
  from: PickFrom;
  /** Of any: the level; -1 for all. */
  level: number;
  /** Of any, for an item: the number of its class; 8 for all. */
  class: number;
  /** Of a group: its number. */
  group: number;
  /** Of a group: which of its positions, from 0. */
  position: number;
  /** Of a list: the types and their chances. */
  list: Chance[];
};

/** Where a value that is ready to use comes from. */
export type ReadyFrom = "event" | "action" | "loop" | "region" | "variable";

/** A value made of what there is where it stands: `Owner of (Killing unit)`. */
export type ReadyValue = {
  /** The value. */
  value: GivenValue;
  /** What it says. */
  text: string;
  /** Where it comes from. */
  from: ReadyFrom;
  /** Whether it is seldom meant, so that it is to be asked for. */
  rare: boolean;
};

/** A map that was opened lately. */
export type RecentMap = {
  /** The map folder's or the archive file's path. */
  path: string;
  /** Whether it is still there, or what a save that was cut off left of it. One on a server that does not answer soon counts as gone. */
  found: boolean;
  /** True for an archive, false for a folder and for one that is gone. */
  archive: boolean;
};

/** A region, as the view draws and picks it. */
export type RegionMark = {
  /** Its number, which it keeps as long as the map is open. */
  number: number;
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

/** What `mapSettings.removeForce` takes. */
export type RemoveForceArgs = {
  /** The force's place. Its players go into the one before it, or after it for the first. */
  force: number;
};

/** What `light.removePoint` takes. */
export type RemoveLightPointArgs = {
  /** Which of its points, by its place. The one at midnight stays. */
  point: number;
  /** Which light. */
  kind: LightKind;
  /** Which of its lamps, by its place. */
  lamp: number;
  /** Which of the lamp's values. */
  quality: LightQuality;
};

/** A position of a random group to take out of it. */
export type RemovePositionArgs = {
  /** The group's number. */
  group: number;
  /** Which of its positions, from 0. */
  position: number;
};

/** An item's new name. */
export type RenameItemArgs = {
  /** Its id. */
  id: number;
  /** The name. */
  name: string;
};

/** What `campaign.renameMap` takes. */
export type RenameMapArgs = {
  /** The map's name in the campaign. */
  map: string;
  /** Its name then, with or without its extension. */
  name: string;
};

/** What `sounds.rename` takes. Triggers and regions that have the sound follow. */
export type RenameSoundArgs = {
  /** The sound's number. */
  number: number;
  /** Its new name, of which only the letters, the digits and `_` count. */
  name: string;
};

/** A type to put in the place of another. The triggers that use such a thing follow, as its name there has the type in it. */
export type ReplaceThingsArgs = {
  /** What both are. */
  kind: ThingKind;
  /** The type there is. */
  from: string;
  /** The type to have. */
  to: string;
  /** Whether the things of the new type become the old one. */
  swap: boolean;
  /** Whether each gets a variation by chance, else only one whose variation the new type does not have. */
  vary: boolean;
  /** The things to look at; null for all. */
  numbers?: number[] | null;
};

/** A tile or cliff type to put in the place of another. */
export type ReplaceTilesArgs = {
  /** The one there is, by its id. */
  from: string;
  /** The one to have, by its id. A tile the map does not list joins its list; a cliff type is one it lists. */
  to: string;
  /** Whether they are cliff types, else tiles. */
  cliffs: boolean;
  /** Whether the corners with the new one get the old one. */
  swap: boolean;
  /** Where; null for the whole map. */
  area?: CornerArea | null;
};

/** Heights to give the ground. */
export type ResetHeightsArgs = {
  /** How high above its cliff level, in game units. */
  height: number;
  /** How far each corner is moved up or down by chance, at most. */
  noise: number;
  /** Where; null for the whole map. */
  area?: CornerArea | null;
};

/** What `mapSettings.resetTechnology` takes. */
export type ResetTechnologyArgs = {
  /** What of the technology. */
  kind: TechnologyKind;
};

/** Doodads and destructables to give another size. */
export type ResizeArgs = {
  /** Their numbers; units and items among them are left as they are. */
  numbers: number[];
  /** What the scale along each one's own x is multiplied by. */
  x: number;
  /** The same along its y. */
  y: number;
  /** The same along its z. */
  z: number;
};

/** What `ai.sameSkills` takes: a hero learns the same as when it is trained at another place. */
export type SameAiSkillsArgs = {
  /** Which of its heroes, by its place. */
  hero: number;
  /** The place whose skills change. */
  place: number;
  /** The place they are taken from. */
  from: number;
  /** The AI. */
  id: string;
};

/** What `map.saveAs` takes. */
export type SaveAsArgs = {
  /** Where the map goes, for a page with no window to ask in; null to ask the user. It is kept as the open one is, as an archive or a folder. */
  path?: string | null;
};

/** What a save did. */
export type SaveReport = {
  /** The files written, by name (`war3map.w3u`), in the order written, then those outside the map by their paths; empty when none changed. */
  written: string[];
  /** The files taken from the map, by name or path. */
  removed: string[];
  /** What the user should know about a save that worked, each thing on a line of its own; empty for nothing. The map's script being behind its files is told by every save until it is not. */
  note: string;
};

/** The map that another was saved as, which is open now in its place. */
export type SavedAs = {
  /** It, as `map.open` gives it. */
  map: MapInfo;
  /** What the user should know about the save, as that of `map.save`; empty for nothing. */
  note: string;
};

/** What `window.scale` takes. */
export type ScaleArgs = {
  /** The size of the whole page, one of SettingsRules.Scales. */
  percent: number;
};

/** What the game makes of the scale that a map has for a doodad, the same along each axis. */
export type ScaleLimits = {
  /** The least of its type: a smaller one counts as this. */
  least: number;
  /** The most of its type. */
  most: number;
  /** The type's own scale in the graphics mode, which it is multiplied by then. */
  own: number;
  /** The same in Classic, which the page needs where it goes by how large the thing is there. */
  classic: number;
};

/** What the map view draws in a graphics mode, but for the placed things and the ground's corners and tiles, which are files of their own. */
export type Scene = {
  /** The mode it is drawn in: the one asked for, or another when the map does not have that. */
  mode: GraphicsMode;
  /** The number of the last change it has: `terrain.changes` gives those since then. */
  number: number;
  /** The number `/terrain/ground` gives this scene's ground by, and `/terrain/things` what is placed on it. */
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
  /** The lights at noon, the map's own where it has some; `terrain.lights` gives another hour's. */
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
  /** Whether the map's file has room for a doodad's or a destructable's tilt. */
  tilts: boolean;
  /** The tileset's name, `Lordaeron Summer`. */
  tilesetName: string;
};

/** One of a map's lights at an hour of the day. */
export type SceneLight = {
  /** The direction toward the light, a unit vector (x east, y north, z up). */
  toward: number[];
  /** The light's colour times its intensity: red, green and blue. */
  color: number[];
  /** The light's ambient intensity: in white in Classic, in its ambient colour in HD and Definitive Edition. */
  ambient: number[];
  /** How strongly the sky lights what the sun does not, in HD and Definitive Edition, which is the light's shadow intensity; 0 in Classic. */
  sky: number;
};

/** A map's lights at an hour of the day. */
export type SceneLights = {
  /** The terrain's light, for the ground and the cliffs. */
  terrain: SceneLight;
  /** The units' light, for every placed thing's model. */
  units: SceneLight;
  /** For HD and Definitive Edition, the path of the day's environment map; empty in Classic, or without one. */
  sky: string;
  /** The one the water mirrors by day. */
  waterSky: string;
  /** The night's environment map. */
  nightSky: string;
  /** The one the water mirrors at night. */
  nightWaterSky: string;
  /** How much of the night's there is, 0 to 1; the rest is the day's. */
  night: number;
};

/** A piece of a function's sentence: text, or the place of an argument. */
export type SentencePart = {
  /** The text, or the argument's name (`Time`). */
  text: string;
  /** The argument's number from 0; null for text. */
  argument: number | null;
};

/** What `ai.setParameter` takes. */
export type SetAiParameterArgs = {
  /** The list of conditions, or the list of a line that has one of its own. */
  place: AiPlace;
  /** The place of the condition or the line. */
  index: number;
  /** Where the parameter is in it. */
  path: string;
  /** What it holds now. */
  kind: ParameterKind;
  /** The key of a named value, the name of a function, or what was typed. */
  value: string;
  /** The number of the function whose parameter it is, as the user saw it: when another has taken its place since, it is refused. Null for whichever is there. */
  holder?: number | null;
  /** The AI. */
  id: string;
};

/** What `ai.setScript` takes. */
export type SetAiScriptArgs = {
  /** The path of the script. */
  path: string;
  /** All of its text. How its lines end does not matter: they go on as they do in the file. */
  text: string;
};

/** New values of an object's fields, set as one edit. */
export type SetArgs = {
  /** The object's kind. */
  kind: Kind;
  /** The object's id. */
  id: string;
  /** The values. When one is refused, none is set. */
  values: NewValue[];
};

/** Another size for the map, or another part of it to play on. */
export type SetBoundsArgs = {
  /** The tiles added to its left side; taken off when negative. */
  addLeft: number;
  /** The tiles added to its bottom side. */
  addBottom: number;
  /** The tiles added to its right side. */
  addRight: number;
  /** The tiles added to its top side. */
  addTop: number;
  /** The tiles left of the playable area. */
  left: number;
  /** The tiles below the playable area. */
  bottom: number;
  /** The tiles right of the playable area. */
  right: number;
  /** The tiles above the playable area. */
  top: number;
};

/** What `campaign.setButton` takes. What is null stays as it is. */
export type SetButtonArgs = {
  /** Its place, from 0. */
  button: number;
  /** The line above its title. */
  chapter?: string | null;
  /** Its title. */
  title?: string | null;
  /** The map that it opens; empty for none. */
  map?: string | null;
  /** Whether it is there from the start. */
  visible?: boolean | null;
  /** Whether it shows as a cinematic. */
  cinematic?: boolean | null;
};

/** A new camera, or what to change of one; what is null stays as it is, or is as World Editor makes a new one. */
export type SetCameraArgs = {
  /** The camera's number; null for a new one. */
  number?: number | null;
  /** The point it looks at. */
  x?: number | null;
  /** The point it looks at. */
  y?: number | null;
  /** How high above the ground that point is. */
  z?: number | null;
  /** Which way it looks, in degrees counter-clockwise from east. */
  rotation?: number | null;
  /** How far down it looks: 270 straight down, 360 level. */
  angleOfAttack?: number | null;
  /** How far from that point it is. */
  distance?: number | null;
  /** Its field of view, in degrees. */
  fieldOfView?: number | null;
  /** Its roll, in degrees. */
  roll?: number | null;
  /** How far away it stops drawing. */
  farZ?: number | null;
  /** How near it starts to draw. */
  nearZ?: number | null;
  /** How far it is tilted from where it looks, in degrees. */
  localPitch?: number | null;
  /** How far it is turned from where it looks, in degrees. */
  localYaw?: number | null;
  /** How far it is rolled besides, in degrees. */
  localRoll?: number | null;
  /** Its name. The triggers that use it follow; code that the user wrote as text does not. */
  name?: string | null;
};

/** What `campaign.set` takes: values of its settings, all in one edit. */
export type SetCampaignArgs = {
  /** The values, by the ids of their fields and level 0. When one is refused, none is set. */
  values: NewValue[];
};

/** The new text of a script, or of a trigger that is text. */
export type SetCodeArgs = {
  /** Its id. */
  id: number;
  /** The text. */
  code: string;
};

/** What `mapSettings.setForce` takes. Null for what stays as it is. */
export type SetForceArgs = {
  /** The force's place. */
  force: number;
  /** The name. */
  name?: string | null;
  /** What its players share. What needs something else brings that along. */
  shares?: MapForceShare[] | null;
};

/** The map's own script; what is left out stays. */
export type SetHeaderArgs = {
  /** The comment on it. */
  comment?: string | null;
  /** Its text. */
  code?: string | null;
};

/** What `light.setPoint` takes. */
export type SetLightPointArgs = {
  /** Which of its points, by its place; 0 for a value that is the same all day. */
  point: number;
  /** Its new hour, kept between the points beside it; null for the one it has. A point at midnight stays there. */
  hour?: number | null;
  /** Its new value, kept to what it can be; null for the one it has. */
  value?: number[] | null;
  /** The same number for each step of one drag, which is one edit then. */
  trail?: number | null;
  /** Which light. */
  kind: LightKind;
  /** Which of its lamps, by its place. */
  lamp: number;
  /** Which of the lamp's values. */
  quality: LightQuality;
};

/** A picture for the minimap. */
export type SetMinimapArgs = {
  /** Its rows from the top, `ToolRules.MinimapSize` pixels each way, four bytes a pixel: red, green, blue and one not used. */
  pixels: string;
};

/** What changes about a trigger. */
export type SetOptionsArgs = {
  /** Its id. */
  id: number;
  /** What changes; what is left out stays. */
  options: TriggerOptions;
};

/** A parameter's new value. */
export type SetParameterArgs = {
  /** The trigger's id. */
  trigger: number;
  /** The parameter. */
  path: string;
  /** What it holds now. */
  kind: ParameterKind;
  /** The key of a named value, the name of a variable or function, or what was typed. */
  value: string;
  /** What the parameters of a function hold, each null for what the game fills in; or the index of an array. */
  inside?: (GivenValue | null)[] | null;
  /** The number of the function whose parameter it is, as the user saw it: when another has taken its place since, it is refused. Null for whichever is there. */
  holder?: number | null;
};

/** What `mapSettings.setPlayers` takes: changes of players, all in one edit. */
export type SetPlayersArgs = {
  /** The changes. */
  players: PlayerChange[];
};

/** A point of the ground for a parameter that holds one. */
export type SetPointArgs = {
  /** The trigger's id. */
  trigger: number;
  /** The parameter. */
  path: string;
  /** How far east the point is, in the game's coordinates. */
  x: number;
  /** How far north. */
  y: number;
  /** The number of the function whose parameter it is, as in SetParameterArgs. */
  holder?: number | null;
};

/** What `mapSettings.setPriorities` takes. */
export type SetPrioritiesArgs = {
  /** Whether they are for enemies, else for allies. */
  enemies: boolean;
  /** The priorities that change; those between users only count for anything. */
  priorities: StartPriority[];
};

/** New properties for placed things. */
export type SetPropertiesArgs = {
  /** Their numbers. */
  numbers: number[];
  /** What to change. What a thing does not have (ThingValue) is left out for it. */
  values: ThingValues;
};

/** A new region, or what to change of one; what is null stays as it is, or is as World Editor makes a new one. */
export type SetRegionArgs = {
  /** The region's number; null for a new one, which needs all four edges. */
  number?: number | null;
  /** Its left edge. An edge that is another one than before goes to the grid regions lie on (`ToolRules.RegionGrid`). */
  left?: number | null;
  /** Its bottom edge. */
  bottom?: number | null;
  /** Its right edge. */
  right?: number | null;
  /** Its top edge. */
  top?: number | null;
  /** Its name. The triggers that use it follow; code that the user wrote as text does not. */
  name?: string | null;
  /** Its colour in the editor, 0xRRGGBB. */
  color?: number | null;
  /** The id of its weather; empty for none. */
  weather?: string | null;
  /** The name of the sound heard in it; empty for none. */
  sound?: string | null;
};

/** What to change of several regions at once; what is null stays as each of them has it. */
export type SetRegionsArgs = {
  /** The regions' numbers. */
  numbers: number[];
  /** How far to move them to the right, which goes to the grid regions lie on (`ToolRules.RegionGrid`). */
  x?: number;
  /** How far to move them up, on that grid too. */
  y?: number;
  /** Their colour in the editor, 0xRRGGBB. */
  color?: number | null;
  /** The id of their weather; empty for none. */
  weather?: string | null;
  /** The name of the sound heard in them; empty for none. */
  sound?: string | null;
};

/** What `mapSettings.set` takes: values of a group of settings, all in one edit. */
export type SetSheetArgs = {
  /** The group of settings. */
  sheet: SettingSheet;
  /** The values, by the ids of their fields and level 0. When one is refused, none is set. */
  values: NewValue[];
};

/** What `sounds.set` takes. What is left out stays, and a number is kept to what it can be. */
export type SetSoundsArgs = {
  /** The numbers of the sounds. */
  numbers: number[];
  /** Whether it starts again at its end. */
  looping?: boolean | null;
  /** Whether it comes from a place. */
  is3D?: boolean | null;
  /** Whether it ends once it is too far away to hear. */
  stopOutOfRange?: boolean | null;
  /** How loud it is. */
  volume?: number | null;
  /** How fast it gets loud when it starts. */
  fadeIn?: number | null;
  /** How fast it gets quiet when it ends. */
  fadeOut?: number | null;
  /** How high it is; 1 is as recorded. */
  pitch?: number | null;
  /** How near it is at its loudest. */
  minDistance?: number | null;
  /** From where on it gets no quieter. */
  maxDistance?: number | null;
  /** From where on it is not heard. */
  distanceCutoff?: number | null;
  /** The name of its effect. */
  effect?: string | null;
  /** The number of its channel. */
  channel?: number | null;
};

/** What `mapSettings.setTech` takes. */
export type SetTechArgs = {
  /** Whether they are abilities, else units, buildings and items. */
  kind: TechnologyKind;
  /** The ids. */
  ids: string[];
  /** For whom. */
  players: number[];
  /** Whether they can be had. */
  available: boolean;
};

/** What `mapSettings.setUpgrades` takes. */
export type SetUpgradesArgs = {
  /** The upgrades, or levels of them. */
  upgrades: UpgradePlace[];
  /** For whom. */
  players: number[];
  /** What they are. A level that cannot be had takes those above it along, and one that is there from the start those below it. One that can be researched again makes those below it no less than that, and those above it no more. */
  state: UpgradeState;
};

/** What a variable becomes. */
export type SetVariableArgs = {
  /** Its id. */
  id: number;
  /** All about it. */
  variable: VariableInput;
};

/** The groups of settings that are single values. */
export type SettingSheet = "description" | "options" | "water" | "loadingScreen" | "preferences" | "postProcessing" | "constants" | "interface";

/** A file that was saved or deleted, by the editor or another program. */
export type SettingsChange = {
  /** Its place in the folder: `settings.json`, `hotkeys.json` or `themes/name.json`. `state.json` is told of only when it could not be read at the start, once it can be. */
  file: string;
  /** Its text now; null when it was deleted or is unreadable. */
  text: string | null;
  /** Whether it is there but another program holds it, so that it cannot be read. It is told of again once it can be. */
  unreadable: boolean;
};

/** Why a message about the settings is refused. */
export type SettingsError = "settingsFile";

/** The files of the `.moonwell` folder, as the page starts from them. */
export type SettingsFiles = {
  /** The folder's path. */
  folder: string;
  /** The text of `settings.json`; null when it is not there or unreadable. */
  settings: string | null;
  /** The text of `hotkeys.json`; null when it is not there or unreadable. */
  hotkeys: string | null;
  /** The text of `state.json`; null when it is not there or unreadable. */
  state: string | null;
  /** The user's own themes. */
  themes: ThemeText[];
  /** The files that are there but could not be read, by their place in the folder. */
  unreadable: string[];
};

/** Doodads and destructables to put back on the ground, their heights fixed no more. */
export type SettleArgs = {
  /** Their numbers; null for all there are. */
  numbers: number[] | null;
};

/** What some placed things have in common. */
export type SharedProperties = {
  /** The first of them; what it does not have itself, such as a unit a scale, is of the first that has it. */
  shown: ThingProperties;
  /** The values that any of them has. */
  has: ThingValue[];
  /** Those that are not the same for all that have them. */
  differ: ThingValue[];
  /** Whether they are all of one type. */
  oneType: boolean;
};

/** What `mapSettings.sheet` and `mapSettings.reset` take. */
export type SheetArgs = {
  /** The group of settings. */
  sheet: SettingSheet;
};

/** A group of settings as the page shows it. */
export type SheetView = {
  /** Why none of it can be edited; null when it can. */
  readOnly: string | null;
  /** The settings, each a field as an object has them, without levels. Its category is what it is listed under, in the page's words. Those that count for nothing in the map as it is are left out, such as the color of a fog that is off. */
  fields: FieldView[];
  /** The lists that they are chosen from which `gameData.choices` does not have, by the keys of the fields. */
  choices: Record<string, ChoiceList>;
  /** What else there is to know, which nobody can change. */
  facts: Fact[];
};

/** The models the game lays along the water's shore, particle emitters all. */
export type ShoreLook = {
  /** The model for a tile the shore runs straight through (`shoreSFile`). */
  straight: string;
  /** The model for a corner of water between land (`shoreICFile`). */
  inside: string;
  /** The model for a corner of land between water (`shoreOCFile`). */
  outside: string;
};

/** What `settings.show` takes. */
export type ShowArgs = {
  /** The place in the folder to open in the program the computer has for it: `themes`, or a file the page may write; null for the folder itself. */
  place?: string | null;
};

/** What `map.show` takes. */
export type ShowMapArgs = {
  /** True for the open campaign, false for the open map. */
  campaign: boolean;
};

/** Whose lights to show. */
export type ShownLightsArgs = {
  /** The graphics mode the map shows in: the game has other lights in each. */
  mode: GraphicsMode;
};

/** What of the two that are open came to the front. Where it stands is told with `map.changed` before this. */
export type ShownMap = {
  /** It, once it was read again, as it had data of before; null when it is as the page had it last. */
  readAgain: CurrentMap | null;
  /** What the user should know, such as that it still has data of before; empty for nothing. */
  note: string;
};

/** Why a message about the map's sounds is refused. */
export type SoundError = "soundFile" | "noSound" | "noSoundFile" | "soundNameTaken" | "notAName" | "noGameValues";

/** What `sounds.file` takes. */
export type SoundFileArgs = {
  /** The path of a sound's file, as the map or the game has it. */
  path: string;
};

/** What a sound's file is. */
export type SoundFileView = {
  /** What kind it is; unknown for one that is not there. */
  format: SoundFormat;
  /** How long it plays; 0 when that is not known. */
  milliseconds: number;
  /** Whether it is one that the map has itself, in place of the game's or not. */
  imported: boolean;
  /** Where it is, to load it from and to put another one in its place: the map and the game can have it with another extension than was asked for. */
  path: string;
};

/** What a sound's file is, which its first bytes say: the game keeps many under the name of another kind. */
export type SoundFormat = "unknown" | "wav" | "mp3" | "ogg" | "flac";

/** What takes the numbers of some of the map's sounds. */
export type SoundNumbersArgs = {
  /** The numbers. */
  numbers: number[];
};

/** One of the map's sounds, or a piece of its music. */
export type SoundView = {
  /** Its number while the map is open. */
  number: number;
  /** Its name, without what the script puts in front of it. */
  name: string;
  /** The whole name, as triggers have it. */
  scriptName: string;
  /** The path of its file. */
  path: string;
  /** Whether it is music, of which only the file and the name count. */
  music: boolean;
  /** Whether its file is one of the map's. */
  imported: boolean;
  /** Whether the game has values for it, to which it can be reset. */
  fromGame: boolean;
  /** Whether it has others than those. */
  changed: boolean;
  /** Whether it starts again at its end. */
  looping: boolean;
  /** Whether it comes from a place. */
  is3D: boolean;
  /** Whether it ends once it is too far away to hear. */
  stopOutOfRange: boolean;
  /** How loud it is. */
  volume: number;
  /** How fast it gets loud when it starts. */
  fadeIn: number;
  /** How fast it gets quiet when it ends. */
  fadeOut: number;
  /** How high it is; 1 is as recorded. */
  pitch: number;
  /** How near it is at its loudest. */
  minDistance: number;
  /** From where on it gets no quieter. */
  maxDistance: number;
  /** From where on it is not heard. */
  distanceCutoff: number;
  /** The name of its effect. */
  effect: string;
  /** The number of its channel. */
  channel: number;
};

/** The map's sounds and music. */
export type SoundsView = {
  /** Each of them, in the file's order. */
  sounds: SoundView[];
  /** Why they cannot be edited; null when they can. */
  problem: string | null;
};

/** What `light.start` takes: which of the game's lights the map's own goes on from. */
export type StartLightArgs = {
  /** Which light. The terrain's starts from a terrain's. */
  kind: LightKind;
  /** The letter of a tileset that has the game's. */
  tileset: string;
  /** The graphics mode, as the game has other lights in each. */
  mode: GraphicsMode;
};

/** One player's priority to start near another one, or far from it. */
export type StartPriority = {
  /** The player's number. */
  player: number;
  /** The other one's. */
  other: number;
  /** How much. */
  priority: MapPriority;
};

/** What `terminal.start` takes. */
export type StartShellArgs = {
  /** The shell, by its id. The first one found runs in place of one that is not there. */
  shell: string;
  /** The terminal's width in characters. */
  columns: number;
  /** Its height in lines. */
  rows: number;
};

/** One of the game's own lights, which a map's can start from. */
export type StockLight = {
  /** Its name, `Lordaeron`. */
  name: string;
  /** The letter of a tileset that has it. */
  tileset: string;
};

/** What a tool for the ground does at some points, as a part of a stroke: from the mouse button's press to its release. */
export type StrokeArgs = {
  /** The stroke's number, another one for each: its parts are one edit. */
  stroke: number;
  /** The tool. */
  tool: GroundTool;
  /** Where the mouse has been since the part before. */
  points: MapPoint[];
  /** The brush. */
  brush: Brush;
  /** The tile it gives the ground, by its id, whatever else it does; null for none, but a paint needs one. */
  tile?: string | null;
  /** The type of the cliffs it makes, by its place in the map's list. */
  cliffType?: number;
  /** Whether a tool for cliffs leaves the water. */
  keepWater?: boolean;
  /** Whether nothing more comes of the stroke, which then takes the things off the map that stand on ground barred to them as it left it. */
  last?: boolean;
};

/** What of the game's technology a map can have changed, each of which World Editor turns on by itself. */
export type TechnologyKind = "techtree" | "abilities" | "upgrades";

/** What the map's players do not have, or have from the start. */
export type TechnologyView = {
  /** Why it cannot be edited; null when it can. */
  readOnly: string | null;
  /** What of it the map has changed. */
  custom: TechnologyKind[];
  /** The numbers of the map's players. */
  players: number[];
  /** The units, buildings, items and abilities that some players do not have. */
  unavailable: UnavailableTech[];
  /** The levels of upgrades that some do not have, or have from the start. */
  upgrades: UpgradeLevel[];
  /** How many levels each upgrade has that has more than one, by its id. */
  levels: Record<string, number>;
};

/** Why no shell started. */
export type TerminalError = "noShell" | "shellFailed";

/** A shell that has ended, after all it printed. It can come before the answer that the shell has started. */
export type TerminalExit = {
  /** The shell. */
  id: number;
  /** Its exit code. */
  code: number;
};

/** What a shell printed. It can come before the answer that the shell has started. */
export type TerminalOutput = {
  /** The shell. */
  id: number;
  /** The text, with its colour codes. */
  text: string;
};

/** A shell a terminal can run. */
export type TerminalShell = {
  /** What the settings remember it by (`pwsh`). */
  id: string;
  /** Its name to show. */
  name: string;
};

/** What `terminal.resize` takes. */
export type TerminalSizeArgs = {
  /** The shell that runs. */
  id: number;
  /** Its new width in characters. */
  columns: number;
  /** Its new height in lines. */
  rows: number;
};

/** A shell that has started. */
export type TerminalStarted = {
  /** What the other messages name it by. No other shell ever has it. */
  id: number;
  /** Which shell it is, by its id. */
  shell: string;
  /** Its name to show. */
  name: string;
  /** The build of Windows, whose console does not do the same in every one. */
  windowsBuild: number;
};

/** What has changed of the terrain since the page last asked, all of it as it is now: what it need not draw again is left out. */
export type TerrainChanges = {
  /** The number of the last change, for the page to ask with the next time. */
  number: number;
  /** The whole scene, with its ground and its things (Scene.Ground), when the ground is another one (of another size, tileset or list of tiles) or the changes since are not known any more. There is nothing else then. */
  scene: Scene | null;
  /** The bytes of the corners changed and the tiles round them (GroundRules). */
  ground: string | null;
  /** The cliff and ramp models there, when they may be others. */
  cliffs: CliffPatch | null;
  /** The pathing there. */
  pathing: PathingPatch | null;
  /** The placed things that are new, or drawn another way. */
  things: PlacedThing[];
  /** The numbers of those that are not on the map any more. */
  gone: number[];
  /** All the regions, when one changed. */
  regions: RegionMark[] | null;
  /** All the cameras, when one changed. */
  cameras: CameraMark[] | null;
};

/** Why a message about the map's terrain is refused. */
export type TerrainError = "noTerrain" | "noInfo" | "terrainFile" | "noType" | "noThing" | "noMark" | "markName" | "tileCount" | "badSize" | "noRoom" | "taken" | "tooLow" | "barred" | "nothingCopied";

/** A ground texture: a sheet of 4 by 4 pieces, 8 by 4 when it has variations. */
export type TerrainTexture = {
  /** Its id in `TerrainArt\Terrain.slk`, `Ldrt`; `blight` for the blight. */
  tileId: string;
  /** Its game path, `TerrainArt\LordaeronSummer\Lords_Dirt.blp`. */
  path: string;
  /** Whether the sheet is twice as wide as it is high: 8 by 4 pieces, the right half variations. */
  extended: boolean;
};

/** A piece of a sentence. */
export type TextPart = {
  /** The text shown. */
  text: string;
  /** The parameter it shows; null for text. */
  parameter: ParameterView | null;
};

/** One of the user's own themes. */
export type ThemeText = {
  /** Its place in the folder (`themes/name.json`). */
  file: string;
  /** The file's text. */
  text: string;
};

/** What kind of thing is placed. */
export type ThingKind = "unit" | "item" | "startLocation" | "destructable" | "doodad";

/** What a placed thing has that others can have too: PlacedThing says what each is. */
export type ThingLook = {
  /** What it is. */
  kind: ThingKind;
  /** Its type's id. */
  typeId: string;
  /** Its type's name. */
  name: string;
  /** Its model's path. */
  model: string;
  /** The texture its model's replaceable texture takes; null for none. */
  texture: string | null;
  /** The player whose colour its team colour takes; -1 for none. */
  player: number;
  /** The player who owns it; -1 for none. */
  owner: number;
  /** Its tint, 0xRRGGBB. */
  tint: number;
  /** Which of its model's shapes it is. */
  variation: number;
  /** Its shadow image in Classic; null for none. */
  shadow: UnitShadow | null;
  /** Whether it is a destructable placed dead. */
  dead: boolean;
  /** The words its animations have in their names beside `stand`. */
  animation: string;
  /** The picture it lays on the ground under it; null for none. */
  under: GroundPicture | null;
  /** The room it takes up; null for none. */
  body: Body | null;
  /** What its type keeps it to; null when that is nothing. */
  limits: TypeLimits | null;
};

/** Everything World Editor's dialog for a placed thing shows. */
export type ThingProperties = {
  /** Its number. */
  number: number;
  /** What it is. */
  kind: ThingKind;
  /** Its type's id. */
  typeId: string;
  /** Its type's name. */
  name: string;
  /** The name triggers use for it; null for a doodad and a start location. */
  ref: string | null;
  /** Where its file has it. */
  x: number;
  /** Where its file has it. */
  y: number;
  /** How high its file has it. */
  z: number;
  /** Its facing, in degrees counter-clockwise from east. */
  facing: number;
  /** A doodad's or destructable's scale along x. */
  scaleX: number;
  /** Its scale along y. */
  scaleY: number;
  /** Its scale along z. */
  scaleZ: number;
  /** Its variation, from 0. */
  variation: number;
  /** How many variations its type has. */
  variations: number;
  /** The type whose looks it has. */
  skin: string;
  /** Whether a doodad or destructable keeps its height when the ground moves. */
  fixedHeight: boolean;
  /** A destructable's life, in percent. */
  life: number;
  /** A unit's player, from 0; -1 for what belongs to nobody. */
  owner: number;
  /** A unit's life in percent; -1 for its type's. */
  health: number;
  /** A unit's mana; -1 for its type's. */
  mana: number;
  /** The gold that a unit has if it is a gold mine. */
  gold: number;
  /** How far a unit sees enemies to fight: -1 as its type, -2 as a camp, else a distance. */
  acquisition: number;
  /** A hero's level. */
  level: number;
  /** A hero's strength; 0 for its type's. */
  strength: number;
  /** A hero's agility; 0 for its type's. */
  agility: number;
  /** A hero's intelligence; 0 for its type's. */
  intelligence: number;
  /** The player whose colour a unit is given, which counts for a type that allows it; -1 for its type's or its owner's. */
  color: number;
  /** The creation number of the region that a unit leads to if it is a waygate; -1 for none. */
  waygate: number;
  /** What a unit carries. */
  items: HeldItem[];
  /** The abilities a unit has another way than its type does. */
  abilities: HeldAbility[];
  /** The number of the map's item table it drops from; -1 for its own Drops. */
  dropTable: number;
  /** What it drops, one item of each set. */
  drops: DropSet[];
  /** What one picked by chance turns into; null for any other thing. */
  random: RandomPick | null;
};

/** Where a thing goes. */
export type ThingSpot = {
  /** Its number. */
  number: number;
  /** Where it goes. */
  x: number;
  /** Where it goes. */
  y: number;
};

/** All placed things, in less room than one by one: a map has many thousands, and most of what one has others have too. So that is there once, and the rest by columns, each with a value a thing. A map's 14,000 trees and doodads took 5.5 MB one by one, and longer to cross the bridge than to be worked out (measured 2026-12-26). */
export type ThingTable = {
  /** What the things have that others can have too, each once. */
  looks: ThingLook[];
  /** Where in Looks each thing's is. */
  look: number[];
  /** The things' numbers, PlacedThing.Number. */
  number: number[];
  /** The names triggers use for them; empty for one without. */
  ref: string[];
  /** Where they stand. */
  x: number[];
  /** Where they stand. */
  y: number[];
  /** Where they stand. */
  z: number[];
  /** Their facings. */
  facing: number[];
  /** Their scales along x. */
  scaleX: number[];
  /** Their scales along y. */
  scaleY: number[];
  /** Their scales along z. */
  scaleZ: number[];
  /** How far they are turned about their own x. */
  roll: number[];
  /** How far they are turned about their own y. */
  pitch: number[];
  /** How far their selection circles are across. */
  circle: number[];
  /** The scales the map has for them. */
  scale: number[];
  /** The facings the map has for them; Facing again for one without. */
  fileFacing: number[];
};

/** A value of a placed thing that can be set (ThingValues). A thing has only those that count for it in the game. */
export type ThingValue = "x" | "y" | "z" | "facing" | "scaleX" | "scaleY" | "scaleZ" | "variation" | "fixedHeight" | "life" | "owner" | "health" | "mana" | "gold" | "acquisition" | "level" | "strength" | "agility" | "intelligence" | "color" | "waygate" | "items" | "abilities" | "drops" | "random";

/** What to change of placed things, as ThingProperties has it; what is null stays as each has it. */
export type ThingValues = {
  /** Where it stands. */
  x?: number | null;
  /** Where it stands. */
  y?: number | null;
  /** How high a doodad or destructable stands, which it then keeps. */
  z?: number | null;
  /** Its facing, in degrees. */
  facing?: number | null;
  /** Its scale along x. */
  scaleX?: number | null;
  /** Its scale along y. */
  scaleY?: number | null;
  /** Its scale along z. */
  scaleZ?: number | null;
  /** Its variation. */
  variation?: number | null;
  /** The type whose looks it has; empty for its own. */
  skin?: string | null;
  /** Whether it keeps its height; false puts it on the ground. */
  fixedHeight?: boolean | null;
  /** A destructable's life, in percent. */
  life?: number | null;
  /** A unit's player. */
  owner?: number | null;
  /** A unit's life, in percent. */
  health?: number | null;
  /** A unit's mana. */
  mana?: number | null;
  /** A gold mine's gold. */
  gold?: number | null;
  /** How far a unit sees enemies to fight. */
  acquisition?: number | null;
  /** A hero's level. */
  level?: number | null;
  /** A hero's strength. */
  strength?: number | null;
  /** A hero's agility. */
  agility?: number | null;
  /** A hero's intelligence. */
  intelligence?: number | null;
  /** The player whose colour a unit has. */
  color?: number | null;
  /** The creation number of the region a waygate leads to. */
  waygate?: number | null;
  /** What a unit carries. */
  items?: HeldItem[] | null;
  /** The abilities a unit has another way than its type does. */
  abilities?: HeldAbility[] | null;
  /** The number of the map's item table a unit or destructable drops from, instead of its own drops. */
  dropTable?: number | null;
  /** What a unit or destructable drops. No other thing is given any. */
  drops?: DropSet[] | null;
  /** What one picked by chance turns into. */
  random?: RandomPick | null;
};

/** Placed things. */
export type ThingsArgs = {
  /** Their numbers. */
  numbers: number[];
};

/** A tileset. */
export type TilesetArgs = {
  /** Its letter. */
  tileset: string;
};

/** A tileset a map can take, with the tiles and cliff types World Editor starts it with. */
export type TilesetKind = {
  /** Its letter, `L`. */
  letter: string;
  /** Its name, `Lordaeron Summer`. */
  name: string;
  /** Its own tiles' ids, in their order. */
  tiles: string[];
  /** Its own cliff types' ids, in their order. */
  cliffs: string[];
  /** The graphics modes that have its tiles' textures: four tilesets have none in Classic (3.0.1). */
  modes: GraphicsMode[];
};

/** A tileset for the map. */
export type TilesetPlan = {
  /** Its letter, which gives the map its water, light and blight. */
  tileset: string;
  /** The ids of its tiles, in order. */
  tiles: string[];
  /** The ids of its cliff types, in order. */
  cliffs: string[];
  /** What the corners with a tile get in its place, by its id; one not named here is kept. */
  replaceTiles: Record<string, string>;
  /** The same for cliff types. */
  replaceCliffs: Record<string, string>;
};

/** What a map's tileset is made of, and everything it can be made of. */
export type TilesetView = {
  /** The letter of the map's tileset. */
  tileset: string;
  /** The tiles the map lists, in its order. */
  tiles: TypeUse[];
  /** The cliff types the map lists, in its order. */
  cliffs: TypeUse[];
  /** The game's tilesets. */
  tilesets: TilesetKind[];
  /** Every tile of the game. */
  allTiles: GroundTile[];
  /** Every cliff type of the game. */
  allCliffs: CliffKind[];
};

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

/** An item of the trigger tree. */
export type TreeItem = {
  /** Its id. */
  id: number;
  /** The id of the category it is in; null for the map itself. */
  parent: number | null;
  /** What it is. */
  kind: TriggerItemKind;
  /** Its name. */
  name: string;
  /** False for a trigger that is switched off. */
  enabled: boolean;
  /** Whether World Editor shows a category open. */
  expanded: boolean;
};

/** What an item of the trigger tree is. */
export type TriggerItemKind = "root" | "category" | "trigger" | "custom" | "script" | "comment" | "variable";

/** What changes about a trigger; each left out stays as it is. */
export type TriggerOptions = {
  /** Whether it is enabled. */
  enabled?: boolean | null;
  /** Whether it is on when the game starts. */
  initiallyOn?: boolean | null;
  /** Whether a trigger that is text runs when the game starts. */
  runOnInit?: boolean | null;
  /** Its comment. */
  description?: string | null;
};

/** The trigger editor's tree, and what else there is one of in a map. */
export type TriggerTree = {
  /** The map, then every item, each with the category it is in, in their order. */
  items: TreeItem[];
  /** Why the triggers cannot be edited; null when they can. */
  problem: string | null;
  /** The comment on the map's own script. */
  headerComment: string;
  /** The map's own script. */
  headerCode: string;
  /** What its scripts are in. */
  language: MapLanguage;
};

/** A trigger or a script that uses something on the map. */
export type TriggerUser = {
  /** Its id; the map's own for the map's script. */
  id: number;
  /** Its name. */
  name: string;
  /** Whether it names it in a text of the user's, which follows no change. */
  inText: boolean;
};

/** What uses some things on the map. */
export type TriggerUses = {
  /** The triggers and scripts that name one, in the tree's order. */
  users: TriggerUser[];
  /** The names of the triggers that would miss a value without them. Until each has another, the script keeps the triggers it has. */
  emptied: string[];
};

/** A trigger, a script or a comment. */
export type TriggerView = {
  /** Its id. */
  id: number;
  /** What it is. */
  kind: TriggerItemKind;
  /** Its name. */
  name: string;
  /** Its comment. */
  description: string;
  /** Whether it is enabled. */
  enabled: boolean;
  /** Whether it is on when the game starts. */
  initiallyOn: boolean;
  /** Whether a trigger that is text runs when the game starts. */
  runOnInit: boolean;
  /** Its events. */
  events: FunctionView[];
  /** Its conditions. */
  conditions: FunctionView[];
  /** Its actions. */
  actions: FunctionView[];
  /** The text of a script, or of a trigger that is text; null for the other kinds. */
  code: string | null;
};

/** Why a message about the map's triggers is refused. */
export type TriggersError = "noCatalog" | "triggersReadOnly" | "notThere" | "badName" | "nameTaken" | "badTriggerValue" | "badTriggerText" | "badPlace";

/** Things to turn. */
export type TurnArgs = {
  /** Their numbers. */
  numbers: number[];
  /** How far, counter-clockwise for who looks against the line they turn about. */
  degrees: number;
  /** Whether they turn about their middle, else each where it stands. They tilt each where it stands. */
  together: boolean;
  /** What they turn about. Only doodads and destructables tilt; units and items among them stay as they are. */
  about?: TurnAxis;
  /** Whether they may come to stand in others; else that is refused. */
  overlap?: boolean;
};

/** What things are turned about. */
export type TurnAxis = "up" | "east" | "north";

/** What `light.turn` takes. */
export type TurnLightArgs = {
  /** Which light. */
  kind: LightKind;
  /** Whether the map has its own. */
  on: boolean;
  /** The graphics mode the map shows in: a new one starts from the light it has there. */
  mode: GraphicsMode;
};

/** How the things of a type turn. */
export type Turning = "freely" | "quarters" | "never";

/** What a thing's type keeps it to, whatever its file or the user says. The page shows by this how a thing will stand before the core has put it there. */
export type TypeLimits = {
  /** The cells along x of the pathing texture that it keeps to a grid by, as that lies unturned; 0 for one that stands anywhere. */
  cellsX: number;
  /** The same along y. */
  cellsY: number;
  /** How it turns. A building faces any way, but its texture always lies the same. */
  turns: Turning;
  /** What the game makes of its scale; null for one that is as large as its file says. */
  scales: ScaleLimits | null;
  /** Whether it stands on the water. One whose height the file fixes does not. */
  floats: Floating;
  /** How it stands on a slope; null for one that stands upright on the ground at its middle. */
  footing: Footing | null;
  /** The bits of a pathing cell (PathingRules) that it does not stand on with any part of it (BarredGround). */
  bars: number;
};

/** A tile or cliff type the map lists. */
export type TypeUse = {
  /** Its id. */
  id: string;
  /** How many of the map's corners have it. */
  corners: number;
};

/** What `terminal.write` takes. */
export type TypedArgs = {
  /** The shell that runs. */
  id: number;
  /** What was typed. */
  text: string;
};

/** A unit, building, item or ability that some players do not have. */
export type UnavailableTech = {
  /** Its id. */
  id: string;
  /** Who. */
  players: number[];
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

/** A level of an upgrade that is not as in the game for some players. */
export type UpgradeLevel = {
  /** The upgrade's id. */
  id: string;
  /** The level, from 1. */
  level: number;
  /** What it is. */
  state: UpgradeState;
  /** For whom. */
  players: number[];
};

/** A level of an upgrade, or all of them. */
export type UpgradePlace = {
  /** The upgrade's id. */
  id: string;
  /** The level, from 1; null for all. */
  level?: number | null;
};

/** What there is of a level of an upgrade. */
export type UpgradeState = "unavailable" | "available" | "researched";

/** What `imports.upload` takes: a file the page was given, such as one dropped on it, or a piece of it. It gives a number for the file, which `imports.add` takes once all of it is there. */
export type UploadArgs = {
  /** The piece. */
  bytes: string;
  /** The number the first piece got; null for that one. */
  upload?: number | null;
};

/** What `mapSettings.useForces` takes. */
export type UseForcesArgs = {
  /** Whether the map has forces of its own. Without, it has one with everybody in it; null to leave it. */
  custom?: boolean | null;
  /** Whether nobody can change the players before the game; null to leave it. */
  fixed?: boolean | null;
};

/** Things on the map. */
export type UsesArgs = {
  /** Their names in the script, such as `gg_snd_Horn`. */
  names: string[];
};

/** What a variable is. */
export type VariableInput = {
  /** Its name: a letter, then letters, digits and `_`, which is not the last. It does not start with `gg_`, as the names of the things on the map do. */
  name: string;
  /** Its type's key. */
  type: string;
  /** Whether it is an array. */
  isArray: boolean;
  /** An array's size; not looked at for any other. */
  size: number;
  /** What it starts with, as the map's file has it; empty for what its type starts with. */
  initial: string;
};

/** A type a variable can have. */
export type VariableType = {
  /** Its key. */
  key: string;
  /** Its name. */
  title: string;
  /** The values it has names for, which such a variable can start with. */
  presets: Choice[];
  /** Whether it can start with a value that is typed in. */
  value: boolean;
  /** Whether that value can have several lines. */
  lines: boolean;
  /** The kind of the object whose id that value is; null for any other value. */
  object: Kind | null;
};

/** A variable. */
export type VariableView = {
  /** Its id. */
  id: number;
  /** Its name. */
  name: string;
  /** Its type's key. */
  type: string;
  /** Its type's name. */
  typeTitle: string;
  /** Whether it is an array. */
  isArray: boolean;
  /** An array's size. */
  size: number;
  /** What it starts with, as the map's file has it; empty for what its type starts with. */
  initial: string;
  /** A typed one as its box starts: a text of the strings file as that text. Else empty. */
  typed: string;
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

/** A weather a region can have. */
export type WeatherKind = {
  /** Its id, `RAhr`. */
  id: string;
  /** Its name, from World Editor's strings. */
  name: string;
};

/** The colours the window has from the page's theme, each `#rrggbb`. */
export type WindowColors = {
  /** What is between the page's panels: the window's background until the page has painted. */
  gutter: string;
  /** The panels' border, for the window's frame. */
  border: string;
};

/** Why a message about the window is refused. */
export type WindowError = "noLog";

/** How the window is. */
export type WindowState = {
  /** Whether it is maximized. */
  maximized: boolean;
};

/** What `settings.write` takes. */
export type WriteArgs = {
  /** The file's place in the folder, one of SettingsRules.Writable. */
  file: string;
  /** Its new text. */
  text: string;
  /** What the file had when the new text was made from it, for one that people edit too. When it has something else by now, it is not written, and that is the answer. Null for a file that is written whatever it has. */
  from?: FileText | null;
};
