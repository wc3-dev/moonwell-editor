// @vitest-environment jsdom
import { flushSync } from "svelte";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { filesChanged } from "../bridge/index.ts";
import { answered } from "../bridge/testing.ts";
import { anyGl } from "../mapView/testing.ts";
import { type Desk, openTerrain } from "./desk.svelte.testing.ts";

vi.mock("../mapView/gl/program.ts", () => ({
  fullScreen: "",
  shaders: () => [],
  program: () => ({}),
  startPrograms: () => {},
  forgetPrograms: () => {},
  floatTexture: () => ({}),
  floatRows: () => {},
  maskTexture: () => ({}),
  byteTexture: () => ({}),
  numberTexture: () => ({}),
  plainTexture: () => ({}),
}));
vi.mock("./minimap.ts", () => ({ gamePicture: () => new Uint8Array([1, 2, 3]) }));

/** A texture of the ground, which a test can have come later. */
const grass = "Grass.blp";
const light = { toward: [0, 0, 1], color: [1, 1, 1], ambient: [0, 0, 0], sky: 0 };
const scene = {
  mode: "sd",
  textures: [{ tileId: "Lgrs", path: grass, extended: false }],
  water: { texture: "Water", frames: 1, rate: 15, tint: -1 },
  lights: { terrain: light, units: light, sky: "", waterSky: "" },
} as never;

let desk: Desk;
beforeEach(async () => {
  const { gl } = anyGl();
  vi.spyOn(HTMLCanvasElement.prototype, "getContext").mockImplementation((() => gl) as never);
  vi.stubGlobal("ImageData", class {});
  desk = await openTerrain({ scene, answers: { "terrain.minimapIsOld": () => answered(true) } });
  await desk.editor.view.allLoaded();
});
afterEach(() => {
  desk.stop();
  vi.restoreAllMocks();
  vi.unstubAllGlobals();
});

/** Imports the texture, which is only there once the function that it gives is called. */
function importSlowly(): () => void {
  const { promise, resolve } = Promise.withResolvers<void>();
  const { read } = desk.core;
  desk.core.read = async (address, use) => {
    if (address.includes("Grass")) await promise;
    return read(address, use);
  };
  filesChanged([grass]);
  flushSync();
  return resolve;
}
const sent = (message: string) => desk.sent.filter(([name]) => name === message).length;
const aWhile = () => new Promise((done) => setTimeout(done, 100));

describe("the game's minimap", () => {
  it("waits for a file that was imported right before the save", async () => {
    const comes = importSlowly();
    const saved = desk.editor.gameMinimap.freshen();
    await aWhile();
    expect(sent("keepMinimap")).toBe(0);
    comes();
    await saved;
    expect(sent("keepMinimap")).toBe(1);
  });

  it("waits so when the user asks for it, however long that takes", async () => {
    const comes = importSlowly();
    const made = desk.editor.gameMinimap.make();
    await aWhile();
    expect(sent("setMinimap")).toBe(0);
    comes();
    await made;
    expect(sent("setMinimap")).toBe(1);
  });

  it("is not made for a map that was opened meanwhile, or is on its way", async () => {
    const comes = importSlowly();
    const made = desk.editor.gameMinimap.make();
    await aWhile();
    desk.openAnother();
    comes();
    await made;
    Object.assign(desk.shell, { opening: true });
    await desk.editor.gameMinimap.make();
    await desk.editor.gameMinimap.freshen();
    expect([sent("setMinimap"), sent("keepMinimap")]).toEqual([0, 0]);
  });

  it("holds up no save of a map that only another page has shown", async () => {
    // The Terrain page is left with the map before drawn.
    desk.stop();
    desk.openAnother();
    desk.core.read = () => new Promise(() => {});
    const scenes = () => desk.core.asked.filter(({ command }) => command === "terrain.scene");
    const before = scenes().length;
    const saved = vi.fn();
    void desk.editor.gameMinimap.freshen().then(saved);
    await aWhile();
    expect(saved).toHaveBeenCalled();
    expect([scenes().length, sent("keepMinimap")]).toEqual([before, 0]);
  });

  it("is none that lacks what has not come once a save goes on", async () => {
    const comes = importSlowly();
    vi.useFakeTimers({ toFake: ["setTimeout", "clearTimeout"] });
    const saved = desk.editor.gameMinimap.freshen();
    await vi.advanceTimersByTimeAsync(6000);
    vi.useRealTimers();
    await saved;
    comes();
    await aWhile();
    expect(sent("keepMinimap")).toBe(0);
  });
});
