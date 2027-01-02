// @vitest-environment jsdom
import { flushSync } from "svelte";
import { afterEach, describe, expect, it, vi } from "vitest";
import { type PlacedThing, type PlaceType, pathingRules } from "../../bridge/index.ts";
import { answered, refused } from "../../bridge/testing.ts";
import { allMade } from "../../controls/index.ts";
import { cameraMark, footman, limitsOf, regionMark } from "../../mapView/testing.ts";
import { type Desk, type Given, openTerrain } from "../desk.svelte.testing.ts";
import { kindsSwitched } from "../layers.ts";

let desk: Desk;
const open = async (given: Given = {}) => {
  desk = await openTerrain(given);
  return desk;
};
afterEach(() => {
  desk.stop();
  vi.unstubAllGlobals();
});

const two = [footman(), footman({ number: 2, x: 200 })];
const ghosts = () => vi.spyOn(desk.editor.view, "showGhosts");
const outlines = () => vi.spyOn(desk.editor.view, "outline");
/** What the edits sent say, without their names. */
const args = <Args>() => desk.sent.map(([, each]) => each as Args);
/** Ends once the edits asked for so far are made. */
const quiet = async () => {
  await allMade();
  await new Promise((resolve) => setTimeout(resolve, 10));
};

describe("the Select tools", () => {
  it("choose the thing clicked, and with Shift add it or take it out", async () => {
    const { editor, press, release, under } = await open({ things: two });
    editor.use("select");
    under.number = 1;
    press(0, 0);
    release(0, 0);
    expect(editor.chosen.numbers).toEqual([1]);
    under.number = 2;
    press(200, 0, { shiftKey: true });
    expect(editor.chosen.numbers).toEqual([1, 2]);
    press(200, 0, { ctrlKey: true });
    expect(editor.chosen.numbers).toEqual([1]);
    // A click on one of several.
    editor.chosen.choose([1, 2]);
    press(200, 0);
    release(201, 0);
    expect(editor.chosen.numbers).toEqual([2]);
    // One that is chosen may be about to be copied, until the button is let go.
    press(200, 0, { shiftKey: true });
    expect(editor.chosen.numbers).toEqual([2]);
    release(200, 0);
    expect(editor.chosen.numbers).toEqual([]);
  });

  it("copy what is chosen with a drag with Shift, and choose the copies", async () => {
    const { editor, move, press, release, under } = await open({
      things: two,
      answers: { "terrain.duplicate": () => answered([1]) },
    });
    editor.use("select");
    under.number = 1;
    const shown = ghosts();
    for (const chosen of [[1, 2], []]) {
      editor.chosen.choose(chosen);
      press(0, 0, { shiftKey: true });
      move(30, 40);
      expect(shown.mock.calls.at(-1)?.[0][0]).toMatchObject({ x: 30, y: 40 });
      release(30, 40);
      await quiet();
      expect(editor.chosen.numbers).toEqual([1]);
    }
    expect(desk.sent).toEqual([
      ["duplicate", { numbers: [1, 2], x: 30, y: 40, z: 0 }],
      ["duplicate", { numbers: [1], x: 30, y: 40, z: 0 }],
    ]);
  });

  it("move all that are chosen with a drag of one, which shows where they go", async () => {
    const { editor, move, press, release, under } = await open({ things: two });
    editor.use("select");
    editor.chosen.choose([1, 2]);
    under.number = 1;
    const shown = ghosts();
    press(0, 0);
    move(2, 0);
    expect(shown.mock.calls.at(-1)?.[0] ?? []).toEqual([]);
    move(30, 40);
    expect(shown.mock.calls.at(-1)?.[0].map(({ x, y }) => [x, y])).toEqual([
      [30, 40],
      [230, 40],
    ]);
    release(30, 40);
    flushSync();
    expect(desk.sent).toEqual([
      [
        "move",
        {
          things: [
            { number: 1, x: 30, y: 40 },
            { number: 2, x: 230, y: 40 },
          ],
        },
      ],
    ]);
    await vi.waitFor(() => expect(shown.mock.calls.at(-1)?.[0]).toEqual([]));
  });

  it("choose the things in a box drawn on the ground", async () => {
    const { editor, move, press, release } = await open({ things: two });
    editor.view.onCanvas = () => (x, y) => [x, y];
    editor.use("select");
    press(-10, -10);
    move(150, 20);
    expect(editor.mouse.drag?.box).toEqual({ left: -10, top: -10, width: 160, height: 30 });
    release(150, 20);
    expect(editor.chosen.numbers).toEqual([1]);
    press(190, -10, { shiftKey: true });
    move(210, 20);
    release(210, 20);
    expect(editor.chosen.numbers).toEqual([1, 2]);
    // A click on the ground.
    press(500, 500);
    release(500, 500);
    expect(editor.chosen.numbers).toEqual([]);
  });

  it("choose a piece of the ground, which stays outlined", async () => {
    const { editor, move, press, release } = await open();
    editor.use("select");
    editor.use("selectArea");
    const shown = outlines();
    press(-1024, -1024);
    move(-800, -900);
    release(-800, -900);
    expect(editor.chosen.area).toEqual({ left: 0, bottom: 0, right: 2, top: 1 });
    expect(shown.mock.calls.at(-1)?.[0][0]?.[0]).toEqual([-1088, -1088]);
  });

  it("have a drag come to nothing when the browser takes the mouse away", async () => {
    const { editor, move, press, under } = await open();
    editor.use("select");
    under.number = 1;
    press(0, 0);
    move(30, 40);
    expect(editor.mouse.drop()).toBe(true);
    expect([desk.sent, editor.mouse.drag, editor.chosen.numbers]).toEqual([[], null, [1]]);
  });
});

describe("the Select tools on regions and cameras", () => {
  const regions = [
    regionMark({ left: 0, bottom: 0, right: 512, top: 256 }),
    regionMark({ number: 2, left: 0, bottom: 0, right: 128, top: 128 }),
  ];
  const cameras = [cameraMark({ x: -500, y: 0 })];

  it("choose one by its border or its cross, and leave what is in it to the box", async () => {
    const { editor, press, release } = await open({ things: [], regions, cameras });
    const { chosen } = editor;
    editor.view.unitsPerPixel = () => 1;
    editor.use("select");
    const click = (x: number, y: number, more?: Partial<PointerEvent>) => {
      press(x, y, more);
      release(x, y);
      return chosen.marks.map(({ kind, number }) => `${kind} ${number}`);
    };
    expect(click(510, 100)).toEqual(["region 1"]);
    expect(click(300, 128)).toEqual([]);
    // Of two borders the smaller region's.
    expect(click(60, 2)).toEqual(["region 2"]);
    expect(click(510, 100, { shiftKey: true })).toEqual(["region 2", "region 1"]);
    // Nothing is there to come to them.
    expect(click(-900, -900, { shiftKey: true })).toEqual(["region 2", "region 1"]);
    expect(click(60, 2, { ctrlKey: true })).toEqual(["region 1"]);
    expect(click(-490, 10)).toEqual(["camera 1"]);
    expect(click(-900, -900)).toEqual([]);
    editor.use("place");
    expect(click(510, 100)).toEqual([]);
  });

  it("choose of two borders as large the one that is painted over the other", async () => {
    const [one, two] = [regionMark(), regionMark({ number: 2, bottom: 128, top: 640 })];
    const { editor, press, release } = await open({ things: [], regions: [one, two] });
    editor.view.unitsPerPixel = () => 1;
    editor.use("select");
    press(2, 300);
    release(2, 300);
    expect(editor.chosen.marks).toEqual([{ kind: "region", number: 2 }]);
  });

  it("move those chosen with a drag, but draw a box from one that is not", async () => {
    const { editor, move, press, release } = await open({ things: [], regions, cameras });
    editor.view.unitsPerPixel = () => 1;
    editor.use("select");
    press(510, 100);
    move(600, 100);
    expect(editor.mouse.drag?.box).toBeTruthy();
    release(600, 100);
    expect(editor.chosen.marks).toEqual([]);
    editor.chosen.chooseRegions([1, 2]);
    move(510, 100);
    expect(editor.cursor).toBe("move");
    const shown = vi.spyOn(editor.view, "draft");
    press(510, 100);
    move(580, 100);
    expect(shown.mock.calls.at(-1)?.[0]).toMatchObject([{ left: 64 }, { left: 64 }]);
    release(580, 100);
    await vi.waitFor(() => expect(desk.sent).toHaveLength(1));
    expect(desk.sent).toEqual([["setRegions", { numbers: [1, 2], x: 64, y: 0 }]]);
    // A click on one of several.
    press(510, 100);
    release(510, 100);
    expect(editor.chosen.region?.number).toBe(1);
  });
});

