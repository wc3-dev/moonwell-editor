// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { afterEach, describe, expect, it } from "vitest";
import { answered, mapAt, refused } from "../bridge/testing.ts";
import type { Subject } from "../controls/index.ts";
import { allThemes, settings } from "../settings/index.ts";
import { themeFileText } from "../settings/testing.ts";
import {
  type Answers,
  aSubject,
  command,
  type Folder,
  game,
  press,
  showWindow,
  stateOf,
} from "./testing.ts";

afterEach(cleanup);

/** Opens the settings, with these in the files, on a part of them. */
async function open(
  part: "General" | "Hotkeys" | "Game data",
  files: Folder & { own?: object } = {},
  answers: Answers = {},
  subjects?: Subject[],
) {
  const { own = {}, ...folder } = files;
  const text = JSON.stringify({ "editor.alphaNotice": false, ...own });
  const window = await showWindow(answers, { settings: text, ...folder }, subjects);
  await press(",", { ctrlKey: true });
  const element = await screen.findByRole("dialog", { name: "Settings" });
  const dialog = within(element);
  await fireEvent.click(dialog.getByRole("option", { name: part }));
  return { ...window, dialog, element };
}

/** The options of the list of choices that is open: the parts of the dialog are options too. */
const choices = () =>
  screen.queryAllByRole("option").filter((each) => !each.closest("[aria-label='Preferences']"));

describe("the general settings", () => {
  it.each([
    ["General", "settings.json", "preferences"],
    ["Hotkeys", "hotkeys.json", "hotkeys"],
  ] as const)(
    "under %s are kept while another program holds %s, which is said",
    async (part, file, what) => {
      const { dialog, core } = await open(part, { own: { "appearance.uiScale": 120 } });
      core.tell({ event: "settings.changed", payload: { file, text: null, unreadable: true } });
      await dialog.findByText(
        new RegExp(`^${file} could not be read, so the editor goes on with the ${what} it has`),
      );
      expect(settings.scale).toBe(120);
    },
  );

  it("are in settings.json as soon as they are changed", async () => {
    const { dialog, written } = await open("General");
    await fireEvent.click(dialog.getByRole("radio", { name: "Classic" }));
    await fireEvent.click(dialog.getByRole("radio", { name: "Low" }));
    dialog.getByText(
      "Hold the right button to look around and fly with W, A, S and D. Drag with the middle button to pan, and turn the wheel to zoom.",
    );
    await fireEvent.click(dialog.getByRole("radio", { name: "Touchpad" }));
    dialog.getByText(
      "Hold the right button to look around and fly with W, A, S and D. Slide two fingers to pan, and spread them to zoom.",
    );
    await fireEvent.click(dialog.getByRole("radio", { name: "120%" }));
    await fireEvent.click(dialog.getByRole("checkbox", { name: /^Round terrain brush/ }));
    await fireEvent.click(dialog.getByRole("checkbox", { name: /^Confirm before reloading/ }));
    await fireEvent.click(dialog.getByRole("checkbox", { name: /^Show beta notice/ }));
    await fireEvent.click(dialog.getByRole("checkbox", { name: /objects hidden in World Editor/ }));
    await fireEvent.click(dialog.getByRole("radio", { name: "Player 2: Blue" }));
    expect(written("settings.json").at(-1)).toEqual({
      "game.graphicsMode": "sd",
      "terrain.textureQuality": "low",
      "terrain.cameraControls": "touchpad",
      "terrain.worldEditorCircle": true,
      "appearance.uiScale": 120,
      "editor.confirm": false,
      "objects.showHidden": true,
      "objects.teamColor": "blue",
    });
    expect([settings.graphicsMode, settings.scale]).toEqual(["sd", 120]);
  });

  it("say what is wrong with their file, and what could not be saved", async () => {
    const broken = '{\n  "editor.alphaNotice": false,\n  "appearance.uiScale": 90\n}';
    const { dialog } = await open(
      "General",
      { settings: broken },
      {
        "settings.show": () => refused("failed", "No program opens it"),
      },
    );
    const alert = dialog.getByRole("alert");
    expect(alert.textContent).toBe(
      "Line 3: appearance.uiScale has a value the editor can't use, so the default is used.",
    );
    await fireEvent.click(dialog.getByRole("button", { name: "Open themes folder" }));
    await waitFor(() =>
      expect(alert.textContent).toContain("Could not open .moonwell/themes: No program opens it"),
    );
  });
});

