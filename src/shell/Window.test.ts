// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { flushSync } from "svelte";
import { SvelteMap } from "svelte/reactivity";
import { afterEach, describe, expect, it, vi } from "vitest";
import { answered, mapAt, refused } from "../bridge/testing.ts";
import { Heading, typing, view } from "../controls/index.ts";
import { settings } from "../settings/index.ts";
import { aSubject, changed, command, game, press, showWindow, stateOf } from "./testing.ts";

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
    expect(await press(",", { ctrlKey: true })).toBe(false);
    await dialog("Preferences");
  });

  it("goes by its place where the keyboard has another character there, and no command has that", async () => {
    const { shell } = await showWindow();
    await shell.session.open("A");
    const [smaller, own] = [command("brushSmaller", "["), command("nextGrid", "Shift+Ä")];
    shell.commands.push(smaller, own);
    await press("å", { code: "BracketLeft" });
    expect(smaller.run).toHaveBeenCalledOnce();
    await press("Ä", { code: "BracketLeft", shiftKey: true });
    expect([smaller.run, own.run].map((run) => vi.mocked(run).mock.calls.length)).toEqual([1, 1]);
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
    await press(",", { ctrlKey: true });
    await dialog("Preferences");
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

    button("File").focus();
    await press("Enter");
    expect(enter.run).not.toHaveBeenCalled();
    button("File").blur();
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
      await press(",", { ctrlKey: true });
      await dialog("Preferences");
      expect(seen).toEqual(["s"]);
      remove();
    });

    it("is its own while a dialog is open", async () => {
      const { shell } = await showWindow();
      shell.dialog = "about";
      flushSync();
      await screen.findByRole("dialog");
      const { box, seen, remove } = taker("");
      await fireEvent.keyDown(box, { key: ",", ctrlKey: true });
      remove();
      expect(seen).toEqual([","]);
      expect(shell.dialog).toBe("about");
    });
  });

  it("of Esc lets go of a button, whose ring would show from then on", async () => {
    await showWindow();
    button("File").focus();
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

describe("the menus", () => {
  const item = (name: RegExp) => screen.findByRole("menuitem", { name });
  const isOff = async (name: RegExp) => (await item(name)).hasAttribute("data-disabled");
  const names = async () =>
    (await screen.findAllByRole("menuitem")).map((each) =>
      each.textContent?.trim().replace(/\s+/g, " "),
    );

  it("have the commands, with their keys, and what cannot be done now is off", async () => {
    const { shell } = await showWindow();
    await fireEvent.click(button("File"));
    expect(await names()).toEqual([
      "New Map… Ctrl N",
      "Open Map… Ctrl O",
      "Open Folder… Ctrl Shift O",
      "Save Map Ctrl S",
      "Save Map As… Ctrl Shift S",
      "Reload Map from Disk",
      "Preferences Ctrl ,",
    ]);
    expect(await isOff(/^Open Folder/)).toBe(false);
    expect(await isOff(/^Reload/)).toBe(true);
    expect(await isOff(/^Save Map Ctrl/)).toBe(true);
    await fireEvent.click(button("File"));

    await shell.session.open("A");
    await fireEvent.click(button("File"));
    expect(await isOff(/^Reload/)).toBe(false);
    expect(await isOff(/^Save Map Ctrl/)).toBe(false);
  });

  it("have those of the page that shows, and those that count on every page", async () => {
    const own = (id: string, menu: "edit.1" | "map.1") => ({ ...command(id), menu });
    const terrain = aSubject("showTerrain", "Terrain Editor", own("turnThing", "edit.1"));
    terrain.everywhere = [own("mapBounds", "map.1")];
    const { shell } = await showWindow({}, undefined, [
      terrain,
      aSubject("showObjects", "Object Editor", own("rename", "edit.1")),
    ]);
    await shell.session.open("A");
    flushSync();
    const all = (menu: "edit" | "map") =>
      shell.menuOf(menu).flatMap((each) => (each === "line" ? [] : each.name));
    expect(all("edit")).toEqual(["Does turnThing", "Undo", "Redo"]);
    shell.show("showObjects");
    expect(all("edit")).toEqual(["Does rename", "Undo", "Redo"]);
    expect(all("map")).toEqual(["Does mapBounds"]);
  });

  it("have the maps opened last, but for the one that is open and those that are gone", async () => {
    const maps = [
      { path: "C:\\Maps\\Arena", found: true, archive: false },
      { path: "C:\\Maps\\Gone", found: false, archive: false },
    ];
    const { shell } = await showWindow({ "settings.recentMaps": () => answered(maps) });
    await waitFor(() => expect(shell.recent.maps).toHaveLength(2));
    await fireEvent.click(button("File"));
    // They are between what saves the map and the preferences.
    const all = shell.menuOf("file").map((each) => (each === "line" ? "" : each.name));
    expect(all.slice(-5)).toEqual(["Reload Map from Disk", "", "Arena", "", "Preferences"]);
    await fireEvent.click(await item(/^Arena/));
    await waitFor(() => expect(shell.map?.info.path).toBe("C:\\Maps\\Arena"));
    await shell.session.open("C:\\Maps\\Other");
    flushSync();
    await waitFor(() => expect(screen.queryByRole("menu")).toBeNull());
    await fireEvent.click(button("File"));
    expect((await names()).filter((name) => name?.includes("C:\\Maps"))).toEqual([
      "Arena C:\\Maps",
    ]);
  });

  it("open and close with their titles, run what is picked, and change with the arrows", async () => {
    await showWindow();
    await fireEvent.click(button("Help"));
    await item(/^About/);
    await fireEvent.click(button("Help"));
    await waitFor(() => expect(screen.queryByRole("menu")).toBeNull());
    await fireEvent.click(button("File"));
    await fireEvent.keyDown(await screen.findByRole("menu", { name: "File" }), {
      key: "ArrowLeft",
    });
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

it("a page's button sends what is typed first", async () => {
  const { shell } = await showWindow();
  await shell.session.open("A");
  flushSync();
  const shown: (string | undefined)[] = [];
  const stop = typing(() => shown.push(shell.page?.name));
  await fireEvent.click(button("Object Editor"));
  stop();
  expect([...shown, shell.page?.name]).toEqual(["Terrain Editor", "Object Editor"]);
});

describe("the areas", () => {
  const area = (text: string) => view(Heading, { text });
  function twoPages() {
    const terrain = aSubject("showTerrain", "Terrain Editor");
    Object.assign(terrain.page, {
      toolbar: area("Brushes"),
      contents: area("Units"),
      shelf: area("Tiles"),
      inspector: area("Footman"),
    });
    return [terrain, aSubject("showObjects", "Object Editor")];
  }
  const shown = () =>
    ["Brushes", "Units", "Tiles", "Footman"].filter((text) => screen.queryByText(text));
  const folder = (state: object | null = null) => ({
    settings: '{"editor.alphaNotice": false}',
    state: state && JSON.stringify(state),
  });

  async function withMap(...how: Parameters<typeof showWindow>) {
    const window = await showWindow(...how);
    await window.shell.session.open("A");
    flushSync();
    return window;
  }

  it("are those the page names, and none while no map is open", async () => {
    const { shell } = await showWindow({}, undefined, twoPages());
    expect(shown()).toEqual([]);
    await shell.session.open("A");
    flushSync();
    expect(shown()).toEqual(["Brushes", "Units", "Tiles", "Footman"]);
    await fireEvent.click(button("Object Editor"));
    expect(shown()).toEqual([]);
  });

  it("fold away and come back, with a key or a button, and are found so again", async () => {
    const { asked } = await withMap({}, undefined, twoPages());
    await press("j", { ctrlKey: true });
    expect(shown()).toEqual(["Brushes", "Units", "Footman"]);
    await fireEvent.click(button("Show or hide the Inspector"));
    expect(shown()).toEqual(["Brushes", "Units"]);
    await press("j", { ctrlKey: true });
    expect(shown()).toEqual(["Brushes", "Units", "Tiles"]);
    const kept = { showTerrain: { sizes: {}, folded: ["inspector"] } };
    expect(asked("settings.keep").at(-1)).toEqual({ key: "areas", value: kept });
    cleanup();
    await withMap({}, folder({ areas: kept }), twoPages());
    expect(shown()).toEqual(["Brushes", "Units", "Tiles"]);
  });

  it("fold away all at once with F11, and only those come back that showed", async () => {
    const { shell } = await withMap({}, undefined, twoPages());
    const all = shown();
    await press("F11");
    expect(shown()).toEqual(["Brushes"]);
    await press("F11");
    expect(shown()).toEqual(all);
    shell.areas.toggle("inspector");
    await press("F11");
    await press("F11");
    expect([shown().length, shell.areas.isFolded("inspector")]).toEqual([3, true]);
    // Folded one by one, they all come back.
    for (const area of ["contents", "shelf"] as const) shell.areas.toggle(area);
    await press("F11");
    expect([shown().length, shell.areas.isFolded("inspector")]).toEqual([3, true]);
  });

  it("are not offered where the page has none", async () => {
    const { shell } = await withMap({}, undefined, twoPages());
    const offered = () => shell.offers().some(({ id }) => id === "shelfPanel");
    expect(offered()).toBe(true);
    await fireEvent.click(button("Object Editor"));
    expect(offered()).toBe(false);
    expect(screen.queryByRole("button", { name: "Show or hide the Shelf" })).toBeNull();
  });

  it("leave the stage the widest in a small window, unless they were made wider", async () => {
    const { shell } = await withMap({}, undefined, twoPages());
    const { areas } = shell;
    const beside = () => [areas.size("contents"), areas.size("inspector")];
    const wide = window.innerWidth;
    const resize = (width: number) => {
      window.innerWidth = width;
      window.dispatchEvent(new Event("resize"));
      flushSync();
    };
    resize(1500);
    expect(beside()).toEqual([270, 290]);
    areas.resize("contents", 300);
    resize(900);
    expect(beside()).toEqual([300, 225]);
    areas.reset("contents");
    expect(beside()).toEqual([243, 225]);
    resize(wide);
  });

  it("change size with a drag, are kept once it ends, and are as usual after a double click", async () => {
    const { asked, shell } = await withMap({}, undefined, twoPages());
    const edge = screen.getByTitle(/^Drag to change the size of Contents/);
    edge.setPointerCapture = () => {};
    const at = (clientX: number) => ({ clientX, pointerId: 1 });
    await fireEvent.pointerDown(edge, at(270));
    await fireEvent.pointerMove(edge, at(320));
    expect(shell.areas.size("contents")).toBe(320);
    const keptAreas = () =>
      (asked("settings.keep") as { key: string }[]).filter(({ key }) => key === "areas");
    expect(keptAreas()).toEqual([]);
    await fireEvent.pointerUp(edge, at(320));
    await fireEvent.pointerMove(edge, at(400));
    const kept = { showTerrain: { sizes: { contents: 320 }, folded: [] } };
    expect(keptAreas()).toEqual([{ key: "areas", value: kept }]);
    await fireEvent.dblClick(edge);
    expect(shell.areas.size("contents")).toBe(270);
  });

  it("are as usual when what was kept of them is odd", async () => {
    const areas = { showTerrain: { sizes: { contents: "wide", shelf: 3 }, folded: "all" } };
    const { shell } = await withMap({}, folder({ areas }), twoPages());
    expect([shell.areas.size("contents"), shell.areas.size("shelf")]).toEqual([270, 230]);
    expect(shown()).toHaveLength(4);
  });
});

/** The console's commands that play the map. */
const plays = () => [command("play", "F5"), command("stopGame")];

describe("the console", () => {
  async function withConsole(open = false) {
    const terminal = { ...command("terminal", "Ctrl+`"), menu: "view.8" as const };
    const console = {
      open,
      commands: [terminal, command("console"), ...plays()],
      playing: false,
      close: vi.fn(),
      showProblems: vi.fn(),
      view: view(Heading, { text: "A shell" }),
      setting: view(Heading, { text: "Its setting" }),
    };
    return { terminal, console, ...(await showWindow({}, undefined, undefined, console)) };
  }

  it("is there with no map too, and stays when another page shows", async () => {
    const { shell } = await withConsole(true);
    const shown = screen.getByText("A shell");
    await shell.session.open("A");
    flushSync();
    await fireEvent.click(button("Object Editor"));
    expect(screen.getByText("A shell")).toBe(shown);
  });

  it("covers the shelf, which is there again behind it", async () => {
    const terrain = aSubject("showTerrain", "Terrain Editor");
    terrain.page.shelf = view(Heading, { text: "Tiles" });
    const state = new SvelteMap([["open", true]]);
    const { shell } = await showWindow({}, undefined, [terrain], {
      get open() {
        return state.get("open") === true;
      },
      commands: [command("console"), ...plays()],
      playing: false,
      close: () => {},
      showProblems: () => {},
      view: view(Heading, { text: "A shell" }),
      setting: view(Heading, { text: "Its setting" }),
    });
    await shell.session.open("A");
    flushSync();
    const hidden = (text: string) => screen.getByText(text).closest(".hidden") !== null;
    expect([hidden("Tiles"), hidden("A shell")]).toEqual([true, false]);
    state.set("open", false);
    flushSync();
    expect([hidden("Tiles"), hidden("A shell")]).toEqual([false, true]);
  });

  it("shows and hides with its key, from the menu and from the palette", async () => {
    const { terminal } = await withConsole();
    await press("`", { ctrlKey: true });
    expect(terminal.run).toHaveBeenCalledTimes(1);

    await fireEvent.click(button("View"));
    await fireEvent.click(await screen.findByRole("menuitem", { name: "Does terminal Ctrl `" }));
    expect(terminal.run).toHaveBeenCalledTimes(2);

    await press("P", { ctrlKey: true, shiftKey: true });
    await fireEvent.click(await screen.findByRole("option", { name: /^Does terminal/ }));
    await waitFor(() => expect(terminal.run).toHaveBeenCalledTimes(3));
  });

  it("has its setting among the general ones", async () => {
    await withConsole();
    await press(",", { ctrlKey: true });
    within(await dialog("Preferences")).getByText("Its setting");
  });
});

describe("the top bar", () => {
  it("plays the map, and closes the game once one runs", async () => {
    const [play = command("play"), stop = command("stopGame")] = plays();
    const now = new SvelteMap([
      ["playing", false],
      ["ready", false],
    ]);
    const { shell } = await showWindow({}, undefined, undefined, {
      open: false,
      get playing() {
        return now.get("playing") === true;
      },
      commands: [command("console"), { ...play, ready: () => now.get("ready") === true }, stop],
      close: () => {},
      showProblems: () => {},
      view: view(Heading, { text: "A shell" }),
      setting: view(Heading, { text: "Its setting" }),
    });
    await shell.session.open("A");
    flushSync();
    expect(button("Does play").hasAttribute("disabled")).toBe(true);
    now.set("ready", true);
    flushSync();
    await fireEvent.click(button("Does play"));
    expect(play.run).toHaveBeenCalledTimes(1);
    expect(screen.queryByRole("button", { name: "Does stopGame" })).toBeNull();
    now.set("playing", true);
    flushSync();
    await fireEvent.click(button("Does stopGame"));
    expect(stop.run).toHaveBeenCalledTimes(1);
  });

  it("says which map is open, and where in its tooltip", async () => {
    const info = mapAt("C:\\Maps\\Arena", { title: "|cffff0000Troll|r Arena", expansion: true });
    await showWindow({ "map.current": () => answered({ map: info, state: stateOf(1) }) });
    expect(screen.getByTitle("C:\\Maps\\Arena").textContent?.trim()).toBe("Troll Arena");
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
      await press(",", { ctrlKey: true });
      await dialog("Preferences");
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
      const names = items.map((each) => each.textContent?.trim().replace(/\s+/g, " "));
      expect(names).toEqual(["Unit b b", "Unit a a"]);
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

  it("names another folder only while that loads", async () => {
    const { core } = await showWindow(open({}));
    const tell = (more: object) => {
      core.tell({ event: "gameData.changed", payload: { ...game, next: "D:\\War3", ...more } });
      flushSync();
    };
    tell({ version: 3 });
    screen.getByText("Loading the game data from War3…");
    screen.getByText("Loading the game data…");
    tell({ version: 4, error: "No game here." });
    screen.getByText("Game data Warcraft III · base tables");
    expect(screen.queryByText("Loading the game data…")).toBeNull();
  });

  it("says what of the map is not saved", async () => {
    const [terrain, objects] = [
      aSubject("showTerrain", "Terrain Editor"),
      aSubject("showObjects", "Object Editor"),
    ];
    const { shell, core } = await showWindow({}, undefined, [terrain, objects]);
    await shell.session.open("A");
    flushSync();
    const dot = () => screen.getByRole("img").title;
    expect(dot()).toBe("No unsaved changes");
    core.tell(changed(stateOf(2, true)));
    flushSync();
    expect(dot()).toBe("Unsaved changes");
    terrain.changed = () => "Terrain";
    objects.changed = ({ parts }) => (parts.objects?.changes ? "Objects" : "");
    core.tell(changed(stateOf(3, true)));
    flushSync();
    expect(dot()).toBe("Terrain, Objects");
  });

  it("counts the map's problems and what a save warns of, and a click shows them in the console", async () => {
    let note = "The script was left as it was.\nThe triggers too.";
    const saves = { "map.save": () => answered({ written: ["war3map.w3r"], backup: "", note }) };
    const showProblems = vi.fn();
    const console = {
      open: false,
      commands: [command("console"), ...plays()],
      playing: false,
      close: vi.fn(),
      showProblems,
      view: view(Heading, { text: "A shell" }),
      setting: view(Heading, { text: "Its setting" }),
    };
    const { shell } = await showWindow(
      { ...open({ problems: ["One file is odd."] }), ...saves },
      undefined,
      undefined,
      console,
    );
    expect(shell.problems).toEqual(["One file is odd."]);
    // Nothing opens by itself.
    expect(showProblems).not.toHaveBeenCalled();
    await fireEvent.click(button("1 map problem"));
    expect(showProblems).toHaveBeenCalledTimes(1);

    await shell.session.save();
    flushSync();
    expect(status()).toBe("Saved 1 file");
    expect(shell.warnings).toHaveLength(2);
    await fireEvent.click(button("Last save: 2 warnings"));
    expect(showProblems).toHaveBeenCalledTimes(2);

    note = "";
    await shell.session.save();
    flushSync();
    expect(screen.queryByRole("button", { name: /^Last save/ })).toBeNull();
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
    // What is done after it waits for it.
    for (const [answer] of later.mock.calls) (answer as () => void)();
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