describe("the gizmo", () => {
  /** A tool with these things chosen, in a view of 600 by 600 pixels that looks at them from above, or down by `pitch`. */
  async function choose(
    things: PlacedThing[],
    numbers: number[],
    tool: "move" | "rotate" | "scale" = "move",
    { pitch = Math.PI / 2, ...given }: Given & { pitch?: number } = {},
  ) {
    const all = await open({ things, ...given });
    const { editor } = all;
    const { view } = editor;
    Object.assign(view.canvas, { width: 600, height: 600 });
    Object.defineProperties(view.canvas, {
      clientWidth: { value: 600 },
      clientHeight: { value: 600 },
      getBoundingClientRect: { value: () => new DOMRect(0, 0, 600, 600) },
    });
    view.move({ x: 0, y: 0, z: 0, distance: 1000, yaw: 0, pitch });
    editor.use(tool);
    editor.chosen.choose(numbers);
    flushSync();
    return { ...all, unit: view.unitsPerPixel() };
  }

  it("moves what is chosen along an arrow, and goes along with its ghosts", async () => {
    const { editor, move, press, release, under, unit } = await choose([footman()], [1]);
    const shown = ghosts();
    const middle = () => editor.gizmo.shape?.x[0]?.[0] ?? 0;
    const before = middle();
    // The gizmo has the mouse before the thing under it.
    under.number = 1;
    press(350, 300);
    move(400, 300);
    expect(editor.gizmo.held).toBe("x");
    const [ghost] = shown.mock.calls.at(-1)?.[0] ?? [];
    expect([ghost?.x, ghost?.y]).toEqual([expect.closeTo(50 * unit), 0]);
    expect(middle()).toBeCloseTo(before + 50);
    release(400, 300);
    flushSync();
    expect(desk.sent).toEqual([
      ["move", { things: [{ number: 1, x: expect.closeTo(50 * unit), y: 0 }] }],
    ]);
    expect(editor.gizmo.held).toBeNull();
  });

  it("stays where it is let go, and the ghosts too, until the view has the things there", async () => {
    const { changed, editor, move, press, release, unit } = await choose([footman()], [1]);
    const there = 50 * unit;
    const middle = () => editor.gizmo.shape?.x[0]?.[0] ?? 0;
    const atRest = middle();
    press(350, 300);
    move(400, 300);
    const left: (number | undefined)[] = [];
    ghosts().mockImplementation((things) => {
      if (things.length === 0) left.push(editor.view.things.get(1)?.x);
    });
    release(400, 300);
    flushSync();
    expect(middle()).toBeCloseTo(atRest + 50);
    await changed({ things: [footman({ x: there })] });
    await vi.waitFor(() => expect(left).toEqual([there]));
    expect(middle()).toBeCloseTo(atRest + 50);
  });

  it("goes in steps with Ctrl", async () => {
    const { editor, press, unit } = await choose([footman()], [1]);
    const shown = ghosts();
    press(334, 266);
    editor.mouse.moved({
      clientX: 334 + 100 / unit,
      clientY: 266 + 20 / unit,
      ctrlKey: true,
    } as PointerEvent);
    flushSync();
    const [ghost] = shown.mock.calls.at(-1)?.[0] ?? [];
    expect([ghost?.x, ghost?.y]).toEqual([128, expect.closeTo(0)]);
  });

  it("turns one where it stands, and several about the middle of the box around them", async () => {
    const things = [footman(), footman({ number: 2, x: 200, facing: 1 })];
    const one = await choose(things, [1], "rotate");
    one.press(216, 300);
    one.move(300, 400);
    one.release(300, 400);
    expect(desk.sent).toEqual([
      ["turn", { numbers: [1], degrees: expect.closeTo(90), together: false }],
    ]);
    desk.stop();

    const { move, press, release, unit } = await choose(things, [1, 2], "rotate");
    const shown = ghosts();
    const middle = 300 + 100 / unit;
    press(middle, 384);
    move(middle + 100, 300);
    const turned = shown.mock.calls.at(-1)?.[0].map(({ x, y, facing }) => [x, y, facing]);
    expect(turned).toEqual([
      [expect.closeTo(100), expect.closeTo(-100), expect.closeTo(Math.PI / 2)],
      [expect.closeTo(100), expect.closeTo(100), expect.closeTo(1 + Math.PI / 2)],
    ]);
    release(middle + 100, 300);
    expect(desk.sent).toEqual([
      ["turn", { numbers: [1, 2], degrees: expect.closeTo(90), together: true }],
    ]);
  });

  it("does nothing when it is only clicked, or let go of with Esc", async () => {
    const { editor, move, press, release } = await choose([footman()], [1]);
    press(350, 300);
    release(350, 300);
    press(350, 300);
    move(400, 300);
    editor.letGo();
    release(400, 300);
    expect([desk.sent, editor.chosen.numbers]).toEqual([[], [1]]);
  });

  it("follows the things as they are dragged themselves", async () => {
    const { editor, move, press, under } = await choose([footman()], [1]);
    const before = editor.gizmo.shape?.middle[0] ?? 0;
    under.number = 1;
    // Beside the gizmo.
    press(200, 100);
    move(200 + 50, 100);
    // The desk's mouse is on the map where it is on the page.
    expect(editor.mouse.shows?.middle).toEqual([50, 0]);
    expect(editor.gizmo.shape?.middle[0]).toBeGreaterThan(before);
  });

  it("is at the middle of the thing's body, and of several at the height between theirs", async () => {
    const things = [footman(), footman({ number: 2, x: 200 })];
    const { editor } = await choose(things, []);
    // The first is tall and leans to the north, and the second lies on the ground.
    editor.view.middleOf = ({ number, x, y }) => (number === 1 ? [x, y + 30, 200] : [x, y, 20]);
    const { onCanvas } = editor.view;
    const seen: number[][] = [];
    editor.view.onCanvas = () => {
      const on = onCanvas.call(editor.view);
      return (...at) => {
        seen.push(at);
        return on(...at);
      };
    };
    const middle = (numbers: number[]) => {
      seen.length = 0;
      editor.chosen.choose(numbers);
      flushSync();
      expect(editor.gizmo.shape).not.toBeNull();
      return seen[0];
    };
    expect(middle([1])).toEqual([0, 30, 200]);
    expect(middle([1, 2])).toEqual([100, 0, 110]);
  });

  it("tilts doodads about its standing rings, where the map's file has room for that", async () => {
    const things = [footman(), footman({ number: 2, kind: "doodad" })];
    const { editor } = await choose(things, [1, 2], "rotate");
    expect(editor.gizmo.shape?.north).toEqual([]);
    desk.stop();

    // From the south, a little above the ground.
    const all = await choose(things, [1], "rotate", { scene: { tilts: true }, pitch: 0.4 });
    expect(all.editor.gizmo.shape?.north).toEqual([]);
    all.editor.chosen.choose([1, 2]);
    flushSync();
    // Half way up the ring on the left, to its top.
    all.press(300 - 59, 300 - 55);
    all.move(300, 300 - 77);
    expect(all.editor.gizmo.held).toBe("north");
    all.release(300, 300 - 77);
    expect(desk.sent).toEqual([
      ["turn", { numbers: [2], degrees: expect.closeTo(45, -1), together: false, about: "north" }],
    ]);
  });

  it("lifts doodads by an arrow up, which is not there with a unit among them", async () => {
    const things = [footman(), footman({ number: 2, kind: "doodad" })];
    const { editor, move, press, release, unit } = await choose(things, [1, 2], "move", {
      pitch: 0.02,
    });
    expect(editor.gizmo.shape?.z).toEqual([]);
    editor.chosen.choose([2]);
    flushSync();
    const shown = ghosts();
    press(300, 240);
    expect(editor.gizmo.held).toBe("z");
    move(300, 200);
    const [ghost] = shown.mock.calls.at(-1)?.[0] ?? [];
    expect(ghost?.z).toBeCloseTo(40 * unit, -1);
    // In steps.
    const at = { clientX: 300, clientY: 240 - 44 / unit, ctrlKey: true, shiftKey: false };
    editor.mouse.moved(at as PointerEvent);
    release(300, 240 - 44 / unit);
    await vi.waitFor(() => expect(desk.sent).toHaveLength(1));
    expect(desk.sent).toEqual([["lift", { numbers: [2], by: 48 }]]);
  });

  it("sizes doodads along their own axes, or along all", async () => {
    // It faces north: ahead is up the view, and its left is to the left.
    const things = [
      footman({ number: 1, kind: "doodad", facing: Math.PI / 2, scaleX: 2, scaleY: 1, scaleZ: 1 }),
      footman({ number: 2, x: 600 }),
    ];
    const { editor, move, press, release } = await choose(things, [1, 2], "scale");
    // The middle is between the two of them.
    const [x = 0, y = 0] = editor.gizmo.shape?.middle ?? [];
    const shown = ghosts();
    press(x, y - 84);
    move(x, y - 126);
    expect(editor.gizmo.held).toBe("sizeX");
    // It goes with the mouse.
    expect(editor.gizmo.shape?.sizeX[1]?.[1]).toBeCloseTo(y - 126);
    const after = shown.mock.calls.at(-1)?.[0].map((ghost) => [ghost.number, ghost.scaleX]);
    expect(after).toEqual([[1, expect.closeTo(3)]]);
    release(x, y - 126);
    press(x - 84, y);
    const over = { clientX: x - 100, clientY: y, ctrlKey: true, shiftKey: false };
    editor.mouse.moved(over as PointerEvent);
    release(x - 100, y);
    press(x, y);
    move(x + 75, y - 75);
    release(x + 75, y - 75);
    await vi.waitFor(() => expect(desk.sent).toHaveLength(3));
    const e = expect.closeTo(Math.E);
    expect(desk.sent).toEqual([
      ["resize", { numbers: [1], x: expect.closeTo(1.5), y: 1, z: 1 }],
      ["resize", { numbers: [1], x: 1, y: 1.2, z: 1 }],
      ["resize", { numbers: [1], x: e, y: e, z: e }],
    ]);
    editor.chosen.choose([2]);
    expect(editor.gizmo.isThere).toBe(false);
  });

  it("leaves things where they last had room, but puts them into others when they may", async () => {
    const body = { radius: 32, air: false, across: 0, up: 0, cells: "" };
    const things = [footman({ body }), footman({ number: 2, x: 200, body })];
    const { editor, move, press, release, unit } = await choose(things, [1]);
    const shown = ghosts();
    const at = () => shown.mock.calls.at(-1)?.[0][0]?.x;
    press(360, 300);
    move(360 + 100 / unit, 300);
    expect(at()).toBeCloseTo(100);
    move(360 + 200 / unit, 300);
    expect(at()).toBeCloseTo(100);
    editor.tools.overlap = true;
    move(360 + 200 / unit, 300);
    expect(at()).toBeCloseTo(200);
    release(360 + 200 / unit, 300);
    expect(desk.sent).toEqual([
      ["move", { things: [{ number: 1, x: expect.closeTo(200), y: 0 }], overlap: true }],
    ]);
  });

  it("copies what is chosen with Shift, beside it or over it", async () => {
    const doodad = footman({ kind: "doodad" });
    const { move, press, release, unit } = await choose([doodad], [1], "move", {
      pitch: 0.5,
      answers: { "terrain.duplicate": () => answered([1]) },
    });
    press(360, 300, { shiftKey: true });
    move(360 + 100 / unit, 300);
    release(360 + 100 / unit, 300);
    await vi.waitFor(() => expect(desk.sent).toHaveLength(1));
    await quiet();
    // Past the arrow to the north, which is shorter from here.
    press(300, 205, { shiftKey: true });
    move(300, 165);
    release(300, 165);
    await vi.waitFor(() => expect(desk.sent).toHaveLength(2));
    const none = expect.closeTo(0);
    expect(desk.sent).toEqual([
      ["duplicate", { numbers: [1], x: expect.closeTo(100, 0), y: none, z: 0 }],
      ["duplicate", { numbers: [1], x: 0, y: 0, z: expect.any(Number) }],
    ]);
  });

  it("moves the regions or the camera chosen along its arrows, and does nothing else with them", async () => {
    const regions = [regionMark({ left: -64, bottom: -64, right: 64, top: 64 })];
    const cameras = [cameraMark({ x: 0, y: 0 })];
    const given = { regions, cameras };
    const { editor, move, press, release, unit } = await choose([], [], "move", given);
    const shown = vi.spyOn(editor.view, "draft");
    const drag = () => {
      press(360, 300);
      move(360 + 100 / unit, 340);
    };
    editor.chosen.mark = { kind: "region", number: 1 };
    flushSync();
    expect(editor.gizmo.shape?.z).toEqual([]);
    drag();
    expect(shown.mock.calls.at(-1)?.[0]).toMatchObject([{ left: 32, bottom: -64 }]);
    expect([editor.gizmo.held, editor.gizmo.shape?.middle[0]]).toEqual([
      "x",
      expect.closeTo(300 + 96 / unit),
    ]);
    release(360 + 100 / unit, 340);
    await vi.waitFor(() => expect(desk.sent).toHaveLength(1));
    editor.chosen.mark = { kind: "camera", number: 1 };
    await quiet();
    flushSync();
    drag();
    release(360 + 100 / unit, 340);
    await vi.waitFor(() => expect(desk.sent).toHaveLength(2));
    expect(desk.sent).toEqual([
      ["setRegions", { numbers: [1], x: 96, y: 0 }],
      ["setCamera", { number: 1, x: expect.closeTo(100, -1), y: expect.closeTo(0) }],
    ]);
    for (const tool of ["rotate", "scale", "select"] as const) {
      editor.use(tool);
      expect([editor.gizmo.isThere, editor.chosen.camera?.number]).toEqual([false, 1]);
    }
  });

  it("takes regions and cameras no further than the map's edge, or than they are", async () => {
    const regions = [
      regionMark({ left: -64, bottom: -64, right: 64, top: 64 }),
      regionMark({ number: 2, left: 1152, bottom: -64, right: 1280, top: 64 }),
    ];
    const given = { regions, cameras: [cameraMark({ x: 0, y: 0 })] };
    // As the game's camera looks, which sees far to the north.
    const looks = { ...given, pitch: (56 * Math.PI) / 180 };
    const { editor, move, press, release } = await choose([], [], "move", looks);
    const { view } = editor;
    const drag = async (mark: typeof editor.chosen.mark) => {
      editor.chosen.mark = mark;
      flushSync();
      // Along the arrow to the north, up to the top of the view.
      const [from = [0, 0], to = [0, 0]] = editor.gizmo.shape?.y ?? [];
      const [x, y] = [(from[0] + to[0]) / 2, (from[1] + to[1]) / 2];
      press(x, y);
      expect(editor.gizmo.held).toBe("y");
      move(x, 0);
      release(x, 0);
      await quiet();
    };
    view.move({ ...view.camera, distance: 4000 });
    await drag({ kind: "region", number: 1 });
    await drag({ kind: "camera", number: 1 });
    // One that is off the map already does not come back to it by itself.
    await drag({ kind: "region", number: 2 });
    expect(desk.sent).toEqual([
      ["setRegions", { numbers: [1], x: 0, y: 1024 }],
      ["setCamera", { number: 1, x: expect.closeTo(0), y: 1024 }],
      ["setRegions", { numbers: [2], x: 0, y: 1024 }],
    ]);
  });

  it("does nothing when the mouse slips in a click", async () => {
    const doodad = footman({ kind: "doodad" });
    for (const tool of ["move", "rotate", "scale"] as const) {
      const { editor, move, press, release } = await choose([doodad], [1], tool);
      const [x, y] = editor.gizmo.shape?.middle ?? [0, 0];
      const at = tool === "rotate" ? x + 84 : x;
      press(at, y);
      expect(editor.gizmo.held).not.toBeNull();
      move(at + 3, y + 1);
      release(at + 3, y + 1);
      await quiet();
      expect(desk.sent).toEqual([]);
      // Once it is a drag it follows the mouse back too.
      press(at, y);
      move(at + 20, y + 20);
      move(at + 3, y + 1);
      release(at + 3, y + 1);
      await quiet();
      expect(desk.sent).toHaveLength(1);
      desk.stop();
    }
    await open();
  });

  it("moves a camera a little too", async () => {
    const cameras = [cameraMark({ x: 0, y: 0 })];
    const { editor, move, press, release } = await choose([], [], "move", { cameras });
    const { view } = editor;
    view.move({ ...view.camera, distance: 250 });
    editor.chosen.mark = { kind: "camera", number: 1 };
    flushSync();
    press(360, 300);
    move(390, 300);
    expect(editor.gizmo.shape?.middle[0]).toBeCloseTo(330);
    release(390, 300);
    await quiet();
    const x = expect.closeTo(30 * view.unitsPerPixel());
    expect(desk.sent).toEqual([["setCamera", { number: 1, x, y: expect.closeTo(0) }]]);
  });

  it("is at the cross of a camera that looks at a point over the ground", async () => {
    const cameras = [cameraMark({ x: 0, y: 0, z: 200 })];
    const { editor } = await choose([], [], "move", { cameras, pitch: 1 });
    editor.chosen.mark = { kind: "camera", number: 1 };
    flushSync();
    const [x = 0, y = 0] = editor.view.onCanvas()(0, 0, 200) ?? [];
    expect(editor.gizmo.shape?.middle).toEqual([expect.closeTo(x), expect.closeTo(y)]);
  });

  it("does not turn an item alone, which faces one way, but has it go round with others", async () => {
    const item = footman({ kind: "item", limits: limitsOf({ turns: "never" }) });
    const things = [item, footman({ number: 2, x: 200 })];
    const { editor } = await choose(things, [1], "rotate");
    expect(editor.gizmo.isThere).toBe(false);
    editor.chosen.choose([1, 2]);
    expect(editor.gizmo.isThere).toBe(true);
    editor.chosen.choose([1]);
    editor.use("move");
    expect(editor.gizmo.isThere).toBe(true);
  });

  it("turns a building alone, though it stays on the grid", async () => {
    const limits = limitsOf({ cellsX: 4, cellsY: 4, turns: "freely" });
    const { editor } = await choose([footman({ limits })], [1], "rotate");
    expect(editor.gizmo.isThere).toBe(true);
  });

  it("is there only with a tool that has one, and something chosen", async () => {
    const { editor, move } = await choose([footman()], [1]);
    const isThere = () => editor.gizmo.shape !== null;
    move(350, 300);
    expect([isThere(), editor.gizmo.over]).toEqual([true, "x"]);
    for (const tool of ["select", "place"] as const) {
      editor.use(tool);
      expect([isThere(), editor.chosen.numbers]).toEqual([false, [1]]);
    }
    editor.use("rotate");
    expect([isThere(), editor.gizmo.over]).toEqual([true, null]);
    editor.chosen.choose([]);
    expect(isThere()).toBe(false);
  });
});

