// Written by tools/MoonwellEditor.Contract of moonwell-editor-core from its C# types. Do not edit it.

export const settingsRules = Object.freeze({
  writable: "^(?:settings\\.json|hotkeys\\.json|themes/[A-Za-z0-9][A-Za-z0-9 ._-]*\\.json|schemas/[A-Za-z0-9][A-Za-z0-9 ._-]*\\.schema\\.json)(?![\\s\\S])",
  gameFolder: "game.folder",
  reopenLastMap: "editor.reopenLastMap",
  scale: "appearance.uiScale",
  scales: [80,100,120],
  defaultScale: 100,
  lastTheme: "lastTheme",
  gutterVariable: "--background-gutter",
  borderVariable: "--border-normal",
  defaultColors: {"gutter":"#0a0909","border":"#373636"},
});

export const playerRules = Object.freeze({
  colors: [16712451,17151,1828794,5570689,16776192,16747021,2211840,14965936,9737879,8306930,1073735,5188357,10223616,195,60415,12386559,15519111,16229771,12582785,14399723,5197909,15528191,30750,10841908],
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

export const objectRules = Object.freeze({
  kinds: ["unit","item","destructable","doodad","ability","buff","upgrade"],
  nameFields: {"unit":["unam"],"item":["unam"],"destructable":["bnam"],"doodad":["dnam"],"ability":["anam"],"buff":["ftip","fnam"],"upgrade":["gnam"]},
  mostLevels: 2000,
  listKinds: {"ability":["ability"],"unit":["unit"],"item":["item"],"upgrade":["upgrade"],"buff":["buff"],"object":["unit","upgrade"]},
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
  notFloatable: 64,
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

export const lightRules = Object.freeze({
  hoursInDay: 24,
  mostIntensity: 9.999999,
});