describe("the theme", () => {
  const box = (dialog: ReturnType<typeof within>) =>
    dialog.getByRole("combobox", { name: "Theme" });
  const mine = { themes: { mine: themeFileText("Mine") } };

  it("is chosen from the editor's own and the user's", async () => {
    const { dialog, written } = await open("General", mine);
    expect(box(dialog).textContent).toContain("Kanagawa Dragon");
    await fireEvent.keyDown(box(dialog), { key: "Enter" });
    await waitFor(() => expect(choices()).toHaveLength(allThemes().length));
    const option = screen.getByRole("option", { name: "Mine" });
    await fireEvent.pointerUp(option, { pointerType: "mouse" });
    await waitFor(() => expect(box(dialog).textContent).toContain("Mine"));
    expect(written("settings.json").at(-1)).toMatchObject({ "appearance.theme": "mine" });
    expect(document.documentElement.style.getPropertyValue("--background-base")).toBe("#101010");
  });

  it("chosen in the file and missing says so, and comes with its file", async () => {
    const { dialog, core } = await open("General", { own: { "appearance.theme": "mine" } });
    expect(box(dialog).textContent).toContain("Kanagawa Dragon");
    dialog.getByText(/^No theme has the id mine, so the default theme, Kanagawa Dragon, is shown/);
    expect(settings.theme).toBe("mine");
    core.tell({
      event: "settings.changed",
      payload: { file: "themes/mine.json", text: themeFileText("Mine") },
    });
    await waitFor(() => expect(box(dialog).textContent).toContain("Mine"));
    expect(dialog.queryByText(/default theme/)).toBeNull();
  });

  it("of the start is picked also when it shows already in the place of another", async () => {
    const { dialog, element, written } = await open("General", {
      own: {
        "appearance.theme": "mine",
        "appearance.codeTheme": "none",
        "appearance.uiScale": 90,
        "game.graphicsMode": "4k",
        "terrain.textureQuality": "4k",
        "terrain.cameraControls": "joystick",
        "objects.teamColor": "beige",
      },
    });
    const picks = async (name: string, option: string) => {
      const list = dialog.getByRole("combobox", { name });
      expect(list.textContent).toContain(option);
      await fireEvent.keyDown(list, { key: "Enter" });
      const choice = await screen.findByRole("option", { name: option });
      await fireEvent.pointerUp(choice, { pointerType: "mouse" });
      await waitFor(() => expect(choices()).toEqual([]));
      expect(list.textContent).toContain(option);
    };
    await picks("Theme", "Kanagawa Dragon");
    expect(dialog.queryByText(/^No theme has the id/)).toBeNull();
    await picks("Code theme", "Dark Plus");
    expect(element.querySelectorAll('[role="radio"][aria-checked="true"]')).toHaveLength(0);
    for (const name of ["100%", "Definitive Edition", "High", "Mouse", "Player 1: Red"]) {
      await fireEvent.click(dialog.getByRole("radio", { name }));
      expect(dialog.getByRole("radio", { name }).getAttribute("aria-checked")).toBe("true");
    }
    expect(written("settings.json").at(-1)).toEqual({
      "editor.alphaNotice": false,
      "appearance.codeTheme": "dark-plus",
    });
    expect(dialog.queryByRole("alert")).toBeNull();
  });

  it("of the start is picked also in the place of a value that is none", async () => {
    const { dialog, written } = await open("General", { own: { "appearance.theme": 5 } });
    expect(box(dialog).textContent).toContain("Kanagawa Dragon");
    await fireEvent.keyDown(box(dialog), { key: "Enter" });
    const option = await screen.findByRole("option", { name: "Kanagawa Dragon" });
    await fireEvent.pointerUp(option, { pointerType: "mouse" });
    expect(written("settings.json")).toEqual([{ "editor.alphaNotice": false }]);
  });

  it("whose file cannot be read says why, with the line", async () => {
    const { dialog } = await open("General", {
      own: { "appearance.theme": "mine" },
      themes: { mine: "{ oo" },
    });
    dialog.getByText(
      "themes/mine.json can't be loaded, so the default theme, Kanagawa Dragon, is shown until it is fixed.",
    );
    dialog.getByText("themes/mine.json can't be loaded, so it is left out:");
    dialog.getByText("Line 1: It is not valid JSON.");
  });

  it("of the user's in the place of one of the editor's says so, and what is wrong with it", async () => {
    const { dialog } = await open("General", {
      own: { "appearance.theme": "nord" },
      themes: {
        nord: themeFileText("My Nord", "#101010", { colours: {} }),
        broken: '{"name": "B", "type": "dark", "colors": {"accent.normal": "red"}}',
      },
    });
    expect(box(dialog).textContent).toContain("My Nord");
    for (const text of [
      "themes/nord.json is used in place of the editor's own theme with the same id.",
      "themes/nord.json loaded, but:",
      "Line 1: colours is not a key the editor knows, so it is skipped.",
      "themes/broken.json can't be loaded, so it is left out:",
      "background.base is required, and is missing.",
      "Line 1: accent.normal is required, and is not a hex colour (#rgb, #rrggbb or #rrggbbaa).",
    ])
      expect(dialog.getByText(text), text).toBeTruthy();
    expect(dialog.queryByText(/default theme/)).toBeNull();
  });

  it("is copied to a new file, which is chosen and opened", async () => {
    const { dialog, asked, written } = await open(
      "General",
      { own: { "appearance.theme": "dracula" } },
      { "settings.show": () => answered() },
    );
    await fireEvent.click(dialog.getByRole("button", { name: "Copy as new theme" }));
    await waitFor(() =>
      expect(asked("settings.show")).toEqual([{ place: "themes/dracula-copy.json" }]),
    );
    expect(written("themes/dracula-copy.json")).toMatchObject([{ name: "Dracula Theme (copy)" }]);
    expect(settings.theme).toBe("dracula-copy");
    await waitFor(() => expect(box(dialog).textContent).toContain("(copy)"));
  });
});

