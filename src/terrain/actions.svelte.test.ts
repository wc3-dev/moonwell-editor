// @vitest-environment jsdom
import { afterEach, describe, expect, it, vi } from "vitest";
import { answered } from "../bridge/testing.ts";
import { cameraMark, footman, regionMark } from "../mapView/testing.ts";
import { type Desk, type Given, openTerrain } from "./desk.svelte.testing.ts";

let desk: Desk;
afterEach(() => {
  desk.stop();
  vi.unstubAllGlobals();
});
const quiet = () => new Promise((resolve) => setTimeout(resolve, 10));

const tree = { kind: "destructable", typeId: "LTlt" } as const;
const some = [
  footman(),
  footman({ number: 2, x: 200 }),
  footman({ number: 3, ...tree }),
  footman({ number: 4, ...tree }),
  footman({ number: 5, kind: "item", typeId: "ratf" }),
];
async function choose(numbers: number[], given: Given = {}) {
  desk = await openTerrain({ things: some, ...given });
  desk.editor.use("select");
  desk.editor.chosen.choose(numbers);
  return desk.editor.things;
}
/** The edits sent, once they all are. */
const sent = async () => {
  await quiet();
  return desk.sent;
};

describe("the things chosen", () => {
  it("are turned and mirrored about their middle", async () => {
    const things = await choose([1, 3]);
    await things.arrange("left");
    await things.arrange("mirrorX");
    expect(await sent()).toEqual([
      ["arrange", { numbers: [1, 3], how: "left" }],
      ["arrange", { numbers: [1, 3], how: "mirrorX" }],
    ]);
  });

  it("are nudged the way the arrow points on the screen, a step at a time", async () => {
    const things = await choose([1]);
    const { view } = desk.editor;
    const step = things.nudge(1, 0);
    // A key held down.
    void things.nudge(1, 0);
    await step;
    // Looking east, right is south.
    view.move({ ...view.camera, yaw: Math.PI / 2 - 0.2 });
    await things.nudge(1, 0);
    await things.nudge(0, 1);
    expect(await sent()).toEqual([
      ["move", { things: [{ number: 1, x: 64, y: 0 }] }],
      ["move", { things: [{ number: 1, x: 0, y: -64 }] }],
      ["move", { things: [{ number: 1, x: 64, y: 0 }] }],
    ]);
  });

  it("are duplicated where they are, but for start locations, and the copies are chosen", async () => {
    const things = await choose([1, 2], {
      things: [footman(), footman({ number: 2, kind: "startLocation" })],
      answers: { "terrain.duplicate": () => answered([1]) },
    });
    const { chosen } = desk.editor;
    chosen.choose([2]);
    expect(things.canDuplicate).toBe(false);
    await things.duplicate();
    expect(await sent()).toEqual([]);
    chosen.choose([1, 2]);
    expect(things.canDuplicate).toBe(true);
    await things.duplicate();
    expect(await sent()).toEqual([["duplicate", { numbers: [1], x: 0, y: 0, z: 0 }]]);
    expect(chosen.numbers).toEqual([1]);
    expect(desk.said).toEqual(["1 thing duplicated. The copy is where the original is."]);
  });

  it("are put on the ground, the doodads and destructibles among them", async () => {
    const things = await choose([1, 3]);
    things.drop();
    expect(await sent()).toEqual([["settle", { numbers: [3] }]]);
  });

  it("are all that show, or all of one type", async () => {
    const things = await choose([]);
    const { editor } = desk;
    editor.layers = { ...editor.layers, kinds: new Set(["unit", "destructable"]) };
    await quiet();
    things.chooseAll();
    expect(editor.chosen.numbers).toEqual([1, 2, 3, 4]);
    things.chooseLike(footman(tree));
    expect(editor.chosen.numbers).toEqual([3, 4]);
    editor.use("selectArea");
    things.chooseAll();
    expect(editor.chosen.area).toEqual({ left: 0, bottom: 0, right: 16, top: 16 });
    expect(editor.chosen.numbers).toEqual([]);
  });

  it("are what Delete takes, and not a region that was chosen before", async () => {
    const things = await choose([], {
      answers: { "terrain.clip": () => answered({ columns: 0, rows: 0, things: [footman()] }) },
    });
    const { editor } = desk;
    const chooseRegion = () => {
      editor.use("regions");
      editor.chosen.mark = { kind: "region", number: 1 };
    };
    chooseRegion();
    things.chooseAll();
    editor.remove();
    expect(await sent()).toEqual([["remove", { numbers: [1, 2, 3, 4, 5] }]]);
    chooseRegion();
    await things.paste();
    expect([editor.tools.group, editor.chosen.mark]).toEqual(["select", null]);
  });

  it("are what the next click places more of, with no variation of another type", async () => {
    const things = await choose([]);
    const { tools } = desk.editor;
    tools.standing = { ...tools.standing, variation: 7 };
    things.placeMore(footman({ kind: "item", typeId: "ratf", owner: -1 }));
    expect([tools.group, tools.placing]).toEqual([
      "place",
      { kind: "item", typeId: "ratf", owner: 0 },
    ]);
    expect(tools.standing.variation).toBeNull();
  });
});

