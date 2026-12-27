// @vitest-environment jsdom
import { cleanup, fireEvent } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { afterEach, expect, it, vi } from "vitest";
import { entryOf } from "../../lists/testing.ts";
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