/** The map ends at 1024 both ways, and the page shows it from straight above. */
function pastTheEdge(): void {
  const { view } = desk.editor;
  view.groundUnder = ({ clientX: x, clientY: y }) =>
    Math.max(Math.abs(x), Math.abs(y)) > 1024 ? null : [x, y, 0];
  view.ray = ({ clientX, clientY }) => ({ origin: [clientX, clientY, 900], direction: [0, 0, -1] });
}

/** What shows lies on water, 100 further up the page than the ground under it. */
const onWater = () => {
  desk.editor.view.groundUnder = ({ clientX, clientY }) => [clientX, clientY - 100, -166];
  desk.editor.view.surfaceUnder = ({ clientX, clientY }) => [clientX, clientY, 0];
};

describe("the tools with a brush", () => {
  it("send a drag as one stroke, with the brush as it is set, and do the opposite with Ctrl", async () => {
    const { editor, move, press, release } = await open();
    editor.use("ground");
    editor.tools.take("raise");
    editor.tools.size = 2;
    press(0, 0, { ctrlKey: true });
    move(40, 0);
    release(40, 0);
    await vi.waitFor(() => expect(desk.sent).toHaveLength(2));
    const [first, second] = args<{ stroke: number; last: boolean }>();
    expect(desk.sent[0]?.[0]).toBe("stroke");
    expect(first).toMatchObject({
      tool: "lower",
      brush: { shape: "circle", size: 2, strength: 1 },
      points: [{ x: 0, y: 0 }],
      tile: null,
      last: false,
    });
    expect(second).toEqual({ ...first, points: [{ x: 40, y: 0 }], last: true });
    press(0, 0, { shiftKey: true });
    release(0, 0);
    await vi.waitFor(() => expect(desk.sent).toHaveLength(4));
    const third = args<{ stroke: number; tool: string }>()[2];
    expect(third?.stroke).not.toBe(first?.stroke);
    expect(third?.tool).toBe("smooth");
  });

  it("show red what the stroke would take as it is by now, until it is gone", async () => {
    let barred = [1, 2];
    const answers = { "terrain.stroke": () => answered(barred) };
    const things = [1, 2, 3].map((number) => footman({ number, x: number * 100 }));
    const { editor, move, press, release } = await open({ things, answers });
    editor.use("ground");
    editor.tools.take("raise");
    const shown = ghosts();
    const red = () => {
      flushSync();
      const all = shown.mock.lastCall?.[0] ?? [];
      expect(all.every(({ tint }) => tint === 0xff3030)).toBe(true);
      return all.map(({ number }) => number);
    };
    press(0, 0);
    await quiet();
    expect(red()).toEqual([1, 2]);
    barred = [2];
    move(200, 0);
    await quiet();
    expect(red()).toEqual([2]);
    barred = [];
    release(200, 0);
    expect(red()).toEqual([2]);
    await vi.waitFor(() => expect(red()).toEqual([]));
  });

  it("get a brush one size larger by a notch of the wheel that is told in parts", async () => {
    const { editor, wheel } = await open();
    editor.use("ground");
    const { size } = editor.tools;
    for (let part = 0; part < 8; part++) expect(wheel(1 / 8, { shiftKey: true })).toBe(true);
    expect(editor.tools.size).toBe(size + 1);
  });

  it("get a larger brush by the wheel with Shift, and a stronger one with Ctrl", async () => {
    const { editor, said, wheel } = await open();
    const { tools } = editor;
    editor.use("ground");
    expect(wheel(1, { shiftKey: true })).toBe(true);
    // Some browsers turn it sideways with Shift.
    wheel(0, { shiftKey: true, deltaX: 100 });
    wheel(1, { shiftKey: true });
    expect(tools.size).toBe(4);
    // Painting has no strength.
    expect(wheel(1, { ctrlKey: true })).toBe(false);
    tools.take("raise");
    expect(wheel(1, { ctrlKey: true })).toBe(true);
    expect([tools.strength, said]).toEqual([1.25, ["The brush's strength is 125%"]]);
    expect(wheel(1, { ctrlKey: true, shiftKey: true })).toBe(false);
  });

  it("show what the brush covers where the mouse is", async () => {
    const { editor, move } = await open();
    const shown = outlines();
    editor.use("cliffs");
    editor.tools.shape = "square";
    editor.tools.size = 1;
    move(10, 10);
    expect(shown.mock.calls.at(-1)?.[0]).toEqual([
      [
        [-64, -64],
        [64, -64],
        [64, 64],
        [-64, 64],
      ],
    ]);
    editor.mouse.left();
    flushSync();
    expect(shown.mock.calls.at(-1)?.[0]).toEqual([]);
  });

  it("show what the brush covers where the mouse is, once the view has moved under it", async () => {
    const { editor, move } = await open();
    const { tools, view } = editor;
    // Which ground is at a point of the page goes with the camera.
    view.groundUnder = ({ clientX, clientY }) => [
      view.camera.x + clientX,
      view.camera.y + clientY,
      0,
    ];
    const shown = outlines();
    editor.use("ground");
    tools.shape = "square";
    tools.size = 1;
    const west = () => shown.mock.lastCall?.[0]?.[0]?.[0]?.[0] ?? Number.NaN;
    move(10, 10);
    const before = west();
    view.move({ ...view.camera, x: view.camera.x + 512 });
    await new Promise(requestAnimationFrame);
    flushSync();
    expect(west()).toBe(before + 512);
  });

  it("keep the outline of the brush that a stroke was begun with", async () => {
    const { editor, move, press, release, wheel } = await open();
    editor.use("ground");
    editor.tools.take("raise");
    const drawn = outlines();
    const across = () => {
      const xs = (drawn.mock.lastCall?.[0]?.[0] ?? []).map(([x]) => x);
      return Math.max(...xs) - Math.min(...xs);
    };
    press(0, 0);
    move(200, 0);
    const before = across();
    wheel(2, { shiftKey: true });
    move(400, 0);
    const now = across();
    release(400, 0);
    await quiet();
    flushSync();
    expect([now, across() > before]).toEqual([before, true]);
  });

  it("paint with the first stroke too, without the shelf", async () => {
    const tiles = [{ id: "Ldrt", name: "Dirt", inMap: true }];
    const answers = { "terrain.palette": () => answered({ tiles, cliffs: [] } as never) };
    const { editor, press, release } = await open({ answers });
    editor.use("ground");
    flushSync();
    // Before the tiles are known there is nothing to paint.
    press(0, 0);
    release(0, 0);
    await quiet();
    for (let stroke = 0; stroke < 2; stroke++) {
      press(0, 0);
      release(0, 0);
      await quiet();
    }
    const drawn = args<{ tile: string; last: boolean }>().filter(({ last }) => !last);
    expect(drawn.map(({ tile }) => tile)).toEqual(["Ldrt", "Ldrt"]);
  });

  it("paint up to the edge of the map when the mouse goes past it, and not along it", async () => {
    const { editor, move, press, release } = await open();
    pastTheEdge();
    editor.use("ground");
    editor.tools.take("raise");
    press(900, 0);
    move(1100, 100);
    move(1100, 500);
    release(1100, 500);
    await quiet();
    const points = args<{ points: { x: number; y: number }[] }>().flatMap((each) => each.points);
    expect(points.at(-1)).toEqual({ x: 1024, y: expect.closeTo(62) });
  });

  it("say why the core refused, once", async () => {
    const answers = { "terrain.stroke": () => refused("tileCount", "Too many tiles.") };
    const { editor, move, press, release, said } = await open({ answers });
    editor.use("ground");
    editor.tools.take("raise");
    press(0, 0);
    move(500, 0);
    await quiet();
    release(500, 0);
    await quiet();
    expect([desk.sent.length, said]).toEqual([1, ["Too many tiles."]]);
  });
});

