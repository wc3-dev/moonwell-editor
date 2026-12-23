// @vitest-environment jsdom
import { beforeEach, describe, expect, it, vi } from "vitest";
import type { PlacedThing, Scene } from "../bridge/index.ts";
import type { Shown } from "./gl/renderer.ts";
import { allLayers } from "./layers.ts";
import { MapView } from "./mapView.ts";
import { footman, terrainBytes } from "./testing.ts";

/** Stands in for what draws: it says what it was made with, and what it was told since. */
type Drawer = { shown: Shown; near: [number, number]; told: string[]; frames: number };
const drawers = vi.hoisted((): Drawer[] => []);
const under = vi.hoisted(() => ({ number: 0 }));

vi.mock("./gl/renderer.ts", () => ({
  MapRenderer: class {
    readonly told: string[] = [];
    readonly moving = false;
    frames = 0;
    constructor(
      _: unknown,
      readonly shown: Shown,
      __: unknown,
      readonly near: [number, number],
    ) {
      drawers.push(this);
    }
    update = (part: string) => this.told.push(part);
    updateThings = async () => this.told.push("things");
    draw = () => this.frames++;
    pickAt = () => under.number;
    picture = () => null;
    dispose = () => this.told.push("gone");
  },
}));

const lost = { now: false };
const gl = {
  isContextLost: () => lost.now,
  getExtension: () => null,
  getParameter: () => "A graphics card",
  clearColor: () => {},
  clear: () => {},
};
let view: MapView;
let moves: number;

beforeEach(() => {
  drawers.length = 0;
  under.number = 0;
  lost.now = false;
  moves = 0;
  view = new MapView({ file: (path) => path, moved: () => moves++, changed: () => {} });
  view.canvas.getContext = (() => gl) as never;
});

/** A flat map of 4 by 4 tiles from the origin. */
const ground = terrainBytes(5, 5, () => 0);
const flat = (change: Partial<Scene> = {}) =>
  ({
    mode: "de",
    columns: 5,
    rows: 5,
    left: 0,
    bottom: 0,
    regions: [],
    cameras: [],
    ...change,
  }) as Scene;
const start = (player: number, x: number, y: number) =>
  footman({ kind: "startLocation", player, x, y });
const at = () => [view.camera.x, view.camera.y];
function drawer(): Drawer {
  const last = drawers.at(-1);
  if (!last) throw new Error("Nothing draws.");
  return last;
}

describe("the camera", () => {
  it("starts over player 1's start location, else the map's middle", () => {
    view.show("A", flat(), ground, [start(1, 10, 20), start(0, 100, 200)]);
    expect(at()).toEqual([100, 200]);
    expect(drawer().near).toEqual([100, 200]);
    view.show("B", flat(), ground, [start(1, 10, 20)]);
    expect(at()).toEqual([256, 256]);
  });

  it("stays when the map is drawn anew, as in another graphics mode", () => {
    view.show("A", flat(), ground, []);
    view.move({ ...view.camera, x: 40, distance: 700 });
    view.show("A", flat({ mode: "sd" }), ground, []);
    expect([...at(), view.camera.distance]).toEqual([40, 256, 700]);
  });

  it("looks at the ground, however high that is", () => {
    const hill = terrainBytes(5, 5, () => 300);
    view.show("A", flat(), hill, []);
    expect(view.camera.z).toBe(300);
    view.move({ ...view.camera, z: 0 });
    expect(view.camera.z).toBe(300);
  });

  it("says when it moved", () => {
    view.show("A", flat(), ground, []);
    const before = moves;
    view.move({ ...view.camera, x: 1 });
    expect(moves).toBe(before + 1);
  });
});

