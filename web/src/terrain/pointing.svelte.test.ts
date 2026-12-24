// @vitest-environment jsdom
import { flushSync } from "svelte";
import { afterEach, describe, expect, it, vi } from "vitest";
import { footman } from "../mapView/testing.ts";
import { type Desk, openTerrain } from "./desk.svelte.testing.ts";

let desk: Desk;
afterEach(() => {
  desk.stop();
  vi.unstubAllGlobals();
});

/** Another page has the user point at something, on a map with a unit, an item, and a tree with no name in the script. */
async function ask(what: "unit" | "item" | "destructable" | "point") {
  const things = [
    footman(),
    footman({ number: 2, kind: "item", ref: "gg_item_ratf_0002" }),
    footman({ number: 3, kind: "destructable", ref: null }),
  ];
  desk = await openTerrain({ things });
  desk.editor.use("select");
  const asked = desk.editor.pointing.ask(what);
  flushSync();
  return asked;
}
async function click(number: number, x = 0, y = 0) {
  desk.under.number = number;
  desk.press(x, y);
  desk.release(x, y);
}

describe("pointing at the map for another page", () => {
  it("gives the name the script has for a thing of the kind that is asked for", async () => {
    const asked = ask("item");
    await vi.waitFor(() => expect(desk?.editor.pointing.what).toBe("item"));
    await click(1);
    expect(desk.editor.pointing.what).toBe("item");
    await click(2);
    expect(await asked).toEqual({ script: "gg_item_ratf_0002" });
    // It chose nothing.
    expect(desk.editor.chosen.numbers).toEqual([]);
  });

  it("gives a point of the ground", async () => {
    const asked = ask("point");
    await vi.waitFor(() => expect(desk?.editor.pointing.what).toBe("point"));
    await click(1, 64, 32);
    expect(await asked).toEqual({ x: 64, y: 32 });
  });

  it("is given up with Esc, and when something else is asked for", async () => {
    const first = ask("unit");
    await vi.waitFor(() => expect(desk?.editor.pointing.what).toBe("unit"));
    const second = desk.editor.pointing.ask("point");
    expect(await first).toBeNull();
    desk.editor.letGo();
    expect(await second).toBeNull();
    expect(desk.editor.pointing.what).toBeNull();
  });
});