describe("the Place tools", () => {
  const type: PlaceType = {
    name: "Footman",
    leastScale: 1,
    mostScale: 1,
    fixedFacing: -1,
    cellsX: 0,
    cellsY: 0,
    samples: [footman({ number: 0 })],
  };
  const answers = {
    "terrain.placeType": () => answered(type),
    "terrain.place": () => answered([7]),
  };

  /** The Place tools with a type, once the core has said what it looks like. */
  async function place(kind: "unit" | "doodad", given: Given = {}) {
    const all = await open({ answers, ...given });
    all.editor.use("place");
    all.editor.tools.placing = { kind, typeId: "hfoo", owner: 3 };
    await vi.waitFor(() => expect(all.editor.offers.placeType?.name).toBe(type.name));
    return all;
  }

  it("put the type down where the mouse is pressed, and choose the new thing", async () => {
    const { changed, editor, move, press, release } = await place("unit");
    const shown = ghosts();
    move(10, 20);
    expect(shown.mock.calls.at(-1)?.[0]).toMatchObject([{ x: 10, y: 20, facing: Math.PI * 1.5 }]);
    press(10, 20);
    expect(desk.sent).toMatchObject([
      [
        "place",
        {
          kind: "unit",
          typeId: "hfoo",
          owner: 3,
          spots: [{ x: 10, y: 20, facing: 270 }],
          overlap: false,
        },
      ],
    ]);
    release(10, 20);
    flushSync();
    // The next shows once the mouse goes on.
    await vi.waitFor(() => expect(shown.mock.calls.at(-1)?.[0]).toEqual([]));
    await quiet();
    await changed({ things: [footman({ number: 7, x: 10, y: 20 })] });
    expect(editor.chosen.numbers).toEqual([7]);
  });

  /** What was sent in one trail: where they go, and whether they may stand in others. */
  const placed = () => {
    const all = args<{ spots: { x: number }[]; trail: number; overlap: boolean }>();
    expect(new Set(all.map(({ trail }) => trail)).size).toBe(1);
    const spots = all.flatMap((each) => each.spots.map(({ x }) => x));
    return { spots, overlap: all.some(({ overlap }) => overlap) };
  };
  /** A type that takes up a circle of 32. */
  const body = { radius: 32, air: false, across: 0, up: 0, cells: "" };
  const wide = { ...type, samples: [footman({ number: 0, body })] };
  const roomy = { ...answers, "terrain.placeType": () => answered(wide) };
  /** One that keeps to a grid, a tile wide. */
  const onGrid = {
    ...answers,
    "terrain.placeType": () => answered({ ...type, cellsX: 4, cellsY: 4 }),
  };

  it("leave a trail while the mouse is dragged, none on another", async () => {
    const { move, press, release } = await place("doodad");
    press(0, 0);
    move(20, 0);
    move(100, 0);
    move(200, 0);
    release(200, 0);
    await vi.waitFor(() => expect(placed().spots).toHaveLength(3));
    // At least 64 apart, as near to that as the steps of the drag go.
    expect(placed()).toEqual({ spots: [0, 68, expect.closeTo(142.9, 1)], overlap: false });
  });

  it("put down another as soon as there is room beside the last, and beside what is there", async () => {
    const things = [footman({ x: 200, body })];
    const { move, press, release } = await place("unit", { answers: roomy, things });
    press(0, 0);
    move(320, 0);
    release(320, 0);
    await vi.waitFor(() => expect(placed().spots).toHaveLength(4));
    // Between 136 and 264 the one that is there takes the room.
    expect(placed()).toEqual({ spots: [0, 64, 128, 272], overlap: false });
  });

  it("show red what has no room, which a click puts down only when it may stand in others", async () => {
    const { editor, move, press, release } = await place("unit", {
      answers: roomy,
      things: [footman({ body })],
    });
    const shown = ghosts();
    move(20, 0);
    expect(shown.mock.calls.at(-1)?.[0]).toMatchObject([{ x: 20, tint: 0xff3030 }]);
    press(20, 0);
    release(20, 0);
    await quiet();
    expect(desk.sent).toEqual([]);
    editor.tools.overlap = true;
    move(20, 0);
    expect(shown.mock.calls.at(-1)?.[0]).toMatchObject([{ x: 20, tint: 0xffffff }]);
    press(20, 0);
    release(20, 0);
    await vi.waitFor(() => expect(desk.sent).toHaveLength(1));
    expect(placed()).toEqual({ spots: [20], overlap: true });
    await quiet();
    move(100, 0);
    expect(shown.mock.calls.at(-1)?.[0]).toMatchObject([{ x: 100, tint: 0xffffff }]);
  });

  it("show on a thing what has no room there, also while a click fails, which does not choose it", async () => {
    const things = [footman({ body })];
    const { editor, move, press, release, under } = await place("unit", { answers: roomy, things });
    const shown = ghosts();
    const last = () => shown.mock.calls.at(-1)?.[0];
    under.number = 1;
    const red = [{ x: 20, tint: 0xff3030 }];
    move(20, 0);
    await vi.waitFor(() => expect(editor.mouse.over).toMatchObject({ what: "thing", number: 1 }));
    expect(last()).toMatchObject(red);
    press(20, 0);
    flushSync();
    expect(last()).toMatchObject(red);
    release(20, 0);
    await quiet();
    expect(last()).toMatchObject(red);
    expect([editor.chosen.numbers, desk.sent]).toEqual([[], []]);
  });

  it("put nothing on ground that is barred to it, nor beside that with its circle", async () => {
    const walks = { body, limits: limitsOf({ bars: pathingRules.notWalkable }) };
    const { editor, move, press, release } = await place("unit", {
      answers: {
        ...roomy,
        "terrain.placeType": () =>
          answered({ ...type, samples: [footman({ number: 0, ...walks })] }),
      },
    });
    vi.spyOn(editor.view, "pathingAt").mockImplementation((x) => (x >= 128 ? 0xca : 0x40));
    // It may stand in others, but not there.
    editor.tools.overlap = true;
    const shown = ghosts();
    const tints = [90, 100, 200].map((x) => {
      move(x, 0);
      return shown.mock.calls.at(-1)?.[0].map(({ tint }) => tint);
    });
    expect(tints).toEqual([[0xffffff], [0xff3030], [0xff3030]]);
    press(200, 0);
    release(200, 0);
    await quiet();
    expect(desk.sent).toEqual([]);
    press(90, 0);
    release(90, 0);
    await vi.waitFor(() => expect(desk.sent).toHaveLength(1));
  });

  it("do not turn a type that faces one way, for which the wheel moves the view", async () => {
    const { editor, wheel } = await place("unit", {
      answers: {
        ...answers,
        "terrain.placeType": () => answered({ ...type, fixedFacing: 270 }),
      },
    });
    const { facing } = editor.tools.standing;
    expect([wheel(1, { ctrlKey: true }), editor.tools.standing.facing]).toEqual([false, facing]);
  });

  it("take the type of the thing under the mouse with Ctrl", async () => {
    const things = [footman({ typeId: "ratf", kind: "item", owner: -1 })];
    const { editor, press, under } = await place("doodad", { things });
    press(0, 0, { ctrlKey: true });
    expect(editor.tools.placing.typeId).toBe("hfoo");
    under.number = 1;
    press(0, 0, { ctrlKey: true });
    expect(editor.tools.placing).toEqual({ kind: "item", typeId: "ratf", owner: 3 });
    expect([editor.chosen.numbers, desk.sent]).toEqual([[], []]);
  });

  it("turn the next one with the wheel and Ctrl, which else moves the view", async () => {
    const { editor, wheel } = await place("unit");
    const { tools } = editor;
    tools.standing = { ...tools.standing, facing: 350, randomFacing: true };
    expect(wheel(1, { ctrlKey: true })).toBe(true);
    expect(tools.standing).toMatchObject({ facing: 5, randomFacing: false });
    wheel(-1, { ctrlKey: true });
    expect(tools.standing.facing).toBe(350);
    // The right button has the wheel for the camera.
    expect([wheel(1), wheel(1, { ctrlKey: true, buttons: 2 })]).toEqual([false, false]);
    expect(wheel(1, { shiftKey: true })).toBe(false);
    tools.placeKind("item");
    expect(wheel(1, { ctrlKey: true })).toBe(false);
    tools.placeKind("doodad");
    expect([wheel(1, { shiftKey: true }), tools.spread.size]).toEqual([true, 2]);
  });

  it("put nothing off the map", async () => {
    const { editor, move, press, release } = await place("doodad", { answers: onGrid });
    editor.tools.spread = { shape: "square", size: 2 };
    const shown = ghosts();
    move(940, 0);
    // Three rows of three, a tile apart: the last column is past the edge.
    expect(shown.mock.calls.at(-1)?.[0]).toHaveLength(6);
    press(940, 0);
    release(940, 0);
    await vi.waitFor(() => expect(desk.sent).toHaveLength(1));
    const [placed] = args<{ spots: { x: number }[] }>();
    expect(placed?.spots.filter(({ x }) => x <= 1024)).toHaveLength(6);
    expect(placed?.spots).toHaveLength(6);
  });

  it("show a unit at its own size after doodads of a set scale", async () => {
    const { editor, move } = await place("doodad");
    const { tools } = editor;
    const shown = ghosts();
    tools.standing = { ...tools.standing, scaling: "set", scale: 3 };
    tools.placeKind("unit");
    tools.placeType("hfoo");
    await vi.waitFor(() => expect(editor.offers.placeType).not.toBeNull());
    move(100, 100);
    expect(shown.mock.calls.at(-1)?.[0]).toMatchObject([{ scaleX: 1, scaleY: 1, scaleZ: 1 }]);
  });

  it("show and choose what they place, though its kind was hidden", async () => {
    const { changed, editor, press, release } = await place("unit");
    editor.layers = kindsSwitched(editor.layers, "unit", "item");
    press(10, 20);
    release(10, 20);
    await quiet();
    await changed({ things: [footman({ number: 7, x: 10, y: 20 })] });
    expect(editor.chosen.numbers).toEqual([7]);
    expect(editor.layers.kinds.has("item")).toBe(false);
  });

  it("have what is done next go by what they place, before the core has answered", async () => {
    const { editor, press, release } = await place("unit", {
      answers: {
        ...answers,
        "terrain.place": () => {
          void desk.changed({ things: [footman({ number: 7, x: 10, y: 20 })] });
          return answered([7]);
        },
      },
    });
    editor.chosen.choose([1]);
    press(10, 20);
    void release(10, 20);
    editor.remove();
    await quiet();
    expect(desk.sent.at(-1)).toEqual(["remove", { numbers: [7] }]);
  });

  it("draw a box until a type is chosen", async () => {
    const { editor, move, press } = await open();
    editor.use("place");
    press(0, 0);
    move(50, 50);
    expect(editor.mouse.drag?.box).toMatchObject({ width: 50, height: 50 });
  });
});

