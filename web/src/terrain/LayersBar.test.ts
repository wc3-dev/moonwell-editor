// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/svelte";
import { afterEach, expect, it } from "vitest";
import type { GraphicsMode } from "../bridge/index.ts";
import { allLayers } from "../mapView/index.ts";
import LayersBar from "./LayersBar.svelte";
import type { TerrainEditor } from "./terrain.svelte.ts";

afterEach(cleanup);

async function open(mode: GraphicsMode) {
  const editor = { layers: allLayers, minimap: true, mode } as TerrainEditor;
  render(LayersBar, { editor });
  await fireEvent.click(screen.getByRole("button", { name: "More to show" }));
  await screen.findByRole("group", { name: "Graphics" });
}

it("says so when the map shows in another graphics mode than the one chosen", async () => {
  await open("sd");
  expect(screen.getByText("The game shows this map in Classic.")).toBeTruthy();
});

it("says nothing of it when the map shows in the mode chosen", async () => {
  await open("de");
  expect(screen.queryByText(/The game shows this map/)).toBeNull();
});
