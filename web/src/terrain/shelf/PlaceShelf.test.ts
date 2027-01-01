// @vitest-environment jsdom
import { cleanup, fireEvent } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { afterEach, expect, it, vi } from "vitest";
import { answered } from "../../bridge/testing.ts";
import { entryOf } from "../../lists/testing.ts";
import { footman } from "../../mapView/testing.ts";
import { areas, type Desk, openTerrain, showAreas } from "../desk.svelte.testing.ts";

let desk: Desk;
afterEach(() => {
  cleanup();
  desk.stop();
  vi.unstubAllGlobals();
});

it("the filter of the types is emptied by Esc, which keeps the tool then", async () => {
  desk = await openTerrain({ objects: { unit: [entryOf("hfoo", "Footman")] } });
  showAreas(desk);
  desk.editor.use("place");
  flushSync();
  const box = areas.shelf().getByRole<HTMLInputElement>("textbox", { name: "Name or id…" });
  const tool = () => desk.editor.tools.group;
  await fireEvent.input(box, { target: { value: "foot" } });
  await fireEvent.keyDown(box, { key: "Escape" });
  expect([box.value, tool()]).toEqual(["", "place"]);
  // With nothing in it, the key is the page's.
  await fireEvent.keyDown(box, { key: "Escape" });
  expect(tool()).toBe("select");
});

it("the grid of what can be placed leaves the keys of back and forward to the window", async () => {
  const objects = { unit: [entryOf("hfoo", "Footman"), entryOf("hkni", "Knight")] };
  desk = await openTerrain({ objects });
  showAreas(desk);
  desk.editor.use("place");
  flushSync();
  const grid = areas.shelf().getByRole("listbox");
  // True when nothing took the key.
  expect(await fireEvent.keyDown(grid, { key: "ArrowRight", altKey: true })).toBe(true);
  expect(await fireEvent.keyDown(grid, { key: "ArrowRight" })).toBe(false);
});

it("shows the type to place more of, whatever the types are filtered by", async () => {
  desk = await openTerrain({
    objects: { unit: [entryOf("hfoo", "Footman")], doodad: [entryOf("ZPlp", "Lilypad")] },
  });
  showAreas(desk);
  desk.editor.use("place");
  desk.editor.tools.placeKind("doodad");
  flushSync();
  const filter = areas.shelf().getByRole("textbox", { name: "Name or id…" });
  await fireEvent.input(filter, { target: { value: "lily" } });
  desk.editor.things.placeMore(footman());
  await areas.shelf().findByRole("option", { name: "Footman" });
  // What the user types next hides it again.
  const units = areas.shelf().getByRole("textbox", { name: "Name or id…" });
  await fireEvent.input(units, { target: { value: "kni" } });
  desk.editor.tools.placing = { ...desk.editor.tools.placing, owner: 3 };
  flushSync();
  expect(units).toHaveProperty("value", "kni");
  expect(areas.shelf().queryByRole("option", { name: "Footman" })).toBeNull();
});

it("has no facing to set for a type that faces one way, as some bridges do", async () => {
  let fixedFacing = 270;
  desk = await openTerrain({
    answers: {
      "terrain.placeType": () =>
        answered({
          ...{ name: "Bridge", leastScale: 1, mostScale: 1, cellsX: 4, cellsY: 4, fixedFacing },
          samples: [footman({ number: 0 })],
        }),
    },
  });
  showAreas(desk);
  desk.editor.use("place");
  const pick = async (typeId: string) => {
    desk.editor.tools.placing = { kind: "destructable", typeId, owner: 0 };
    await vi.waitFor(() => expect(desk.editor.offers.placeType).not.toBeNull());
    flushSync();
    return areas.shelf().queryByRole("textbox", { name: "Facing" }) !== null;
  };
  expect(await pick("YT18")).toBe(false);
  fixedFacing = -1;
  expect(await pick("LTlt")).toBe(true);
});
