// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { SvelteMap } from "svelte/reactivity";
import { afterEach, describe, expect, it, vi } from "vitest";
import { answered, mapAt, refused } from "../bridge/testing.ts";
import { Heading, Popover, typing, view } from "../controls/index.ts";
import { settings } from "../settings/index.ts";
import { aSubject, changed, command, press, showWindow, stateOf } from "./testing.ts";

afterEach(cleanup);

const button = (name: string | RegExp) => screen.getByRole("button", { name }) as HTMLButtonElement;
const status = () => screen.getByRole("status").textContent?.trim();
const dialog = (name: string) => screen.findByRole("dialog", { name });
const noDialog = () => waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
const variable = (name: string) => document.documentElement.style.getPropertyValue(name);

const inWindow = {
  "window.state": () => answered({ maximized: false }),
  "window.painted": () => answered(),
  "window.scale": () => answered(),
  "window.colors": () => answered(),
};

describe("the window", () => {
  it("is called after the open map", async () => {
    const { shell } = await showWindow();
    expect(document.title).toBe("Moonwell Editor");
    await shell.session.open("C:\\Maps\\Arena");
    flushSync();
    expect(document.title).toBe("C:\\Maps\\Arena — Moonwell Editor");
  });

  it("opens with the alpha notice until the settings turn it off", async () => {
    await showWindow({}, {});
    const notice = await dialog("Moonwell Editor is alpha software, use with caution");
    await fireEvent.click(within(notice).getByRole("button", { name: "Close" }));
    await noDialog();
    cleanup();
    await showWindow();
    expect(screen.queryByRole("dialog")).toBeNull();
  });

  it("has the size the settings say, and follows them", async () => {
    const { asked } = await showWindow(inWindow, { settings: '{"appearance.uiScale": 120}' });
    await waitFor(() => expect(asked("window.scale")).toEqual([{ percent: 120 }]));
    settings.scale = 80;
    flushSync();
    expect(asked("window.scale").at(-1)).toEqual({ percent: 80 });
  });

  it("wears the theme the settings say, and follows them", async () => {
    const { asked } = await showWindow(inWindow, { settings: '{"appearance.theme": "nord"}' });
    await waitFor(() => expect(asked("window.colors")).toHaveLength(1));
    expect(asked("window.colors")).toEqual([
      { gutter: variable("--background-gutter"), border: variable("--border-normal") },
    ]);
    const before = variable("--background-panel");
    settings.theme = "dracula";
    flushSync();
    expect(variable("--background-panel")).not.toBe(before);
    expect(asked("window.colors")).toHaveLength(2);
  });

  it("has the colours of the theme scripts are drawn in, and follows the settings", async () => {
    await showWindow(inWindow, {
      settings: '{"editor.alphaNotice": false, "appearance.codeTheme": "dracula"}',
    });
    const keyword = () => variable("--code-keyword").toLowerCase();
    await waitFor(() => expect(keyword()).toBe("#ff79c6"));
    settings.codeTheme = "nord";
    flushSync();
    await waitFor(() => expect(keyword()).toBe("#81a1c1"));
  });
});

