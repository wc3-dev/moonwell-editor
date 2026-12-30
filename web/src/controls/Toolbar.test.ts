// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/svelte";
import { tick } from "svelte";
import { afterEach, expect, it, vi } from "vitest";
import { icons } from "./icons.ts";
import Toolbar from "./Toolbar.svelte";

afterEach(cleanup);

const tools = (...names: string[]) => names.map((name) => ({ name, icon: icons.x, run: vi.fn() }));
const button = (name: string) => screen.getByRole("button", { name });
const stops = () => screen.getAllByRole("button").map(({ tabIndex }) => tabIndex);

it("leaves the arrows with Alt to the page", async () => {
  render(Toolbar, { label: "Tools", tools: tools("A", "B") });
  button("A").focus();
  const heard = vi.fn();
  document.body.addEventListener("keydown", heard);
  // True when nothing has prevented it.
  expect(await fireEvent.keyDown(button("A"), { key: "ArrowRight", altKey: true })).toBe(true);
  document.body.removeEventListener("keydown", heard);
  expect(heard).toHaveBeenCalledOnce();
  expect(document.activeElement).toBe(button("A"));
  await fireEvent.keyDown(button("A"), { key: "ArrowRight" });
  expect(document.activeElement).toBe(button("B"));
});

it("is a stop of the Tab key still once it has fewer tools", async () => {
  const { rerender } = render(Toolbar, { label: "Tools", tools: tools("A", "B", "C") });
  await tick();
  button("A").focus();
  await fireEvent.keyDown(button("A"), { key: "End" });
  expect(stops()).toEqual([-1, -1, 0]);
  await rerender({ tools: tools("A", "B") });
  await tick();
  expect(stops()).toEqual([0, -1]);
});

it("keeps the focus as it gets fewer tools, while the button that has it stays", async () => {
  const { rerender } = render(Toolbar, { label: "Tools", tools: tools("A", "B", "C") });
  await tick();
  button("A").focus();
  await rerender({ tools: tools("A", "B") });
  await tick();
  expect(document.activeElement).toBe(button("A"));
});
