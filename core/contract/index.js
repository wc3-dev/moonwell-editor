// Written by tools/MoonwellEditor.Contract from its C# types. Do not edit it.

export const settingsRules = Object.freeze({
  writable: "^(?:settings\\.json|hotkeys\\.json|themes/[A-Za-z0-9][A-Za-z0-9 ._-]*\\.json|schemas/[A-Za-z0-9][A-Za-z0-9 ._-]*\\.schema\\.json)(?![\\s\\S])",
  gameFolder: "game.folder",
  reopenLastMap: "editor.reopenLastMap",
  checkForUpdates: "editor.checkForUpdates",
  graphicsMode: "game.graphicsMode",
  defaultGraphicsMode: "de",
  scale: "appearance.uiScale",
  scales: [80,100,120],
  defaultScale: 100,
  lastTheme: "lastTheme",
  gutterVariable: "--background-gutter",
  borderVariable: "--border-normal",
  defaultColors: {"gutter":"#0a0909","border":"#373636"},
});

export const playerRules = Object.freeze({
  colors: [16712451,17151,1828794,5570689,16776192,16747021,2211840,14965936,9737879,8306930,1073735,5188357,10223616,195,60415,12386559,15519367,16229772,12648321,14465516,5197909,15528191,30750,10842164],
  neutralColor: 3026222,
  neutralHostile: 24,
  neutralPassive: 27,
});

export const newMapRules = Object.freeze({
  size: 64,
  tileset: "L",
  cliffLevel: 2,
  highestCliffLevel: 14,
  marginLeft: 6,
  marginRight: 6,
  marginBottom: 4,
  marginTop: 8,
});

export const compositeMapRules = Object.freeze({
  blend: 4,
  blends: [0,2,4,8,16],
});

export const objectRules = Object.freeze({
  kinds: ["unit","item","destructable","doodad","ability","buff","upgrade"],
  nameFields: {"unit":["unam"],"item":["unam"],"destructable":["bnam"],"doodad":["dnam"],"ability":["anam"],"buff":["ftip","fnam"],"upgrade":["gnam"]},
  mostLevels: 2000,
  listKinds: {"ability":["ability"],"unit":["unit"],"item":["item"],"upgrade":["upgrade"],"buff":["buff"],"object":["unit","upgrade"]},
  sharedIds: ["doodad","destructable"],
  id: "^[\\x21-\\x2B\\x2D-\\x7E]{4}(?![\\s\\S])",
});

export const groundRules = Object.freeze({
  tileSize: 128,
  layers: 4,
  noLayer: 255,
  drawn: 1,
  outside: 2,
  rampGround: 4,
  wet: 8,
  foam: 16,
  quartersAcross: 4,
});

export const pathingRules = Object.freeze({
  cellSize: 32,
  notWalkable: 2,
  notFlyable: 4,
  notBuildable: 8,
  blighted: 32,
  notFloatable: 64,
  notSwimmable: 128,
  cliff: 256,
  water: 512,
});

export const thingRules = Object.freeze({
  startLocation: "sloc",
  randomUnit: "uDNR",
  randomBuilding: "bDNR",
  randomItem: "iDNR",
  goldMine: "ngol",
  unknownModel: "Objects\\InvalidObject\\InvalidObject.mdl",
  leastScale: 0.1,
  mostScale: 10,
  grid: 64,
  facing: 270,
  itemSlots: 6,
});

export const toolRules = Object.freeze({
  largestBrush: 8,
  mostTiles: 64,
  mostCliffTypes: 15,
  leastSize: 32,
  mostSize: 480,
  sizeStep: 32,
  leastPlayable: 16,
  minimapSize: 256,
  regionGrid: 32,
});

export const mapPlayerRules = Object.freeze({
  most: 24,
  nameLength: 32,
});

export const lightRules = Object.freeze({
  hoursInDay: 24,
  mostIntensity: 9.999999,
});

export const importRules = Object.freeze({
  roots: ["war3mapImported","war3campImported","_HD.w3mod","_DE.w3mod","_Teen.w3mod","_Locales"],
  locales: ["enUS","deDE","esES","frFR","itIT","koKR","plPL","ruRU","zhCN","zhTW","esMX","ptBR"],
});

export const soundRules = Object.freeze({
  mostName: 83,
  mostVolume: 127,
  mostFade: 127,
  leastPitch: 0.1,
  mostPitch: 2,
  mostDistance: 100000,
  channels: 23,
  extensions: [".wav",".mp3",".ogg",".flac"],
  effects: ["DefaultEAXON","SpellsEAX","DoodadsEAX","CombatSoundsEAX","MissilesEAX","KotoDrumsEAX","HeroAcksEAX"],
});

export const aiRules = Object.freeze({
  heroes: 3,
  heroLevels: 10,
  firstHero: "1HIA",
  secondHero: "2HIA",
  thirdHero: "3HIA",
  anyTown: -1,
  mainTown: 0,
  firstMine: -3,
  mostTowns: 11,
  allWorkers: -1,
  workersNotAttacking: -2,
  allUnits: -1,
  firstHeroOnly: 1095319880,
  always: -1,
  ownCondition: -2,
  mostUnits: 999,
  mostSeconds: 99999,
});
