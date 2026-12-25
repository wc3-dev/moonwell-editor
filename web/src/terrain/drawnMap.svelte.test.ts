// @vitest-environment jsdom
import { beforeEach, describe, expect, it, vi } from "vitest";
import { connect, type MapInfo, type MapState, on, part } from "../bridge/index.ts";
import { editTheTerrain, type FakeCore } from "../bridge/testing.ts";
import { MapView } from "../mapView/index.ts";
import { DrawnMap } from "./drawnMap.svelte.ts";

const path = "C:\\Maps\\Sample";
const messages = part("terrain");
let core: FakeCore;
let state: MapState;
let info: MapInfo;
let view: MapView;
let drawn: DrawnMap;

beforeEach(async () => {
  core = editTheTerrain();
  connect(core);
  vi.stubGlobal("fetch", vi.fn(core.fetch));
  on("map", "changed", (told) => {
    state = told;
  });
  info = await part("map").open({ path, discard: false });
  view = new MapView({
    file: (file) => file,
    moved: () => {},
    changed: () => {},
    touchpad: () => false,
  });
  drawn = new DrawnMap(view);
});

/** Shows the map as it stands now, as a page does each time the core tells of a change. */
const show = (more: { pathing?: boolean; mode?: "de" | "sd" } = {}) =>
  drawn.show({ map: { info, state }, mode: "de", pathing: false, ...more });
const asked = (command: string) => core.names.filter((name) => name === command).length;
const quiet = () => new Promise((resolve) => setTimeout(resolve, 20));

const raise = {
  stroke: 1,
  tool: "raise",
  points: [{ x: 0, y: 0 }],
  brush: { shape: "circle", size: 2, strength: 64 },
} as const;
const stroke = () => messages.stroke({ ...raise, points: [...raise.points] });

describe("the map drawn", () => {
  it("is taken whole once, and then by what each edit changed", async () => {
    const [shows, changes] = [vi.spyOn(view, "show"), vi.spyOn(view, "change")];
    show();
    expect(drawn.ready).toBe(false);
    await vi.waitFor(() => expect(drawn.ready).toBe(true));
    expect(view.map).toBe(path);
    const things = drawn.things.size;
    expect(view.groundAt(0, 0)).toBe(0);

    await stroke();
    show();
    await vi.waitFor(() => expect(changes).toHaveBeenCalledOnce());
    expect(view.groundAt(0, 0)).toBe(64);
    expect([shows.mock.calls.length, asked("terrain.scene"), asked("terrain.things")]).toEqual([
      1, 1, 1,
    ]);
    expect([drawn.ready, drawn.things.size, drawn.scenes]).toEqual([true, things, 1]);
  });

  it("takes edits that come while it is asking together", async () => {
    const changes = vi.spyOn(view, "change");
    show();
    await vi.waitFor(() => expect(drawn.ready).toBe(true));
    await stroke();
    show();
    show();
    show();
    await vi.waitFor(() => expect(changes).toHaveBeenCalled());
    await quiet();
    expect(asked("terrain.changes")).toBe(1);
  });

  it("has its things taken again after an object was changed, those that are the same kept", async () => {
    show();
    await vi.waitFor(() => expect(drawn.ready).toBe(true));
    const before = [...drawn.things.values()];
    const set = vi.spyOn(view, "setThings");
    const { objects, ...parts } = state.parts;
    state = { ...state, parts: { ...parts, objects: { version: 99, changes: 1 } } };
    expect(objects?.version).not.toBe(99);
    show();
    await vi.waitFor(() => expect(set).toHaveBeenCalledOnce());
    expect([...drawn.things.values()].every((thing, at) => thing === before[at])).toBe(true);
    expect(asked("terrain.scene")).toBe(1);
  });

  it("gets the pathing when it is needed, once", async () => {
    const paint = vi.spyOn(view, "setPathing");
    show();
    await vi.waitFor(() => expect(drawn.ready).toBe(true));
    expect(paint).not.toHaveBeenCalled();
    vi.mocked(fetch).mockResolvedValueOnce(new Response(new ArrayBuffer(8)));
    show({ pathing: true });
    await vi.waitFor(() => expect(paint).toHaveBeenCalledOnce());
    show({ pathing: true });
    await quiet();
    expect(paint).toHaveBeenCalledOnce();
  });

  it("stays until it is there in another mode, but goes when another map is open", async () => {
    show();
    await vi.waitFor(() => expect(drawn.ready).toBe(true));
    show({ mode: "sd" });
    expect([drawn.ready, view.map]).toEqual([false, path]);
    drawn.show(null);
    expect(view.map).toBe("");
    await quiet();
    // The answers for the map that is gone come to nothing.
    expect([view.map, drawn.scene]).toEqual(["", null]);
  });

  it("is loaded anew when the map was read from disk again, but not whenever it is taken whole", async () => {
    const shows = vi.spyOn(view, "show");
    const ready = () => vi.waitFor(() => expect(drawn.ready).toBe(true));
    show();
    await ready();
    // After anything that failed the whole of it is taken again.
    vi.mocked(fetch).mockResolvedValueOnce(new Response(null, { status: 404 }));
    show({ pathing: true });
    await vi.waitFor(() => expect(drawn.problem).toContain("could not give terrain/pathing"));
    show();
    await ready();
    // What the core says of the map once it has read it again.
    info = { ...info };
    show();
    expect(drawn.ready).toBe(false);
    await ready();
    expect(shows.mock.calls.map(([map, , , , again]) => [map, again])).toEqual([
      [path, true],
      [path, false],
      [path, true],
    ]);
  });

  it("says why it could not be drawn, and tries again with the next edit", async () => {
    vi.mocked(fetch).mockResolvedValueOnce(new Response(null, { status: 404 }));
    show();
    await vi.waitFor(() => expect(drawn.problem).toContain("could not give terrain/ground"));
    await quiet();
    expect([asked("terrain.scene"), drawn.ready]).toEqual([1, false]);
    show();
    await vi.waitFor(() => expect(drawn.ready).toBe(true));
    expect(drawn.problem).toBe("");
  });
});
