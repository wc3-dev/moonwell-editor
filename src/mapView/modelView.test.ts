// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { Batch } from "./gl/batches.ts";
import type { Picture, Tells } from "./gl/modelDrawing.ts";
import type { Files } from "./gl/modelStore.ts";
import type { ReadFile } from "./lone.ts";
import type { ParsedModel } from "./model/mdx.ts";
import { type ModelState, ModelView } from "./modelView.ts";
import { fakeScreen } from "./testing.ts";

/** Stands in for what draws: what it was made with and told, and the pictures it drew. */
type Drawer = {
  mode: string;
  files: Files;
  tells: Tells;
  given: Batch[];
  pictures: Picture[];
  gone: boolean;
};
const drawers = vi.hoisted((): Drawer[] => []);
/** What reading a file gives; undefined for one that cannot be read. */
const read = vi.hoisted(() => ({ model: undefined as unknown }));

vi.mock("./gl/modelDrawing.ts", () => ({
  ModelDrawing: class {
    given: Batch[] = [];
    pictures: Picture[] = [];
    gone = false;
    readonly moving = false;
    constructor(
      _: unknown,
      readonly mode: string,
      readonly files: Files,
      readonly tells: Tells,
    ) {
      drawers.push(this);
    }
    give(batch: Batch) {
      this.given.push(batch);
      this.files.model?.(batch.model, batch.pose, false);
      this.tells.arrived();
    }
    draw = (picture: Picture) => this.pictures.push(picture);
    dispose() {
      this.gone = true;
    }
  },
}));
vi.mock("./model/mdx.ts", async (original) => ({
  ...(await original<object>()),
  readModel: () => {
    if (!read.model) throw new Error("Not a model.");
    return read.model;
  },
}));

const box = {
  Vertices: new Float32Array([-10, -10, 0, 10, 10, 100, 0, 0, 0]),
  Normals: new Float32Array([0, 0, 1, 0, 0, 1, 0, 0, 1]),
  TVertices: [new Float32Array(6)],
  VertexGroup: new Uint8Array(3),
  Groups: [[0]],
  Faces: new Uint16Array([0, 1, 2]),
  MaterialID: 0,
};
const footman = (change: Partial<ParsedModel> = {}): ParsedModel => ({
  Sequences: [
    { Name: "Attack", Interval: [0, 1000] },
    { Name: "Stand", Interval: [2000, 3000] },
  ],
  Textures: [{ Image: "Textures\\Footman.blp" }],
  Materials: [{ Layers: [{ FilterMode: 0, TextureID: 0 }] }],
  Geosets: [box],
  GeosetAnims: [],
  Nodes: [{ ObjectId: 0, PivotPoint: [0, 0, 0] }],
  ...change,
});

const lost = vi.fn();
const emptied = vi.fn();
const gl = {
  bindFramebuffer: () => {},
  clearColor: () => {},
  clear: emptied,
  isContextLost: () => false,
  getExtension: (name: string) => (name === "WEBGL_lose_context" ? { loseContext: lost } : null),
};
/** What becomes of a file that is read, and which was the last. */
const file = {
  is: "there" as "there" | "gone" | "broken",
  last: "",
  signal: undefined as AbortSignal | undefined,
};
const readFile: ReadFile = async (path, mode, use, how) => {
  file.last = `${mode}:${path}`;
  file.signal = how?.signal;
  if (file.is === "broken") throw new Error("The connection is lost.");
  return file.is === "gone" ? null : use(new Uint8Array());
};
let view: ModelView;
let states: ModelState[];
let detach: () => void;

beforeEach(() => {
  drawers.length = 0;
  lost.mockClear();
  emptied.mockClear();
  file.is = "there";
  read.model = footman();
  HTMLCanvasElement.prototype.getContext = (() => gl) as never;
  HTMLCanvasElement.prototype.setPointerCapture = () => {};
  states = [];
  view = new ModelView({ read: readFile, changed: (state) => states.push(state) });
  detach = view.attach(document.createElement("div"));
});
afterEach(() => {
  detach();
  vi.unstubAllGlobals();
});

