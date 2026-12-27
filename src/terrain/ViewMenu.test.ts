// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/svelte";
import { afterEach, expect, it } from "vitest";
import type { GraphicsMode } from "../bridge/index.ts";
import { allLayers } from "../mapView/index.ts";
import { remembered } from "../settings/index.ts";
import { inPopup, isOwn } from "../shell/keys.ts";
import { Sight } from "./sight.svelte.ts";
import type { TerrainEditor } from "./terrain.svelte.ts";
import ViewMenu from "./ViewMenu.svelte";

afterEach(cleanup);

async function open(mode: GraphicsMode) {
  const editor = { layers: allLayers, minimap: true, mode, sight: new Sight() } as TerrainEditor;
  render(ViewMenu, { editor });
  await fireEvent.click(screen.getByRole("button", { name: "View" }));
  await screen.findByRole("group", { name: "Graphics" });
}

it("says so when the map shows in another graphics mode than the one chosen", async () => {
  await open("sd");
  expect(screen.getByText("The game shows this map in Classic.")).toBeTruthy();
});

it("sets the colour of the grid, which is remembered", async () => {
  await open("de");
  await fireEvent.click(screen.getByRole("button", { name: "Colour of the grid" }));
  await fireEvent.input(await screen.findByLabelText("The colour's code"), {
    target: { value: "#ff8000" },
  });
  await fireEvent.click(screen.getByRole("button", { name: "Set" }));
  expect(remembered("gridColor")).toBe(0xff8000);
  expect(new Sight().gridColor).toBe(0xff8000);
  expect(screen.getByRole("group", { name: "Graphics" })).toBeTruthy();
});

it("opens without the colours that were open when it closed", async () => {
  await open("de");
  await fireEvent.click(screen.getByRole("button", { name: "Colour of the grid" }));
  await screen.findByLabelText("The colour's code");
  await fireEvent.click(screen.getByRole("button", { name: "View" }));
  await waitFor(() => expect(screen.queryByRole("group", { name: "Graphics" })).toBeNull());
  await fireEvent.click(screen.getByRole("button", { name: "View" }));
  await screen.findByRole("group", { name: "Graphics" });
  expect(screen.queryByLabelText("The colour's code")).toBeNull();
});

it("says nothing of it when the map shows in the mode chosen", async () => {
  await open("de");
  expect(screen.queryByText(/The game shows this map/)).toBeNull();
});

it("has the keys that are pressed in it", async () => {
  await open("de");
  const box = screen.getByRole("checkbox", { name: "Units" });
  expect([inPopup(box), isOwn(box, "Delete")]).toEqual([true, true]);
});
