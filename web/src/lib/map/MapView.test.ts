// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/svelte";
import { afterEach, beforeEach, describe, expect, test, vi } from "vitest";
import { later } from "../../test/fakeApp.ts";
import { CommandQueue } from "../app/commandQueue.ts";
import { t } from "../text.ts";
import MapView from "./MapView.svelte";
import MapViewHost from "./MapViewHost.test.svelte";
import type { MapSceneView, PlacedThing } from "./scene.ts";
import { chosen, mapActions, terrainTools } from "./terrainTools.svelte.ts";

const fake = vi.hoisted(() => ({
  scenes: new Map<string, Promise<unknown>>(),
  hosts: 0,
  selectMarks: 0,
  /** The things last circled. */
  circled: [] as object[],
  reads: 0,
  patched: 0,
  cliffAsks: 0,
  strokeEnds: 0,
  /** What was asked of the app, in order; and an answer a stroke step waits for, when set. */
  asked: [] as string[],
  hold: null as Promise<unknown> | null,
  /** The changes sent to placed things, and the app's list and answer about a type to place. */
  sent: [] as [string, unknown][],
  things: [] as object[],
  placeType: null as unknown,
  /** The thing under the mouse. */
  under: 1,
  undone: { left: 0, bottom: 0, columns: 0, rows: 0, bytes: "", tiles: false, cliffs: false },
}));

vi.mock("../api.ts", async (original) => ({
  ...(await original<typeof import("../api.ts")>()),
  mapScene: (mode: string) => {
    fake.reads++;
    return fake.scenes.get(mode);
  },
  terrainStroke: async () => {
    fake.asked.push("stroke");
    await fake.hold;
    return {
      left: 0,
      bottom: 0,
      columns: 0,
      rows: 0,
      bytes: "",
      tiles: false,
      cliffs: true,
    };
  },
  terrainStrokeEnd: async () => {
    fake.asked.push("end");
    fake.strokeEnds++;
    return { rises: [] };
  },
  terrainCliffs: async () => {
    fake.cliffAsks++;
    return [];
  },
  terrainThings: async () => fake.things,
  terrainPlaceType: async () => fake.placeType,
  terrainPlace: async (args: { spots: object[] }) => {
    fake.sent.push(["place", args]);
    fake.things = [...fake.things, { ...footman, number: 2, ref: "gg_unit_hfoo_0002" }];
    return { numbers: [2], version: 0 };
  },
  terrainThing: {
    move: async (spots: object[]) => {
      fake.sent.push(["move", spots]);
      return { numbers: [1], version: 0 };
    },
    turn: async (numbers: number[], degrees: number, together: boolean) => {
      fake.sent.push(["turn", [numbers, Math.round(degrees), together]]);
      return { numbers, version: 0 };
    },
    remove: async (numbers: number[]) => {
      fake.sent.push(["remove", numbers]);
      fake.things = [];
      return { numbers: [], version: 0 };
    },
  },
  terrainCopy: async (numbers: number[], area: object | null) => {
    fake.sent.push(["copy", [numbers, area]]);
    return { columns: 0, rows: 0, things: [] };
  },
  terrainClip: async () => ({ columns: 0, rows: 0, things: [footman] }),
  terrainPaste: async (args: object) => {
    fake.sent.push(["paste", args]);
    return {
      changed: 1,
      numbers: [1],
      redraw: { ground: { ...fake.undone, columns: 0 }, things: true, marks: false, version: 0 },
    };
  },
  terrainUndone: async () => ({ ground: fake.undone, things: false, marks: false, version: 1 }),
  terrainUrl: (mode: string) => `terrain/${mode}`,
}));

vi.mock("./gl/host.ts", () => ({
  GlHost: class {
    constructor(_canvas: HTMLCanvasElement, build: (gl: unknown) => () => void) {
      fake.hosts++;
      build({ getExtension: () => null, getParameter: () => "a graphics card", RENDERER: 0 });
    }
    stop(): void {}
  },
}));

