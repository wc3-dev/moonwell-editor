// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { afterEach, describe, expect, it } from "vitest";
import { answered, mapAt, refused } from "../bridge/testing.ts";
import { type Icon, icons } from "../controls/index.ts";
import { settings } from "../settings/index.ts";
import { Recent } from "./recent.svelte.ts";
import { type Answers, aCore, game, showWindow } from "./testing.ts";

afterEach(cleanup);

const button = (name: string | RegExp) => screen.getByRole("button", { name }) as HTMLButtonElement;
const chooseGame = "Choose Warcraft III folder…";
const noGame = {
  folder: null,
  loaded: false,
  next: null,
  error: null,
  version: 1,
  game: null,
};

describe("the start page", () => {
  it("names the editor", async () => {
    await showWindow();
    expect(screen.getByRole("heading", { level: 1, name: "Moonwell Editor" })).toBeTruthy();
  });

  it("opens a map folder or a map archive", async () => {
    const { asked } = await showWindow({ "map.ask": () => answered(null) });
    await fireEvent.click(button("Open Folder…"));
    await waitFor(() => expect(button("Open Map…").disabled).toBe(false));
    await fireEvent.click(button("Open Map…"));
    expect(asked("map.ask")).toEqual([{ kind: "folder" }, { kind: "archive" }]);
  });

  it("asks for a map once, however often the button is clicked before the dialog shows", async () => {
    const { asked } = await showWindow({ "map.ask": () => answered(null) });
    await fireEvent.click(button("Open Map…"));
    await fireEvent.click(button("Open Map…"));
    expect(asked("map.ask")).toHaveLength(1);
  });

  it("shows the keys of what it opens, the user's own too", async () => {
    await showWindow({}, { hotkeys: '{"newMap": ["F9"]}' });
    const actions = within(screen.getByRole("group", { name: "Start", hidden: true }));
    expect(
      actions
        .getAllByRole("button", { hidden: true })
        .map((action) => [action.ariaLabel, action.querySelector("kbd")?.textContent]),
    ).toEqual([
      ["New Map…", "F9"],
      ["New Campaign…", undefined],
      ["Open Map…", "Ctrl O"],
      ["Open Folder…", "Ctrl Shift O"],
    ]);
  });

  it("asks for the game's folder when it is not found, and the maps wait for it", async () => {
    const { asked, core } = await showWindow({
      "gameData.state": () => answered(noGame),
      "gameData.choose": () => answered({ ...game, loaded: false, version: 2 }),
      "settings.recentMaps": () =>
        answered([{ path: "D:\\Maps\\Arena", found: true, archive: false }]),
    });
    await screen.findByText(/could not find the game/);
    expect(button("Open Folder…").disabled).toBe(true);
    expect(
      ((await screen.findByRole("button", { name: "Arena" })) as HTMLButtonElement).disabled,
    ).toBe(true);

    await fireEvent.click(button(chooseGame));
    await screen.findByText("Loading Warcraft III: Reforged data…");
    expect(asked("gameData.choose")).toHaveLength(1);
    expect(screen.queryByRole("button", { name: chooseGame })).toBeNull();

    core.tell({ event: "gameData.changed", payload: { ...game, version: 3 } });
    await waitFor(() => expect(button("Open Folder…").disabled).toBe(false));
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
      name: "Reopen last map at startup",
      hidden: true,
    });
    await fireEvent.click(box);
    expect(settings.reopenLastMap).toBe(true);
    expect(written("settings.json")).toMatchObject([{ "editor.reopenLastMap": true }]);
  });
});

