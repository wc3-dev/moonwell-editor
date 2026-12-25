// @vitest-environment jsdom
import { flushSync } from "svelte";
import { afterEach, describe, expect, it, vi } from "vitest";
import { answered, refused } from "../bridge/testing.ts";
import { cameraMark, footman, regionMark } from "../mapView/testing.ts";
import { type Desk, type Given, openTerrain } from "./desk.svelte.testing.ts";
import { kindSwitched } from "./layers.ts";

let desk: Desk;
const open = async (given: Given = {}) => {
  desk = await openTerrain(given);
  return desk;
};
afterEach(() => {
  desk.stop();
  vi.unstubAllGlobals();
});
const texts = () => desk.editor.notes.map(({ text }) => text);

describe("what is said over the map", () => {
  it("is what keeps it from being drawn", async () => {
    await open();
    // jsdom has no WebGL.
    const noWebGl = "This page cannot draw 3D (WebGL is off), so the map does not show.";
    expect(texts()).toEqual([noWebGl]);
    desk.openAnother();
    expect(texts()).toEqual(["Drawing the map…", noWebGl]);
  });

  it("is why the core could not say what there is to draw", async () => {
    let answer = answered({});
    await open({ answers: { "terrain.changes": () => answer } });
    answer = refused("terrainFile", "The terrain cannot be read.");
    await desk.changed({});
    expect(texts()[0]).toBe("The map could not be drawn: The terrain cannot be read.");
  });
});

describe("a group of tools", () => {
  it("lets go of what another works on", async () => {
    const { editor } = await open();
    const { chosen, clip, tools } = editor;
    editor.toggle("select");
    chosen.choose([1]);
    editor.toggle("place");
    expect(chosen.numbers).toEqual([1]);
    clip.pasted = { columns: 0, rows: 0, things: [] };
    editor.toggle("regions");
    expect([chosen.numbers, clip.pasting]).toEqual([[], false]);
    chosen.mark = { kind: "region", number: 1 };
    editor.toggle("cameras");
    expect(chosen.mark).toBeNull();
    editor.toggle("cameras");
    expect(tools.group).toBeNull();
  });
});