vi.mock("./gl/renderer.ts", () => ({
  allLayers: { kinds: new Set(["Unit"]), regions: true, cameras: true },
  MapRenderer: class {
    moving = false;
    draw(): void {}
    setLayers(): void {}
    setBounds(): void {}
    setFog(): void {}
    setPathing(): void {}
    setSelection(things: object[]): void {
      fake.circled = things;
    }
    setGhost(): void {}
    setThings(): void {}
    setMarks(): void {}
    picture(): null {
      return null;
    }
    setBrush(): void {}
    selectMark(): void {
      fake.selectMarks++;
    }
    setCliffs(): void {}
    terrainChanged(): void {
      fake.patched++;
    }
    pickAt(): number {
      return fake.under;
    }
    dispose(): void {}
  },
}));

class NoResizeObserver {
  observe(): void {}
  disconnect(): void {}
}

const footman = {
  number: 1,
  facing: 0,
  kind: "Unit",
  name: "Footman",
  ref: "gg_unit_hfoo_0001",
  typeId: "hfoo",
  x: 0,
  y: 0,
  z: 0,
};

function scene(things: object[] = [footman]): MapSceneView {
  return {
    columns: 2,
    rows: 2,
    left: 0,
    bottom: 0,
    things: things as PlacedThing[],
    regions: [],
    cameras: [],
    problems: [],
  } as unknown as MapSceneView;
}

// A 2 by 2 corner grid: its size, three floats a corner and 25 bytes a tile.
function terrain(): ArrayBuffer {
  const bytes = new ArrayBuffer(8 + 4 * 12 + 25);
  new Int32Array(bytes, 0, 2).set([2, 2]);
  return bytes;
}

beforeEach(() => {
  fake.scenes.clear();
  fake.hosts = 0;
  fake.selectMarks = 0;
  fake.circled = [];
  fake.reads = 0;
  fake.patched = 0;
  fake.cliffAsks = 0;
  fake.strokeEnds = 0;
  fake.asked = [];
  fake.hold = null;
  fake.sent = [];
  fake.things = [{ ...footman, number: 1 }];
  fake.placeType = null;
  fake.under = 1;
  chosen.things = [];
  globalThis.ResizeObserver = NoResizeObserver as never;
  vi.stubGlobal("requestAnimationFrame", (draw: FrameRequestCallback) =>
    setTimeout(() => draw(performance.now())),
  );
  vi.stubGlobal("cancelAnimationFrame", (id: number) => clearTimeout(id));
  vi.stubGlobal("fetch", async () => ({ ok: true, arrayBuffer: async () => terrain() }));
});

afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});

const settled = () => new Promise((resolve) => setTimeout(resolve, 20));

describe("a map still loading", () => {
  test("draws nothing once the view has gone", async () => {
    const answer = later(scene());
    fake.scenes.set("sd", answer.answer);
    const view = render(MapView, { mode: "sd" });
    view.unmount();
    answer.release();
    await settled();
    expect(fake.hosts).toBe(0);
  });

  test("is dropped when the mode changes, and the new mode's load is waited for", async () => {
    const sd = later(scene());
    const hd = later(scene());
    fake.scenes.set("sd", sd.answer);
    fake.scenes.set("hd", hd.answer);
    const view = render(MapView, { mode: "sd" });
    await view.rerender({ mode: "hd" });
    sd.release();
    await settled();
    expect(screen.getByText(t("mapView.loading"))).toBeTruthy();
    expect(fake.hosts).toBe(0);
    hd.release();
    await waitFor(() => expect(screen.queryByText(t("mapView.loading"))).toBeNull());
    expect(fake.hosts).toBe(1);
  });
});

test("hovering names a thing, and a click with no tool on circles it, leaving the regions' lines alone", async () => {
  fake.scenes.set("sd", Promise.resolve(scene()));
  render(MapView, { mode: "sd" });
  await waitFor(() => expect(fake.hosts).toBe(1));
  const { selectMarks } = fake;
  const map = screen.getByLabelText(t("main.map"));
  await fireEvent.pointerMove(map, { clientX: 5, clientY: 5 });
  await waitFor(() => expect(screen.getByTestId("map-selection").textContent).toMatch("Footman"));
  expect(fake.circled).toEqual([]);
  await fireEvent.pointerDown(map, { button: 0, clientX: 5, clientY: 5 });
  await fireEvent.pointerUp(map, { button: 0, clientX: 5, clientY: 5 });
  await waitFor(() => expect(fake.circled).toEqual([footman]));
  expect(fake.selectMarks).toBe(selectMarks);
});

