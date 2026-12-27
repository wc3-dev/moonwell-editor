// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, within } from "@testing-library/svelte";
import { tick } from "svelte";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import type { ObjectUser, ObjectView } from "../bridge/index.ts";
import { fieldOf, unitOf } from "../fields/testing.ts";
import { entryOf } from "../lists/testing.ts";
import { useFolder } from "../settings/testing.ts";
import type { ObjectEditor } from "./editor.svelte.ts";
import ObjectSections from "./ObjectSections.svelte";

/** In place of what draws models: which it was asked for. */
const shown = vi.hoisted(() => [] as { path: string }[]);
vi.mock("../mapView/index.ts", () => ({
  ModelView: class {
    readonly canvas = document.createElement("canvas");
    readonly attach = () => () => {};
    player = 0;
    show = (model: { path: string }) => shown.push(model);
    repaint = () => {};
  },
}));

const open = vi.fn();
let users: { found: ObjectUser[] | null; problem: string };
let sections = $state<ObjectEditor["sections"]>();
const editor = () =>
  ({
    open,
    sections,
    usersOf: () => users,
    lists: {
      findIn: (_: unknown, id: string) =>
        id === "Adef" ? { kind: "ability", entry: entryOf("Adef", "Defend") } : undefined,
    },
  }) as unknown as ObjectEditor;

const footman = (life: string, model = "Footman.mdl"): ObjectView =>
  unitOf([
    fieldOf({ id: "umdl", type: "string", asset: "model", value: model }),
    fieldOf({ id: "uhpm", value: life }),
    fieldOf({
      id: "uabi",
      label: "Abilities",
      type: "objectList",
      listOf: "ability",
      value: "Adef",
    }),
  ]);
const section = (name: string) => within(screen.getByRole("region", { name }));

beforeEach(() => {
  useFolder();
  shown.length = 0;
  open.mockClear();
  users = { found: null, problem: "" };
  sections = { model: true, tooltip: true, uses: false, users: false };
  // The page lays nothing out here, so the panel is given a width.
  vi.spyOn(HTMLElement.prototype, "clientWidth", "get").mockReturnValue(280);
});
afterEach(() => {
  cleanup();
  vi.restoreAllMocks();
});

it("does not load the model anew when another field is edited", async () => {
  const { rerender } = render(ObjectSections, { editor: editor(), object: footman("420") });
  await tick();
  await rerender({ object: footman("500") });
  expect(shown.map(({ path }) => path)).toEqual(["Footman.mdl"]);
  await rerender({ object: footman("500", "Knight.mdl") });
  expect(shown.map(({ path }) => path)).toEqual(["Footman.mdl", "Knight.mdl"]);
  await rerender({ object: footman("500", "") });
  expect(section("Model").getByText("Its fields name no model.")).toBeTruthy();
});

it("lists what the object uses, by name, and opens what is clicked", async () => {
  render(ObjectSections, { editor: editor(), object: footman("420") });
  const heading = section("Uses").getByRole("button", { name: /^Uses/ });
  expect([heading.textContent?.replace(/\s+/g, " ").trim(), heading.ariaExpanded]).toEqual([
    "Uses 1",
    "false",
  ]);
  await fireEvent.click(heading);
  const defend = section("Uses").getByRole("button", { name: /Defend/ });
  expect(defend.title).toBe("Abilities · Abilities");
  await fireEvent.click(defend);
  expect(open).toHaveBeenCalledWith("ability", "Adef");
});

it("says that it looks for what uses the object, then what does, or why it cannot", async () => {
  const { rerender } = render(ObjectSections, { editor: editor(), object: footman("420") });
  await fireEvent.click(section("Used by").getByRole("button", { name: /^Used by/ }));
  expect(section("Used by").getByText("Looking…")).toBeTruthy();
  users = {
    found: [
      { kind: "unit", id: "hbar", name: "", suffix: "", fields: ["Units Trained"] },
      { kind: "unit", id: "h001", name: "Guard", suffix: "(Elite)", fields: ["Abilities"] },
    ],
    problem: "",
  };
  await rerender({ editor: editor() });
  expect(section("Used by").getByTitle("Units · Units Trained").textContent).toContain("hbar");
  // Two of one name are told apart by their suffix.
  expect(section("Used by").getByText("Guard (Elite)")).toBeTruthy();
  users = { found: null, problem: "The map is damaged." };
  await rerender({ editor: editor() });
  expect(section("Used by").getByText("The map is damaged.")).toBeTruthy();
});
