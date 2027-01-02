// @vitest-environment jsdom
import { beforeEach, describe, expect, it, vi } from "vitest";
import { connect, type MapInfo, type MapState, on, part, type Scene } from "../bridge/index.ts";
import { answered, editTheTerrain, type FakeCore } from "../bridge/testing.ts";
import { MapView } from "../mapView/index.ts";
import { anyGl } from "../mapView/testing.ts";
import { DrawnMap, noon, type Wanted } from "./drawnMap.svelte.ts";

const path = "C:\\Maps\\Sample";
const id = 1;
const messages = part("terrain");
let core: FakeCore;
let state: MapState;
let info: MapInfo;
let view: MapView;
let drawn: DrawnMap;

beforeEach(async () => {
  core = editTheTerrain();
  connect(core);
  on("map", "changed", (told) => {
    state = told;
  });
  info = await part("map").open({ path, discard: false });
  view = new MapView({
    read: async () => null,
    moved: () => {},
    lost: (is) => {
      if (!is) drawn.cardBack();
    },
    changed: () => {},
    touchpad: () => false,
    flySpeed: () => 1000,
    setFlySpeed: () => {},
  });
  drawn = new DrawnMap(view);
});

/** Shows the map as it stands now, as a page does each time the core tells of a change. */
const show = (more: Partial<Wanted> = {}) =>
  drawn.show({
    map: { id, info, state },
    mode: "de",
    hour: noon,
    pathing: false,
    files: [],
    ...more,
  });
const asked = (command: string) => core.names.filter((name) => name === command).length;
const quiet = () => new Promise((resolve) => setTimeout(resolve, 20));

const raise = {
  stroke: 1,
  tool: "raise",
  points: [{ x: 0, y: 0 }],
  brush: { shape: "circle", size: 2, strength: 5 },
} as const;
const stroke = () => messages.stroke({ ...raise, points: [...raise.points] });

describe("the map drawn", () => {
  it("is taken whole once, and then by what each edit changed", async () => {
    const [shows, changes] = [vi.spyOn(view, "show"), vi.spyOn(view, "change")];
    show();
    expect(drawn.ready).toBe(false);
    await vi.waitFor(() => expect(drawn.ready).toBe(true));
    expect(view.map).toBe(String(id));
    const things = drawn.things.size;
    expect(view.groundAt(0, 0)).toBe(0);

    await stroke();
    show();
    await vi.waitFor(() => expect(changes).toHaveBeenCalledOnce());
    expect(view.groundAt(0, 0)).toBe(64);
    // Its things came as a file, with the ground.
    expect([shows.mock.calls.length, asked("terrain.scene"), asked("terrain.things")]).toEqual([
      1, 1, 0,
    ]);
    expect(things).toBeGreaterThan(0);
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

  it("has the scene taken again after an import, which can be of what only the core reads", async () => {
    show();
    await vi.waitFor(() => expect(drawn.ready).toBe(true));
    const shows = vi.spyOn(view, "show");
    state = { ...state, parts: { ...state.parts, imports: { version: 99, changes: 1 } } };
    show({ files: ["PathTextures\\4x4Default.tga"] });
    expect(drawn.ready).toBe(true);
    await vi.waitFor(() => expect(shows).toHaveBeenCalledOnce());
    // What has loaded is kept.
    expect(shows.mock.calls[0]?.[4]).toBe(false);
    show({ files: ["PathTextures\\4x4Default.tga"] });
    await quiet();
    expect([shows.mock.calls.length, asked("terrain.scene"), asked("terrain.changes")]).toEqual([
      1, 2, 0,
    ]);
  });

  it("has the ground taken again in Classic after an object was changed, as shadows are in it", async () => {
    // The recorded core has a map of another mode, whatever is asked for.
    const { reply } = core;
    core.reply = (id, answer) => {
      const result = answer.result as Partial<Scene> | null | undefined;
      return reply.call(
        core,
        id,
        result?.mode ? { ...answer, result: { ...result, mode: "sd" } } : answer,
      );
    };
    show();
    await vi.waitFor(() => expect(drawn.ready).toBe(true));
    const shows = vi.spyOn(view, "show");
    state = { ...state, parts: { ...state.parts, objects: { version: 99, changes: 1 } } };
    show();
    await vi.waitFor(() => expect(shows).toHaveBeenCalledOnce());
    await quiet();
    expect([asked("terrain.scene"), asked("terrain.things")]).toEqual([2, 0]);
  });

  it("gets the pathing when it is needed, once", async () => {
    const paint = vi.spyOn(view, "setPathing");
    show();
    await vi.waitFor(() => expect(drawn.ready).toBe(true));
    expect(paint).not.toHaveBeenCalled();
    vi.spyOn(core, "read").mockImplementationOnce(async (_, use) => use(new Uint8Array(8)));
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
    expect([drawn.ready, view.map]).toEqual([false, String(id)]);
    drawn.show(null);
    expect(view.map).toBe("");
    await quiet();
    // The answers for the map that is gone come to nothing.
    expect([view.map, drawn.scene]).toEqual(["", null]);
  });

  it("takes no answer that comes once the campaign is in front, which is what the core speaks of then", async () => {
    let isInFront = true;
    drawn = new DrawnMap(view, () => isInFront);
    show();
    isInFront = false;
    await vi.waitFor(() => expect(drawn.isBehind).toBe(false));
    expect([asked("terrain.scene"), drawn.ready, view.map]).toEqual([1, false, ""]);
    isInFront = true;
    show();
    await vi.waitFor(() => expect(drawn.ready).toBe(true));
    expect(view.map).toBe(String(id));
  });

  it("is loaded anew when a file it is made of is another one, but not for any other file", async () => {
    const shows = vi.spyOn(view, "show");
    const ready = () => vi.waitFor(() => expect(drawn.ready).toBe(true));
    const uses = vi.spyOn(view, "shows").mockImplementation((file) => file === "tree.mdx");
    show();
    await ready();
    show({ files: ["icon.blp"] });
    expect(drawn.ready).toBe(true);
    show({ files: ["icon.blp", "tree.mdx"] });
    expect(drawn.ready).toBe(false);
    await ready();
    show({ files: ["icon.blp", "tree.mdx"] });
    await quiet();
    expect(shows.mock.calls.map(([, , , , again]) => again)).toEqual([true, true]);
    expect(uses).toHaveBeenCalledTimes(2);
  });

  it("is loaded anew when the map was read from disk again, but not whenever it is taken whole", async () => {
    const shows = vi.spyOn(view, "show");
    const ready = () => vi.waitFor(() => expect(drawn.ready).toBe(true));
    show();
    await ready();
    // After anything that failed the whole of it is taken again.
    vi.spyOn(core, "read").mockResolvedValueOnce(null);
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
      [String(id), true],
      [String(id), false],
      [String(id), true],
    ]);
  });

  it("says why it could not be drawn, and tries again with the next edit", async () => {
    vi.spyOn(core, "read").mockResolvedValueOnce(null);
    show();
    await vi.waitFor(() => expect(drawn.problem).toContain("could not give terrain/ground"));
    await quiet();
    expect([asked("terrain.scene"), drawn.ready]).toEqual([1, false]);
    show();
    await vi.waitFor(() => expect(drawn.ready).toBe(true));
    expect(drawn.problem).toBe("");
  });
});