test.each([
  [24, t("app.folder.hostile")],
  [27, t("app.folder.passive")],
  [2, t("mapView.player", { number: 3 })],
])("a unit owned by %i shows its owner, not the colour it takes", async (owner, shown) => {
  fake.scenes.set("sd", Promise.resolve(scene([{ ...footman, kind: "Unit", player: 5, owner }])));
  render(MapView, { mode: "sd" });
  await waitFor(() => expect(fake.hosts).toBe(1));
  await fireEvent.pointerMove(screen.getByLabelText(t("main.map")), { clientX: 5, clientY: 5 });
  await waitFor(() => expect(screen.getByText(new RegExp(shown))).toBeTruthy());
});

test("an undo of a stroke redraws the part it touched, without reading the map again", async () => {
  // A 1 by 1 patch of corner (1, 1): its head, then three floats.
  const patch = new ArrayBuffer(16 + 12);
  new Int32Array(patch, 0, 4).set([1, 1, 1, 1]);
  const bytes = btoa(String.fromCharCode(...new Uint8Array(patch)));
  fake.undone = { left: 1, bottom: 1, columns: 1, rows: 1, bytes, tiles: false, cliffs: false };
  fake.scenes.set("sd", Promise.resolve(scene()));
  const view = render(MapViewHost, { terrainVersion: 0 });
  await waitFor(() => expect(fake.hosts).toBe(1));
  await view.rerender({ terrainVersion: 1 });
  await waitFor(() => expect(fake.patched).toBe(1));
  await settled();
  expect(fake.reads).toBe(1);
  expect(fake.hosts).toBe(1);
});

test("a cliff stroke shows its cliff models as it goes, not only once the button is up", async () => {
  fake.scenes.set("sd", Promise.resolve(scene()));
  render(MapView, { mode: "sd" });
  await waitFor(() => expect(fake.hosts).toBe(1));
  terrainTools.group = "cliffs";
  terrainTools.tool = "CliffUp";
  HTMLCanvasElement.prototype.setPointerCapture = () => {};
  try {
    await fireEvent.pointerDown(screen.getByLabelText(t("main.map")), {
      button: 0,
      clientX: 0.5,
      clientY: 0.5,
    });
    await waitFor(() => expect(fake.cliffAsks).toBeGreaterThan(0));
  } finally {
    terrainTools.group = null;
  }
});

// A second button pressed while the first is down gives no pointerdown, and the last one let go gives the pointerup
// (Pointer Events, chorded buttons): after left, then right, then left up and right up, the pointerup is the right's.
test.each([
  [
    "the last button let go is another",
    (map: HTMLElement) => fireEvent.pointerUp(map, { button: 2 }),
  ],
  ["the browser cancels the pointer", (map: HTMLElement) => fireEvent.pointerCancel(map)],
  ["the view loses the pointer", (map: HTMLElement) => fireEvent.lostPointerCapture(map)],
])("a brush stroke ends when %s", async (_, end) => {
  fake.scenes.set("sd", Promise.resolve(scene()));
  render(MapView, { mode: "sd" });
  await waitFor(() => expect(fake.hosts).toBe(1));
  terrainTools.group = "ground";
  terrainTools.tool = "Raise";
  HTMLCanvasElement.prototype.setPointerCapture = () => {};
  HTMLCanvasElement.prototype.releasePointerCapture = () => {};
  try {
    const map = screen.getByLabelText(t("main.map"));
    await fireEvent.pointerDown(map, { button: 0, clientX: 0.5, clientY: 0.5 });
    await end(map);
    await waitFor(() => expect(fake.strokeEnds).toBe(1));
  } finally {
    terrainTools.group = null;
  }
});