describe("a key", () => {
  it("runs its command, and the browser does nothing with it", async () => {
    const { shell } = await showWindow();
    await shell.session.open("A");
    expect(await press("F10")).toBe(false);
    await dialog("Settings");
  });

  it("does nothing while its command cannot run, and is the browser's when it has none", async () => {
    const { asked } = await showWindow();
    expect(await press("s", { ctrlKey: true })).toBe(false);
    expect(await press("q", { ctrlKey: true })).toBe(true);
    expect(asked("map.save")).toEqual([]);
  });

  it("is a dialog's while one is open", async () => {
    const { shell, asked } = await showWindow({ "map.save": () => refused("failed") });
    await shell.session.open("A");
    await press("F10");
    await dialog("Settings");
    await press("s", { ctrlKey: true });
    expect(asked("map.save")).toEqual([]);
    await press("Escape");
    await noDialog();
    await press("s", { ctrlKey: true });
    expect(asked("map.save")).toHaveLength(1);
  });

  it("of one letter is for the page and not for a box, a popup or a pressed button", async () => {
    const grid = command("nextGrid", "G");
    const enter = command("thingProperties", "Enter");
    const { shell } = await showWindow({}, undefined, [
      aSubject("showTerrain", "Terrain Editor", grid, enter),
    ]);
    await shell.session.open("A");
    flushSync();
    const box = document.body.appendChild(document.createElement("input"));
    box.focus();
    await press("g");
    expect(grid.run).not.toHaveBeenCalled();
    box.blur();
    await press("g");
    expect(grid.run).toHaveBeenCalledOnce();

    button("Menu").focus();
    await press("Enter");
    expect(enter.run).not.toHaveBeenCalled();
    button("Menu").blur();
    await press("Enter");
    expect(enter.run).toHaveBeenCalledOnce();
    box.remove();
  });

  it("of what a box or an open panel has itself is theirs", async () => {
    const paste = { ...command("paste", "Ctrl+V"), boxHasIt: true, panelHasIt: true };
    const { shell } = await showWindow({}, undefined, [
      aSubject("showObjects", "Object Editor", paste),
    ]);
    await shell.session.open("A");
    flushSync();
    const panel = document.body.appendChild(document.createElement("div"));
    panel.dataset.popup = "";
    const inPanel = panel.appendChild(document.createElement("button"));
    const box = document.body.appendChild(document.createElement("input"));
    for (const element of [inPanel, box]) {
      element.focus();
      await press("v", { ctrlKey: true });
    }
    expect(paste.run).not.toHaveBeenCalled();
    box.blur();
    await press("v", { ctrlKey: true });
    expect(paste.run).toHaveBeenCalledOnce();
    panel.remove();
    box.remove();
  });

  it("of a copy is the browser's while text is selected", async () => {
    const copy = command("copy", "Ctrl+C");
    const { shell } = await showWindow({}, undefined, [
      aSubject("showObjects", "Object Editor", copy),
    ]);
    await shell.session.open("A");
    const text = document.body.appendChild(document.createElement("p"));
    text.textContent = "Footman";
    getSelection()?.selectAllChildren(text);
    expect(await press("c", { ctrlKey: true })).toBe(true);
    expect(copy.run).not.toHaveBeenCalled();
    getSelection()?.removeAllRanges();
    text.remove();
    await press("c", { ctrlKey: true });
    expect(copy.run).toHaveBeenCalledOnce();
  });

  describe("in what takes every key it gets", () => {
    /** An element with the focus that takes each key it sees, but for those of the commands it leaves. */
    function taker(leaves: string) {
      const seen: string[] = [];
      const around = document.body.appendChild(document.createElement("div"));
      around.dataset.leavesKeys = leaves;
      const box = around.appendChild(document.createElement("div"));
      box.tabIndex = 0;
      box.addEventListener("keydown", (event) => seen.push(event.key));
      box.focus();
      return { box, seen, remove: () => around.remove() };
    }
    const ctrl = { ctrlKey: true };

    it("is the window's where a text box leaves it too, as in an editor of code", async () => {
      const own = command("deleteObject", "Delete");
      const { shell, asked } = await showWindow(
        { "map.save": () => refused("failed") },
        undefined,
        [aSubject("showObjects", "Object Editor", own)],
      );
      await shell.session.open("A");
      const { seen, remove } = taker("");
      for (const [key, more] of [["s", ctrl], ["z", ctrl], ["x"], ["Delete"]] as const) {
        await press(key, more);
      }
      remove();
      expect(asked("map.save")).toHaveLength(1);
      expect(asked("map.undo")).toEqual([]);
      expect(own.run).not.toHaveBeenCalled();
      expect(seen).toEqual(["z", "x", "Delete"]);
    });

    it("is the window's only for the commands it names, as in a terminal", async () => {
      const { shell, asked } = await showWindow();
      await shell.session.open("A");
      const { seen, remove } = taker("commandPalette settings");
      await press("s", ctrl);
      expect(asked("map.save")).toEqual([]);
      await press("F10");
      await dialog("Settings");
      expect(seen).toEqual(["s"]);
      remove();
    });

    it("is its own while a dialog is open", async () => {
      const { shell } = await showWindow();
      shell.dialog = "about";
      flushSync();
      await screen.findByRole("dialog");
      const { box, seen, remove } = taker("");
      await fireEvent.keyDown(box, { key: "F10" });
      remove();
      expect(seen).toEqual(["F10"]);
      expect(shell.dialog).toBe("about");
    });
  });

  it("of Esc lets go of a button, whose ring would show from then on", async () => {
    await showWindow();
    button("Menu").focus();
    await press("Escape");
    expect(document.activeElement).toBe(document.body);
  });
});