describe("what is chosen", () => {
  it("is as the map has it after an edit, and gone with it", async () => {
    const { editor } = await open({ things: [footman(), footman({ number: 2 })] });
    const { chosen } = editor;
    editor.use("select");
    chosen.choose([2, 1]);
    await desk.changed({ things: [footman({ number: 2, x: 99 })] });
    expect(chosen.things.map(({ x }) => x)).toEqual([99, 0]);
    await desk.changed({ gone: [2] });
    expect(chosen.numbers).toEqual([1]);
    // An undo brings it back.
    await desk.changed({ things: [footman({ number: 2 })] });
    expect(chosen.numbers).toEqual([2, 1]);

    chosen.mark = { kind: "region", number: 1 };
    await desk.changed({ regions: [regionMark({ name: "Gate" })] });
    expect(chosen.region?.name).toBe("Gate");
    await desk.changed({ regions: [] });
    expect(chosen.mark).toBeNull();
  });

  it("is nothing that does not show, until it shows again", async () => {
    const things = [footman(), footman({ number: 2, kind: "item", typeId: "ratf" })];
    const { editor } = await open({ things });
    const { chosen } = editor;
    const circles = vi.spyOn(editor.view, "choose");
    editor.use("select");
    chosen.choose([1, 2]);
    editor.layers = kindSwitched(editor.layers, "unit");
    flushSync();
    expect(circles).toHaveBeenLastCalledWith([2]);
    editor.remove();
    await vi.waitFor(() => expect(desk.sent).toEqual([["remove", { numbers: [2] }]]));
    editor.layers = kindSwitched(editor.layers, "unit");
    expect(chosen.numbers).toEqual([1, 2]);
  });

  it("is let go when another map opens", async () => {
    const { editor, openAnother } = await open();
    const { chosen, tools } = editor;
    chosen.choose([1]);
    chosen.area = { left: 0, bottom: 0, right: 1, top: 1 };
    chosen.mark = { kind: "region", number: 1 };
    tools.group = "place";
    tools.placing = { kind: "unit", typeId: "h000", owner: 0 };
    editor.dialog = "properties";
    openAnother();
    await vi.waitFor(() => expect(editor.drawn.ready).toBe(true));
    expect([chosen.numbers, chosen.area, chosen.mark]).toEqual([[], null, null]);
    expect([tools.group, tools.placing.typeId, editor.dialog]).toEqual(["place", "", null]);
  });

  it("goes one at a time with Esc", async () => {
    const { editor, move, press } = await open();
    const { chosen, clip, tools } = editor;
    editor.use("place");
    tools.placing = { kind: "unit", typeId: "hfoo", owner: 0 };
    chosen.choose([1]);
    desk.under.number = 1;
    press(0, 0);
    move(50, 0);
    clip.pasted = { columns: 0, rows: 0, things: [] };
    const left = () => [
      clip.pasting,
      editor.mouse.drag !== null,
      chosen.numbers.length,
      tools.placing.typeId,
    ];
    editor.letGo();
    expect(left()).toEqual([false, true, 1, "hfoo"]);
    editor.letGo();
    expect(left()).toEqual([false, false, 1, "hfoo"]);
    editor.letGo();
    expect(left()).toEqual([false, false, 0, "hfoo"]);
    editor.letGo();
    expect(left()).toEqual([false, false, 0, ""]);
  });

  it("is what the line at the foot names, and what the view looks at", async () => {
    const things = [footman({ x: -300 }), footman({ number: 2, x: 300 })];
    const { editor } = await open({ things, cameras: [cameraMark({ x: 64, y: 64 })] });
    const { chosen, view } = editor;
    editor.mouse.over = { what: "ground", x: 1, y: 2, z: 3 };
    expect(editor.named?.text).toBe("Point 1, 2, 3");
    editor.look();
    expect([view.camera.x, view.camera.y]).toEqual([1, 2]);
    editor.picked = { what: "mark", mark: { kind: "camera", number: 1 } };
    expect(editor.named?.text).toBe("Intro · gg_cam_Intro");
    editor.look();
    expect(view.camera.x).toBe(64);
    chosen.choose([1]);
    expect(editor.named).toMatchObject({
      text: "Footman · hfoo · gg_unit_hfoo_0001",
      owner: "Player 1",
    });
    chosen.choose([1, 2]);
    expect(editor.named?.text).toBe("2 things chosen");
    editor.look();
    expect(view.camera.x).toBe(0);
  });

  it("is circled, as is what a click picked, and not what is under the mouse", async () => {
    const { editor } = await open({ things: [footman(), footman({ number: 2 })] });
    const [circles, marks] = [vi.spyOn(editor.view, "choose"), vi.spyOn(editor.view, "mark")];
    editor.mouse.over = { what: "thing", number: 1 };
    editor.picked = { what: "mark", mark: { kind: "region", number: 1 } };
    flushSync();
    expect(circles).not.toHaveBeenCalledWith([1]);
    expect(marks).toHaveBeenLastCalledWith({ kind: "region", number: 1 });
    editor.picked = { what: "thing", number: 1 };
    flushSync();
    expect(circles).toHaveBeenLastCalledWith([1]);
    editor.chosen.choose([2]);
    flushSync();
    expect(circles).toHaveBeenLastCalledWith([2]);
  });
});

describe("the pathing", () => {
  it("is got the first time it is to show", async () => {
    const { editor } = await open();
    const paint = vi.spyOn(editor.view, "setPathing").mockImplementation(() => {});
    const pathing = "http://core/terrain/pathing";
    expect(fetch).not.toHaveBeenCalledWith(pathing);
    editor.layers = { ...editor.layers, pathing: "ground" };
    await vi.waitFor(() => expect(paint).toHaveBeenCalledOnce());
    expect(fetch).toHaveBeenCalledWith(pathing);
    expect(editor.view.layers.pathing).toBe("ground");
  });
});
