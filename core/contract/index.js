// Written by tools/MoonwellEditor.Contract of moonwell-editor-core from its C# types. Do not edit it.

export const playerRules = Object.freeze({
  colors: [16712451,17151,1828794,5570689,16776192,16747021,2211840,14965936,9737879,8306930,1073735,5188357,10223616,195,60415,12386559,15519111,16229771,12582785,14399723,5197909,15528191,30750,10841908],
  neutralColor: 3026222,
  neutralHostile: 24,
  neutralPassive: 27,
});

export const objectRules = Object.freeze({
  kinds: ["unit","item","destructable","doodad","ability","buff","upgrade"],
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
