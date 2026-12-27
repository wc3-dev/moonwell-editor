// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/svelte";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import { useFolder } from "../settings/testing.ts";
import FilePicker from "./FilePicker.svelte";
import { FakePage, fieldOf, unitOf } from "./testing.ts";

const rock = "war3mapImported\\Rock.mdx";

vi.mock("../mapView/index.ts", () => ({
  /** In place of what draws, in a mode that has the rock alone. */
  ModelView: class {
    readonly canvas = document.createElement("canvas");
    readonly attach = () => () => {};
    readonly repaint = () => {};
    constructor(readonly host: { changed(state: object): void }) {}
    async show({ path }: { path: string }): Promise<void> {
      const state = { animations: [], playing: -1, missing: [], turning: true, lifted: false };
      this.host.changed({ ...state, status: "loading" });
      await Promise.resolve();
      this.host.changed({ ...state, status: path === rock ? "shows" : "notFound" });
    }
  },
}));

beforeEach(() => useFolder());
afterEach(cleanup);

it("previews the one model that all variations share, and says its path", async () => {
  const model = fieldOf({
    id: "dfil",
    label: "Model",
    type: "string",
    asset: "model",
    value: rock,
  });
  const doodad = unitOf([model, fieldOf({ id: "dvar", value: "3" })], { kind: "doodad" });
  const { panel } = new FakePage(doodad, { files: () => [rock] });
  render(FilePicker, { panel, field: model, kind: "model", onpick: () => {} });
  await fireEvent.click(screen.getByRole("button", { name: "Pick the Model" }));
  const says = () => document.querySelector("[data-popup] p.truncate")?.textContent;
  await waitFor(() => expect(says()).toBe(rock));
  expect(screen.queryByRole("alert")).toBeNull();
});