describe("a copy", () => {
  it("is of the things chosen, and a cut takes them away", async () => {
    const things = await choose([]);
    expect([things.canCopy, await things.copy()]).toEqual([false, false]);
    desk.editor.chosen.choose([1, 2]);
    await things.cut();
    expect(await sent()).toEqual([
      ["copy", { numbers: [1, 2], area: null }],
      ["remove", { numbers: [1, 2] }],
    ]);
  });

  it("has no start locations, so a cut leaves them on the map", async () => {
    const start = footman({ number: 6, kind: "startLocation", typeId: "sloc" });
    const things = await choose([1, 6], { things: [...some, start] });
    await things.cut();
    expect(await sent()).toEqual([
      ["copy", { numbers: [1, 6], area: null }],
      ["remove", { numbers: [1] }],
    ]);
    expect(desk.said).toEqual(["Start locations stay on the map: they cannot be cut."]);
    // With nothing else to cut, what was copied before stays.
    desk.editor.chosen.choose([6]);
    await things.cut();
    expect(await sent()).toHaveLength(2);
  });

  it("is of a piece of the ground with what stands on it", async () => {
    const things = await choose([]);
    const { editor } = desk;
    const { chosen } = editor;
    editor.use("selectArea");
    expect(things.canCopy).toBe(false);
    const area = { left: 7, bottom: 7, right: 9, top: 9 };
    chosen.area = area;
    await things.copy();
    expect(await sent()).toEqual([["copy", { numbers: [1, 3, 4, 5], area }]]);
  });

  it("is turned while it is pasted, and not pasted when there is none", async () => {
    let clip: object | null = null;
    const things = await choose([1], { answers: { "terrain.clip": () => answered(clip) } });
    const { editor, said } = desk;
    await things.paste();
    expect([editor.clip.pasting, said]).toEqual([false, ["Nothing has been copied yet."]]);
    clip = { columns: 0, rows: 0, things: [footman()] };
    await things.paste();
    expect(editor.clip.pasting).toBe(true);
    clip = { columns: 0, rows: 0, things: [footman({ facing: 1 })] };
    void things.arrange("left");
    await vi.waitFor(() => expect(editor.clip.pasted?.things[0]?.facing).toBe(1));
    expect(desk.sent.find(([name]) => name === "arrangeClip")).toEqual([
      "arrangeClip",
      { how: "left" },
    ]);
  });

  it("does not follow the mouse once the user let go of it before it came", async () => {
    const clip = { columns: 0, rows: 0, things: [footman()] };
    const things = await choose([1], { answers: { "terrain.clip": () => answered(clip) } });
    const { editor, said } = desk;
    const first = things.paste();
    editor.letGo();
    await first;
    expect([editor.clip.pasting, editor.chosen.numbers, said]).toEqual([false, [1], []]);

    await things.paste();
    const turned = things.arrange("left");
    editor.clip.stop();
    await turned;
    await new Promise((resolve) => setTimeout(resolve, 20));
    expect(editor.clip.pasting).toBe(false);
  });
});

describe("the region or camera chosen", () => {
  const open = async () => {
    const answers = { "terrain.setCamera": () => answered(3) };
    desk = await openTerrain({ regions: [regionMark()], cameras: [cameraMark()], answers });
    return desk.editor;
  };

  it("is changed by some of its values", async () => {
    const { chosen, marks } = await open();
    chosen.mark = { kind: "region", number: 1 };
    marks.setRegion({ name: "Gate" });
    marks.setCamera({ x: 1 });
    chosen.mark = { kind: "camera", number: 1 };
    marks.setCamera({ roll: 5 });
    expect(await sent()).toEqual([
      ["setRegion", { number: 1, name: "Gate" }],
      ["setCamera", { number: 1, roll: 5 }],
    ]);
  });

  it("is a camera made from the view, aimed at it or looked through", async () => {
    const { chosen, lookThrough, marks, view } = await open();
    view.move({ ...view.camera, x: 64, y: 32, distance: 1000, yaw: 0, pitch: Math.PI / 4 });
    await marks.newCamera();
    chosen.mark = { kind: "camera", number: 1 };
    marks.aim();
    const aim = { x: 64, y: 32, distance: 1000, rotation: 90, angleOfAttack: 315 };
    expect(await sent()).toEqual([
      ["setCamera", { number: null, ...aim }],
      ["setCamera", { number: 1, ...aim }],
    ]);
    lookThrough();
    expect(view.camera).toMatchObject({ x: 0, y: 0, distance: 1650 });
  });

  it("goes the way of an arrow key, by half a tile", async () => {
    const { chosen, things } = await open();
    chosen.mark = { kind: "region", number: 1 };
    await things.nudge(1, 0);
    chosen.mark = { kind: "camera", number: 1 };
    await things.nudge(0, 1);
    const { x, y } = cameraMark();
    expect(await sent()).toEqual([
      ["setRegions", { numbers: [1], x: 64, y: 0 }],
      ["setCamera", { number: 1, x, y: y + 64 }],
    ]);
  });

  it("is taken off the map", async () => {
    const { chosen, marks } = await open();
    marks.remove();
    chosen.mark = { kind: "region", number: 1 };
    marks.remove();
    chosen.mark = { kind: "camera", number: 1 };
    marks.remove();
    expect(await sent()).toEqual([
      ["removeMarks", { regions: [1], cameras: [] }],
      ["removeMarks", { regions: [], cameras: [1] }],
    ]);
  });
});
