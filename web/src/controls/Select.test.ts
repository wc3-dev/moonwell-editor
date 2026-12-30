// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/svelte";
import { afterEach, expect, it, vi } from "vitest";
import Select from "./Select.svelte";

afterEach(cleanup);

async function pick(name: string) {
  const button = screen.getByRole("combobox", { name: "Add a tile" });
  await fireEvent.keyDown(button, { key: "Enter" });
  await fireEvent.pointerUp(await screen.findByRole("option", { name }));
}

it("has a choice picked again when the page did not take it over", async () => {
  const onpick = vi.fn();
  const options = [
    { value: "Ldrt", label: "Dirt" },
    { value: "Lgrs", label: "Grass" },
  ];
  render(Select, { label: "Add a tile", options, value: "", missing: "Add…", onpick });
  await pick("Grass");
  await pick("Grass");
  expect(onpick.mock.calls).toEqual([["Lgrs"], ["Lgrs"]]);
  expect(screen.getByRole("combobox").textContent?.trim()).toBe("Add…");
});

it.each([true, false])("opens a list that has one value under two headings", async (snug) => {
  // The core lists a shadow that buildings and destructables have under both.
  const options = [
    { value: "", label: "None" },
    { value: "BuildingShadowSmall", label: "Scout Tower", group: "Buildings" },
    { value: "BuildingShadowSmall", label: "Summer Tree Wall", group: "Destructibles" },
    { value: "ShadowGate", label: "Gate", group: "Destructibles" },
  ];
  const onpick = vi.fn();
  render(Select, { label: "Shadow", options, value: "BuildingShadowSmall", snug, onpick });
  const button = screen.getByRole("combobox");
  expect(button.textContent).toContain("Scout Tower");
  await fireEvent.keyDown(button, { key: "Enter" });

  // Both are the one that is chosen.
  await screen.findByRole("option", { name: "None" });
  expect(
    screen
      .getAllByRole("option")
      .map((option) => [option.textContent?.trim(), option.getAttribute("aria-selected")]),
  ).toEqual([
    ["None", "false"],
    ["Scout Tower", "true"],
    ["Summer Tree Wall", "true"],
    ["Gate", "false"],
  ]);
  await fireEvent.pointerUp(screen.getByRole("option", { name: "Gate" }));
  expect(onpick.mock.calls).toEqual([["ShadowGate"]]);
});

it("picks nothing by the name of a key", async () => {
  const onpick = vi.fn();
  const options = ["Flesh", "Metal", "Wood"].map((label) => ({ value: label, label }));
  render(Select, { label: "Armor Type", options, value: "Wood", onpick });
  // The Windows key.
  await fireEvent.keyDown(screen.getByRole("combobox"), { key: "Meta", metaKey: true });
  await fireEvent.keyDown(screen.getByRole("combobox"), { key: "f" });
  expect(onpick).not.toHaveBeenCalled();
});

it("takes the Enter that opened it for one press while it is held", async () => {
  render(Select, {
    label: "Tile",
    options: [{ value: "a", label: "Dirt" }],
    value: "",
    onpick: vi.fn(),
  });
  const button = screen.getByRole("combobox");
  await fireEvent.keyDown(button, { key: "Enter" });
  await screen.findByRole("option", { name: "Dirt" });
  await fireEvent.keyDown(button, { key: "Enter", repeat: true });
  expect(button.ariaExpanded).toBe("true");
});

it("has the choice that shows picked again while another one is on its way", async () => {
  const onpick = vi.fn((_: string) => new Promise<void>(() => {}));
  const options = ["Dirt", "Grass"].map((label) => ({ value: label, label }));
  render(Select, { label: "Add a tile", options, value: "Dirt", onpick });
  await pick("Dirt");
  await pick("Grass");
  await pick("Dirt");
  expect(onpick.mock.calls).toEqual([["Grass"], ["Dirt"]]);
});
