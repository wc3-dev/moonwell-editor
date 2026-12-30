// @vitest-environment jsdom
import { afterEach, describe, expect, it, vi } from "vitest";
import { answered } from "../bridge/testing.ts";
import { allMade, inTurn, type Place } from "../controls/index.ts";
import { cameraMark, footman, regionMark } from "../mapView/testing.ts";
import { type Desk, type Given, openTerrain } from "./desk.svelte.testing.ts";

let desk: Desk;
afterEach(() => {
  desk.stop();
  vi.unstubAllGlobals();
});
/** Ends once the edits asked for so far are made. */
const quiet = async () => {
  await allMade();
  await new Promise((resolve) => setTimeout(resolve, 10));
};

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

describe("a view of the map", () => {
  it("is a place, which comes back as it was left after a jump to something else", async () => {
    desk = await openTerrain({ things: some, cameras: [cameraMark({ z: 500 })] });
    const { editor, shell } = desk;
    const { chosen, view } = editor;
    const places: Place[] = [editor.placeNow()];
    vi.spyOn(shell, "visit").mockImplementation((place) => {
      places.at(-1)?.leave?.();
      places.push(place);
    });
    view.move({ ...view.camera, x: 64, y: 32, distance: 1000 });
    const first = view.camera;
    editor.use("select");
    chosen.choose([2]);
    editor.look();
    expect(view.camera).toMatchObject({ x: 200 });
    chosen.mark = { kind: "camera", number: 1 };
    editor.lookThrough();
    editor.lookAtAll();
    expect(places.map((place) => place.name())).toEqual([
      "Terrain Editor",
      expect.stringContaining("hfoo"),
      cameraMark().name,
      "Whole map",
    ]);
    expect(editor.placeNow()).toBe(places.at(-1));

    places[0]?.show();
    expect(view.camera).toEqual(first);
    places[2]?.show();
    expect([view.aloft, view.eye[2]]).toEqual([true, expect.closeTo(1868, 0)]);
  });

  it("is the same place while there is nothing to jump to", async () => {
    desk = await openTerrain();
    const visit = vi.spyOn(desk.shell, "visit");
    desk.editor.look();
    desk.editor.lookThrough();
    expect(visit).not.toHaveBeenCalled();
  });
});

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
    const aim = { x: 64, y: 32, z: 0, distance: 1000, rotation: 90, angleOfAttack: 315, roll: 0 };
    expect(await sent()).toEqual([
      ["setCamera", { number: null, ...aim }],
      // The view is never turned by angles of its own.
      ["setCamera", { number: 1, ...aim, localPitch: 0, localYaw: 0, localRoll: 0 }],
    ]);
    lookThrough();
    expect(view.camera).toMatchObject({ x: 0, y: 0, distance: 1650, roll: 0 });
  });

  it("is nudged up to the map's edge, and no further", async () => {
    const edge = regionMark({ left: 896, bottom: 0, right: 1024, top: 128 });
    const cameras = [cameraMark({ x: -1000, y: 1500 })];
    desk = await openTerrain({ regions: [edge], cameras });
    const { chosen, things } = desk.editor;
    chosen.mark = { kind: "region", number: 1 };
    await things.nudge(1, 0);
    await things.nudge(-1, 0);
    chosen.mark = { kind: "camera", number: 1 };
    await things.nudge(-1, 0);
    // It is off the map to the north, and may go back.
    await things.nudge(0, 1);
    await things.nudge(0, -1);
    expect(await sent()).toEqual([
      ["setRegions", { numbers: [1], x: 64, y: 0 }],
      ["setRegions", { numbers: [1], x: -64, y: 0 }],
      ["setCamera", { number: 1, x: -1000, y: 1436 }],
    ]);
  });

  it("is made as high as a view in the air", async () => {
    desk = await openTerrain();
    const { marks, view } = desk.editor;
    view.fly({ ...view.camera, z: 800, distance: 1000, pitch: 0 });
    expect([view.aloft, view.eye]).toEqual([true, [0, -1000, 800]]);
    await marks.newCamera();
    expect(desk.sent).toEqual([["setCamera", expect.objectContaining({ z: 800 })]]);
  });

  it("comes down to the ground when it is aimed at a view of that", async () => {
    desk = await openTerrain({ cameras: [cameraMark({ z: 500 })] });
    const { chosen, marks } = desk.editor;
    chosen.mark = { kind: "camera", number: 1 };
    await marks.aim();
    expect(desk.sent).toEqual([["setCamera", expect.objectContaining({ z: 0 })]]);
  });

  it("is looked through at its height", async () => {
    desk = await openTerrain({ cameras: [cameraMark({ z: 500 })] });
    const { chosen, lookThrough, view } = desk.editor;
    chosen.mark = { kind: "camera", number: 1 };
    lookThrough();
    expect(view.eye[2]).toBeCloseTo(1868, 0);
    expect(desk.editor.looksThrough).toBe(true);
  });

  it("is made to draw as far as the view is away, and aimed so where it draws less far", async () => {
    desk = await openTerrain({ cameras: [cameraMark({ farZ: 20_000 })] });
    const { chosen, marks, view } = desk.editor;
    const sentFarZ = () => (desk.sent.at(-1)?.[1] as { farZ?: number } | undefined)?.farZ;
    view.move({ ...view.camera, distance: 8000 });
    await marks.newCamera();
    expect(sentFarZ()).toBe(16_000);
    chosen.mark = { kind: "camera", number: 1 };
    await marks.aim();
    expect(sentFarZ()).toBeUndefined();
    view.move({ ...view.camera, distance: 12_000 });
    await marks.aim();
    expect(sentFarZ()).toBe(24_000);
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

describe("a copy of nothing but start locations", () => {
  const start = footman({ number: 6, kind: "startLocation", typeId: "sloc" });

  it("is not made, so what was copied before stays, and it says why", async () => {
    const things = await choose([6], { things: [...some, start] });
    expect([things.canCopy, await things.copy()]).toEqual([false, false]);
    expect(await sent()).toEqual([]);
    expect(desk.said).toEqual(["Start locations cannot be copied: each player has one."]);
  });

  it("is none to paste", async () => {
    const clip = { columns: 0, rows: 0, things: [] };
    const things = await choose([], { answers: { "terrain.clip": () => answered(clip) } });
    await things.paste();
    expect([desk.editor.clip.pasting, desk.said]).toEqual([
      false,
      ["Nothing has been copied yet."],
    ]);
  });
});

describe("a copy that is made while another is pasted", () => {
  const item = footman({ number: 5, kind: "item", typeId: "ratf" });
  const paste = async () => {
    let copied = footman();
    const things = await choose([5], {
      answers: {
        "terrain.copy": () => {
          copied = item;
          return answered(null);
        },
        "terrain.clip": () => answered({ columns: 0, rows: 0, things: [copied] }),
      },
    });
    await things.paste();
    return things;
  };
  const shown = () => desk.editor.clip.pasted?.things[0]?.typeId;

  it("is what follows the mouse from then on, and nothing does before it is known", async () => {
    const things = await paste();
    expect(shown()).toBe("hfoo");
    const copied = things.copy();
    expect(shown()).toBeUndefined();
    await copied;
    expect(shown()).toBe("ratf");
  });

  it("is that also when it was cut", async () => {
    const things = await paste();
    await things.cut();
    expect(shown()).toBe("ratf");
  });
});

describe("what is done before the core has answered the last edit", () => {
  /** The core tells what an edit changed, and then answers it. */
  const does = (changes: Parameters<Desk["changed"]>[0], answer?: unknown) => () => {
    void desk.changed(changes);
    return answered(answer);
  };
  const copied = { "terrain.duplicate": does({ things: [footman({ number: 6 })] }, [6]) };

  it("moves a thing on from where the first move puts it, and shows it there meanwhile", async () => {
    const moved = does({ things: [footman({ x: 30, y: 40 })] });
    await choose([1], { answers: { "terrain.move": moved } });
    const { editor, move, press, release, under } = desk;
    const places = () => editor.mouse.shows?.ghosts?.map(({ x, y }) => [x, y]);
    under.number = 1;
    press(0, 0);
    move(30, 40);
    void release(30, 40);
    // Another drag before it has landed.
    press(30, 40);
    expect(places()).toEqual([[30, 40]]);
    move(130, 40);
    expect(places()).toEqual([[130, 40]]);
    void release(130, 40);
    // An arrow key.
    void editor.things.nudge(1, 0);
    expect(await sent()).toEqual([
      ["move", { things: [{ number: 1, x: 30, y: 40 }] }],
      ["move", { things: [{ number: 1, x: 130, y: 40 }] }],
      ["move", { things: [{ number: 1, x: 94, y: 40 }] }],
    ]);
  });

  it("moves a thing on from where turning it with others put it, once that is drawn", async () => {
    const turned = does({ things: [footman({ x: 128 })] });
    const things = await choose([1], { answers: { "terrain.arrange": turned } });
    void things.arrange("left");
    void things.nudge(1, 0);
    expect((await sent()).at(-1)).toEqual(["move", { things: [{ number: 1, x: 192, y: 0 }] }]);
  });

  it("moves a camera on from where the first move puts it", async () => {
    const moved = does({ cameras: [cameraMark({ x: 64, y: 0 })] }, 1);
    const cameras = [cameraMark({ x: 0, y: 0 })];
    await choose([], { cameras, answers: { "terrain.setCamera": moved } });
    const { chosen, marks } = desk.editor;
    chosen.mark = { kind: "camera", number: 1 };
    void marks.move([64, 0]);
    void marks.move([0, 64]);
    expect((await sent()).at(-1)).toEqual(["setCamera", { number: 1, x: 64, y: 64 }]);
  });

  it("takes away the copy and not the thing that was duplicated", async () => {
    const things = await choose([1], { answers: copied });
    void things.duplicate();
    // The Delete key.
    things.remove();
    expect((await sent()).at(-1)).toEqual(["remove", { numbers: [6] }]);
  });

  it("is still of the copy once the user has chosen something else, which stays chosen", async () => {
    const things = await choose([1], { answers: copied });
    void things.duplicate();
    things.remove();
    desk.editor.chosen.choose([2]);
    await things.nudge(1, 0);
    expect((await sent()).slice(1)).toEqual([
      ["remove", { numbers: [6] }],
      ["move", { things: [{ number: 2, x: 264, y: 0 }] }],
    ]);
    expect(desk.editor.chosen.numbers).toEqual([2]);
  });

  it("takes back a cut as a whole, and not what was done before it", async () => {
    const things = await choose([1]);
    void things.cut();
    // Ctrl+Z.
    const before = await inTurn(async () => desk.sent.map(([name]) => name));
    expect(before).toEqual(["copy", "remove"]);
  });

  it("is nothing any more once another map is open", async () => {
    const things = await choose([1]);
    void things.nudge(1, 0);
    things.remove();
    desk.openAnother();
    expect((await sent()).map(([name]) => name)).toEqual(["move"]);
  });
});