describe("the Select Area tool", () => {
  it("lets go of the ground chosen with a click that slips by a pixel", async () => {
    const { editor, move, press, release } = await open();
    editor.use("selectArea");
    press(-256, -256);
    move(256, 256);
    release(256, 256);
    expect(editor.chosen.area).toEqual({ left: 6, bottom: 6, right: 10, top: 10 });
    press(300, 300);
    move(301, 300);
    release(301, 300);
    expect(editor.chosen.area).toBeNull();
  });

  it("chooses up to the edge of the map when the mouse goes past it", async () => {
    const { editor, move, press, release } = await open();
    pastTheEdge();
    editor.use("selectArea");
    press(0, 0);
    move(1500, 256);
    release(1500, 256);
    expect(editor.chosen.area).toEqual({ left: 8, bottom: 8, right: 16, top: 10 });
  });
});

describe("the Regions tools", () => {
  const answers = { "terrain.setRegion": () => answered(4) };
  const region = regionMark({ left: 0, bottom: 0, right: 512, top: 256 });

  it("draw a new one on the grid of the ground, and choose it", async () => {
    const { changed, editor, move, press, release } = await open({ answers });
    editor.use("regions");
    const shown = vi.spyOn(editor.view, "draft");
    press(-600, -600);
    move(-300, -500);
    const draft = { left: -608, bottom: -608, right: -288, top: -512 };
    expect(shown.mock.calls.at(-1)?.[0]).toMatchObject([draft]);
    release(-300, -500);
    await vi.waitFor(() => expect(desk.sent).toHaveLength(1));
    expect(desk.sent[0]).toEqual([
      "setRegion",
      { number: null, left: -608, bottom: -608, right: -288, top: -512 },
    ]);
    await quiet();
    await changed({ regions: [region, regionMark({ number: 4 })] });
    expect(editor.chosen.region?.number).toBe(4);
  });

  it("move one, and give the chosen one another size by its corner", async () => {
    const { editor, move, press, release } = await open({ answers, regions: [region] });
    editor.use("regions");
    press(200, 100);
    expect(editor.chosen.region?.number).toBe(1);
    move(264, 100);
    release(264, 100);
    press(510, 250);
    move(600, 400);
    release(600, 400);
    await vi.waitFor(() => expect(desk.sent).toHaveLength(2));
    expect(desk.sent).toEqual([
      ["setRegions", { numbers: [1], x: 64, y: 0 }],
      ["setRegion", { number: 1, right: 608, top: 416 }],
    ]);
  });

  it("give one another size by its border, half a cell wide, and say so with the pointer", async () => {
    const { editor, move, press, release } = await open({ answers, regions: [region] });
    editor.view.unitsPerPixel = () => 1;
    editor.use("regions");
    const drag = (from: readonly [number, number], to: readonly [number, number]) => {
      move(...from);
      const pointer = editor.cursor;
      press(...from);
      move(...to);
      release(...to);
      return pointer;
    };
    expect(drag([500, 128], [560, 300])).toBe("ew-resize");
    expect(drag([256, 10], [300, -60])).toBe("ns-resize");
    // Inside the border, and a corner goes further in than that.
    expect(drag([490, 128], [490, 128])).toBe("move");
    expect(drag([484, 230], [484, 230])).toBe("nesw-resize");
    expect(drag([10, 10], [-60, -60])).toBe("nesw-resize");
    expect(drag([10, 250], [-60, 330])).toBe("nwse-resize");
    // Not past the side across from it.
    expect(drag([500, 128], [-20, 128])).toBe("ew-resize");
    expect(drag([256, 128], [256, 130])).toBe("move");
    move(-600, -600);
    expect(editor.cursor).toBe("");
    // Looking east, what goes to the right of the map goes up on the view.
    editor.view.move({ ...editor.view.camera, yaw: Math.PI / 2 });
    move(400, 100);
    move(500, 128);
    expect(editor.cursor).toBe("ns-resize");
    await quiet();
    // Only the edges that are held: another can be on its way.
    expect(args()).toEqual([
      { number: 1, right: 576 },
      { number: 1, bottom: -64 },
      { number: 1, left: -64, bottom: -64 },
      { number: 1, left: -64, top: 352 },
      { number: 1, right: 32 },
    ]);
  });

  it("choose several with a box drawn with Shift, or a click, and move and remove them together", async () => {
    const regions = [
      region,
      regionMark({ number: 2, left: 64, bottom: 64, right: 128, top: 128 }),
      regionMark({ number: 3, left: 600, bottom: 0, right: 700, top: 64 }),
    ];
    const { editor, move, press, release } = await open({ answers, regions });
    editor.view.onCanvas = () => (x, y) => [x, y];
    editor.use("regions");
    const chosen = () => editor.chosen.regions.map(({ number }) => number);
    const draw = (from: readonly [number, number], to: readonly [number, number]) => {
      press(...from, { shiftKey: true });
      move(...to);
      expect(editor.mouse.drag?.box).toBeTruthy();
      release(...to);
    };
    // The large one is not chosen by a box inside it.
    draw([40, 40], [200, 200]);
    expect(chosen()).toEqual([2]);
    draw([400, 20], [650, 40]);
    expect([chosen(), editor.chosen.region]).toEqual([[2, 1, 3], null]);
    press(300, 200, { ctrlKey: true });
    release(300, 200);
    expect([chosen(), desk.sent]).toEqual([[2, 3], []]);

    const shown = vi.spyOn(editor.view, "draft");
    press(96, 96);
    move(160, 60);
    expect(editor.cursor).toBe("move");
    const drafts = [
      { number: 2, left: 128, bottom: 32 },
      { number: 3, left: 664, bottom: -32 },
    ];
    expect(shown.mock.calls.at(-1)?.[0]).toMatchObject(drafts);
    release(160, 60);
    flushSync();
    // They stay there until the map has them.
    expect(shown.mock.calls.at(-1)?.[0]).toMatchObject(drafts);
    await vi.waitFor(() => expect(shown.mock.calls.at(-1)?.[0]).toEqual([]));
    expect(desk.sent).toHaveLength(1);
    expect(desk.sent[0]).toEqual(["setRegions", { numbers: [2, 3], x: 64, y: -32 }]);
    editor.remove();
    await vi.waitFor(() => expect(desk.sent).toHaveLength(2));
    expect(desk.sent[1]).toEqual(["removeMarks", { regions: [2, 3], cameras: [] }]);
    // A click on one of several.
    press(610, 30);
    release(610, 30);
    expect(chosen()).toEqual([3]);
  });

  it("move a small one that is chosen, and resize it by a corner from outside", async () => {
    const small = regionMark({ left: 0, bottom: 0, right: 64, top: 64 });
    const { editor, move, press, release } = await open({ answers, regions: [small] });
    editor.use("regions");
    const drag = (from: readonly [number, number], to: readonly [number, number]) => {
      press(...from);
      move(...to);
      release(...to);
    };
    drag([32, 32], [132, 32]);
    drag([32, 32], [132, 32]);
    drag([68, 68], [128, 96]);
    await quiet();
    expect(args()).toEqual([
      { numbers: [1], x: 96, y: 0 },
      { numbers: [1], x: 96, y: 0 },
      { number: 1, right: 128, top: 96 },
    ]);
  });

  it("take the smallest one by the corner that is nearest", async () => {
    const least = regionMark({ left: 0, bottom: 0, right: 32, top: 32 });
    const { editor, move, press, release } = await open({ answers, regions: [least] });
    editor.use("regions");
    press(16, 16);
    release(16, 16);
    press(36, 36);
    move(100, 100);
    release(100, 100);
    await quiet();
    expect(args()).toEqual([{ number: 1, right: 96, top: 96 }]);
  });

  it("leave one where it is when the mouse slips in a click, however far away it is seen from", async () => {
    const { editor, move, press, release } = await open({ answers, regions: [region] });
    editor.use("regions");
    // A pixel is ten of the map's units.
    editor.view.groundUnder = ({ clientX, clientY }) => [clientX * 10, clientY * 10, 0];
    const slip = (pixels: number) => {
      press(20, 10);
      move(20 + pixels, 10);
      release(20 + pixels, 10);
    };
    slip(2);
    await quiet();
    expect([editor.chosen.region?.number, desk.sent]).toEqual([1, []]);
    slip(5);
    await quiet();
    expect(args()).toEqual([{ numbers: [1], x: 64, y: 0 }]);
  });

  it("put only the edge that is dragged on the grid, of one that lies beside it", async () => {
    const beside = regionMark({ left: 10, bottom: 10, right: 210, top: 170 });
    const { editor, move, press, release } = await open({ answers, regions: [beside] });
    editor.view.unitsPerPixel = () => 1;
    editor.use("regions");
    press(208, 80);
    move(258, 80);
    release(258, 80);
    press(208, 80);
    release(208, 80);
    await quiet();
    expect(args()).toEqual([{ number: 1, right: 288 }]);
  });

  it("keep what the drag before did to the other edges of a region", async () => {
    const { editor, move, press, release } = await open({ answers, regions: [region] });
    editor.view.unitsPerPixel = () => 1;
    editor.use("regions");
    editor.chosen.mark = { kind: "region", number: 1 };
    press(505, 128);
    move(700, 128);
    release(700, 128);
    press(256, 250);
    move(256, 400);
    release(256, 400);
    await vi.waitFor(() => expect(desk.sent).toHaveLength(2));
    expect(args()).toEqual([
      { number: 1, right: 704 },
      { number: 1, top: 416 },
    ]);
  });

  it("leave the user with another one that was clicked before the core has answered a drag", async () => {
    const other = regionMark({ number: 2, left: 640, bottom: 0, right: 896, top: 256 });
    const { editor, move, press, release } = await open({
      answers: { "terrain.setRegion": () => answered(1) },
      regions: [region, other],
    });
    editor.view.unitsPerPixel = () => 1;
    editor.use("regions");
    editor.chosen.mark = { kind: "region", number: 1 };
    press(256, 250);
    move(256, 400);
    void release(256, 400);
    press(768, 128);
    void release(768, 128);
    expect(editor.chosen.region?.number).toBe(2);
    await quiet();
    expect(editor.chosen.region?.number).toBe(2);
  });

  it("draw one up to the edge of the map when the mouse goes past it", async () => {
    const { editor, move, press, release } = await open({ answers, regions: [] });
    pastTheEdge();
    editor.use("regions");
    press(0, 0);
    move(900, 200);
    // The side that is still on the map follows the mouse.
    move(1100, 400);
    release(1100, 400);
    await vi.waitFor(() => expect(desk.sent).toHaveLength(1));
    expect(args()).toEqual([{ number: null, left: 0, bottom: 0, right: 1024, top: 416 }]);
  });

  it("drag a border up to the edge of the map, and a whole one as far as the mouse is on it", async () => {
    const { editor, move, press, release } = await open({ answers, regions: [region] });
    pastTheEdge();
    editor.view.unitsPerPixel = () => 1;
    editor.use("regions");
    const drag = (from: readonly [number, number], to: readonly [number, number]) => {
      press(...from);
      move(...to);
      release(...to);
    };
    drag([505, 128], [1500, 128]);
    drag([256, 128], [1500, 128]);
    await quiet();
    expect(args()).toEqual([
      { number: 1, right: 1024 },
      { numbers: [1], x: 768, y: 0 },
    ]);
  });

  it("draw one on the map, also straight along each of its edges", async () => {
    const { editor, move, press, release } = await open({ answers, regions: [] });
    editor.use("regions");
    for (const side of [1, -1]) {
      press(side * 1016, 0);
      move(side * 1018, 200);
      release(side * 1020, 400);
      press(0, side * 1016);
      move(200, side * 1018);
      release(400, side * 1020);
    }
    await vi.waitFor(() => expect(desk.sent).toHaveLength(4));
    const [right, top, left, bottom] = args<Record<"left" | "bottom" | "right" | "top", number>>();
    expect([right?.left, right?.right].sort()).toEqual([1024, 992]);
    expect([top?.bottom, top?.top].sort()).toEqual([1024, 992]);
    expect([left?.left, left?.right].sort()).toEqual([-1024, -992]);
    expect([bottom?.bottom, bottom?.top].sort()).toEqual([-1024, -992]);
  });

  it("show the regions again once one is drawn", async () => {
    const { editor, move, press, release } = await open({ answers, regions: [region] });
    editor.layers = { ...editor.layers, regions: false };
    flushSync();
    editor.use("regions");
    press(-600, -600);
    release(-600, -600);
    expect(editor.layers.regions).toBe(false);
    press(-600, -600);
    move(-300, -500);
    expect(editor.view.layers.regions).toBe(true);
    release(-300, -500);
  });

  it("only choose one with a click", async () => {
    const { editor, press, release } = await open({ answers, regions: [region] });
    editor.use("regions");
    press(200, 100);
    release(201, 100);
    expect([editor.chosen.region?.number, desk.sent]).toEqual([1, []]);
    press(-600, -600);
    release(-600, -600);
    expect([editor.chosen.mark, desk.sent]).toEqual([null, []]);
  });
});

