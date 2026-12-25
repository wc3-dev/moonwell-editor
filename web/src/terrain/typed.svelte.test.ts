// @vitest-environment jsdom
/** What is typed beside the map, or set with a number's arrows, which send it a moment later and never have the focus. */
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { afterEach, expect, it, vi } from "vitest";
import { answered } from "../bridge/testing.ts";
import { cameraMark, footman, regionMark } from "../mapView/testing.ts";
import { type Desk, type Given, openTerrain } from "./desk.svelte.testing.ts";
import TerrainPage from "./TerrainPage.svelte";
import type { ToolGroup } from "./tools.svelte.ts";

let desk: Desk;
afterEach(() => {
  cleanup();
  desk.stop();
  vi.unstubAllGlobals();
});

/** The page with the tools of a group in hand, over a map with two of everything. */
async function open(group: ToolGroup, given: Given = {}) {
  const numbered = ({ number }: { number: number }) => answered(number);
  desk = await openTerrain({
    things: [footman(), footman({ number: 2, x: 200 })],
    regions: [regionMark(), regionMark({ number: 2, name: "Second", left: 600, right: 900 })],
    cameras: [cameraMark(), cameraMark({ number: 2, name: "Outro", x: 500 })],
    answers: { "terrain.setRegion": numbered, "terrain.setCamera": numbered },
    ...given,
  });
  const { editor, lists, shell } = desk;
  render(TerrainPage, { editor, lists, shell });
  editor.use(group);
  flushSync();
  return editor;
}

const dock = () => within(screen.getByRole("complementary", { name: "Terrain tools" }));
const boxes = (name: string) => dock().getAllByRole<HTMLInputElement>("textbox", { name });
const pick = async (name: string) => fireEvent.click(dock().getByRole("option", { name }));

/** Goes a step up with the arrow beside a number. */
async function step(name: string): Promise<void> {
  const box = boxes(name)[0]?.parentElement as HTMLElement;
  await fireEvent.click(within(box).getByRole("button", { name: "One more" }));
}

it("goes to the camera or region it was set for, when another is picked in the list", async () => {
  const editor = await open("cameras");
  await pick("Intro");
  await step("Near Z");
  await pick("Outro");
  expect(editor.chosen.camera?.number).toBe(2);
  expect(desk.sent).toEqual([["setCamera", { number: 1, nearZ: 110 }]]);
  editor.use("regions");
  flushSync();
  await pick("Second");
  await step("Left");
  await pick("Spawn");
  expect(desk.sent.slice(1)).toEqual([["setRegion", { number: 2, left: 632 }]]);
});

it("goes to the thing it was set for, when a click with the right button chooses another", async () => {
  const editor = await open("select");
  editor.chosen.choose([1]);
  flushSync();
  await step("Facing");
  await desk.hover(2);
  await fireEvent.contextMenu(screen.getByRole("application", { name: "Map" }));
  expect(editor.chosen.numbers).toEqual([2]);
  expect(desk.sent).toEqual([["setProperties", { numbers: [1], values: { facing: 15 } }]]);
});

it("counts for what the next click places", async () => {
  const placed: unknown[] = [];
  const editor = await open("place", {
    things: [],
    answers: {
      "terrain.placeType": () => answered({ fixedFacing: -1, samples: [footman()] }),
      "terrain.place": ({ spots }: { spots: { facing: number }[] }) => {
        placed.push(...spots.map(({ facing }) => facing));
        return answered([1]);
      },
    },
  });
  editor.tools.placing = { kind: "unit", typeId: "hfoo", owner: 0 };
  await waitFor(() => expect(editor.offers.placeType).not.toBeNull());
  const [facing] = boxes("Facing");
  facing?.focus();
  await fireEvent.input(facing as HTMLElement, { target: { value: "10" } });
  desk.press(0, 0);
  desk.release(0, 0);
  await waitFor(() => expect(placed).toEqual([10]));
});

it("comes to nothing once another map is open", async () => {
  const editor = await open("select");
  editor.chosen.choose([1]);
  flushSync();
  await step("Facing");
  desk.openAnother();
  flushSync();
  await new Promise((resolve) => setTimeout(resolve, 450));
  expect(editor.chosen.numbers).toEqual([]);
  expect(desk.sent).toEqual([]);
});
