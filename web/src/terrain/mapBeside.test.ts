// @vitest-environment jsdom
import { cleanup, render, screen } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { MapBeside, MapPick, Pointed } from "../controls/index.ts";
import { footman, regionMark } from "../mapView/testing.ts";
import { type Desk, openTerrain } from "./desk.svelte.testing.ts";
import MapPanel from "./MapBeside.svelte";

let desk: Desk;
const picked: Pointed[] = [];

beforeEach(() => {
  picked.length = 0;
});
afterEach(() => {
  cleanup();
  desk.stop();
  vi.unstubAllGlobals();
});

/** The map beside another page, which takes some things, with two units and a tree that the script has no name for. */
async function show(takes: MapPick[], more: Partial<MapBeside> = {}) {
  const things = [
    footman(),
    footman({ number: 2, kind: "item", ref: "gg_item_ratf_0002", name: "Claws" }),
    footman({ number: 3, kind: "destructable", ref: null }),
  ];
  desk = await openTerrain({ things, regions: [regionMark()] });
  const beside: MapBeside = {
    takes,
    asks: true,
    names: [],
    spots: [],
    ghosts: [],
    saysOf: ({ name }) => `Take ${name}`,
    pick: (pointed) => void picked.push(pointed),
    over: () => {},
    ...more,
  };
  render(MapPanel, { editor: desk.editor, beside });
  flushSync();
}

const mouse = (type: string, x: number, y: number, more = {}) => {
  const event = new MouseEvent(type, { bubbles: true, clientX: x, clientY: y, ...more });
  screen.getByRole("application").dispatchEvent(event);
};
function click(number: number, to: [number, number] = [64, 32], more = {}) {
  desk.under.number = number;
  mouse("pointerdown", 64, 32, more);
  mouse("pointerup", ...to, more);
}

describe("the map beside another page", () => {
  it("gives what is clicked, by its name in the script, when the page takes it", async () => {
    await show(["item"]);
    click(1);
    expect(picked).toEqual([]);
    click(2);
    expect(picked).toMatchObject([
      { what: "item", script: "gg_item_ratf_0002", name: "Claws 0002" },
    ]);
    // It chose nothing on the map's own page.
    expect(desk.editor.chosen.numbers).toEqual([]);
  });

  it("gives nothing for what the script has no name for, nor after a drag, which moves the view", async () => {
    await show(["destructable", "unit"]);
    click(3);
    click(1, [164, 32]);
    expect(picked).toEqual([]);
  });

  it("gives a point of the ground, and that with Shift though something is there", async () => {
    await show(["unit", "point"]);
    click(0);
    click(1, [64, 32], { shiftKey: true });
    const point = { what: "point", script: "", x: 64, y: 32 };
    expect(picked).toMatchObject([point, point]);
  });

  it("leaves the map's own page the view as it was, also in the air", async () => {
    desk = await openTerrain();
    const { view } = desk.editor;
    view.fly({ ...view.camera, z: 800, distance: 1000, pitch: 0 });
    const before = view.eye;
    const none = { takes: [], asks: false, names: [], ghosts: [], saysOf: () => "" };
    const spots = [{ x: 900, y: 900 }];
    const beside: MapBeside = { ...none, spots, pick: () => {}, over: () => {} };
    render(MapPanel, { editor: desk.editor, beside });
    view.moveOver(500, 500);
    cleanup();
    expect([view.aloft, view.eye]).toEqual([true, before]);
  });

  it("leaves it the view of a place that the user goes back to", async () => {
    desk = await openTerrain();
    const { editor, shell } = desk;
    const { view } = editor;
    const older = editor.placeNow();
    vi.spyOn(shell, "visit").mockImplementation(() => older.leave?.());
    view.moveOver(-500, -500);
    editor.lookAtAll();
    view.moveOver(500, 500);
    const none = { takes: [], asks: false, names: [], ghosts: [], spots: [], saysOf: () => "" };
    const beside: MapBeside = { ...none, pick: () => {}, over: () => {} };
    render(MapPanel, { editor, beside });
    // As the shell does it: the place shows, and then the other page goes.
    void older.show();
    cleanup();
    expect([view.camera.x, view.camera.y]).toEqual([-500, -500]);
  });

  it("marks a point on a map that is drawn only later", async () => {
    desk = await openTerrain();
    desk.stop();
    desk.openAnother();
    const none = { takes: [], asks: false, names: [], ghosts: [], saysOf: () => "" };
    const spots = [{ x: 100, y: 100 }];
    const beside: MapBeside = { ...none, spots, pick: () => {}, over: () => {} };
    const { drawn, view } = desk.editor;
    render(MapPanel, { editor: desk.editor, beside });
    flushSync();
    expect(drawn.ready).toBe(false);
    const outline = vi.spyOn(view, "outline");
    await vi.waitFor(() => expect(drawn.ready).toBe(true));
    flushSync();
    // Two rings around it, for the map that shows by now.
    expect(outline.mock.lastCall?.[0]).toHaveLength(2);
  });

  it("has what the page names stand out, and the map as it was once it goes", async () => {
    const chosen = vi.fn();
    await show([], { asks: false, names: ["gg_unit_hfoo_0001"] });
    desk.editor.view.choose = chosen;
    cleanup();
    expect(chosen).toHaveBeenLastCalledWith([]);
  });
});
