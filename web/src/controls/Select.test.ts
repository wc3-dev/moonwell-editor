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
