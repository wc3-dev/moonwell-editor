// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { afterEach, describe, expect, it } from "vitest";
import { answered, refused } from "../bridge/testing.ts";
import { settings } from "../settings/index.ts";
import { type Answers, game, press, showWindow } from "./testing.ts";

afterEach(cleanup);

const button = (name: string | RegExp) => screen.getByRole("button", { name }) as HTMLButtonElement;
const chooseGame = "Choose the Warcraft III folder…";
const noGame = { folder: null, loaded: false, error: null, version: 1, game: null };

describe("the start page", () => {
  it("names the editor and its version", async () => {
    await showWindow();
    expect(screen.getByRole("heading", { level: 1, name: "Moonwell Editor" })).toBeTruthy();
    expect(screen.getByText("Edit Warcraft III: Reforged maps · 1.2.3")).toBeTruthy();
  });

  it("opens a map folder or a map archive", async () => {
    const { asked } = await showWindow({ "map.ask": () => answered(null) });
    await fireEvent.click(button("Open map folder…"));
    await fireEvent.click(button("Open map archive…"));
    expect(asked("map.ask")).toEqual([{ archive: false }, { archive: true }]);
  });

  it("opens the settings and the command palette, and shows their keys", async () => {
    await showWindow(
      {},
      { settings: '{"editor.alphaNotice": false}', hotkeys: '{"settings": ["F9"]}' },
    );
    expect(button("Settings…").textContent).toContain("F9");
    await fireEvent.click(button("Settings…"));
    await screen.findByRole("dialog", { name: "Settings" });
    await press("Escape");
    await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
    expect(button("All commands…").textContent).toContain("Ctrl Shift P");
    await fireEvent.click(button("All commands…"));
    await screen.findByPlaceholderText("Type a command…");
  });

  it("asks for the game's folder when it is not found, and the maps wait for it", async () => {
    const { asked, core } = await showWindow({
      "gameData.state": () => answered(noGame),
      "gameData.choose": () => answered({ ...game, loaded: false, version: 2 }),
      "settings.recentMaps": () => answered([{ path: "D:\\Maps\\Arena", found: true }]),
    });
    await screen.findByText(/could not find the game/);
    expect(button("Open map folder…").disabled).toBe(true);
    expect(
      ((await screen.findByRole("button", { name: "Arena" })) as HTMLButtonElement).disabled,
    ).toBe(true);

    await fireEvent.click(button(chooseGame));
    await screen.findByText("Loading Warcraft III: Reforged data…");
    expect(asked("gameData.choose")).toHaveLength(1);
    expect(screen.queryByRole("button", { name: chooseGame })).toBeNull();

    core.tell({ event: "gameData.changed", payload: { ...game, version: 3 } });
    await waitFor(() => expect(button("Open map folder…").disabled).toBe(false));
    expect(button("Arena").disabled).toBe(false);
    expect(screen.queryByText("Loading Warcraft III: Reforged data…")).toBeNull();
  });

  it("says why the game's data did not load, and why no folder could be chosen", async () => {
    await showWindow({
      "gameData.state": () => answered({ ...noGame, folder: "D:/War3", error: "No storage here" }),
      "gameData.choose": () => refused("failed", "The folder is gone"),
    });
    await screen.findByText("D:/War3 did not load: No storage here");
    await fireEvent.click(button(chooseGame));
    await screen.findByText("The folder is gone");
  });

  it("has the switch that opens the last map at start", async () => {
    const { written } = await showWindow({}, {});
    const box = screen.getByRole("checkbox", {
      name: "Reopen the last map at start",
      hidden: true,
    });
    await fireEvent.click(box);
    expect(settings.reopenLastMap).toBe(true);
    expect(written("settings.json")).toMatchObject([{ "editor.reopenLastMap": true }]);
  });
});

describe("the recent maps", () => {
  const arena = { path: "D:\\Maps\\Arena", found: true };
  const troll = { path: "D:\\Maps\\Troll Valley.w3x", found: true };
  const gone = { path: "D:\\Old\\Gone", found: false };
  const recent = (maps: (typeof arena)[], more: Answers = {}) =>
    showWindow({ "settings.recentMaps": () => answered(maps), ...more });

  it("are listed by name with their folders, the latest first", async () => {
    await recent([arena, troll]);
    const items = within(await screen.findByRole("list", { name: "Recent" })).getAllByRole(
      "listitem",
    );
    expect(
      items.map((item) => within(item).getAllByRole("button")[0]?.textContent?.trim()),
    ).toEqual(["Arena", "Troll Valley.w3x"]);
    expect(items.every((item) => within(item).queryByText("D:\\Maps"))).toBe(true);
  });

  it("have a line that says where they will be while there are none", async () => {
    await recent([]);
    await screen.findByText("The maps you open are listed here.");
  });

  it("open at a click, or say why not", async () => {
    const { shell, answers } = await recent([arena], {
      "map.open": () => refused("mapFile", "No such map"),
    });
    await fireEvent.click(await screen.findByRole("button", { name: "Arena" }));
    expect((await screen.findByRole("alert")).textContent).toBe("No such map");
    delete answers["map.open"];
    expect(shell.map).toBeNull();
  });

  it("go when the user takes them off", async () => {
    const { asked } = await recent([arena, troll], {
      "settings.forgetMap": () => answered([troll]),
    });
    await fireEvent.click(await screen.findByRole("button", { name: "Remove Arena from Recent" }));
    await waitFor(() => expect(screen.queryByRole("button", { name: "Arena" })).toBeNull());
    expect(asked("settings.forgetMap")).toEqual([{ path: arena.path }]);
    expect(button("Troll Valley.w3x")).toBeTruthy();
  });

  describe("with one that is gone", () => {
    async function click() {
      const window = await recent([gone, arena], { "settings.forgetMap": () => answered([arena]) });
      const entry = await screen.findByRole("button", { name: "Gone" });
      expect(entry.title).toBe("D:\\Old\\Gone is not there any more.");
      await fireEvent.click(entry);
      const dialog = within(await screen.findByRole("dialog", { name: "Map not found" }));
      return { ...window, dialog };
    }

    it("offer to take it off", async () => {
      const { asked, dialog } = await click();
      expect(asked("map.open")).toEqual([]);
      await fireEvent.click(dialog.getByRole("button", { name: "Remove" }));
      await waitFor(() => expect(screen.queryByRole("button", { name: "Gone" })).toBeNull());
      expect(asked("settings.forgetMap")).toEqual([{ path: gone.path }]);
      expect(screen.queryByRole("dialog")).toBeNull();
    });

    it("keep it when the user cancels", async () => {
      const { asked, dialog } = await click();
      await fireEvent.click(dialog.getByRole("button", { name: "Cancel" }));
      await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
      flushSync();
      expect(asked("settings.forgetMap")).toEqual([]);
      expect(button("Gone")).toBeTruthy();
    });
  });
});
