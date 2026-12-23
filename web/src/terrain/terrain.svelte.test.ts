// @vitest-environment jsdom
import { flushSync } from "svelte";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { connect, type MapInfo, type MapState, on, part } from "../bridge/index.ts";
import { type FakeCore, lookAtAMap } from "../bridge/testing.ts";
import { graphics, type OpenMap } from "../controls/index.ts";
import { TerrainEditor } from "./terrain.svelte.ts";

const path = "C:\\Maps\\Sample";
let core: FakeCore;
let state: MapState;
let map = $state.raw<OpenMap | null>(null);
let editor: TerrainEditor;
let stop = () => {};

const texts = () => editor.notes.map(({ text }) => text);
const drawn = () => vi.waitFor(() => expect(editor.view.map).toBe(map?.info.path));
const asked = (command: string) => core.names.filter((name) => name === command).length;

beforeEach(async () => {
  core = lookAtAMap();
  connect(core);
  vi.stubGlobal("fetch", vi.fn(core.fetch));
  on("map", "changed", (told) => {
    state = told;
  });
  const info: MapInfo = await part("map").open({ path, discard: false });
  map = { info, state };
  const shell = {
    get map() {
      return map;
    },
  };
  editor = new TerrainEditor(shell);
  stop = $effect.root(() => editor.follow());
});
afterEach(() => {
  stop();
  graphics.mode = "de";
  vi.unstubAllGlobals();
});

describe("the map", () => {
  it("is drawn once its scene, ground and things are there", async () => {
    flushSync();
    expect(texts()).toEqual(["Drawing the map…"]);
    await drawn();
    // jsdom has no WebGL.
    expect(texts()).toEqual(["This page cannot draw 3D (WebGL is off), so the map does not show."]);
    expect(editor.view.edges).toEqual({ left: -1024, bottom: -768, right: 1024, top: 768 });
    expect([asked("terrain.scene"), asked("terrain.things")]).toEqual([1, 1]);
  });

  it("has only its things asked for again after an object was changed", async () => {
    await drawn();
    if (!map) throw new Error("No map.");
    const { terrain, objects } = map.state.parts;
    const parts = { terrain, objects: { ...objects, version: 9, changes: 1 } };
    map = { ...map, state: { ...map.state, parts } as MapState };
    await vi.waitFor(() => expect(asked("terrain.things")).toBe(2));
    expect(asked("terrain.scene")).toBe(1);
  });

  it("goes when another is opened, and says why that one cannot be drawn", async () => {
    await drawn();
    vi.mocked(fetch).mockResolvedValue(new Response(null, { status: 404 }));
    const info: MapInfo = { ...(map?.info as MapInfo), path: "C:\\Maps\\Other" };
    map = { info, state };
    flushSync();
    expect(editor.view.map).toBe("");
    await vi.waitFor(() =>
      expect(texts()).toContain(
        "The map could not be drawn: The core could not give terrain/ground.",
      ),
    );
  });

  it("stays while it is got in another graphics mode", async () => {
    await drawn();
    graphics.mode = "sd";
    flushSync();
    expect(editor.view.map).toBe(path);
    expect(texts()).toContain("Drawing the map…");
  });
});

describe("the pathing", () => {
  it("is got the first time it is to show", async () => {
    await drawn();
    const pathing = "http://core/terrain/pathing";
    const paint = vi.spyOn(editor.view, "setPathing");
    expect(fetch).not.toHaveBeenCalledWith(pathing);

    editor.layers = { ...editor.layers, pathing: "ground" };
    await vi.waitFor(() => expect(paint).toHaveBeenCalledOnce());
    expect(fetch).toHaveBeenCalledWith(pathing);
    expect(editor.view.layers.pathing).toBe("ground");
  });
});

describe("what is chosen", () => {
  const spot = { owner: "", thing: null, x: 100, y: 200 };

  it("is marked, and can be looked at from near", async () => {
    await drawn();
    const mark = vi.spyOn(editor.view, "mark");
    editor.selected = { ...spot, text: "Spawn", mark: "gg_rct_Spawn" };
    flushSync();
    expect(mark).toHaveBeenLastCalledWith("gg_rct_Spawn");

    editor.lookAtPicked();
    expect(editor.view.camera).toMatchObject({ x: 100, y: 200, distance: 900 });
  });

  it("is let go when the map is drawn anew", async () => {
    await drawn();
    editor.selected = { ...spot, text: "Spawn", mark: "gg_rct_Spawn" };
    flushSync();
    const parts = { ...state.parts, terrain: { version: 9, changes: 1 } };
    map = { info: map?.info as MapInfo, state: { ...state, parts } as MapState };
    await vi.waitFor(() => expect(editor.selected).toBeNull());
  });
});