test("a save asked as a stroke ends waits for the stroke's last points", async () => {
  fake.scenes.set("sd", Promise.resolve(scene()));
  const queue = new CommandQueue();
  render(MapView, { mode: "sd", queued: queue.run });
  await waitFor(() => expect(fake.hosts).toBe(1));
  terrainTools.group = "ground";
  terrainTools.tool = "Raise";
  HTMLCanvasElement.prototype.setPointerCapture = () => {};
  HTMLCanvasElement.prototype.releasePointerCapture = () => {};
  const first = later(null);
  fake.hold = first.answer;
  try {
    const map = screen.getByLabelText(t("main.map"));
    await fireEvent.pointerDown(map, { button: 0, clientX: 0.5, clientY: 0.5 });
    // The first step is on its way while Raise's repeat gathers another point; then the button comes up.
    await new Promise((resolve) => setTimeout(resolve, 150));
    await fireEvent.pointerUp(map, { button: 0, clientX: 0.5, clientY: 0.5 });
    const saved = queue.run(async () => {
      fake.asked.push("save");
    });
    fake.hold = null;
    first.release();
    await saved;
    expect(fake.asked).toEqual(["stroke", "stroke", "end", "save"]);
  } finally {
    terrainTools.group = null;
  }
});

describe("the gizmo", () => {
  const map = () => screen.getByLabelText(t("main.map"));
  const part = (handle: string) => {
    const found = document.querySelector(`[data-handle=${handle}]`);
    if (!found) throw new Error("No gizmo");
    return found;
  };
  const sizes = ["clientWidth", "clientHeight"] as const;

  beforeEach(async () => {
    HTMLCanvasElement.prototype.setPointerCapture = () => {};
    HTMLCanvasElement.prototype.releasePointerCapture = () => {};
    for (const size of sizes)
      Object.defineProperty(HTMLCanvasElement.prototype, size, { value: 600, configurable: true });
    vi.spyOn(HTMLCanvasElement.prototype, "getBoundingClientRect").mockReturnValue(
      new DOMRect(0, 0, 600, 600),
    );
    fake.scenes.set("sd", Promise.resolve(scene([{ ...footman, x: 64, y: 64 }])));
    fake.things = [{ ...footman, x: 64, y: 64 }];
    render(MapView, { mode: "sd" });
    await waitFor(() => expect(fake.hosts).toBe(1));
    terrainTools.group = "select";
    mapActions.now?.choose([1]);
    await waitFor(() => expect(screen.getByTestId("gizmo")).toBeTruthy());
  });
  afterEach(() => {
    vi.restoreAllMocks();
    for (const size of sizes) Reflect.deleteProperty(HTMLCanvasElement.prototype, size);
    terrainTools.group = null;
    terrainTools.place = { kind: "Unit", type: null, owner: 0 };
  });

  // The camera looks north at the thing, in the middle of the canvas.
  test("an arrow moves what is chosen along its axis", async () => {
    await fireEvent.pointerDown(part("x"), { button: 0, clientX: 340, clientY: 300 });
    await fireEvent.pointerMove(map(), { clientX: 400, clientY: 250 });
    expect(fake.sent).toEqual([]);
    await fireEvent.pointerUp(map(), { button: 0, clientX: 400, clientY: 250 });
    await waitFor(() => expect(fake.sent).toHaveLength(1));
    const [[what, spots] = []] = fake.sent as [string, { x: number; y: number }[]][];
    expect(what).toBe("move");
    expect(spots?.[0]?.x).toBeGreaterThan(200);
    expect(spots?.[0]?.y).toBe(64);
  });

  test("the ring turns it, in steps of 15 degrees with Ctrl", async () => {
    await fireEvent.pointerDown(part("turn"), { button: 0, clientX: 400, clientY: 300 });
    await fireEvent.pointerMove(map(), { clientX: 300, clientY: 230, ctrlKey: true });
    await fireEvent.pointerUp(map(), { button: 0, clientX: 300, clientY: 230 });
    await waitFor(() => expect(fake.sent).toEqual([["turn", [[1], 90, false]]]));
  });

  test("Esc drops a drag", async () => {
    await fireEvent.pointerDown(part("xy"), { button: 0, clientX: 340, clientY: 270 });
    await fireEvent.pointerMove(map(), { clientX: 400, clientY: 250 });
    await fireEvent.keyDown(map(), { key: "Escape" });
    await fireEvent.pointerUp(map(), { button: 0, clientX: 400, clientY: 250 });
    await settled();
    expect(fake.sent).toEqual([]);
    expect(chosen.things).toHaveLength(1);
  });

  test("is not there with nothing chosen", async () => {
    mapActions.now?.choose([]);
    await waitFor(() => expect(screen.queryByTestId("gizmo")).toBeNull());
  });
});

