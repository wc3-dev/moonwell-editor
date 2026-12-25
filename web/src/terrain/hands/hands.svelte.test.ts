// @vitest-environment jsdom
import { flushSync } from "svelte";
import { afterEach, describe, expect, it, vi } from "vitest";
import type { PlacedThing, PlaceType } from "../../bridge/index.ts";
import { answered, refused } from "../../bridge/testing.ts";
import { cameraMark, footman, regionMark } from "../../mapView/testing.ts";
import { type Desk, type Given, openTerrain } from "../desk.svelte.testing.ts";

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
const quiet = () => new Promise((resolve) => setTimeout(resolve, 10));

describe("with no tool", () => {
  it("a click picks what is under the mouse, and a drag does nothing", async () => {
    const { editor, press, release, under } = await open();
    under.number = 1;
    press(5, 5);
    release(5, 5);
    expect(editor.picked).toEqual({ what: "thing", number: 1 });
    expect(editor.named?.text).toBe("Footman · hfoo · gg_unit_hfoo_0001");
    under.number = 0;
    press(5, 5);
    release(50, 5);
    expect(editor.picked).toEqual({ what: "thing", number: 1 });
  });
});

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
    editor.tools.selects = "ground";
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

describe("the gizmo", () => {
  /** The Select tools with these things chosen, in a view of 600 by 600 pixels that looks at them from above. */
  async function choose(things: PlacedThing[], numbers: number[], answers: Given["answers"] = {}) {
    const all = await open({ things, answers });
    const { editor } = all;
    const { view } = editor;
    Object.assign(view.canvas, { width: 600, height: 600 });
    Object.defineProperties(view.canvas, {
      clientWidth: { value: 600 },
      clientHeight: { value: 600 },
      getBoundingClientRect: { value: () => new DOMRect(0, 0, 600, 600) },
    });
    view.move({ x: 0, y: 0, z: 0, distance: 1000, yaw: 0, pitch: Math.PI / 2 });
    editor.use("select");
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
    press(330, 270);
    editor.mouse.moved({
      clientX: 330 + 100 / unit,
      clientY: 270 + 20 / unit,
      ctrlKey: true,
    } as PointerEvent);
    flushSync();
    const [ghost] = shown.mock.calls.at(-1)?.[0] ?? [];
    expect([ghost?.x, ghost?.y]).toEqual([128, expect.closeTo(0)]);
  });

  it("turns one where it stands, and several about the middle of the box around them", async () => {
    const things = [footman(), footman({ number: 2, x: 200, facing: 1 })];
    const one = await choose(things, [1]);
    one.press(400, 300);
    one.move(300, 200);
    one.release(300, 200);
    expect(desk.sent).toEqual([
      ["turn", { numbers: [1], degrees: expect.closeTo(90), together: false }],
    ]);
    desk.stop();

    const { move, press, release, unit } = await choose(things, [1, 2]);
    const shown = ghosts();
    const middle = 300 + 100 / unit;
    press(middle, 200);
    move(middle - 100, 300);
    const turned = shown.mock.calls.at(-1)?.[0].map(({ x, y, facing }) => [x, y, facing]);
    expect(turned).toEqual([
      [expect.closeTo(100), expect.closeTo(-100), expect.closeTo(Math.PI / 2)],
      [expect.closeTo(100), expect.closeTo(100), expect.closeTo(1 + Math.PI / 2)],
    ]);
    release(middle - 100, 300);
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
    const before = editor.gizmo.shape?.turn[0]?.[0] ?? 0;
    under.number = 1;
    press(300, 300);
    move(300 + 50, 300);
    // The desk's mouse is on the map where it is on the page.
    expect(editor.mouse.shows?.middle).toEqual([50, 0]);
    expect(editor.gizmo.shape?.turn[0]?.[0]).toBeGreaterThan(before);
  });

  it("is there only while a press chooses things, and something is chosen", async () => {
    const { editor, move } = await choose([footman()], [1], {
      "terrain.placeType": () => answered({ samples: [] }),
    });
    const isThere = () => editor.gizmo.shape !== null;
    move(350, 300);
    expect([isThere(), editor.gizmo.over]).toEqual([true, "x"]);
    editor.use("place");
    expect(isThere()).toBe(true);
    editor.tools.placing = { kind: "unit", typeId: "hfoo", owner: 0 };
    await vi.waitFor(() => expect(editor.offers.placeType).not.toBeNull());
    expect(isThere()).toBe(false);
    editor.use("select");
    editor.chosen.choose([]);
    expect([isThere(), editor.gizmo.over]).toEqual([false, null]);
  });
});