describe("saving, undo and redo", () => {
  it("say what they did in the status bar", async () => {
    const saved = { written: ["war3map.w3u"], backup: "", note: "" };
    const { shell } = await showWindow({
      "map.save": () => answered(saved),
      "map.undo": () => answered(true),
      "map.redo": () => answered(false),
    });
    await shell.session.open("A");
    await press("s", { ctrlKey: true });
    await waitFor(() => expect(status()).toBe("Saved 1 file"));
    await press("z", { ctrlKey: true });
    await waitFor(() => expect(status()).toBe("Undone"));
    await press("z", { ctrlKey: true, shiftKey: true });
    await waitFor(() => expect(status()).toBe("Nothing to redo"));
  });

  it("leave undo to a box", async () => {
    const { shell, asked } = await showWindow({ "map.undo": () => answered(true) });
    await shell.session.open("A");
    const box = document.body.appendChild(document.createElement("textarea"));
    box.focus();
    await press("z", { ctrlKey: true });
    box.remove();
    expect(asked("map.undo")).toEqual([]);
  });
});

describe("the menu", () => {
  const item = (name: RegExp) => screen.findByRole("menuitem", { name });
  const isOff = async (name: RegExp) => (await item(name)).hasAttribute("data-disabled");

  it("has what can be done with a map, with its keys, and what cannot be done now is off", async () => {
    const { shell, core } = await showWindow();
    await fireEvent.click(button("Menu"));
    expect(
      (await screen.findAllByRole("menuitem")).map((each) => each.textContent?.trim()),
    ).toEqual([
      "Open Folder",
      "Open Archive (.w3x, .w3m) Ctrl O",
      "Reload the map from disk",
      "Save Ctrl S",
      "Settings F10",
      "Command Palette Ctrl Shift P",
      "About",
    ]);
    expect(await isOff(/^Open Folder/)).toBe(false);
    expect(await isOff(/^Reload/)).toBe(true);
    expect(await isOff(/^Save/)).toBe(true);
    await fireEvent.click(button("Menu"));

    await shell.session.open("A");
    await fireEvent.click(button("Menu"));
    expect(await isOff(/^Reload/)).toBe(false);
    expect(await isOff(/^Save/)).toBe(true);
    await fireEvent.click(button("Menu"));

    core.tell(changed(stateOf(2, true)));
    await fireEvent.click(button("Menu"));
    expect(await isOff(/^Save/)).toBe(false);
  });

  it("opens and closes with its button, and runs what is picked", async () => {
    await showWindow();
    await fireEvent.click(button("Menu"));
    await item(/^About/);
    await fireEvent.click(button("Menu"));
    await waitFor(() => expect(screen.queryByRole("menu")).toBeNull());
    await fireEvent.click(button("Menu"));
    await fireEvent.click(await item(/^About/));
    await dialog("About");
  });
});

describe("the pages", () => {
  it("each have a button, which is off while no map is open", async () => {
    const { shell } = await showWindow();
    expect(button("Object Editor").disabled).toBe(true);
    await shell.session.open("A");
    flushSync();
    expect(button("Terrain Editor").ariaPressed).toBe("true");
    await fireEvent.click(button("Object Editor"));
    expect(shell.page?.name).toBe("Object Editor");
    expect([button("Terrain Editor").ariaPressed, button("Object Editor").ariaPressed]).toEqual([
      "false",
      "true",
    ]);
  });

  it("that have nothing to show have a button that is off and says why, and stay if they show", async () => {
    const scripts = aSubject("showScripts", "Script Editor");
    const why = new SvelteMap([["scripts", "No script is open"]]);
    scripts.page.empty = () => why.get("scripts") ?? "";
    const { shell } = await showWindow({}, undefined, [
      aSubject("showTerrain", "Terrain"),
      scripts,
    ]);
    await shell.session.open("A");
    flushSync();
    expect(button("Script Editor")).toMatchObject({ disabled: true, title: "No script is open" });
    expect(shell.offers().map(({ id }) => id)).not.toContain("showScripts");
    why.clear();
    flushSync();
    expect(button("Script Editor")).toMatchObject({ disabled: false, title: "Script Editor" });
    await fireEvent.click(button("Script Editor"));
    why.set("scripts", "No script is open");
    flushSync();
    expect(button("Script Editor")).toMatchObject({ disabled: true, ariaPressed: "true" });
    expect(shell.page).toBe(scripts.page);
  });
});