describe("the Regions and Cameras tools", () => {
  it("leave what does not show", async () => {
    const answers = { "terrain.setRegion": () => answered(4) };
    const region = regionMark({ left: 0, bottom: 0, right: 512, top: 256 });
    const { editor, move, press, release } = await open({ answers, regions: [region] });
    editor.layers = { ...editor.layers, regions: false, cameras: false };
    flushSync();
    editor.use("cameras");
    press(10, 0);
    expect([editor.chosen.mark, editor.mouse.drag]).toEqual([null, null]);
    editor.use("regions");
    // The corner of the one chosen in the list.
    editor.chosen.mark = { kind: "region", number: 1 };
    press(510, 250);
    move(600, 400);
    release(600, 400);
    await vi.waitFor(() => expect(desk.sent).toHaveLength(1));
    expect(args()).toEqual([{ number: null, left: 512, bottom: 256, right: 608, top: 416 }]);
  });
});

describe("the Cameras tools", () => {
  it("move what one looks at", async () => {
    const { editor, move, press, release } = await open({ cameras: [cameraMark({ x: 100 })] });
    editor.use("cameras");
    press(130, 0);
    expect(editor.chosen.camera?.number).toBe(1);
    move(300, 50);
    release(300, 50);
    await vi.waitFor(() => expect(desk.sent).toHaveLength(1));
    // By as much as the mouse went, which took it 30 beside the middle.
    expect(desk.sent[0]).toEqual(["setCamera", { number: 1, x: 270, y: 50 }]);
    press(-900, -900);
    expect([editor.chosen.mark, editor.mouse.drag]).toEqual([null, null]);
  });

  it("move it by a little, but not with a click that slips", async () => {
    const { editor, move, press, release } = await open({ cameras: [cameraMark({ x: 100 })] });
    editor.use("cameras");
    press(100, 0);
    move(103, 0);
    release(103, 0);
    press(100, 0);
    move(105, 0);
    release(105, 0);
    await quiet();
    expect(desk.sent).toEqual([["setCamera", { number: 1, x: 105, y: 0 }]]);
  });

  it("move one that looks at a point over the ground on the level of that", async () => {
    const { editor, move, press, release } = await open({ cameras: [cameraMark({ z: 300 })] });
    const { view } = editor;
    // The mouse is at the points of that level, and what lies under it is further north.
    view.cameraUnder = () => editor.drawn.scene?.cameras[0] ?? null;
    view.groundUnder = ({ clientX, clientY }) => [clientX, clientY + 200, 0];
    view.ray = ({ clientX, clientY }) => ({
      origin: [clientX, clientY - 600, 1200],
      direction: [0, Math.SQRT1_2 * 0.9, -Math.SQRT1_2 * 1.35],
    });
    editor.use("cameras");
    press(0, 0);
    move(100, 40);
    release(100, 40);
    // Off the map it stays at the edge.
    press(0, 0);
    move(5000, 40);
    release(5000, 40);
    await quiet();
    const y = expect.closeTo(40);
    expect(desk.sent).toEqual([
      ["setCamera", { number: 1, x: 100, y }],
      ["setCamera", { number: 1, x: 1024, y }],
    ]);
  });
});

