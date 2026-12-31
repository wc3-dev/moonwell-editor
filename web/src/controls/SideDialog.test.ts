// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/svelte";
import { createRawSnippet } from "svelte";
import { afterEach, expect, it, vi } from "vitest";
import { icons } from "./icons.ts";
import SideDialog from "./SideDialog.svelte";

afterEach(cleanup);

const icon = icons.sliders;
const props = {
  title: "Preferences",
  groups: [
    { name: "Editor", entries: [{ id: "general", name: "General", icon }] },
    {
      name: "Other",
      entries: [
        { id: "hotkeys", name: "Hotkeys", icon },
        { id: "game", name: "Game data", icon },
      ],
    },
  ],
  shown: "general",
  children: createRawSnippet(() => ({ render: () => "<p>What shows</p>" })),
};
const show = (more: { shown?: string; fills?: boolean } = {}) => {
  const onshow = vi.fn();
  render(SideDialog, { props: { ...props, onshow, oncancel: vi.fn(), ...more } });
  return { onshow, menu: screen.getByRole("listbox", { name: "Preferences" }) };
};

it("has a menu of its parts by their headings, with the one that shows", () => {
  const { menu } = show({ shown: "hotkeys" });
  const groups = within(menu).getAllByRole("group");
  expect(groups.map((group) => group.getAttribute("aria-label"))).toEqual(["Editor", "Other"]);
  expect(within(menu).getAllByRole("option")).toHaveLength(3);
  expect(within(menu).getByRole("option", { selected: true }).textContent?.trim()).toBe("Hotkeys");
});

it("shows another at a click and by the arrow keys, over the headings", async () => {
  const { menu, onshow } = show();
  await fireEvent.click(within(menu).getByRole("option", { name: "Game data" }));
  expect(document.activeElement).toBe(menu);
  await fireEvent.keyDown(menu, { key: "ArrowDown" });
  await fireEvent.keyDown(menu, { key: "End" });
  await fireEvent.keyDown(menu, { key: "ArrowDown", altKey: true });
  expect(onshow.mock.calls.flat()).toEqual(["game", "hotkeys", "game"]);
});

it("gives the focus to what it shows, which scrolls, or to the menu where that scrolls by itself", async () => {
  show();
  await waitFor(() => expect(document.activeElement?.textContent?.trim()).toBe("What shows"));
  cleanup();
  const { menu } = show({ fills: true });
  await waitFor(() => expect(document.activeElement).toBe(menu));
});
