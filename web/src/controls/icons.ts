/** The page's own icons: what its buttons do and what stands in its lists. Those of World Editor are in `drawings.ts`. */

import comment from "./drawings/Actions-Comment.svg?raw";
import dialog from "./drawings/Actions-Dialog.svg?raw";
import game from "./drawings/Actions-Game.svg?raw";
import hero from "./drawings/Actions-Hero.svg?raw";
import condition from "./drawings/Actions-Logical.svg?raw";
import player from "./drawings/Actions-Player.svg?raw";
import variable from "./drawings/Actions-SetVariables.svg?raw";
import sound from "./drawings/Actions-Sound.svg?raw";
import unitGroup from "./drawings/Actions-UnitGroup.svg?raw";
import eye from "./drawings/Actions-Visibility.svg?raw";
import clock from "./drawings/Events-Time.svg?raw";
import { drawn } from "./drawings.ts";
import action from "./icons/action.svg?raw";
import alliance from "./icons/alliance.svg?raw";
import arrowDown from "./icons/arrowDown.svg?raw";
import arrowLeft from "./icons/arrowLeft.svg?raw";
import arrowRight from "./icons/arrowRight.svg?raw";
import arrowUp from "./icons/arrowUp.svg?raw";
import boundary from "./icons/boundary.svg?raw";
import boundaryRemove from "./icons/boundaryRemove.svg?raw";
import castle from "./icons/castle.svg?raw";
import check from "./icons/check.svg?raw";
import chevronDown from "./icons/chevronDown.svg?raw";
import chevronLeft from "./icons/chevronLeft.svg?raw";
import chevronRight from "./icons/chevronRight.svg?raw";
import chevronUp from "./icons/chevronUp.svg?raw";
import chooseLike from "./icons/chooseLike.svg?raw";
import circle from "./icons/circle.svg?raw";
import cliffDown from "./icons/cliffDown.svg?raw";
import cliffDownTwo from "./icons/cliffDownTwo.svg?raw";
import cliffLevel from "./icons/cliffLevel.svg?raw";
import cliffUp from "./icons/cliffUp.svg?raw";
import cliffUpTwo from "./icons/cliffUpTwo.svg?raw";
import collapseAll from "./icons/collapseAll.svg?raw";
import commandCard from "./icons/commandCard.svg?raw";
import commentPlus from "./icons/commentPlus.svg?raw";
import copy from "./icons/copy.svg?raw";
import cut from "./icons/cut.svg?raw";
import deepWater from "./icons/deepWater.svg?raw";
import dice from "./icons/dice.svg?raw";
import duplicate from "./icons/duplicate.svg?raw";
import eraser from "./icons/eraser.svg?raw";
import expandAll from "./icons/expandAll.svg?raw";
import eyeOff from "./icons/eyeOff.svg?raw";
import file from "./icons/file.svg?raw";
import fileCode from "./icons/fileCode.svg?raw";
import fileInput from "./icons/fileInput.svg?raw";
import fileMissing from "./icons/fileMissing.svg?raw";
import fileOutput from "./icons/fileOutput.svg?raw";
import filePlus from "./icons/filePlus.svg?raw";
import files from "./icons/files.svg?raw";
import fileText from "./icons/fileText.svg?raw";
import filter from "./icons/filter.svg?raw";
import flag from "./icons/flag.svg?raw";
import folder from "./icons/folder.svg?raw";
import folderInput from "./icons/folderInput.svg?raw";
import folderOpen from "./icons/folderOpen.svg?raw";
import folderPlus from "./icons/folderPlus.svg?raw";
import glow from "./icons/glow.svg?raw";
import hammer from "./icons/hammer.svg?raw";
import house from "./icons/house.svg?raw";
import housePlus from "./icons/housePlus.svg?raw";
import image from "./icons/image.svg?raw";
import keyboard from "./icons/keyboard.svg?raw";
import leaf from "./icons/leaf.svg?raw";
import loading from "./icons/loading.svg?raw";
import lock from "./icons/lock.svg?raw";
import lockOpen from "./icons/lockOpen.svg?raw";
import lower from "./icons/lower.svg?raw";
import map from "./icons/map.svg?raw";
import mapFile from "./icons/mapFile.svg?raw";
import mapPlus from "./icons/mapPlus.svg?raw";
import minus from "./icons/minus.svg?raw";
import mirrorX from "./icons/mirrorX.svg?raw";
import mirrorY from "./icons/mirrorY.svg?raw";
import move from "./icons/move.svg?raw";
import moveVertical from "./icons/moveVertical.svg?raw";
import music from "./icons/music.svg?raw";
import noise from "./icons/noise.svg?raw";
import number from "./icons/number.svg?raw";
import openElsewhere from "./icons/openElsewhere.svg?raw";
import paint from "./icons/paint.svg?raw";
import panelBottom from "./icons/panelBottom.svg?raw";
import panelLeft from "./icons/panelLeft.svg?raw";
import panelRight from "./icons/panelRight.svg?raw";
import paste from "./icons/paste.svg?raw";
import paw from "./icons/paw.svg?raw";
import pencil from "./icons/pencil.svg?raw";
import pickaxe from "./icons/pickaxe.svg?raw";
import plateau from "./icons/plateau.svg?raw";
import play from "./icons/play.svg?raw";
import plus from "./icons/plus.svg?raw";
import pointer from "./icons/pointer.svg?raw";
import puzzle from "./icons/puzzle.svg?raw";
import raise from "./icons/raise.svg?raw";
import ramp from "./icons/ramp.svg?raw";
import replace from "./icons/replace.svg?raw";
import rotate from "./icons/rotate.svg?raw";
import rotateLeft from "./icons/rotateLeft.svg?raw";
import rotateRight from "./icons/rotateRight.svg?raw";
import roughen from "./icons/roughen.svg?raw";
import saveCopy from "./icons/saveCopy.svg?raw";
import scale from "./icons/scale.svg?raw";
import shovel from "./icons/shovel.svg?raw";
import skull from "./icons/skull.svg?raw";
import sliders from "./icons/sliders.svg?raw";
import smooth from "./icons/smooth.svg?raw";
import square from "./icons/square.svg?raw";
import stamp from "./icons/stamp.svg?raw";
import swords from "./icons/swords.svg?raw";
import target from "./icons/target.svg?raw";
import terminal from "./icons/terminal.svg?raw";
import trash from "./icons/trash.svg?raw";
import trigger from "./icons/trigger.svg?raw";
import warning from "./icons/warning.svg?raw";
import water from "./icons/water.svg?raw";
import windowClose from "./icons/windowClose.svg?raw";
import windowMaximize from "./icons/windowMaximize.svg?raw";
import windowMinimize from "./icons/windowMinimize.svg?raw";
import windowRestore from "./icons/windowRestore.svg?raw";
import x from "./icons/x.svg?raw";
import zeppelin from "./icons/zeppelin.svg?raw";

