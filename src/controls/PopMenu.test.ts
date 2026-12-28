// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor } from "@testing-library/svelte";
import { afterEach, expect, it } from "vitest";
import PopMenu, { type OpenMenu } from "./PopMenu.svelte";

afterEach(cleanup);

const menuOf = (name: string): OpenMenu => ({
  items: [{ name, run: () => {} }],
  at: { x: 0, y: 0 },
});

it("shows the menu of what was clicked last, in the place of the one before", async () => {
  const { rerender } = render(PopMenu, { label: "Tree", menu: menuOf("Footman") });
  await screen.findByRole("menuitem", { name: "Footman" });
  await fireEvent.pointerDown(document.body, { button: 2 });
  await rerender({ menu: menuOf("Knight") });
  await screen.findByRole("menuitem", { name: "Knight" });
  await new Promise((done) => setTimeout(done, 50));
  expect(screen.getAllByRole("menuitem").map((each) => each.textContent?.trim())).toEqual([
    "Knight",
  ]);
  await waitFor(() => expect(document.activeElement).toBe(screen.getByRole("menu")));
});