describe("the recent maps", () => {
  const arena = { path: "D:\\Maps\\Arena", found: true, archive: false };
  const troll = { path: "D:\\Maps\\Troll Valley.w3x", found: true, archive: true };
  const gone = { path: "D:\\Old\\Gone", found: false, archive: false };
  const recent = (maps: (typeof arena)[], more: Answers = {}) => {
    let left = maps;
    const forgets = ({ path }: { path: string }) => {
      left = left.filter((map) => map.path !== path);
      return answered();
    };
    const known = () => answered(left);
    return showWindow({ "settings.recentMaps": known, "settings.forgetMap": forgets, ...more });
  };

  it("are listed by name with their folders, the latest first", async () => {
    await recent([arena, troll]);
    const items = within(await screen.findByRole("list", { name: "Recent maps" })).getAllByRole(
      "listitem",
    );
    expect(
      items.map((item) => within(item).getAllByRole("button")[0]?.getAttribute("aria-label")),
    ).toEqual(["Arena", "Troll Valley.w3x"]);
    expect(items.every((item) => within(item).queryByText("D:\\Maps"))).toBe(true);
  });

  it("show whether each is an archive or a folder, whatever its name ends in", async () => {
    const folder = { path: "D:\\Maps\\Folder.w3x", found: true, archive: false };
    await recent([troll, folder, gone]);
    await screen.findByRole("button", { name: "Folder.w3x" });
    const drawing = (place: Element) => place.querySelector("svg")?.innerHTML;
    const icon = (name: string) => drawing(button(name));
    const of = (icon: Icon) => drawing(render(icon).container);
    expect(icon("Troll Valley.w3x")).toBe(of(icons.mapFile));
    expect(icon("Folder.w3x")).toBe(of(icons.folder));
    expect(icon("Gone")).toBe(of(icons.fileMissing));
  });

  it("lose one to a double click on its cross, and not the next, which is under the mouse by then", async () => {
    const forgotten: string[] = [];
    await recent([arena, troll, gone], {
      "settings.forgetMap": ({ path }: { path: string }) => {
        forgotten.push(path);
        return answered();
      },
    });
    const press = async (name: string, detail: number) =>
      fireEvent.click(await screen.findByRole("button", { name: `Remove ${name} from the list` }), {
        detail,
      });
    await press("Arena", 1);
    await press("Troll Valley.w3x", 2);
    await press("Gone", 1);
    await waitFor(() => expect(forgotten).toContain(gone.path));
    expect(forgotten).toEqual([arena.path, gone.path]);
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
    const { asked } = await recent([arena, troll]);
    await fireEvent.click(
      await screen.findByRole("button", { name: "Remove Arena from the list" }),
    );
    await waitFor(() => expect(screen.queryByRole("button", { name: "Arena" })).toBeNull());
    expect(asked("settings.forgetMap")).toEqual([{ path: arena.path }]);
    expect(button("Troll Valley.w3x")).toBeTruthy();
  });

  it("are asked for again when the window gets the focus, as a drive may have come or gone", async () => {
    const { answers } = await recent([gone, arena]);
    await screen.findByRole("button", { name: "Gone" });
    answers["settings.recentMaps"] = () =>
      answered([
        { ...gone, found: true },
        { ...arena, found: false },
      ]);
    await fireEvent.focus(window);
    await waitFor(() => expect(button("Gone").title).toBe(gone.path));
    expect(button("Arena").title).toBe("D:\\Maps\\Arena is not there any more.");
  });

  it("open one that was gone at the start and is there again", async () => {
    const { answers, asked } = await recent([gone]);
    const row = await screen.findByRole("button", { name: "Gone" });
    answers["settings.recentMaps"] = () => answered([{ ...gone, found: true }]);
    await fireEvent.click(row);
    await waitFor(() => expect(asked("map.open")).toEqual([{ path: gone.path, discard: false }]));
    expect(screen.queryByRole("dialog")).toBeNull();
  });

  it("have one that was opened before they were known", async () => {
    aCore({ "settings.recentMaps": () => answered([arena]) });
    const maps = new Recent();
    const known = maps.load();
    maps.opened(mapAt("C:\\New.w3x"));
    await known;
    expect(maps.maps?.map(({ path }) => path)).toEqual(["C:\\New.w3x", arena.path]);
  });

  describe("with one that is gone", () => {
    async function click() {
      const window = await recent([gone, arena]);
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