describe("a graphics card that goes away and comes back", () => {
  let gone: boolean;
  let name: string;

  beforeEach(() => {
    [gone, name] = [false, "A graphics card"];
    const answers: Record<string, () => unknown> = {
      // Its calls fail a moment before it says that it is lost.
      isContextLost: () => false,
      getProgramParameter: () => !gone,
      getParameter: () => name,
    };
    const { gl } = anyGl();
    const card = new Proxy(gl, {
      get: (all, call: string) => answers[call] ?? all[call as "flush"],
    });
    view.canvas.getContext = (() => card) as never;
  });

  const lose = () => {
    gone = true;
    view.canvas.dispatchEvent(new Event("webglcontextlost", { cancelable: true }));
  };
  /** As after the end of Chrome's graphics process, which then draws without the card. */
  const comeBack = async () => {
    [gone, name] = [false, "SwiftShader"];
    view.canvas.dispatchEvent(new Event("webglcontextrestored"));
    await quiet();
  };

  it("has the map that was put on it just then drawn after all", async () => {
    gone = true;
    show();
    await vi.waitFor(() => expect(drawn.isBehind).toBe(false));
    expect(drawn.ready).toBe(false);
    lose();
    await comeBack();
    expect([view.map, drawn.ready, drawn.graphics]).toEqual([String(id), true, "software"]);
  });

  it("is known not to draw any more when the browser draws without it", async () => {
    show();
    await vi.waitFor(() => expect(drawn.ready).toBe(true));
    expect(drawn.graphics).toBe("card");
    lose();
    await comeBack();
    expect([drawn.ready, drawn.graphics, asked("terrain.scene")]).toEqual([true, "software", 1]);
  });

  it("asks for nothing when no map is open", async () => {
    lose();
    await comeBack();
    expect([drawn.ready, asked("terrain.scene")]).toEqual([false, 0]);
  });
});

describe("the light on the map", () => {
  /** The lights of an hour, as any core would say them, and the hours it was asked for. */
  const lightsOf = (hour: number, version: number) => ({ sky: `${version}`, waterSky: `${hour}` });
  let hours: number[];
  let version: number;
  beforeEach(() => {
    hours = [];
    version = 1;
    const { send } = core;
    core.send = (text) => {
      const { id, command, args } = JSON.parse(text);
      if (command !== "terrain.lights") return send.call(core, text);
      hours.push(args.hour);
      const result = lightsOf(args.hour, version);
      setTimeout(() => core.reply(id, answered(result)));
    };
  });

  it("is noon's until another hour is wanted, and nothing else is asked for again then", async () => {
    const lit = vi.spyOn(view, "light");
    show();
    await vi.waitFor(() => expect(drawn.ready).toBe(true));
    expect(hours).toEqual([]);
    const { lights } = view.scene as Scene;
    for (const hour of [17, 18, 19]) show({ hour });
    await vi.waitFor(() => expect(lit).toHaveBeenLastCalledWith(lights, lightsOf(19, 1)));
    expect(hours.at(-1)).toBe(19);
    // Those that came while it was asking are passed over.
    expect(hours.length).toBeLessThan(3);
    expect(asked("terrain.scene")).toBe(1);
  });

  it("is taken anew for noon too once one of the map's lights is another", async () => {
    const lit = vi.spyOn(view, "light");
    show({ hour: 18 });
    await vi.waitFor(() => expect(drawn.ready).toBe(true));
    // The map is at that hour from the start.
    expect([hours, lit.mock.calls]).toEqual([[18], []]);
    version = 2;
    state = { ...state, parts: { ...state.parts, light: { version: 99, changes: 1 } } };
    show({ hour: 18 });
    await vi.waitFor(() => expect(lit).toHaveBeenCalledOnce());
    expect(lit).toHaveBeenCalledWith(lightsOf(12, 2), lightsOf(18, 2));
    show({ hour: 18 });
    await quiet();
    expect(lit).toHaveBeenCalledOnce();
  });
});