describe("over water", () => {
  const region = regionMark({ left: 0, bottom: 0, right: 512, top: 512 });

  it("a region is taken by the border that shows, and a camera by its cross on the ground", async () => {
    const { editor, move, press, release } = await open({
      regions: [region],
      cameras: [cameraMark({ x: -500, y: 0 })],
    });
    onWater();
    editor.view.unitsPerPixel = () => 1;
    editor.use("select");
    const click = (x: number, y: number) => {
      press(x, y);
      release(x, y);
      return editor.chosen.mark;
    };
    expect(click(256, 505)).toEqual({ kind: "region", number: 1 });
    expect(click(256, 405)).toBeNull();
    expect(click(-500, 100)).toEqual({ kind: "camera", number: 1 });
    move(-500, 100);
    expect(editor.cursor).toBe("move");
    editor.use("regions");
    move(256, 505);
    expect(editor.cursor).toBe("ns-resize");
    press(256, 505);
    move(256, 600);
    release(256, 600);
    await quiet();
    expect(args()).toEqual([{ number: 1, top: 608 }]);
  });

  it("a brush and a piece of the ground are where their outlines show", async () => {
    const { editor, move, press, release } = await open();
    onWater();
    const shown = outlines();
    editor.use("cliffs");
    editor.tools.size = 1;
    editor.tools.shape = "square";
    flushSync();
    await quiet();
    move(256, 256);
    expect(shown.mock.lastCall?.[0][0]?.[0]).toEqual([192, 192]);
    press(256, 256);
    release(256, 256);
    await quiet();
    expect(args()).toMatchObject([{ points: [{ x: 256, y: 256 }] }, { points: [], last: true }]);
    editor.use("selectArea");
    press(0, 0);
    move(128, 128);
    release(128, 128);
    expect(editor.chosen.area).toEqual({ left: 8, bottom: 8, right: 9, top: 9 });
  });

  it("a paste with ground goes by its outline, and one of things by the ground they stand on", async () => {
    const { editor, press } = await open();
    onWater();
    for (const columns of [2, 0]) {
      editor.clip.pasted = { columns, rows: columns, things: [footman()] };
      press(300, 300);
    }
    await quiet();
    expect(args()).toMatchObject([
      { x: 300, y: 300 },
      { x: 300, y: 200 },
    ]);
  });
});

