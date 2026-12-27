// @vitest-environment jsdom
import { expect, it, vi } from "vitest";
import { answered } from "../bridge/testing.ts";
import { openTerrain } from "./desk.svelte.testing.ts";

it("the type to place is asked for anew after an import, such as of its pathing texture", async () => {
  let cells = 0;
  const type = { name: "Tree", leastScale: 1, mostScale: 1, fixedFacing: -1, samples: [] };
  const { editor, imported, stop } = await openTerrain({
    answers: { "terrain.placeType": () => answered({ ...type, cellsX: cells, cellsY: cells }) },
  });
  const cellsOfType = () => editor.offers.placeType?.cellsX;
  editor.use("place");
  editor.tools.placeType("LTlt");
  await vi.waitFor(() => expect(cellsOfType()).toBe(0));
  cells = 4;
  imported();
  await vi.waitFor(() => expect(cellsOfType()).toBe(4));
  stop();
});
