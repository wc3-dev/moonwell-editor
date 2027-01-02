// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/svelte";
import { createRawSnippet, flushSync } from "svelte";
import { SvelteMap } from "svelte/reactivity";
import { afterEach, describe, expect, it, vi } from "vitest";
import { answered, mapAt, refused } from "../bridge/testing.ts";
import {
  allMade,
  type Command,
  Dialog,
  Heading,
  icons,
  NumberInput,
  type PageSubject,
  Select,
  type Shell,
  type Subject,
  sendTyped,
  typing,
  view,
} from "../controls/index.ts";
import { remembered, settings } from "../settings/index.ts";
import type { EditorShell } from "./shell.svelte.ts";
import {
  about,
  aSubject,
  askedOf,
  changed,
  command,
  game,
  press,
  showWindow,
  stateOf,
} from "./testing.ts";

afterEach(cleanup);

const button = (name: string | RegExp) => screen.getByRole("button", { name }) as HTMLButtonElement;
const status = () => screen.getByRole("status").textContent?.trim();
const dialog = (name: string) => screen.findByRole("dialog", { name });
const tab = (name: string) => screen.getByRole<HTMLButtonElement>("tab", { name });
const noDialog = () => waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
const variable = (name: string) => document.documentElement.style.getPropertyValue(name);

const inWindow = {
  "window.state": () => answered({ maximized: false }),
  "window.painted": () => answered(),
  "window.scale": () => answered(),
  "window.colors": () => answered(),
};

/** A subject with settings of the map in the place of a page. */
const withSettings = (shell: Shell, ...commands: Command[]): Subject => ({
  settings: {
    id: "water",
    name: "Map Settings",
    ready: () => shell.map !== null && !shell.opening,
    groups: [{ entries: [{ id: "depth", name: "Depth", icon: icons.water }] }],
    shown: "depth",
    show: vi.fn(),
    view: view(Heading, { text: "Deep water" }),
    fills: true,
  },
  commands,
  everywhere: [
    {
      ...command("mapSettings", "Ctrl+."),
      menu: "file.4",
      ready: () => shell.map !== null,
      run: () => shell.showSettings("water"),
    },
  ],
});