const shown = { path: "Footman.mdl", mode: "de", texture: null } as const;
function drawer(): Drawer {
  const last = drawers.at(-1);
  if (!last) throw new Error("Nothing draws.");
  return last;
}
const frame = () => new Promise((resolve) => requestAnimationFrame(resolve));
const picture = async () => {
  await frame();
  await frame();
  return drawer().pictures.at(-1) as Picture;
};
const mouse = (type: string, x: number, y: number) => {
  const event = new MouseEvent(type, { clientX: x, clientY: y });
  view.canvas.dispatchEvent(Object.assign(event, { pointerId: 1 }));
};
const wheel = (deltaY: number, ctrlKey = false) =>
  view.canvas.dispatchEvent(new WheelEvent("wheel", { deltaY, ctrlKey }));

describe("a model's view", () => {
  it("plays the model's Stand, turning, with all of its body in view", async () => {
    await view.show(shown);
    expect(view.state).toEqual({
      status: "shows",
      animations: ["Attack", "Stand"],
      playing: 1,
      missing: [],
      turning: true,
      lifted: false,
    });
    expect(drawer().given.map(({ model, pose }) => [model, pose])).toEqual([["Footman.mdl", 1]]);
    const first = await picture();
    expect([first.view.x, first.view.y, first.view.z]).toEqual([0, 0, 50]);
    const second = await picture();
    expect(second.view.yaw).toBeLessThan(first.view.yaw);
  });

  it("takes another animation or team colour without loading the model again", async () => {
    await view.show(shown);
    view.play(0);
    view.player = 1;
    view.play(7);
    expect(view.state.playing).toBe(0);
    expect(drawers).toHaveLength(1);
    const [stand, attack, blue] = drawer().given;
    expect([stand?.pose, attack?.pose, blue?.pose]).toEqual([1, 0, 0]);
    expect(Array.from(blue?.instances.subarray(19, 22) ?? [])).not.toEqual(
      Array.from(attack?.instances.subarray(19, 22) ?? []),
    );
    expect(drawer().given).toHaveLength(3);
  });

  it("says the name of the animation, by which another file's is found", async () => {
    await view.show(shown);
    view.play(0);
    expect(drawer().given.map(({ pose, animation }) => [pose, animation])).toEqual([
      [1, "Stand"],
      [0, "Attack"],
    ]);
  });

  it("stops turning when the user turns, zooms or lifts it, until it is asked to again", async () => {
    await view.show(shown);
    const { view: before } = await picture();
    mouse("pointerdown", 0, 0);
    mouse("pointermove", 100, 20);
    mouse("pointerup", 100, 20);
    mouse("pointermove", 900, 900);
    const turned = await picture();
    expect(turned.view.yaw - before.yaw).toBeCloseTo(1, 1);
    expect(turned.view.pitch - before.pitch).toBeCloseTo(0.2);
    expect(view.state.turning).toBe(false);

    wheel(100);
    wheel(100, true);
    const far = await picture();
    expect(far.view.distance).toBeCloseTo(before.distance * 1.12);
    expect(far.view.z).toBeLessThan(50);
    expect(view.state.lifted).toBe(true);

    view.lower();
    view.turn();
    expect((await picture()).view.z).toBe(50);
    expect([view.state.lifted, view.state.turning]).toEqual([false, true]);
  });

  it("zooms by as much as a wheel with fine steps turns, or two fingers on a touchpad", async () => {
    await view.show(shown);
    const before = (await picture()).view.distance;
    for (let part = 0; part < 12; part++) wheel(3);
    expect((await picture()).view.distance / before).toBeCloseTo(1.12 ** 0.36);
  });

  it("zooms as two fingers spread, which a touchpad tells as Ctrl with the wheel", async () => {
    detach();
    const pad = { read: readFile, changed: () => {}, touchpad: () => true };
    view = new ModelView(pad);
    detach = view.attach(document.createElement("div"));
    await view.show(shown);
    const before = (await picture()).view;
    for (let part = 0; part < 10; part++) wheel(-5, true);
    const spread = (await picture()).view;
    expect(spread.distance / before.distance).toBeCloseTo(Math.exp(-0.5));
    expect([spread.z, view.state.lifted]).toEqual([before.z, false]);
    // Two that slide zoom too, by parts of a notch.
    wheel(50);
    expect((await picture()).view.distance / spread.distance).toBeCloseTo(1.12 ** 0.5);
  });

  it("starts anew with another model", async () => {
    await view.show(shown);
    wheel(100, true);
    await view.show({ ...shown, path: "Knight.mdl", mode: "sd" });
    expect(drawers.map(({ mode, gone }) => [mode, gone])).toEqual([
      ["de", true],
      ["sd", false],
    ]);
    expect([view.state.turning, view.state.lifted]).toEqual([true, false]);
    await drawer().files.read("a.blp", () => {});
    expect(file.last).toBe("sd:a.blp");
  });

  it("reads no more textures of a model that is gone", async () => {
    await view.show(shown);
    await drawer().files.read("Textures\\Footman.blp", () => null);
    const { signal } = file;
    expect(signal?.aborted).toBe(false);
    await view.show({ ...shown, path: "Knight.mdl" });
    expect(signal?.aborted).toBe(true);
  });

  it("shows only the last of two models asked for at once", async () => {
    await Promise.all([view.show(shown), view.show({ ...shown, path: "Knight.mdl" })]);
    expect(drawers.flatMap(({ given }) => given.map(({ model }) => model))).toEqual(["Knight.mdl"]);
  });

  it("fills a tree's texture as nothing else says", async () => {
    read.model = footman({ Textures: [{ ReplaceableId: 32 }] });
    await view.show(shown);
    expect(drawer().given[0]?.texture).toBe("ReplaceableTextures\\AshenvaleTree\\AshenTree.blp");
    await view.show({ ...shown, texture: "Own" });
    expect(drawer().given[0]?.texture).toBe("Own");
  });

  it("says which textures are missing, each once, and that nothing shows", async () => {
    await view.show(shown);
    drawer().files.missing?.("a.blp");
    drawer().files.missing?.("a.blp");
    expect(view.state.missing).toEqual(["a.blp"]);
    drawer().tells.nothing();
    expect(view.state.status).toBe("nothing");
    // Another animation may show something.
    view.play(0);
    expect(view.state.status).toBe("shows");
  });

  it("leaves nothing of the model before when there is no model", async () => {
    await view.show(shown);
    await view.show({ ...shown, path: "Knight.mdl" });
    expect(emptied).not.toHaveBeenCalled();
    file.is = "gone";
    await view.show(shown);
    expect(emptied).toHaveBeenCalledOnce();
  });

  it("says why there is no model", async () => {
    file.is = "gone";
    await view.show(shown);
    expect(view.state.status).toBe("notFound");
    file.is = "broken";
    await view.show(shown);
    expect(view.state.status).toBe("notLoaded");
    file.is = "there";
    read.model = undefined;
    await view.show(shown);
    expect(view.state.status).toBe("notRead");
    // Its vertices go by a bone that the file counts and does not name.
    read.model = footman({ Geosets: [{ ...box, Groups: [new Array(1)] }] });
    await view.show(shown);
    expect(view.state.status).toBe("notRead");
    expect(drawers).toHaveLength(0);
  });

  it("stands on the colour of its place, however CSS writes that, and on the new one once told", async () => {
    let backgroundColor = "color(srgb 0.9 0.8 0.7)";
    vi.stubGlobal("getComputedStyle", () => ({ backgroundColor }));
    await view.show(shown);
    // Standing still, it draws only what is asked for.
    mouse("pointerdown", 0, 0);
    mouse("pointerup", 0, 0);
    expect((await picture()).background).toEqual([0.9, 0.8, 0.7]);
    backgroundColor = "rgb(51, 102, 204)";
    const drawn = drawer().pictures.length;
    view.repaint();
    expect((await picture()).background).toEqual([0.2, 0.4, 0.8]);
    expect(drawer().pictures).toHaveLength(drawn + 1);
  });

  it("is as sharp as the screen, also once the window is on one of another scale", () => {
    const moveTo = fakeScreen();
    const sharp = new ModelView({ read: readFile, changed: () => {} });
    vi.spyOn(sharp.canvas, "clientWidth", "get").mockReturnValue(240);
    vi.spyOn(sharp.canvas, "clientHeight", "get").mockReturnValue(240);
    const leave = sharp.attach(document.createElement("div"));
    expect(sharp.canvas.width).toBe(240);
    moveTo(2);
    expect(sharp.canvas.width).toBe(480);
    leave();
  });

  it("gives its graphics context back when it closes, and says nothing after", async () => {
    await view.show(shown);
    const told = states.length;
    detach();
    expect([lost.mock.calls.length, drawer().gone]).toEqual([1, true]);
    drawer().tells.nothing();
    expect(states).toHaveLength(told);
  });

  it("says so where there is no WebGL", async () => {
    HTMLCanvasElement.prototype.getContext = () => null;
    const blind = new ModelView({ read: readFile, changed: () => {} });
    await blind.show(shown);
    expect(blind.state.status).toBe("noWebGl");
  });
});