it("a page's button in the header sends what is typed first", async () => {
  const { shell } = await showWindow();
  await shell.session.open("A");
  flushSync();
  const shown: (string | undefined)[] = [];
  const stop = typing(() => shown.push(shell.page?.name));
  await fireEvent.click(button("Object Editor"));
  stop();
  expect([...shown, shell.page?.name]).toEqual(["Terrain Editor", "Object Editor"]);
});

it("the page that shows has its tools in the header", async () => {
  const terrain = aSubject("showTerrain", "Terrain Editor");
  terrain.page.tools = view(Popover, {
    label: "Brushes",
    anchor: document.body,
    onclose: () => {},
    children: (() => {}) as never,
  });
  const { shell } = await showWindow({}, undefined, [
    terrain,
    aSubject("showObjects", "Object Editor"),
  ]);
  const tools = () => screen.queryByRole("dialog", { name: "Brushes" });
  expect(tools()).toBeNull();
  await shell.session.open("A");
  flushSync();
  expect(tools()).toBeTruthy();
  await fireEvent.click(button("Object Editor"));
  await waitFor(() => expect(tools()).toBeNull());
});

describe("the panel under the pages", () => {
  async function withPanel() {
    const toggle = command("terminal", "Ctrl+`");
    const setting = view(Heading, { text: "Its setting" });
    const panel = { name: "Terminal", toggle, view: view(Heading, { text: "A shell" }), setting };
    return { toggle, ...(await showWindow({}, undefined, undefined, panel)) };
  }

  it("is there with no map too, and stays when another page shows", async () => {
    const { shell } = await withPanel();
    const shown = screen.getByText("A shell");
    await shell.session.open("A");
    flushSync();
    await fireEvent.click(button("Object Editor"));
    expect(screen.getByText("A shell")).toBe(shown);
  });

  it("shows and hides with its key, from the menu and from the palette", async () => {
    const { toggle } = await withPanel();
    await press("`", { ctrlKey: true });
    expect(toggle.run).toHaveBeenCalledTimes(1);

    await fireEvent.click(button("Menu"));
    await fireEvent.click(await screen.findByRole("menuitem", { name: "Terminal Ctrl `" }));
    expect(toggle.run).toHaveBeenCalledTimes(2);

    await press("P", { ctrlKey: true, shiftKey: true });
    await fireEvent.click(await screen.findByRole("option", { name: /^Does terminal/ }));
    await waitFor(() => expect(toggle.run).toHaveBeenCalledTimes(3));
  });

  it("has its setting among the general ones", async () => {
    await withPanel();
    await press("F10");
    within(await dialog("Settings")).getByText("Its setting");
  });
});

