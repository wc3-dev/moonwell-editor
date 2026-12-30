/** For the tests of the drawing: terrains and things made by hand, and a screen of another scale. */
import { vi } from "vitest";
import type { CameraMark, PlacedThing, RegionMark, TypeLimits } from "../bridge/index.ts";

export { anyGl } from "./gl/testing.ts";

/** The bytes before the first corner: which corner that is, and how many there are. */
const head = 16;

/**
 * Terrain bytes as the core writes them: the first corner, columns, rows, ground, relief, water, layers, tiles and baked
 * shadows (the first quarter of a tile's quarter in shadow).
 */
export function terrainBytes(
  columns: number,
  rows: number,
  ground: (index: number) => number,
  water: (index: number) => number = () => Number.NaN,
  [left, bottom]: [column: number, row: number] = [0, 0],
): ArrayBuffer {
  const corners = columns * rows;
  const tiles = (columns - 1) * (rows - 1);
  const buffer = new ArrayBuffer(head + corners * 12 + tiles * 25);
  const view = new DataView(buffer);
  [left, bottom, columns, rows].forEach((each, at) => {
    view.setInt32(at * 4, each, true);
  });
  for (let i = 0; i < corners; i++) {
    view.setFloat32(head + i * 4, ground(i), true);
    view.setFloat32(head + corners * 4 + i * 4, ground(i) / 2, true);
    view.setFloat32(head + corners * 8 + i * 4, water(i), true);
  }
  const layers = new Uint8Array(buffer, head + corners * 12, tiles * 8);
  layers.fill(255);
  layers.set([3, 19], 0);
  new Uint8Array(buffer, head + corners * 12 + tiles * 8, tiles).fill(1);
  new Uint8Array(buffer, head + corners * 12 + tiles * 9, tiles * 16)[0] = 255;
  return buffer;
}

/** A Footman of player 1 in the middle of the map, but for what `change` says. */
export function footman(change: Partial<PlacedThing> = {}): PlacedThing {
  return {
    number: 1,
    kind: "unit",
    typeId: "hfoo",
    name: "Footman",
    ref: "gg_unit_hfoo_0001",
    x: 0,
    y: 0,
    z: 0,
    facing: 0,
    scaleX: 1,
    scaleY: 1,
    scaleZ: 1,
    model: "units\\human\\Footman\\Footman.mdl",
    texture: null,
    player: 0,
    owner: 0,
    tint: 0xffffff,
    variation: 0,
    shadow: null,
    dead: false,
    roll: 0,
    pitch: 0,
    animation: "",
    under: null,
    circle: 0,
    scale: 1,
    fileFacing: null,
    body: null,
    limits: null,
    ...change,
  };
}

/** What a type keeps its things to that keeps them to nothing, but for what `change` says. */
export function limitsOf(change: Partial<TypeLimits> = {}): TypeLimits {
  return {
    ...{ cellsX: 0, cellsY: 0, turns: "freely", scales: null, floats: "never", footing: null },
    walks: false,
    ...change,
  };
}

/** A region of four by four tiles from the origin, but for what `change` says. */
export function regionMark(change: Partial<RegionMark> = {}): RegionMark {
  return {
    number: 1,
    name: "Spawn",
    ref: "gg_rct_Spawn",
    left: 0,
    bottom: 0,
    right: 512,
    top: 512,
    color: 0x8080ff,
    creation: 0,
    weather: "",
    sound: "",
    ...change,
  };
}

/** A camera over the origin, as the game's own looks, but for what `change` says. */
export function cameraMark(change: Partial<CameraMark> = {}): CameraMark {
  return {
    number: 1,
    name: "Intro",
    ref: "gg_cam_Intro",
    x: 0,
    y: 0,
    z: 0,
    rotation: 90,
    angleOfAttack: 304,
    distance: 1650,
    fieldOfView: 70,
    roll: 0,
    farZ: 5000,
    nearZ: 100,
    localPitch: 0,
    localYaw: 0,
    localRoll: 0,
    ...change,
  };
}

/**
 * Puts a `ResizeObserver` in the page that tells, as a browser's does, when what it watches of an element has another size, and
 * gives what moves the window to a screen of another scale: nothing has another size there but in the screen's pixels.
 */
export function fakeScreen(): (scale: number) => void {
  const told: (() => void)[] = [];
  class Observer {
    readonly #tell: (entries: object[]) => void;
    constructor(tell: (entries: object[]) => void) {
      this.#tell = tell;
    }
    observe({ clientWidth, clientHeight }: Element, { box }: ResizeObserverOptions = {}): void {
      if (box !== "device-pixel-content-box") return;
      told.push(() => {
        const inScreen = (length: number) => Math.round(length * devicePixelRatio);
        const size = { inlineSize: inScreen(clientWidth), blockSize: inScreen(clientHeight) };
        this.#tell([{ devicePixelContentBoxSize: [size] }]);
      });
    }
    unobserve(): void {}
    disconnect(): void {}
  }
  vi.stubGlobal("ResizeObserver", Observer);
  return (scale) => {
    vi.stubGlobal("devicePixelRatio", scale);
    for (const tell of told) tell();
  };
}