describe("a paste", () => {
  const clip = { columns: 2, rows: 3, things: [footman({ number: 0, x: -64 })] };
  const answers = {
    "terrain.clip": () => answered(clip),
    "terrain.paste": () => answered([1]),
  };

  it("follows the mouse where it fits the ground, and goes on with Shift", async () => {
    const { editor, move, press } = await open({ answers });
    await editor.things.paste();
    expect([editor.tools.group, editor.clip.pasting]).toEqual(["select", true]);
    const [things, lines] = [ghosts(), outlines()];
    move(70, 20);
    // The middle of an even number of columns is between two, of an odd number of rows on one.
    expect(lines.mock.calls.at(-1)?.[0][0]?.[0]).toEqual([64 - 128, 0 - 192]);
    expect(things.mock.calls.at(-1)?.[0]).toMatchObject([{ x: 0, y: 0 }]);

    press(70, 20, { shiftKey: true });
    expect(editor.clip.pasting).toBe(true);
    press(70, 20);
    expect(editor.clip.pasting).toBe(false);
    await vi.waitFor(() => expect(editor.chosen.numbers).toEqual([1]));
    const pastes = desk.sent.filter(([name]) => name === "paste").map(([, args]) => args);
    expect(pastes).toEqual([
      { x: 70, y: 20, parts: editor.tools.parts },
      { x: 70, y: 20, parts: editor.tools.parts },
    ]);
  });

  it("is turned by quarters with the wheel and Ctrl", async () => {
    const { editor, wheel } = await open({ answers });
    await editor.things.paste();
    expect(wheel(1, { ctrlKey: true })).toBe(true);
    await quiet();
    wheel(-1, { ctrlKey: true });
    await quiet();
    const turns = desk.sent.filter(([name]) => name === "arrangeClip").map(([, turn]) => turn);
    expect(turns).toEqual([{ how: "left" }, { how: "right" }]);
    expect(editor.clip.pasting).toBe(true);
  });

  it("is turned once by a notch that is told in parts, and as often as notches come at once", async () => {
    const { editor, wheel } = await open({ answers });
    await editor.things.paste();
    const turns = async () => {
      await quiet();
      return desk.sent.flatMap(([name, turn]) =>
        name === "arrangeClip" ? [(turn as { how: string }).how] : [],
      );
    };
    // The view does not zoom meanwhile.
    for (let part = 0; part < 4; part++) expect(wheel(1 / 4, { ctrlKey: true })).toBe(true);
    expect(await turns()).toEqual(["left"]);
    wheel(-2, { ctrlKey: true });
    expect(await turns()).toEqual(["left", "right", "right"]);
    // All the way round is nothing.
    wheel(5, { ctrlKey: true });
    expect(await turns()).toEqual(["left", "right", "right", "left"]);
  });

  it("of ground with things on it leaves those chosen, which a cut takes and copies", async () => {
    const { editor, press } = await open({ answers });
    editor.use("selectArea");
    editor.chosen.area = { left: 0, bottom: 0, right: 1, top: 2 };
    await editor.things.paste();
    press(70, 20);
    await vi.waitFor(() => expect(editor.chosen.numbers).toEqual([1]));
    await editor.things.cut();
    expect(desk.sent.slice(-2)).toEqual([
      ["copy", { numbers: [1], area: null }],
      ["remove", { numbers: [1] }],
    ]);
    // Until another piece of the ground is begun.
    press(-600, -600);
    expect(editor.chosen.numbers).toEqual([]);
  });

  it("does not mark pasted things red when only tiles change the ground beneath them", async () => {
    const blocked = footman({
      number: 0,
      x: -64,
      limits: limitsOf({ bars: pathingRules.notBuildable }),
    });
    const tileClip = { columns: 2, rows: 3, things: [blocked] };
    const { core, editor, move } = await open({
      answers: { "terrain.clip": () => answered(tileClip), "terrain.paste": () => answered([1]) },
    });
    vi.mocked(core.read).mockImplementation(async (address) =>
      address.endsWith("/pathing") ? new Uint8Array(64).fill(pathingRules.notBuildable) : null,
    );
    editor.tools.parts = { tiles: true, heights: false, cliffs: false, water: false, things: true };
    await editor.things.paste();
    editor.view.pathingAt = () => pathingRules.notBuildable;
    const shown = ghosts();
    move(70, 20);
    expect(shown.mock.calls.at(-1)?.[0]).toMatchObject([{ tint: 0xffffff }]);

    editor.tools.parts = {
      tiles: false,
      heights: false,
      cliffs: false,
      water: false,
      things: true,
    };
    move(70, 20);
    expect(shown.mock.calls.at(-1)?.[0]).toMatchObject([{ tint: 0xff3030 }]);
  });
});

describe("a paste of things that keep to the grid", () => {
  const body = { radius: 0, air: false, across: 4, up: 4, cells: "2".repeat(16) };
  const limits = limitsOf({ cellsX: 4, cellsY: 4, turns: "never" });
  const tree = footman({
    kind: "destructable",
    typeId: "LTlt",
    facing: 1.5 * Math.PI,
    body,
    limits,
  });
  const unit = footman({ x: 200, body: { radius: 31, air: false, across: 0, up: 0, cells: "" } });
  const paste = async (there: PlacedThing[], things: PlacedThing[]) => {
    const clip = { columns: 0, rows: 0, things };
    const answers = {
      "terrain.clip": () => answered(clip),
      "terrain.paste": () => answered([9]),
    };
    const all = await open({ things: there, answers });
    await all.editor.things.paste();
    return { ...all, shown: ghosts() };
  };

  it.each([
    ["has room beside a tree", tree, 0xffffff],
    ["has none beside a Footman", unit, 0xff3030],
  ])("shows a tree where the core puts it, which %s", async (_, there, tint) => {
    const { move, shown } = await paste([there], [tree]);
    // The core puts it at 128, 0.
    move(100, 0);
    expect(shown.mock.calls.at(-1)?.[0]).toMatchObject([{ x: 128, y: 0, tint }]);
  });

  it("shows all as far from the mouse as the first that keeps to the grid, so that they stay as far apart", async () => {
    const { move, shown } = await paste([], [{ ...unit, x: 96 }, tree]);
    move(100, 0);
    expect(shown.mock.calls.at(-1)?.[0]).toMatchObject([
      { x: 224, y: 0 },
      { x: 128, y: 0 },
    ]);
  });

  it("does not show what the core leaves out, as it is off the map", async () => {
    const { move, shown } = await paste([], [tree, { ...tree, number: 2, y: 128 }]);
    move(0, 960);
    expect(shown.mock.calls.at(-1)?.[0].map(({ y }) => y)).toEqual([960]);
  });

  it("shows and chooses what is put down, though its kind was hidden", async () => {
    const { changed, editor, press } = await paste([], [tree]);
    editor.layers = kindsSwitched(editor.layers, "destructable");
    press(0, 0);
    await quiet();
    await changed({ things: [{ ...tree, number: 9 }] });
    expect(editor.chosen.numbers).toEqual([9]);
  });
});

describe("a drag of many things", () => {
  it.each([500, 501])("of %s leaves them where the last of them had room", async (count) => {
    const body = { radius: 1, air: false, across: 0, up: 0, cells: "" };
    const things = Array.from({ length: count }, (_, at) =>
      footman({ number: at + 1, x: -900, y: -1000 + at * 4, body }),
    );
    // It stands where the last of them would go.
    const other = footman({ number: 900, x: -200, y: -1000 + (count - 1) * 4, body });
    const { editor, move, press, under } = await open({ things: [...things, other] });
    editor.use("select");
    editor.chosen.choose(things.map(({ number }) => number));
    under.number = 1;
    press(-900, -1000);
    move(-600, -1000);
    move(-200, -1000);
    expect(editor.mouse.drag?.ghosts?.[0]?.x).toBe(-600);
    expect(editor.mouse.drag?.ghosts).toHaveLength(500);
  });
});

describe("copies of a base with its start location", () => {
  it("go where the mouse is, as the start location stays", async () => {
    const start = footman({ number: 2, kind: "startLocation", typeId: "sloc", x: 1000 });
    const { editor, move, press, release, under } = await open({
      things: [footman(), start],
      answers: { "terrain.duplicate": () => answered([1]) },
    });
    editor.use("select");
    editor.chosen.choose([1, 2]);
    under.number = 1;
    press(0, 0, { shiftKey: true });
    move(500, 0);
    release(500, 0);
    await quiet();
    expect(desk.sent).toEqual([["duplicate", { numbers: [1], x: 500, y: 0, z: 0 }]]);
  });
});

describe("a box with Shift or Ctrl", () => {
  it.each(["shiftKey", "ctrlKey"])("round nothing leaves the regions, with %s", async (key) => {
    const { editor, move, press, release } = await open({ things: [], regions: [regionMark()] });
    editor.view.onCanvas = () => (x, y) => [x, y];
    editor.use("select");
    editor.chosen.mark = { kind: "region", number: 1 };
    press(-900, -900, { [key]: true });
    move(-800, -800);
    release(-800, -800);
    expect(editor.chosen.marks).toEqual([{ kind: "region", number: 1 }]);
    // Without a key it lets go of them.
    press(-900, -900);
    move(-800, -800);
    release(-800, -800);
    expect(editor.chosen.marks).toEqual([]);
  });
});

describe("the pathing", () => {
  it("is asked for as soon as something is chosen that swims only where it lets ships alone", async () => {
    const limits = limitsOf({ floats: "whereShipsGo" });
    const { core, editor } = await open({ things: [footman(), footman({ number: 2, limits })] });
    const reads = () => vi.mocked(core.read).mock.calls.map(([address]) => address);
    editor.chosen.choose([1]);
    flushSync();
    await quiet();
    expect(reads()).not.toContain("/terrain/pathing");
    editor.chosen.choose([2]);
    flushSync();
    await vi.waitFor(() => expect(reads()).toContain("/terrain/pathing"));
  });

  it("is asked for as soon as something is chosen that some ground is barred to, which stays off that", async () => {
    const things = [footman({ limits: limitsOf({ bars: pathingRules.notWalkable }) })];
    const { core, editor, move, press, release, under } = await open({ things });
    const reads = () => vi.mocked(core.read).mock.calls.map(([address]) => address);
    editor.chosen.choose([1]);
    flushSync();
    await vi.waitFor(() => expect(reads()).toContain("/terrain/pathing"));
    vi.spyOn(editor.view, "pathingAt").mockImplementation((x) => (x >= 128 ? 0xca : 0x40));
    under.number = 1;
    press(0, 0);
    move(100, 0);
    move(200, 0);
    release(200, 0);
    await vi.waitFor(() => expect(desk.sent).toHaveLength(1));
    // Where it last could stand.
    expect(desk.sent).toMatchObject([["move", { things: [{ number: 1, x: 100, y: 0 }] }]]);
  });
});