describe("the window", () => {
  it("is called after the open map", async () => {
    const { shell } = await showWindow();
    expect(document.title).toBe("Moonwell Editor");
    await shell.session.open("C:\\Maps\\Arena");
    flushSync();
    expect(document.title).toBe("C:\\Maps\\Arena — Moonwell Editor");
  });

  it("opens with the beta notice until the settings turn it off", async () => {
    await showWindow({}, {});
    const notice = await dialog("Moonwell Editor is beta software, use with caution");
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

  it("has the background of the theme scripts are drawn in, and follows the settings", async () => {
    await showWindow(inWindow, {
      settings: '{"editor.alphaNotice": false, "appearance.codeTheme": "dracula"}',
    });
    const background = () => variable("--code-bg").toLowerCase();
    await waitFor(() => expect(background()).toBe("#282a36"));
    settings.codeTheme = "nord";
    flushSync();
    await waitFor(() => expect(background()).toBe("#2e3440"));
  });
});

describe("the notice of a newer version", () => {
  const newer = {
    version: "0.6.0",
    page: "https://github.com/wc3-dev/moonwell-editor/releases/0.6",
  };
  const name = "Version 0.6.0 is available";
  const link = () => screen.findByRole<HTMLAnchorElement>("link", { name });
  const none = () => waitFor(() => expect(screen.queryByRole("link")).toBeNull());

  it("leads to its page, which opens beside the editor", async () => {
    await showWindow({ "updates.look": () => answered(newer) });
    const { href, target } = await link();
    expect([href, target]).toEqual([newer.page, "_blank"]);
  });

  it("comes once GitHub has answered, and goes for good when it is dismissed", async () => {
    const { core, asked } = await showWindow({ "updates.dismiss": () => answered() });
    await waitFor(() => expect(asked("updates.look")).toHaveLength(1));
    await none();
    core.tell({ event: "updates.found", payload: newer });
    await link();
    await fireEvent.click(button("Dismiss"));
    await none();
    expect(asked("updates.dismiss")).toEqual([{ version: "0.6.0" }]);
  });

  it("is not there where the settings say no", async () => {
    await showWindow({ "updates.look": () => answered(newer) });
    await link();
    settings.checkForUpdates = false;
    flushSync();
    await none();
  });

  it("says nothing of what goes wrong", async () => {
    const { asked, shell } = await showWindow({ "updates.look": () => refused("failed") });
    await waitFor(() => expect(asked("updates.look")).toHaveLength(1));
    await none();
    expect([shell.problem, shell.notice]).toEqual(["", null]);
  });
});

it("leaves the browser's menu to a box and to all of a terminal, and has none elsewhere", async () => {
  await showWindow();
  const terminal = document.body.appendChild(document.createElement("div"));
  terminal.dataset.leavesKeys = "terminal";
  const text = terminal.appendChild(document.createElement("span"));
  const box = document.body.appendChild(document.createElement("input"));
  const comes = [text, terminal, box, document.body].map((at) => fireEvent.contextMenu(at));
  expect(await Promise.all(comes)).toEqual([true, true, true, false]);
  terminal.remove();
  box.remove();
});

describe("a key", () => {
  it("runs its command, and the browser does nothing with it", async () => {
    const { shell } = await showWindow();
    await shell.session.open("A");
    expect(await press(",", { ctrlKey: true })).toBe(false);
    await dialog("Settings");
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

  it("goes by its place where the keyboard has no Latin letter there", async () => {
    const { shell, asked } = await showWindow({ "map.save": () => refused("failed") });
    await shell.session.open("A");
    await press("ы", { ctrlKey: true, code: "KeyS" });
    expect(asked("map.save")).toHaveLength(1);
  });

  it("sends what is typed before it runs its command, once", async () => {
    const done: string[] = [];
    const copies = {
      ...command("duplicateThings", "Ctrl+D"),
      run: () => {
        sendTyped();
        done.push("copied");
      },
    };
    const off = { ...command("nextGrid", "Ctrl+G"), ready: () => false };
    const { shell } = await showWindow({}, undefined, [
      aSubject("showTerrain", "Terrain Editor", copies, off),
    ]);
    await shell.session.open("A");
    flushSync();
    const stop = typing(() => {
      stop();
      done.push("sent");
    });
    await press("g", { ctrlKey: true });
    expect(done).toEqual([]);
    await press("d", { ctrlKey: true });
    expect(done).toEqual(["sent", "copied"]);
  });

  it("that is held down switches something once, and does anything else as long as it is held", async () => {
    const [play, undo] = [{ ...command("playSound", "Space"), once: true }, command("more", "F8")];
    const subject = aSubject("showSounds", "Sound Editor", play, undo);
    subject.page.contents = subject.page.stage;
    const { shell } = await showWindow({}, undefined, [subject]);
    await shell.session.open("A");
    flushSync();
    for (const key of [" ", "F8"]) {
      expect(await press(key)).toBe(false);
      expect(await press(key, { repeat: true })).toBe(false);
    }
    expect(play.run).toHaveBeenCalledOnce();
    expect(undo.run).toHaveBeenCalledTimes(2);

    const isFolded = () => shell.areas.isFolded("contents");
    const before = isFolded();
    await press("b", { ctrlKey: true });
    await press("b", { ctrlKey: true, repeat: true });
    expect(isFolded()).toBe(!before);
  });

  it("does nothing while its command cannot run, and is the browser's when it has none", async () => {
    const { asked } = await showWindow();
    expect(await press("s", { ctrlKey: true })).toBe(false);
    expect(await press("q", { ctrlKey: true })).toBe(true);
    expect(asked("map.save")).toEqual([]);
  });

  it("is of the subject whose settings show, else undo and save, and of nothing under them", async () => {
    const [filters, copies] = [command("filterFields", "Ctrl+F"), command("copy", "Ctrl+C")];
    const under = [command("filterContents", "Ctrl+F"), command("copy", "Ctrl+C")] as const;
    const { shell, asked } = await showWindow(
      { "map.save": () => refused("failed") },
      undefined,
      (shell) => [
        aSubject("showTerrain", "Terrain Editor", ...under),
        aSubject("showObjects", "Object Editor"),
        withSettings(shell, filters, copies),
      ],
    );
    const ran = (...commands: Command[]) =>
      commands.map(({ run }) => vi.mocked(run).mock.calls.length);
    // Without a map there is nothing of it to set.
    await press(".", { ctrlKey: true });
    await noDialog();
    await press(",", { ctrlKey: true });
    await dialog("Settings");
    expect(tab("Map Settings").disabled).toBe(true);
    await press("Escape");
    await noDialog();
    await shell.session.open("A");
    expect(shell.pages.map(({ page }) => page.name)).toEqual(["Terrain Editor", "Object Editor"]);
    await press("f", { ctrlKey: true });
    expect(ran(...under)).toEqual([1, 0]);

    await press(".", { ctrlKey: true });
    await dialog("Settings");
    expect(tab("Map Settings").getAttribute("aria-selected")).toBe("true");
    await press("f", { ctrlKey: true });
    await press("c", { ctrlKey: true });
    await press("Tab", { ctrlKey: true });
    await press("s", { ctrlKey: true });
    expect(ran(filters, copies)).toEqual([1, 1]);
    expect(ran(...under)).toEqual([1, 0]);
    expect(shell.page?.name).toBe("Terrain Editor");
    expect(asked("map.save")).toHaveLength(1);

    // One that comes over it has the keys, as any other.
    const children = createRawSnippet(() => ({ render: () => "<p>Deep</p>" }));
    const over = render(Dialog, { props: { title: "Sure?", oncancel: vi.fn(), children } });
    await press("f", { ctrlKey: true });
    expect(ran(filters)).toEqual([1]);
    over.unmount();
    await press("Escape");
    await noDialog();
    await press("c", { ctrlKey: true });
    expect(ran(...under)).toEqual([1, 1]);
  });

  it("goes from one tab of the settings to the other, whose keys count then", async () => {
    const filters = command("filterFields", "Ctrl+F");
    const { shell, asked } = await showWindow({}, undefined, (shell) => [
      aSubject("showTerrain", "Terrain Editor"),
      withSettings(shell, filters),
    ]);
    await shell.session.open("A");
    await press(",", { ctrlKey: true });
    await dialog("Settings");
    await fireEvent.click(screen.getByRole("option", { name: "Game data" }));
    await press("f", { ctrlKey: true });
    await press("s", { ctrlKey: true });
    expect(filters.run).not.toHaveBeenCalled();
    expect(asked("map.save")).toEqual([]);
    await press(".", { ctrlKey: true });
    screen.getByText("Deep water");
    await press("f", { ctrlKey: true });
    expect(filters.run).toHaveBeenCalledOnce();
    // The preferences are where they were left, and F1 goes to the hotkeys there.
    await press(",", { ctrlKey: true });
    const shown = () => screen.getByRole("option", { selected: true }).textContent?.trim();
    expect(shown()).toBe("Game data");
    await fireEvent.click(tab("Map Settings"));
    screen.getByText("Deep water");
    await press("F1");
    expect(shown()).toBe("Hotkeys");
    await press("Escape");
    await noDialog();
    await press(",", { ctrlKey: true });
    await dialog("Settings");
    expect(shown()).toBe("General");
  });

  it("is a dialog's while one is open", async () => {
    const { shell, asked } = await showWindow({ "map.save": () => refused("failed") });
    await shell.session.open("A");
    await press(",", { ctrlKey: true });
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

  describe("with a dropdown", () => {
    async function withDropdown(...labels: string[]) {
      const pathing = command("nextPathing", "P");
      const remove = { ...command("deleteObject", "Delete"), panelHasIt: true };
      const copies = command("duplicateThings", "Ctrl+D");
      const subject = aSubject("showTerrain", "Terrain Editor", pathing, remove, copies);
      const onpick = vi.fn();
      const options = labels.map((label, at) => ({ value: `${at}`, label }));
      subject.page.inspector = view(Select, { label: "Player", options, value: "0", onpick });
      const { shell } = await showWindow({}, undefined, [subject]);
      await shell.session.open("A");
      flushSync();
      const box = screen.getByRole("combobox", { name: "Player" });
      box.focus();
      return { box, pathing, remove, copies, onpick };
    }

    it("that was used last changes nothing there", async () => {
      const { pathing, onpick } = await withDropdown("Neutral Hostile", "Player 1");
      await press("p");
      expect(pathing.run).toHaveBeenCalledOnce();
      expect(onpick).not.toHaveBeenCalled();
    });

    it("that is open is for its list, and the list closes for one that is a command's", async () => {
      const { box, pathing, remove, copies } = await withDropdown("Neutral Hostile", "Player 1");
      await press("Enter");
      const choice = await screen.findByRole("option", { name: "Player 1", hidden: true });
      await press("p");
      expect(choice.hasAttribute("data-highlighted")).toBe(true);
      await press("Delete");
      expect(pathing.run).not.toHaveBeenCalled();
      expect(remove.run).not.toHaveBeenCalled();
      await press("d", { ctrlKey: true });
      expect(copies.run).toHaveBeenCalledOnce();
      expect(box.ariaExpanded).toBe("false");
    });
  });

  it("that goes to an end of a list is for the tree that has the focus", async () => {
    const drop = command("dropToGround", "End");
    const { shell } = await showWindow({}, undefined, [
      aSubject("showTerrain", "Terrain Editor", drop),
    ]);
    await shell.session.open("A");
    flushSync();
    const tree = document.body.appendChild(document.createElement("div"));
    tree.setAttribute("role", "tree");
    tree.tabIndex = 0;
    tree.focus();
    await press("End");
    expect(drop.run).not.toHaveBeenCalled();
    tree.remove();
    await press("End");
    expect(drop.run).toHaveBeenCalledOnce();
  });

  it("of a copy is the page's once the mouse was pressed beside the text that is selected", async () => {
    const copy = command("copy", "Ctrl+C");
    const { shell } = await showWindow({}, undefined, [
      aSubject("showTerrain", "Terrain Editor", copy),
    ]);
    await shell.session.open("A");
    const text = document.body.appendChild(document.createElement("p"));
    text.textContent = "The game did not start.";
    await fireEvent.pointerDown(text);
    getSelection()?.selectAllChildren(text);
    await press("c", { ctrlKey: true });
    expect(copy.run).not.toHaveBeenCalled();
    // The browser keeps what is selected where the text pressed on cannot be.
    await fireEvent.pointerDown(button("File"));
    await press("c", { ctrlKey: true });
    expect(copy.run).toHaveBeenCalledOnce();
    text.remove();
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
      await dialog("Settings");
      expect(seen).toEqual(["s"]);
      remove();
    });

    it("is the window's for every page's command where it names the pages", async () => {
      const sounds = aSubject("showSounds", "Sound Editor");
      sounds.page.keys = ["Ctrl+4"];
      const { shell } = await showWindow({}, undefined, [
        aSubject("showObjects", "Object Editor"),
        sounds,
      ]);
      await shell.session.open("A");
      const { seen, remove } = taker("pages");
      await press("4", ctrl);
      expect(shell.page?.id).toBe("showSounds");
      await press("s", ctrl);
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
    const saved = { written: ["war3map.w3u"], removed: [], note: "" };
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

  it("offer to save a map elsewhere that another program has changed, but not one of a campaign", async () => {
    const { answers, asked, shell } = await showWindow();
    answers["map.save"] = () => refused("changedOnDisk", "The files changed.");
    answers["map.saveAs"] = () => answered(null);
    await shell.session.open("A");
    void shell.session.save();
    await fireEvent.click(await screen.findByRole("button", { name: "Save Map As…" }));
    await waitFor(() => expect(shell.session.saving).toBe(false));
    expect(asked("map.saveAs")).toEqual([{ path: null }]);
    expect(screen.queryByRole("dialog")).toBeNull();

    answers["map.open"] = ({ path }: { path: string }) =>
      answered(mapAt(path, { campaign: "Saga.w3n" }), changed(stateOf(9)));
    await shell.session.open("B");
    void shell.session.save();
    await screen.findByRole("button", { name: "Reload…" });
    expect(screen.queryByRole("button", { name: "Save Map As…" })).toBeNull();
  });

  describe("in a box", () => {
    /** Two boxes over a map, and how often the map's undo ran. */
    async function boxes() {
      const { shell, asked } = await showWindow({ "map.undo": () => answered(true) });
      await shell.session.open("A");
      const [box, other] = ["textarea", "input"].map((tag) =>
        document.body.appendChild(document.createElement(tag)),
      ) as [HTMLTextAreaElement, HTMLInputElement];
      const undo = async () => {
        const left = await press("z", { ctrlKey: true });
        await allMade();
        return left;
      };
      /** The user types, or the browser takes something back. */
      const has = (value: string, inputType = "insertText", of: HTMLElement = box) => {
        of.dispatchEvent(new InputEvent("beforeinput", { inputType, bubbles: true }));
        (of as HTMLInputElement).value = value;
        return fireEvent(of, new InputEvent("input", { inputType, bubbles: true }));
      };
      const undone = () => asked("map.undo").length;
      return { box, other, undo, has, undone };
    }
    afterEach(() => {
      for (const box of document.querySelectorAll("body > textarea, body > input")) box.remove();
    });

    it("are the box's while typing is the last thing the user did", async () => {
      const { box, undo, has, undone } = await boxes();
      box.focus();
      await has("Foot");
      expect(await undo()).toBe(true);
      await has("Fo", "historyUndo");
      await fireEvent.pointerDown(box);
      expect(await undo()).toBe(true);
      expect(undone()).toBe(0);
    });

    it("are the map's once all that was typed there is taken back, or another box was typed in", async () => {
      const { box, other, undo, has, undone } = await boxes();
      box.focus();
      await undo();
      expect(undone()).toBe(1);
      await has("F");
      await has("", "historyUndo");
      await undo();
      expect(undone()).toBe(2);
      await has("F");
      other.focus();
      await undo();
      expect(undone()).toBe(3);
    });

    it("are the map's once the page wrote there, what was typed was sent, or a command ran", async () => {
      const { box, undo, has, undone } = await boxes();
      box.focus();
      await has("F");
      box.value = "Footman";
      await undo();
      expect(undone()).toBe(1);
      await has("Footman 1");
      await press("Enter");
      await undo();
      expect(undone()).toBe(2);
      await has("Footman 2");
      await press("Tab", { ctrlKey: true });
      await undo();
      expect(undone()).toBe(3);
      await has("Footman 3");
      await fireEvent.pointerDown(document.body);
      await undo();
      expect(undone()).toBe(4);
    });

    it("are the map's once all is taken back that was typed since the last of it was sent", async () => {
      const { box, undo, has, undone } = await boxes();
      box.focus();
      await has("200");
      await press("Enter");
      box.value = "0200";
      await has("300");
      expect(await undo()).toBe(true);
      await has("0200", "historyUndo");
      expect(await undo()).toBe(false);
      expect(undone()).toBe(1);
    });

    it("are the box's in a text while there is something left of all its lines", async () => {
      const { box, undo, has, undone } = await boxes();
      box.focus();
      await has("One");
      await press("Enter");
      await has("One\n", "insertLineBreak");
      await has("One", "historyUndo");
      expect(await undo()).toBe(true);
      await has("", "historyUndo");
      expect(await undo()).toBe(false);
      expect(undone()).toBe(1);
    });

    it("are the browser's in a dialog, but only for what was typed in the box with the focus", async () => {
      const { box, has, undo, undone } = await boxes();
      box.focus();
      await has("200");
      await press("Enter");
      await press("P", { ctrlKey: true, shiftKey: true });
      const typed = await screen.findByPlaceholderText("Type a command…");
      expect(document.activeElement).toBe(typed);
      const redo = () => press("y", { ctrlKey: true });
      expect([await undo(), await redo()]).toEqual([false, false]);
      await has("open", "insertText", typed);
      expect(await undo()).toBe(true);
      await has("", "historyUndo", typed);
      expect([await undo(), await redo()]).toEqual([false, true]);
      expect(undone()).toBe(0);
    });

    it.each(["ArrowUp", "*2", "2.50"])(
      "undo %s in a number's box while the cursor is still in it",
      async (how) => {
        const { shell, asked } = await showWindow({ "map.undo": () => answered(true) });
        await shell.session.open("A");
        flushSync();
        const onset = vi.fn();
        render(NumberInput, { label: "Width", value: 5, onset });
        const box = screen.getByRole("textbox", { name: "Width" });
        box.focus();
        if (how === "ArrowUp") await press(how);
        else {
          await fireEvent.input(box, { target: { value: how } });
          await press("Enter");
        }
        await press("z", { ctrlKey: true });
        await vi.waitFor(() => expect(asked("map.undo")).toHaveLength(1));
        expect(onset).toHaveBeenCalledOnce();
      },
    );
  });

  it("undo the step of a number's arrow that was clicked just before", async () => {
    const order: string[] = [];
    const undo = () => {
      order.push("undo");
      return answered(true);
    };
    const { shell } = await showWindow({ "map.undo": undo });
    await shell.session.open("A");
    flushSync();
    render(NumberInput, { label: "Width", value: 5, onset: () => void order.push("step") });
    await fireEvent.click(screen.getByRole("button", { name: "One more" }));
    await press("z", { ctrlKey: true });
    await vi.waitFor(() => expect(order).toHaveLength(2));
    expect(order).toEqual(["step", "undo"]);
  });
});

describe("while another map opens", () => {
  const saved = () => answered({ map: mapAt("A 2"), note: "" }, changed(stateOf(9)));
  const ways = {
    "map.open": (shell: EditorShell) => shell.session.open("B"),
    "map.saveAs": (shell: EditorShell) => shell.session.saveAs("A 2"),
    "map.reload": (shell: EditorShell) => shell.session.reloadAnyway(),
  };
  /** Ends once the core is asked, and before it answers. */
  async function isOpening({ session }: EditorShell): Promise<void> {
    for (let tries = 0; tries < 20 && !session.opening; tries++) await Promise.resolve();
    expect(session.opening).toBe(true);
  }

  it.each(Object.entries(ways))("(%s) the page changes nothing in the map", async (_, begin) => {
    const remove = command("deleteObject", "Delete");
    const { core, shell } = await showWindow(
      {
        "map.undo": () => answered(true),
        "map.saveAs": saved,
        "map.reload": () => answered(mapAt("A"), changed(stateOf(9))),
      },
      undefined,
      [aSubject("showTerrain", "Terrain Editor", remove)],
    );
    await shell.session.open("A");
    const main = screen.getByRole("main");
    const opening = begin(shell);
    await isOpening(shell);
    await press("Delete");
    await press("z", { ctrlKey: true });
    flushSync();
    expect(main.inert || main.hasAttribute("inert")).toBe(true);
    await opening;
    flushSync();
    expect(main.inert || main.hasAttribute("inert")).toBe(false);
    expect(remove.run).not.toHaveBeenCalled();
    expect(core.names).not.toContain("map.undo");
    await press("Delete");
    expect(remove.run).toHaveBeenCalledOnce();
  });

  it("the settings show the preferences alone, and then what showed before", async () => {
    const { shell } = await showWindow({}, undefined, (shell) => [
      aSubject("showTerrain", "Terrain Editor"),
      withSettings(shell),
    ]);
    await shell.session.open("A");
    shell.showSettings("water");
    await screen.findByText("Deep water");
    const opening = shell.session.open("B");
    await isOpening(shell);
    flushSync();
    expect([tab("Map Settings").disabled, screen.queryByText("Deep water")]).toEqual([true, null]);
    await opening;
    flushSync();
    expect(tab("Map Settings").disabled).toBe(false);
    screen.getByText("Deep water");
  });

  it.each(["dialogs", "stage"])(
    "a page's dialog takes no click, also one of its %s",
    async (part) => {
      const children = createRawSnippet(() => ({ render: () => "<button>Delete them</button>" }));
      const dialog = view(
        Dialog as never,
        { title: "Files", oncancel: () => {}, children } as never,
      );
      const subject = aSubject("showTerrain", "Terrain Editor");
      const { shell } = await showWindow({}, undefined, [
        part === "stage"
          ? { ...subject, page: { ...subject.page, stage: dialog } }
          : { ...subject, dialogs: dialog },
      ]);
      await shell.session.open("A");
      const opening = shell.session.open("B");
      flushSync();
      expect(button("Delete them").closest("[inert]")).not.toBeNull();
      await opening;
      flushSync();
      expect(button("Delete them").closest("[inert]")).toBeNull();
    },
  );

  it("what had the focus gets it back", async () => {
    const { shell } = await showWindow({ "map.saveAs": saved });
    await shell.session.open("A");
    flushSync();
    const box = screen.getByRole("main").appendChild(document.createElement("input"));
    box.focus();
    const saving = shell.session.saveAs("A 2");
    await isOpening(shell);
    flushSync();
    // As a browser does with what is inert.
    box.blur();
    await saving;
    flushSync();
    expect(document.activeElement).toBe(box);
  });
});

describe("closing the window while a save runs", () => {
  const closing = { event: "window.closing", payload: null };
  const moment = () => new Promise((resolve) => setTimeout(resolve, 30));

  /** Map A with an edit, and Ctrl+S pressed. The save waits for `drawn`, as it does for the terrain page's picture. */
  async function saving(settings: string) {
    let dirty = true;
    let drawn = () => {};
    const terrain = {
      ...aSubject("showTerrain", "Terrain Editor"),
      beforeSave: () => new Promise<void>((resolve) => (drawn = resolve)),
    };
    const window = await showWindow(
      {
        ...inWindow,
        "window.hold": () => answered(true),
        "window.closeNow": () => answered(),
        "map.current": () => answered({ map: mapAt("A"), state: stateOf(1, dirty) }),
        "map.save": () => {
          dirty = false;
          return answered({ written: ["war3map.w3e"], removed: [], note: "" });
        },
      },
      { settings },
      [terrain],
    );
    await press("s", { ctrlKey: true });
    return { ...window, drawn: () => drawn() };
  }

  it.each([true, false])("comes after it (with questions: %s)", async (confirm) => {
    const { core, drawn } = await saving(
      JSON.stringify({ "editor.alphaNotice": false, "editor.confirm": confirm }),
    );
    core.tell(closing);
    await moment();
    expect(screen.queryByRole("dialog")).toBeNull();
    drawn();
    await waitFor(() => expect(core.names).toContain("window.closeNow"));
    expect(core.names.indexOf("window.closeNow")).toBeGreaterThan(core.names.indexOf("map.save"));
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
      "New Campaign…",
      "Open Map… Ctrl O",
      "Open Folder… Ctrl Shift O",
      "Open Campaign…",
      "Save Map Ctrl S",
      "Save Map As… Ctrl Shift S",
      "Close Map",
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
    const own = (id: string, menu: "edit.1" | "tools.1") => ({ ...command(id), menu });
    const terrain = aSubject("showTerrain", "Terrain Editor", own("turnThing", "edit.1"));
    terrain.everywhere = [own("mapHeights", "tools.1")];
    const { shell } = await showWindow({}, undefined, [
      terrain,
      aSubject("showObjects", "Object Editor", own("rename", "edit.1")),
    ]);
    await shell.session.open("A");
    flushSync();
    const all = (menu: "edit" | "tools") =>
      shell.menuOf(menu).flatMap((each) => (each === "line" ? [] : each.name));
    expect(all("edit")).toEqual(["Does turnThing", "Undo", "Redo"]);
    shell.show("showObjects");
    expect(all("edit")).toEqual(["Does rename", "Undo", "Redo"]);
    expect(all("tools")).toEqual(["Does mapHeights", "Join Terrain to This Map…"]);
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

  it("lead to the folder of the error log", async () => {
    const { core } = await showWindow();
    await fireEvent.click(button("Help"));
    await fireEvent.click(await item(/^Open Error Log Folder/));
    expect(askedOf(core, "window.showLog")).toHaveLength(1);
  });

  it("have that folder off where nothing is written down", async () => {
    await showWindow({ "window.about": () => answered({ ...about, hasLog: false }) });
    await fireEvent.click(button("Help"));
    expect(await isOff(/^Open Error Log Folder/)).toBe(true);
  });

  const menu = () => document.querySelector("[role='menu']");
  const menuHasFocus = () => waitFor(() => expect(document.activeElement).toBe(menu()));

  it("ask nothing of what they hung from once they are closed, as by a double click beside them", async () => {
    const beside = { button: 0, clientX: 500, clientY: 500 };
    const faults: string[] = [];
    const onerror = (event: ErrorEvent) => {
      faults.push(event.message);
      event.preventDefault();
    };
    window.addEventListener("error", onerror);
    await showWindow();
    for (let between = 0; between < 24; between += 2) {
      await fireEvent.click(button("File"));
      await menuHasFocus();
      await fireEvent.pointerDown(document.body, beside);
      await new Promise((go) => setTimeout(go, between));
      await fireEvent.pointerDown(document.body, beside);
      await waitFor(() => expect(menu()).toBeNull());
    }
    window.removeEventListener("error", onerror);
    expect(faults).toEqual([]);
  });

  it("change under the mouse, and the click that comes with it leaves the new one open", async () => {
    await showWindow();
    await fireEvent.pointerEnter(button("Edit"));
    expect(menu()).toBeNull();
    await fireEvent.click(button("File"));
    await fireEvent.pointerEnter(button("Edit"));
    await fireEvent.click(button("Edit"));
    await waitFor(() => expect(menu()?.ariaLabel).toBe("Edit"));
    await fireEvent.click(button("Edit"));
    await waitFor(() => expect(menu()).toBeNull());
  });

  it("give the focus back also after an arrow went to the next one", async () => {
    const { shell } = await showWindow();
    await shell.session.open("A");
    button("File").focus();
    await fireEvent.click(button("File"));
    await menuHasFocus();
    const first = menu();
    await press("ArrowRight");
    await waitFor(() => expect(menu()).not.toBe(first));
    await menuHasFocus();
    await press("Escape");
    await waitFor(() => expect(menu()).toBeNull());
    await waitFor(() => expect(document.activeElement).toBe(button("File")));
  });

  it("close once the open map asks something, which is not to be under them", async () => {
    const { shell } = await showWindow();
    await shell.session.open("A");
    await fireEvent.click(button("Edit"));
    await menuHasFocus();
    shell.session.question = { about: "reload" };
    await screen.findByRole("dialog");
    await waitFor(() => expect(menu()).toBeNull());
    expect(shell.session.question).toEqual({ about: "reload" });
  });

  it("close for a key that runs a command, and what had the focus before gets it back", async () => {
    await showWindow();
    button("File").focus();
    await fireEvent.click(button("File"));
    await menuHasFocus();
    await press(",", { ctrlKey: true });
    await dialog("Settings");
    expect(menu()).toBeNull();
    await waitFor(() => expect(document.activeElement?.closest("[role='dialog']")).toBeTruthy());
    await press("Escape");
    await noDialog();
    await waitFor(() => expect(document.activeElement).toBe(button("File")));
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
    await fireEvent.click(button("Toggle Inspector"));
    expect(shown()).toEqual(["Brushes", "Units"]);
    await press("j", { ctrlKey: true });
    expect(shown()).toEqual(["Brushes", "Units", "Tiles"]);
    const kept = { showTerrain: { folded: ["inspector"] } };
    expect(remembered("areas")).toEqual(kept);
    // Only what changed goes to the file, where another window may have changed the rest.
    const place = { key: "areas", within: ["showTerrain", "folded"] };
    expect(asked("settings.keepInList")).toEqual([
      { ...place, add: "shelf" },
      { ...place, add: "inspector" },
      { ...place, remove: "shelf" },
    ]);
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

  it("come back with F11 also when the shelf came after the others were folded away", async () => {
    const [terrain, objects] = twoPages() as [PageSubject, PageSubject];
    const lists = new SvelteMap([["shelf", false]]);
    const { shelf } = terrain.page;
    Object.defineProperty(terrain.page, "shelf", {
      get: () => (lists.get("shelf") ? shelf : undefined),
    });
    await withMap({}, undefined, [terrain, objects]);
    await press("F11");
    lists.set("shelf", true);
    flushSync();
    expect(shown()).toEqual(["Brushes", "Tiles"]);
    await press("F11");
    expect(shown()).toEqual(["Brushes"]);
    await press("F11");
    expect(shown()).toEqual(["Brushes", "Units", "Tiles", "Footman"]);
  });

  it("are not offered where the page has none", async () => {
    const { shell } = await withMap({}, undefined, twoPages());
    const offered = () => shell.offers().some(({ id }) => id === "shelfPanel");
    expect(offered()).toBe(true);
    await fireEvent.click(button("Object Editor"));
    expect(offered()).toBe(false);
    expect(screen.queryByRole("button", { name: "Toggle Shelf" })).toBeNull();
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
    areas.resize("contents", 310);
    resize(900);
    expect(beside()).toEqual([310, 225]);
    areas.reset("contents");
    expect(beside()).toEqual([243, 225]);
    resize(wide);
  });

  it("change size with a drag, are kept once it ends, and are as usual after a double click", async () => {
    const { asked, shell } = await withMap({}, undefined, twoPages());
    const edge = screen.getByTitle(/^Drag to resize Contents/);
    edge.setPointerCapture = () => {};
    const at = (clientX: number) => ({ clientX, pointerId: 1 });
    await fireEvent.pointerDown(edge, at(270));
    // In steps from the usual size.
    await fireEvent.pointerMove(edge, at(279));
    expect(shell.areas.size("contents")).toBe(270);
    await fireEvent.pointerMove(edge, at(320));
    expect(shell.areas.size("contents")).toBe(330);
    const keptAreas = () =>
      (asked("settings.keep") as { key: string }[]).filter(({ key }) => key === "areas");
    expect(keptAreas()).toEqual([]);
    await fireEvent.pointerUp(edge, at(320));
    await fireEvent.pointerMove(edge, at(400));
    const within = ["showTerrain", "sizes", "contents"];
    expect(keptAreas()).toEqual([{ key: "areas", within, value: 330 }]);
    await fireEvent.dblClick(edge);
    expect(shell.areas.size("contents")).toBe(270);
  });

  it("have sizes on the same steps, within what the window has room for, also those kept from before", async () => {
    const kept = { showTerrain: { sizes: { contents: 283, inspector: 201 } } };
    const { shell } = await withMap({}, folder({ areas: kept }), twoPages());
    const { areas } = shell;
    expect([areas.size("contents"), areas.size("inspector")]).toEqual([290, 210]);
    areas.resize("inspector", 283);
    expect(areas.size("inspector")).toBe(areas.size("contents"));
    areas.resize("contents", 5000);
    const most = window.innerWidth - 500;
    expect(areas.size("contents")).toBeLessThanOrEqual(most);
    expect(areas.size("contents")).toBeGreaterThan(most - 20);
    for (const area of ["contents", "shelf", "inspector"] as const) areas.resize(area, 0);
    expect([areas.size("contents"), areas.size("shelf"), areas.size("inspector")]).toEqual([
      170, 110, 210,
    ]);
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

  it.each(["its button", "its key"])(
    "gives way to the shelf that is asked for with %s",
    async (way) => {
      const terrain = aSubject("showTerrain", "Terrain Editor");
      terrain.page.shelf = view(Heading, { text: "Tiles" });
      const state = new SvelteMap([["open", true]]);
      const { shell } = await showWindow({}, undefined, [terrain], {
        get open() {
          return state.get("open") === true;
        },
        commands: [command("console"), ...plays()],
        playing: false,
        close: () => state.set("open", false),
        showProblems: () => {},
        view: view(Heading, { text: "A shell" }),
        setting: view(Heading, { text: "Its setting" }),
      });
      await shell.session.open("A");
      flushSync();
      const shelf = button("Toggle Shelf");
      const ask = () =>
        way === "its key" ? press("j", { ctrlKey: true }) : fireEvent.click(shelf);
      expect(shelf.ariaPressed).toBe("false");
      await ask();
      expect(state.get("open")).toBe(false);
      expect(screen.getByText("Tiles").closest(".hidden")).toBeNull();
      expect(shelf.ariaPressed).toBe("true");
      await ask();
      expect(screen.queryByText("Tiles")).toBeNull();
    },
  );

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
    within(await dialog("Settings")).getByText("Its setting");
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

  it("says which map is open, by its name as it is now, and where in its tooltip", async () => {
    const state = { ...stateOf(1), title: "|cffff0000Troll|r Arena" };
    const { core, shell } = await showWindow({
      "map.current": () => answered({ map: mapAt("C:\\Maps\\Arena"), state }),
    });
    const shown = () => screen.getByTitle("C:\\Maps\\Arena").textContent?.trim();
    expect(shown()).toBe("Troll Arena");
    core.tell(changed({ ...stateOf(2, true), title: "Orc Arena" }));
    flushSync();
    expect(shown()).toBe("Orc Arena");
    expect(shell.facts[0]?.value).toBe("Orc Arena");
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

  it("has the window's buttons work while a dialog is open, which stays", async () => {
    const { asked } = await showWindow({ ...inWindow, "window.minimize": () => answered() });
    await press(",", { ctrlKey: true });
    const settings = await dialog("Settings");
    await waitFor(() => expect(settings.contains(document.activeElement)).toBe(true));
    const minimize = screen.getByRole("button", { name: "Minimize", hidden: true });
    // Bits UI takes a press outside a dialog for one that closes it, after a moment.
    await fireEvent.pointerDown(minimize, { button: 0, clientX: 1 });
    await new Promise((done) => setTimeout(done, 50));
    await fireEvent.click(minimize);
    expect(asked("window.minimize")).toHaveLength(1);
    expect(screen.queryByRole("dialog")).toBe(settings);
    await fireEvent.pointerDown(document.body, { button: 0, clientX: 1 });
    await noDialog();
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
  const open = (map: object, state: object = {}) => ({
    "map.current": () => answered({ map: mapAt("A", map), state: { ...stateOf(1), ...state } }),
  });

  it("names the game's data and the tables the map reads", async () => {
    await showWindow(open({}, { options }));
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
    const saves = {
      "map.save": () => answered({ written: ["war3map.w3r"], removed: [], note }),
    };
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

it("the palette is closed by its own key, also when that goes by its place", async () => {
  const hotkeys = '{"commandPalette": ["Ctrl+Shift+1"]}';
  await showWindow({}, { settings: '{"editor.alphaNotice": false}', hotkeys });
  const key = { ctrlKey: true, shiftKey: true, code: "Digit1" };
  await press("!", key);
  const palette = await screen.findByRole("dialog");
  await waitFor(() => expect(palette.contains(document.activeElement)).toBe(true));
  await press("!", key);
  await noDialog();
});