describe("placed things", () => {
  const map = () => screen.getByLabelText(t("main.map"));
  const at = (x: number, more = {}) => ({ button: 0, clientX: x, clientY: 0.5, ...more });

  beforeEach(async () => {
    HTMLCanvasElement.prototype.setPointerCapture = () => {};
    HTMLCanvasElement.prototype.releasePointerCapture = () => {};
    fake.scenes.set("sd", Promise.resolve(scene()));
    render(MapView, { mode: "sd" });
    await waitFor(() => expect(fake.hosts).toBe(1));
  });
  afterEach(() => {
    terrainTools.group = null;
    terrainTools.pasting = false;
    terrainTools.place = { kind: "Unit", type: null, owner: 0 };
  });

  test("a click chooses one, Shift takes it out again, and Delete removes it", async () => {
    terrainTools.group = "select";
    await fireEvent.pointerDown(map(), at(0.5));
    await fireEvent.pointerUp(map(), at(0.5));
    expect(chosen.things.map((thing) => thing.number)).toEqual([1]);
    await fireEvent.pointerDown(map(), at(0.5, { shiftKey: true }));
    expect(chosen.things).toEqual([]);
    mapActions.now?.choose([1]);
    mapActions.now?.remove();
    await waitFor(() => expect(fake.sent).toEqual([["remove", [1]]]));
    await waitFor(() => expect(chosen.things).toEqual([]));
  });

  test("the arrows nudge what is chosen by a grid step", async () => {
    terrainTools.group = "select";
    mapActions.now?.choose([1]);
    await fireEvent.keyDown(map(), { key: "ArrowRight" });
    await waitFor(() => expect(fake.sent).toEqual([["move", [{ number: 1, x: 64, y: 0 }]]]));
  });

  test("a click on the ground places the type chosen and chooses the new thing", async () => {
    fake.under = 0;
    fake.placeType = {
      name: "Footman",
      minScale: 1,
      maxScale: 1,
      fixedFacing: -1,
      cellsX: 0,
      cellsY: 0,
      samples: [footman],
    };
    terrainTools.group = "place";
    terrainTools.place = { kind: "Unit", type: "hfoo", owner: 3 };
    await waitFor(() => expect(chosen.type).not.toBeNull());
    await fireEvent.pointerDown(map(), at(0.5));
    expect(fake.sent).toEqual([]);
    await fireEvent.pointerUp(map(), at(0.5));
    await waitFor(() => expect(chosen.things.map((thing) => thing.number)).toEqual([2]));
    const [[what, args] = []] = fake.sent;
    expect(what).toBe("place");
    expect(args).toMatchObject({
      kind: "Unit",
      typeId: "hfoo",
      owner: 3,
      spots: [{ facing: 270 }],
    });
  });

  test("a copy is pasted with a click, and Shift goes on pasting", async () => {
    terrainTools.group = "select";
    mapActions.now?.choose([1]);
    mapActions.now?.copy();
    await waitFor(() => expect(fake.sent).toEqual([["copy", [[1], null]]]));
    mapActions.now?.paste();
    await waitFor(() => expect(terrainTools.pasting).toBe(true));
    await fireEvent.pointerDown(map(), at(0.5, { shiftKey: true }));
    await waitFor(() => expect(fake.sent).toHaveLength(2));
    expect(terrainTools.pasting).toBe(true);
    await fireEvent.pointerDown(map(), at(0.5));
    expect(terrainTools.pasting).toBe(false);
    await waitFor(() =>
      expect(fake.sent.map(([what]) => what)).toEqual(["copy", "paste", "paste"]),
    );
  });
});