describe("the theme scripts are drawn in", () => {
  it("is one of VS Code's 64, whatever themes the user has", async () => {
    const { dialog, written } = await open("General", { themes: { mine: themeFileText("Mine") } });
    const box = await dialog.findByRole("combobox", { name: "Code theme" });
    expect(box.textContent).toContain("Dark Plus");
    await fireEvent.keyDown(box, { key: "Enter" });
    await waitFor(() => expect(choices()).toHaveLength(64));
    const option = screen.getByRole("option", { name: "Monokai" });
    await fireEvent.pointerUp(option, { pointerType: "mouse" });
    await waitFor(() => expect(box.textContent).toContain("Monokai"));
    expect(written("settings.json").at(-1)).toMatchObject({ "appearance.codeTheme": "monokai" });
  });
});

describe("the hotkeys", () => {
  const keysOf = (dialog: ReturnType<typeof within>, name: string) =>
    dialog.getByRole("button", { name: new RegExp(`^${name}: `) });

  it("are changed by a click and a key press, and reset", async () => {
    const { dialog, shell, written } = await open("Hotkeys");
    expect(keysOf(dialog, "Redo").textContent?.trim()).toBe("Ctrl Y, Ctrl Shift Z");
    expect(keysOf(dialog, "Show Object Editor").textContent?.trim()).toBe("None");

    await fireEvent.click(keysOf(dialog, "Save Map"));
    expect(keysOf(dialog, "Save Map").textContent?.trim()).toBe("Press a key…");
    // A modifier alone is no key yet.
    await press("Control", { ctrlKey: true });
    await press("F5");
    expect(keysOf(dialog, "Save Map").textContent?.trim()).toBe("F5");
    expect(written("hotkeys.json").at(-1)).toMatchObject({ save: ["F5"] });
    expect(shell.keyOf("save")).toBe("F5");

    const reset = dialog.getByRole("button", { name: "Reset Save Map" }) as HTMLButtonElement;
    expect(reset.title).toBe("Reset to Ctrl S");
    await fireEvent.click(reset);
    expect(keysOf(dialog, "Save Map").textContent?.trim()).toBe("Ctrl S");
    expect(reset.disabled).toBe(true);
  });

  it("open with F1, by where they count, with what the mouse does first", async () => {
    const own = command("nextGrid", "G");
    const [terrain, objects] = [
      aSubject("showTerrain", "Terrain Editor", own, command("copy", "Ctrl+C")),
      aSubject("showObjects", "Object Editor", command("fieldIds"), command("copy", "Ctrl+C")),
    ];
    terrain.gestures = () => [{ does: "Pan", how: "Middle button + drag" }];
    await showWindow({}, undefined, [terrain, objects]);
    await press("F1");
    const dialog = within(await screen.findByRole("dialog", { name: "Settings" }));
    const headings = dialog.getAllByRole("heading", { level: 3 }).map((each) => each.textContent);
    expect(headings).toEqual([
      "Mouse in Terrain Editor",
      ...["All pages", "Several pages", "Terrain Editor", "Object Editor"],
    ]);
    const lists = dialog.getAllByRole("list").map((list) => list.textContent?.trim() ?? "");
    expect(lists[0]).toMatch(/^Pan *Middle button \+ drag$/);
    expect(lists.slice(2).map((text) => /Does \w+/.exec(text)?.[0])).toEqual([
      ...["Does copy", "Does nextGrid", "Does fieldIds"],
    ]);
  });

  it("say so when a key is another command's by its place on the keyboard", async () => {
    const [weaker, hide] = [command("brushWeaker", "Shift+["), command("hideThings", "H")];
    const { dialog } = await open("Hotkeys", {}, {}, [
      aSubject("showTerrain", "Terrain Editor", weaker, hide),
    ]);
    await fireEvent.click(keysOf(dialog, "Does hideThings"));
    // Shift and [ on an American keyboard.
    await press("{", { code: "BracketLeft", shiftKey: true });
    expect(keysOf(dialog, "Does hideThings").textContent?.trim()).toBe("Shift [");
    dialog.getByText("also Does brushWeaker");
  });

  it("stay as they are at Esc, which leaves the dialog open, or when the window loses the focus", async () => {
    const { dialog, element } = await open("Hotkeys");
    await fireEvent.click(keysOf(dialog, "Undo"));
    await press("Escape");
    expect(keysOf(dialog, "Undo").textContent?.trim()).toBe("Ctrl Z");
    expect(element.isConnected).toBe(true);
    await fireEvent.click(keysOf(dialog, "Undo"));
    await fireEvent.blur(window);
    await press("F7");
    expect(keysOf(dialog, "Undo").textContent?.trim()).toBe("Ctrl Z");
  });

  it("stay as they are once something else has the focus, such as a question over the dialog", async () => {
    const { dialog, written, core } = await open(
      "Hotkeys",
      {},
      {
        "map.current": () => answered({ map: mapAt("A"), state: stateOf(1, true) }),
        "map.save": () => answered({ written: [], removed: [], note: "" }),
        "window.hold": () => answered(true),
        "window.closeNow": () => answered(),
      },
    );
    keysOf(dialog, "Undo").focus();
    await fireEvent.click(keysOf(dialog, "Undo"));
    core.tell({ event: "window.closing", payload: {} });
    const question = await screen.findByRole("dialog", { name: "Unsaved changes" });
    const save = within(question).getByRole("button", { name: "Save" });
    await waitFor(() => expect(document.activeElement).toBe(save));
    // The browser clicks the button for it then.
    expect(await press("Enter")).toBe(true);
    expect(keysOf(dialog, "Undo").textContent?.trim()).toBe("Ctrl Z");
    expect(written("hotkeys.json")).toEqual([]);
  });

  it("are not taken from the Enter that asked for one while it is held", async () => {
    const { dialog } = await open("Hotkeys");
    // Enter on the button clicks it, and the keyboard repeats the press.
    await fireEvent.click(keysOf(dialog, "Undo"));
    await press("Enter", { repeat: true });
    expect(keysOf(dialog, "Undo").textContent?.trim()).toBe("Press a key…");
    await press("F7");
    expect(keysOf(dialog, "Undo").textContent?.trim()).toBe("F7");
  });

  it("say which other command has the same key, and reset all at once", async () => {
    const { dialog } = await open("Hotkeys", { hotkeys: '{"undo": ["Ctrl+S"], "reload": ["F5"]}' });
    dialog.getByText("also Save Map");
    dialog.getByText("also Undo");
    await fireEvent.click(dialog.getByRole("button", { name: "Reset all hotkeys" }));
    expect(dialog.queryByText(/^also/)).toBeNull();
    expect(keysOf(dialog, "Reload Map from Disk").textContent?.trim()).toBe("None");
  });

  it("say what is wrong with their file", async () => {
    const { dialog } = await open("Hotkeys", {
      hotkeys: '{\n  "nope": ["F1"],\n  "save": "F5"\n}',
    });
    dialog.getByText("Line 2: nope is not one of the editor's commands, so it is skipped.");
    dialog.getByText(
      'Line 3: save needs a list of keys, such as ["Ctrl+S"], so its usual keys are used.',
    );
  });
});

describe("the page on the game's data", () => {
  it("says where it is read from, and lets the user choose another folder", async () => {
    const next = { ...game, next: "D:\\War3", version: 3 };
    const { dialog, asked, core } = await open(
      "Game data",
      {},
      { "gameData.choose": () => answered(next) },
    );
    for (const text of ["C:\\Warcraft III", "3.0.1.24371", "Loaded"]) dialog.getByText(text);
    await fireEvent.click(dialog.getByRole("button", { name: "Change folder…" }));
    await dialog.findByText("Loading D:\\War3…");
    dialog.getByText("C:\\Warcraft III");
    expect(asked("gameData.choose")).toHaveLength(1);

    const failed = { ...next, error: "No game here", version: 4 };
    core.tell({ event: "gameData.changed", payload: failed });
    await dialog.findByText("Loaded. D:\\War3 did not load: No game here");
    dialog.getByText("C:\\Warcraft III");
  });

  it("says why it did not load", async () => {
    const { dialog, core } = await open("Game data");
    const failed = { ...game, loaded: false, error: "No storage here", version: 3, game: null };
    core.tell({ event: "gameData.changed", payload: failed });
    await dialog.findByText("Did not load: No storage here");
  });
});
