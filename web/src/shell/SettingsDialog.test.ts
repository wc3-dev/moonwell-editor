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
  type Folder,
  game,
  press,
  showWindow,
  stateOf,
} from "./testing.ts";

afterEach(cleanup);

/** Opens the settings, with these in the files, on a tab. */
async function open(
  tab: "General" | "Hotkeys" | "Map" | "Game data",
  files: Folder & { own?: object } = {},
  answers: Answers = {},
  subjects?: Subject[],
) {
  const { own = {}, ...folder } = files;
  const text = JSON.stringify({ "editor.alphaNotice": false, ...own });
  const window = await showWindow(answers, { settings: text, ...folder }, subjects);
  await press("F10");
  const element = await screen.findByRole("dialog", { name: "Settings" });
  const dialog = within(element);
  if (tab !== "General") {
    // Bits UI's tabs open as the press starts.
    await fireEvent.mouseDown(dialog.getByRole("tab", { name: tab }), { button: 0 });
    await fireEvent.click(dialog.getByRole("tab", { name: tab }));
  }
  return { ...window, dialog, element };
}

describe("the general settings", () => {
  it("are in settings.json as soon as they are changed", async () => {
    const { dialog, written } = await open("General");
    await fireEvent.click(dialog.getByRole("radio", { name: "Classic" }));
    dialog.getByText("Drag with the middle button to pan the map, with Ctrl to rotate it.");
    await fireEvent.click(dialog.getByRole("radio", { name: "Touchpad" }));
    dialog.getByText("Drag with the right button to pan the map, with Ctrl to rotate it.");
    await fireEvent.click(dialog.getByRole("radio", { name: "120%" }));
    await fireEvent.click(dialog.getByRole("checkbox", { name: /^Ask before reloading/ }));
    await fireEvent.click(dialog.getByRole("checkbox", { name: /^Show the alpha notice/ }));
    await fireEvent.click(dialog.getByRole("checkbox", { name: /hidden objects/ }));
    await fireEvent.click(dialog.getByRole("radio", { name: "Player 2: Blue" }));
    expect(written("settings.json").at(-1)).toEqual({
      "game.graphicsMode": "sd",
      "terrain.cameraControls": "touchpad",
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
    const options = await screen.findAllByRole("option");
    expect(options).toHaveLength(allThemes().length);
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
    expect(await screen.findAllByRole("option")).toHaveLength(64);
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
    expect(keysOf(dialog, "Show the Object Editor").textContent?.trim()).toBe("None");

    await fireEvent.click(keysOf(dialog, "Save the map"));
    expect(keysOf(dialog, "Save the map").textContent?.trim()).toBe("Press a key…");
    // A modifier alone is no key yet.
    await press("Control", { ctrlKey: true });
    await press("F5");
    expect(keysOf(dialog, "Save the map").textContent?.trim()).toBe("F5");
    expect(written("hotkeys.json").at(-1)).toMatchObject({ save: ["F5"] });
    expect(shell.commandOf("F5")?.id).toBe("save");

    const reset = dialog.getByRole("button", { name: "Reset Save the map" }) as HTMLButtonElement;
    expect(reset.title).toBe("Back to Ctrl S");
    await fireEvent.click(reset);
    expect(keysOf(dialog, "Save the map").textContent?.trim()).toBe("Ctrl S");
    expect(reset.disabled).toBe(true);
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
    dialog.getByText("also Save the map");
    dialog.getByText("also Undo");
    await fireEvent.click(dialog.getByRole("button", { name: "Reset every hotkey" }));
    expect(dialog.queryByText(/^also/)).toBeNull();
    expect(keysOf(dialog, "Reload the map from disk").textContent?.trim()).toBe("None");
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

describe("the page on the map", () => {
  const openMap = (more: object) => ({
    "map.current": () => answered({ map: mapAt("C:\\Maps\\Arena", more), state: stateOf(1) }),
  });

  it("says what it is and which tables the game reads for it", async () => {
    const options = {
      dataSet: "Custom",
      dataVersion: "Frozen Throne",
      values: "custom_v1",
      objects: "base",
    };
    const more = {
      title: "Troll |cffff0000Arena|r",
      expansion: false,
      options,
      problems: ["One."],
    };
    const { dialog } = await open("Map", {}, openMap(more));
    for (const text of [
      "Troll Arena",
      "C:\\Maps\\Arena",
      "Folder, Reign of Chaos (RoC)",
      "Custom",
      "Frozen Throne",
      "From custom_v1",
      "Those in the base tables",
      "1 (the status bar lists them)",
    ])
      expect(dialog.getByText(text), text).toBeTruthy();
  });

  it("says what the subjects know of it", async () => {
    const objects = {
      ...aSubject("showObjects", "Object Editor"),
      facts: () => [{ name: "Custom objects", value: "Units: 12" }],
    };
    const { dialog } = await open("Map", {}, openMap({}), [objects]);
    dialog.getByText("Custom objects");
    dialog.getByText("Units: 12");
  });

  it("says when its data set is not known, and when no map is open", async () => {
    const { dialog } = await open("Map", {}, openMap({}));
    dialog.getByText("Unknown: the map has no war3map.w3i the editor can read");
    dialog.getByText("Folder");
    cleanup();
    (await open("Map")).dialog.getByText("No map is open.");
  });
});

describe("the page on the game's data", () => {
  it("says where it is read from, and lets the user choose another folder", async () => {
    const { dialog, asked } = await open(
      "Game data",
      {},
      {
        "gameData.choose": () =>
          answered({ ...game, folder: "D:\\War3", loaded: false, version: 3 }),
      },
    );
    for (const text of ["C:\\Warcraft III", "3.0.1.24371", "Loaded"]) dialog.getByText(text);
    await fireEvent.click(dialog.getByRole("button", { name: "Change folder…" }));
    await dialog.findByText("Loading…");
    dialog.getByText("D:\\War3");
    expect(asked("gameData.choose")).toHaveLength(1);
  });

  it("says why it did not load", async () => {
    const { dialog, core } = await open("Game data");
    const failed = { ...game, loaded: false, error: "No storage here", version: 3, game: null };
    core.tell({ event: "gameData.changed", payload: failed });
    await dialog.findByText("Did not load: No storage here");
  });
});