describe("the tools with a brush", () => {
  it("send a drag as one stroke, with the brush as it is set and turned round with Shift", async () => {
    const { editor, move, press, release } = await open();
    editor.use("ground");
    editor.tools.take("raise");
    editor.tools.size = 2;
    press(0, 0, { shiftKey: true });
    move(70, 0);
    release(70, 0);
    await vi.waitFor(() => expect(desk.sent).toHaveLength(2));
    const [first, second] = args<{ stroke: number }>();
    expect(desk.sent[0]?.[0]).toBe("stroke");
    expect(first).toMatchObject({
      tool: "lower",
      brush: { shape: "circle", size: 2, strength: 16 },
      points: [{ x: 0, y: 0 }],
      tile: null,
    });
    expect(second).toEqual({ ...first, points: [{ x: 70, y: 0 }] });
    press(0, 0);
    release(0, 0);
    await vi.waitFor(() => expect(desk.sent).toHaveLength(3));
    expect(args<{ stroke: number }>()[2]?.stroke).not.toBe(first?.stroke);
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

  it("say why the core refused, once", async () => {
    const answers = { "terrain.stroke": () => refused("tileCount", "Too many tiles.") };
    const { editor, move, press, release, said } = await open({ answers });
    editor.use("ground");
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
    await vi.waitFor(() => expect(all.editor.offers.placeType).toEqual(type));
    return all;
  }

  it("put the type down where the mouse is let go, and choose the new thing", async () => {
    const { changed, editor, move, press, release } = await place("unit");
    const shown = ghosts();
    move(10, 20);
    expect(shown.mock.calls.at(-1)?.[0]).toMatchObject([{ x: 10, y: 20, facing: Math.PI * 1.5 }]);
    press(10, 20);
    // A unit leaves no trail.
    move(400, 20);
    expect(desk.sent).toEqual([]);
    release(400, 20);
    await vi.waitFor(() => expect(desk.sent).toHaveLength(1));
    expect(desk.sent[0]).toMatchObject([
      "place",
      { kind: "unit", typeId: "hfoo", owner: 3, spots: [{ x: 10, y: 20, facing: 270 }] },
    ]);
    await quiet();
    await changed({ things: [footman({ number: 7, x: 10, y: 20 })] });
    expect(editor.chosen.numbers).toEqual([7]);
  });

  it("leave a trail of doodads, none on another", async () => {
    const { move, press, release } = await place("doodad");
    press(0, 0);
    move(20, 0);
    move(100, 0);
    move(200, 0);
    release(200, 0);
    await vi.waitFor(() => expect(desk.sent).toHaveLength(1));
    const [placed] = args<{ spots: { x: number }[] }>();
    expect(placed?.spots.map(({ x }) => x)).toEqual([0, 100, 200]);
  });

  it("choose a thing that is there already, but not with a brush of several", async () => {
    const { editor, press, release, under } = await place("doodad");
    under.number = 1;
    press(0, 0);
    release(0, 0);
    expect([editor.chosen.numbers, desk.sent]).toEqual([[1], []]);
    editor.tools.spread = { shape: "square", size: 2 };
    press(0, 0);
    release(0, 0);
    await vi.waitFor(() => expect(desk.sent).toHaveLength(1));
    expect(args<{ spots: unknown[] }>()[0]?.spots).toHaveLength(9);
  });

  it("put nothing off the map", async () => {
    const { editor, move, press, release } = await place("doodad");
    editor.tools.spread = { shape: "square", size: 2 };
    const shown = ghosts();
    move(940, 0);
    // Three rows of three, a tile apart and by chance a little off that: the last column is past the edge.
    expect(shown.mock.calls.at(-1)?.[0]).toHaveLength(6);
    press(940, 0);
    release(940, 0);
    await vi.waitFor(() => expect(desk.sent).toHaveLength(1));
    const [placed] = args<{ spots: { x: number }[] }>();
    expect(placed?.spots.filter(({ x }) => x <= 1024)).toHaveLength(6);
    expect(placed?.spots).toHaveLength(6);
  });

  it("draw a box until a type is chosen", async () => {
    const { editor, move, press } = await open();
    editor.use("place");
    press(0, 0);
    move(50, 50);
    expect(editor.mouse.drag?.box).toMatchObject({ width: 50, height: 50 });
  });
});

describe("the Regions tools", () => {
  const answers = { "terrain.setRegion": () => answered(4) };
  const region = regionMark({ left: 0, bottom: 0, right: 512, top: 256 });

  it("draw a new one on the ground, and choose it", async () => {
    const { changed, editor, move, press, release } = await open({ answers });
    editor.use("regions");
    const shown = outlines();
    press(-600, -600);
    move(-300, -500);
    expect(shown.mock.calls.at(-1)?.[0][0]).toHaveLength(4);
    release(-300, -500);
    await vi.waitFor(() => expect(desk.sent).toHaveLength(1));
    expect(desk.sent[0]).toEqual([
      "setRegion",
      { number: null, left: -600, bottom: -600, right: -300, top: -500 },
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
    expect(args()).toEqual([
      { number: 1, left: 64, bottom: 0, right: 576, top: 256 },
      { number: 1, left: 0, bottom: 0, right: 600, top: 400 },
    ]);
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
      { number: 1, left: 100, bottom: 0, right: 164, top: 64 },
      { number: 1, left: 100, bottom: 0, right: 164, top: 64 },
      { number: 1, left: 0, bottom: 0, right: 128, top: 96 },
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
    expect(args()).toEqual([{ number: 1, left: 0, bottom: 0, right: 100, top: 100 }]);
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
    expect(args()).toEqual([{ number: 1, left: 50, bottom: 0, right: 562, top: 256 }]);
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
    expect(args()).toEqual([{ number: null, left: 510, bottom: 250, right: 600, top: 400 }]);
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
    expect(desk.sent[0]).toEqual(["setCamera", { number: 1, x: 300, y: 50 }]);
    press(-900, -900);
    expect([editor.chosen.mark, editor.mouse.drag]).toEqual([null, null]);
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

  it("of ground with things on it leaves those chosen, which a cut takes and copies", async () => {
    const { editor, press } = await open({ answers });
    editor.use("select");
    editor.choose("ground");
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
});
