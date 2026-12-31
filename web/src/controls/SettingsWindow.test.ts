// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/svelte";
import { afterEach, expect, it, vi } from "vitest";
import Heading from "./Heading.svelte";
import { icons } from "./icons.ts";
import SettingsWindow from "./SettingsWindow.svelte";
import { type SettingsTab, view } from "./subject.ts";

afterEach(cleanup);

const icon = icons.sliders;
const tabOf = (id: string, name: string, more: Partial<SettingsTab> = {}) => ({
  id,
  name,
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
  show: vi.fn(),
  view: view(Heading, { text: `What ${name} shows` }),
  closed: vi.fn(),
  ...more,
});
/** Shows a window whose first tab has something more. */
const show = (more: Partial<SettingsTab> = {}, other: Partial<SettingsTab> = {}) => {
  const tab = tabOf("preferences", "Preferences", more);
  const tabs = [tab, tabOf("map", "Map Settings", other)];
  const ontab = vi.fn();
  const window = render(SettingsWindow, { props: { tabs, tab, ontab, oncancel: vi.fn() } });
  return { ...window, tab, tabs, ontab, menu: screen.getByRole("listbox", { name: tab.name }) };
};
const tabs = () => screen.getAllByRole<HTMLButtonElement>("tab");

it("has a menu of the tab's parts by their headings, with the one that shows", () => {
  const { menu } = show({ shown: "hotkeys" });
  const groups = within(menu).getAllByRole("group");
  expect(groups.map((group) => group.getAttribute("aria-label"))).toEqual(["Editor", "Other"]);
  expect(within(menu).getAllByRole("option")).toHaveLength(3);
  expect(within(menu).getByRole("option", { selected: true }).textContent?.trim()).toBe("Hotkeys");
});

it("shows another part at a click and by the arrow keys, over the headings", async () => {
  const { menu, tab } = show();
  await fireEvent.click(within(menu).getByRole("option", { name: "Game data" }));
  expect(document.activeElement).toBe(menu);
  await fireEvent.keyDown(menu, { key: "ArrowDown" });
  await fireEvent.keyDown(menu, { key: "End" });
  await fireEvent.keyDown(menu, { key: "ArrowDown", altKey: true });
  expect(vi.mocked(tab.show).mock.calls.flat()).toEqual(["game", "hotkeys", "game"]);
});

it("goes to another tab, with its own menu and what that shows", async () => {
  const { ontab, rerender, tabs: all } = show();
  expect(tabs().map((tab) => tab.getAttribute("aria-selected"))).toEqual(["true", "false"]);
  await fireEvent.click(screen.getByRole("tab", { name: "Map Settings" }));
  expect(ontab).toHaveBeenCalledWith("map");
  await rerender({ tab: all[1] });
  screen.getByRole("listbox", { name: "Map Settings" });
  screen.getByText("What Map Settings shows");
  expect(screen.queryByText("What Preferences shows")).toBeNull();
});

it("has a tab off that has nothing to set now", () => {
  show({}, { ready: () => false });
  expect(tabs().map(({ disabled }) => disabled)).toEqual([false, true]);
});

it("tells every tab that it has closed", () => {
  const { tabs, unmount } = show();
  expect(tabs.map(({ closed }) => vi.mocked(closed).mock.calls.length)).toEqual([0, 0]);
  unmount();
  expect(tabs.map(({ closed }) => vi.mocked(closed).mock.calls.length)).toEqual([1, 1]);
});

it("gives the focus to what it shows, which scrolls, or to the menu where that scrolls by itself", async () => {
  show();
  await waitFor(() =>
    expect(document.activeElement?.textContent?.trim()).toBe("What Preferences shows"),
  );
  cleanup();
  const { menu } = show({ fills: true });
  await waitFor(() => expect(document.activeElement).toBe(menu));
});