describe("the title bar", () => {
  it("says what the open map is and where", async () => {
    const info = mapAt("C:\\Maps\\Arena", { title: "|cffff0000Troll|r Arena", expansion: true });
    await showWindow({ "map.current": () => answered({ map: info, state: stateOf(1) }) });
    for (const text of ["Troll Arena", "Folder", "Expansion", "C:\\Maps\\Arena"])
      expect(screen.getByText(text)).toBeTruthy();
    expect(screen.getByTitle("A Frozen Throne (expansion) map")).toBeTruthy();
  });

  it("has the window's buttons, but not in a browser", async () => {
    const done = () => answered();
    const { asked, core } = await showWindow({
      ...inWindow,
      "window.minimize": done,
      "window.maximize": done,
      "window.close": done,
    });
    await fireEvent.click(button("Minimize"));
    await fireEvent.click(button("Maximize"));
    core.tell({ event: "window.changed", payload: { maximized: true } });
    flushSync();
    await fireEvent.click(button("Restore"));
    await fireEvent.click(button("Close"));
    expect(asked("window.minimize")).toHaveLength(1);
    expect(asked("window.maximize")).toHaveLength(2);
    expect(asked("window.close")).toHaveLength(1);
    cleanup();
    await showWindow();
    expect(screen.queryByRole("button", { name: "Close" })).toBeNull();
  });

  describe("walks through the places visited", () => {
    async function visited(...keys: string[]) {
      const window = await showWindow();
      await window.shell.session.open("A");
      for (const key of keys)
        window.shell.visit({ key, name: () => `Unit ${key}`, note: key, show: vi.fn() });
      flushSync();
      return () => [window.shell.history.behind.length, window.shell.history.ahead.length];
    }

    it("a step at a click, or with the mouse's own buttons", async () => {
      const steps = await visited("a", "b", "c");
      expect(button("Forward").disabled).toBe(true);
      await fireEvent.click(button("Back"));
      expect(steps()).toEqual([1, 1]);
      await fireEvent.click(button("Forward"));
      expect(steps()).toEqual([2, 0]);
      await fireEvent.mouseUp(document.body, { button: 3 });
      expect(steps()).toEqual([1, 1]);
      await fireEvent.mouseUp(document.body, { button: 4 });
      expect(steps()).toEqual([2, 0]);
    });

    it("not with the mouse's own buttons while a dialog is open", async () => {
      const steps = await visited("a", "b");
      await press("F10");
      await dialog("Settings");
      await fireEvent.mouseUp(document.body, { button: 3 });
      expect(steps()).toEqual([1, 0]);
    });

    it("any number of steps from the list, which holding an arrow down opens", async () => {
      const steps = await visited("a", "b", "c");
      vi.useFakeTimers();
      await fireEvent.pointerDown(button("Back"), { button: 0 });
      vi.advanceTimersByTime(450);
      vi.useRealTimers();
      await fireEvent.click(button("Back"));
      const items = await screen.findAllByRole("menuitem");
      expect(steps()).toEqual([2, 0]);
      expect(items.map((each) => each.textContent?.trim())).toEqual(["Unit b b", "Unit a a"]);
      await fireEvent.click(items[1] as HTMLElement);
      expect(steps()).toEqual([0, 2]);
    });

    it("from the list a right click opens, which a press on the arrow closes", async () => {
      const steps = await visited("a", "b");
      await fireEvent.contextMenu(button("Back"));
      await screen.findByRole("menu", { name: "History" });
      const back = screen.getByLabelText("Back");
      await fireEvent.pointerDown(back, { button: 0 });
      await fireEvent.click(back);
      await waitFor(() => expect(screen.queryByRole("menu")).toBeNull());
      expect(steps()).toEqual([1, 0]);
    });
  });
});