describe("what is drawn", () => {
  it("is kept while only the placed things are others", () => {
    const scene = flat();
    const things = [footman()];
    view.show("A", scene, ground, things);
    view.show("A", scene, ground, things);
    expect(drawer().told).toEqual([]);

    const moved = [footman({ x: 9 })];
    view.show("A", scene, ground, moved);
    expect(drawers).toHaveLength(1);
    expect(drawer().told).toEqual(["things"]);
    expect(drawer().shown.things).toBe(moved);
  });

  it("is the same after the graphics context was lost, with every change since the map was opened", () => {
    const scene = flat();
    const later = [footman({ x: 9 })];
    const layers = { ...allLayers, water: false };
    view.show("A", scene, ground, [footman()]);
    view.show("A", scene, ground, later);
    view.layers = layers;
    view.highlight(later);
    view.mark("gg_rct_Spawn");
    view.move({ ...view.camera, x: 40 });

    lost.now = true;
    view.canvas.dispatchEvent(new Event("webglcontextlost", { cancelable: true }));
    expect(drawer().told.at(-1)).toBe("gone");
    lost.now = false;
    view.canvas.dispatchEvent(new Event("webglcontextrestored"));

    expect(drawers).toHaveLength(2);
    expect(drawer().shown).toMatchObject({ scene, layers, marked: "gg_rct_Spawn" });
    expect(drawer().shown.things).toBe(later);
    expect(drawer().shown.highlighted).toBe(later);
    expect(drawer().near).toEqual([40, 256]);
  });

  it("has the layers chosen before the map was there", () => {
    const layers = { ...allLayers, grid: "large" } as const;
    view.layers = layers;
    view.show("A", flat(), ground, []);
    expect(drawer().shown.layers).toBe(layers);
  });

  it("keeps the pathing in another mode, but not in another map", () => {
    const pathing = new ArrayBuffer(8 + 1);
    new DataView(pathing).setInt32(0, 1, true);
    new DataView(pathing).setInt32(4, 1, true);
    view.show("A", flat(), ground, []);
    view.setPathing(pathing);
    expect(drawer().told).toEqual(["pathing"]);
    const { pathing: cells } = drawer().shown;
    view.show("A", flat({ mode: "sd" }), ground, []);
    expect(drawer().shown.pathing).toBe(cells);
    view.show("B", flat(), ground, []);
    expect(drawer().shown.pathing).toBeNull();
  });

  it("is nothing for a map without terrain, or once cleared", () => {
    view.show("A", flat({ columns: 0, rows: 0 }), new ArrayBuffer(8), []);
    expect(drawers).toHaveLength(0);
    view.show("B", flat(), ground, []);
    view.clear();
    expect(drawer().told).toEqual(["gone"]);
    expect([view.map, view.edges]).toEqual(["", null]);
  });
});

describe("in a page", () => {
  const frame = () => new Promise((resolve) => requestAnimationFrame(resolve));

  it("draws only while the page shows, and keeps what it has loaded", async () => {
    const holder = document.createElement("div");
    view.show("A", flat(), ground, []);
    await frame();
    expect(drawer().frames).toBe(0);

    const leave = view.attach(holder);
    await frame();
    expect(holder.contains(view.canvas)).toBe(true);
    const { frames } = drawer();
    expect(frames).toBeGreaterThan(0);

    leave();
    view.move({ ...view.camera, x: 1 });
    await frame();
    expect(holder.contains(view.canvas)).toBe(false);
    expect(drawer().frames).toBe(frames);

    view.attach(holder);
    await frame();
    expect(drawers).toHaveLength(1);
    expect(drawer().frames).toBeGreaterThan(frames);
  });
});

describe("what is under the mouse", () => {
  const region = { ref: "gg_rct_Spawn", left: 0, bottom: 0, right: 512, top: 512 };
  const camera = { ref: "gg_cam_Intro", x: 256, y: 256 };
  const middle = { clientX: 150, clientY: 75 };
  const show = (things: PlacedThing[] = []) =>
    view.show(
      "A",
      flat({ regions: [region], cameras: [camera] } as unknown as Partial<Scene>),
      ground,
      things,
    );

  beforeEach(() => {
    view.canvas.getBoundingClientRect = () => new DOMRect(0, 0, 300, 150);
  });

  it("is a thing by its number, the camera and region there, and the ground", () => {
    const things = [footman(), footman({ number: 2 })];
    show(things);
    under.number = 2;
    const found = view.under(middle);
    expect(found?.thing).toBe(things[1]);
    expect([found?.camera?.ref, found?.region?.ref]).toEqual(["gg_cam_Intro", "gg_rct_Spawn"]);
    expect(found?.ground?.map((each) => Math.round(each) + 0)).toEqual([256, 256, 0]);
  });

  it("is no region or camera that does not show", () => {
    show();
    view.layers = { ...allLayers, regions: false, cameras: false };
    expect(view.under(middle)).toMatchObject({ thing: null, camera: null, region: null });
  });

  it("is nothing with no map, or without 3D", () => {
    expect(view.under(middle)).toBeNull();
    view = new MapView({ file: (path) => path, moved: () => {}, changed: () => {} });
    view.canvas.getContext = () => null;
    show();
    expect([view.graphics, view.under(middle)]).toEqual(["none", null]);
  });
});