/** Each in the colour of the text beside it. Some are the pictures of World Editor's categories of functions. */
export const icons = {
  action: drawn(action),
  alliance: drawn(alliance),
  arrowDown: drawn(arrowDown),
  arrowLeft: drawn(arrowLeft),
  arrowRight: drawn(arrowRight),
  arrowUp: drawn(arrowUp),
  boundary: drawn(boundary),
  boundaryRemove: drawn(boundaryRemove),
  castle: drawn(castle),
  check: drawn(check),
  chevronDown: drawn(chevronDown),
  chevronLeft: drawn(chevronLeft),
  chevronRight: drawn(chevronRight),
  chevronUp: drawn(chevronUp),
  chooseLike: drawn(chooseLike),
  circle: drawn(circle),
  cliffDown: drawn(cliffDown),
  cliffDownTwo: drawn(cliffDownTwo),
  cliffLevel: drawn(cliffLevel),
  cliffUp: drawn(cliffUp),
  cliffUpTwo: drawn(cliffUpTwo),
  clock: drawn(clock),
  collapseAll: drawn(collapseAll),
  commandCard: drawn(commandCard),
  comment: drawn(comment),
  commentPlus: drawn(commentPlus),
  condition: drawn(condition),
  copy: drawn(copy),
  cut: drawn(cut),
  deepWater: drawn(deepWater),
  dialog: drawn(dialog),
  dice: drawn(dice),
  duplicate: drawn(duplicate),
  eraser: drawn(eraser),
  expandAll: drawn(expandAll),
  eye: drawn(eye),
  eyeOff: drawn(eyeOff),
  file: drawn(file),
  fileCode: drawn(fileCode),
  fileInput: drawn(fileInput),
  fileMissing: drawn(fileMissing),
  fileOutput: drawn(fileOutput),
  filePlus: drawn(filePlus),
  files: drawn(files),
  fileText: drawn(fileText),
  filter: drawn(filter),
  flag: drawn(flag),
  folder: drawn(folder),
  folderInput: drawn(folderInput),
  folderOpen: drawn(folderOpen),
  folderPlus: drawn(folderPlus),
  game: drawn(game),
  glow: drawn(glow),
  hammer: drawn(hammer),
  hero: drawn(hero),
  house: drawn(house),
  housePlus: drawn(housePlus),
  image: drawn(image),
  keyboard: drawn(keyboard),
  leaf: drawn(leaf),
  loading: drawn(loading),
  lock: drawn(lock),
  lockOpen: drawn(lockOpen),
  lower: drawn(lower),
  map: drawn(map),
  mapFile: drawn(mapFile),
  mapPlus: drawn(mapPlus),
  minus: drawn(minus),
  mirrorX: drawn(mirrorX),
  mirrorY: drawn(mirrorY),
  move: drawn(move),
  moveVertical: drawn(moveVertical),
  music: drawn(music),
  noise: drawn(noise),
  number: drawn(number),
  openElsewhere: drawn(openElsewhere),
  paint: drawn(paint),
  panelBottom: drawn(panelBottom),
  panelLeft: drawn(panelLeft),
  panelRight: drawn(panelRight),
  paste: drawn(paste),
  paw: drawn(paw),
  pencil: drawn(pencil),
  pickaxe: drawn(pickaxe),
  plateau: drawn(plateau),
  play: drawn(play),
  player: drawn(player),
  plus: drawn(plus),
  pointer: drawn(pointer),
  puzzle: drawn(puzzle),
  raise: drawn(raise),
  ramp: drawn(ramp),
  replace: drawn(replace),
  rotate: drawn(rotate),
  rotateLeft: drawn(rotateLeft),
  rotateRight: drawn(rotateRight),
  roughen: drawn(roughen),
  saveCopy: drawn(saveCopy),
  scale: drawn(scale),
  shovel: drawn(shovel),
  skull: drawn(skull),
  sliders: drawn(sliders),
  smooth: drawn(smooth),
  sound: drawn(sound),
  square: drawn(square),
  stamp: drawn(stamp),
  swords: drawn(swords),
  target: drawn(target),
  terminal: drawn(terminal),
  trash: drawn(trash),
  trigger: drawn(trigger),
  unitGroup: drawn(unitGroup),
  variable: drawn(variable),
  warning: drawn(warning),
  water: drawn(water),
  windowClose: drawn(windowClose),
  windowMaximize: drawn(windowMaximize),
  windowMinimize: drawn(windowMinimize),
  windowRestore: drawn(windowRestore),
  x: drawn(x),
  zeppelin: drawn(zeppelin),
};