describe("the status bar", () => {
  const options = {
    dataSet: "Custom",
    dataVersion: "Frozen Throne",
    values: "custom_v1",
    objects: "base",
  };
  const open = (more: object) => ({
    "map.current": () => answered({ map: mapAt("A", more), state: stateOf(1) }),
  });

  it("names the game's data and the tables the map reads", async () => {
    await showWindow(open({ options }));
    const text = screen.getByText("Game data Warcraft III · custom_v1");
    expect(text.title).toBe(
      "C:\\Warcraft III\nCustom · Frozen Throne: the values of custom_v1, the objects of the base tables.",
    );
    cleanup();
    await showWindow(open({}));
    expect(screen.getByText("Game data Warcraft III · base tables")).toBeTruthy();
  });

  it("says what of the map is not saved", async () => {
    const [terrain, objects] = [
      aSubject("showTerrain", "Terrain Editor"),
      aSubject("showObjects", "Object Editor"),
    ];
    const { shell, core } = await showWindow({}, undefined, [terrain, objects]);
    await shell.session.open("A");
    flushSync();
    expect(screen.getByText("No unsaved changes")).toBeTruthy();
    core.tell(changed(stateOf(2, true)));
    flushSync();
    expect(screen.getByText("● Unsaved changes")).toBeTruthy();
    terrain.changed = () => "terrain";
    objects.changed = ({ parts }) => `${parts.objects?.changes} object`;
    core.tell(changed(stateOf(3, true)));
    flushSync();
    expect(screen.getByText("● Terrain and 1 object changed, not saved")).toBeTruthy();
  });

  it("shows what a save warns of until it is closed, and says that it does until a save does not", async () => {
    let note = "The script was left as it was.\nThe triggers too.";
    const saves = { "map.save": () => answered({ written: ["war3map.w3r"], backup: "", note }) };
    const { shell } = await showWindow({ ...open({ problems: ["One file is odd."] }), ...saves });
    const list = (name: string) => screen.queryByRole("region", { name });
    const warnings = () => list("Warnings of the last save");
    expect(list("Map problems")).toBeTruthy();

    await shell.session.save();
    await waitFor(() => expect(warnings()).toBeTruthy());
    expect(within(warnings() as HTMLElement).getAllByRole("listitem")).toHaveLength(2);
    expect(list("Map problems")).toBeNull();
    expect(status()).toBe("Saved 1 file");

    await press("Escape");
    expect(warnings()).toBeNull();
    await shell.session.save();
    flushSync();
    expect(warnings()).toBeNull();
    await fireEvent.click(button("Last save: 2 warnings"));
    expect(warnings()).toBeTruthy();
    await fireEvent.click(button("1 map problem"));
    expect([warnings(), !!list("Map problems")]).toEqual([null, true]);

    note = "The triggers too.";
    await shell.session.save();
    await waitFor(() => expect(warnings()).toBeTruthy());
    note = "";
    await shell.session.save();
    await waitFor(() => expect(warnings()).toBeNull());
    expect(screen.queryByRole("button", { name: /^Last save/ })).toBeNull();
  });

  it("shows a map's problems when it opens, until they are closed", async () => {
    await showWindow(open({ problems: ["One file is odd."] }));
    const list = () => screen.queryByRole("region", { name: "Map problems" });
    expect(list()?.textContent).toContain("One file is odd.");
    await press("Escape");
    expect(list()).toBeNull();
    await fireEvent.click(button("1 map problem"));
    expect(list()).toBeTruthy();
    await fireEvent.click(button("Close"));
    expect(list()).toBeNull();
  });

  it("names the keys to undo with while it has nothing to say", async () => {
    const { shell } = await showWindow(open({}));
    const keys = "Undo Ctrl Z · Redo Ctrl Y";
    expect(screen.getByText(keys)).toBeTruthy();
    shell.say("Saved");
    flushSync();
    expect(screen.queryByText(keys)).toBeNull();
  });

  it("has a mark while the core works for more than a moment and the window has the focus", async () => {
    const { shell } = await showWindow({ "map.undo": () => answered(true) });
    await shell.session.open("A");
    vi.useFakeTimers();
    const focus = vi.spyOn(document, "hasFocus").mockReturnValue(true);
    const mark = (after: number) => {
      vi.advanceTimersByTime(after);
      flushSync();
      return screen.queryByText("Loading…") !== null;
    };
    // The answer comes by a timer too, so it is held back.
    const later = vi.spyOn(globalThis, "setTimeout").mockReturnValue(0 as never);
    void shell.session.undo();
    flushSync();
    expect(mark(100)).toBe(false);
    expect(mark(100)).toBe(true);
    focus.mockReturnValue(false);
    expect(mark(100)).toBe(false);
    later.mockRestore();
    focus.mockRestore();
    vi.useRealTimers();
  });
});

describe("reading the map again", () => {
  it("asks first, and says what would be lost", async () => {
    const { shell, core, asked } = await showWindow({
      "map.reload": () => answered(mapAt("A"), changed(stateOf(5))),
    });
    await shell.session.open("A");
    void shell.command("reload").run();
    const asks = await dialog("Reload the map from disk?");
    expect(within(asks).queryByText(/unsaved changes/)).toBeNull();
    core.tell(changed(stateOf(2, true)));
    flushSync();
    within(asks).getByText("The map has unsaved changes: reloading drops them.");
    await fireEvent.click(within(asks).getByRole("button", { name: "Reload" }));
    await waitFor(() => expect(status()).toBe("Reloaded the map from disk"));
    expect(asked("map.reload")).toEqual([{ discard: true }]);
    await noDialog();
  });
});
