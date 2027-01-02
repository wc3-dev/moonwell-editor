import { readFileSync } from "node:fs";
import { beforeEach, describe, expect, test } from "vitest";
import { connect, settingsRules } from "../bridge/index.ts";
import { answered, FakeCore } from "../bridge/testing.ts";
import schema from "./schemas/settings.schema.json";
import {
  cameraControls,
  graphicsModes,
  settings,
  settingsDefaults,
  settingsProblems,
  textureQualities,
} from "./settings.svelte.ts";
import { useFolder } from "./testing.ts";

const defaults = {
  theme: "kanagawa-dragon",
  codeTheme: null,
  scale: 100,
  gameFolder: null,
  graphicsMode: "de",
  textureQuality: "high",
  cameraControls: "mouse",
  worldEditorCircle: false,
  fpsCounter: false,
  teamColor: "red",
  showHidden: false,
  confirm: true,
  alphaNotice: true,
  reopenLastMap: false,
  checkForUpdates: true,
  terminalShell: null,
};

let core: FakeCore;
beforeEach(() => {
  core = new FakeCore(() => answered());
  connect(core);
  useFolder();
});

const written = () => core.asked.map(({ args }) => (args as { text: string }).text);

describe("reading settings.json", () => {
  test("no file is every default", () => {
    expect(settings).toEqual(defaults);
    expect(settingsProblems()).toEqual([]);
  });

  test("every key is read, and those the page does not know are nobody's mistake", () => {
    useFolder({
      settings: `{
        // all of them
        "appearance.theme": "nord",
        "appearance.codeTheme": "monokai",
        "appearance.uiScale": 80,
        "game.folder": "D:/War3",
        "game.graphicsMode": "hd",
        "terrain.textureQuality": "low",
        "terrain.cameraControls": "touchpad",
        "terrain.worldEditorCircle": true,
        "terrain.fpsCounter": true,
        "objects.teamColor": "lightBlue",
        "objects.showHidden": true,
        "editor.confirm": false,
        "editor.alphaNotice": false,
        "editor.reopenLastMap": true,
        "editor.checkForUpdates": false,
        "terminal.shell": "bash",
        "editor.experimental": true,
      }`,
    });
    expect(settings).toEqual({
      theme: "nord",
      codeTheme: "monokai",
      scale: 80,
      gameFolder: "D:/War3",
      graphicsMode: "hd",
      textureQuality: "low",
      cameraControls: "touchpad",
      worldEditorCircle: true,
      fpsCounter: true,
      teamColor: "lightBlue",
      showHidden: true,
      confirm: false,
      alphaNotice: false,
      reopenLastMap: true,
      checkForUpdates: false,
      terminalShell: "bash",
    });
    expect(settingsProblems()).toEqual([]);
  });

  test("a value that cannot be used is the default, with its line", () => {
    useFolder({ settings: '{\n  "editor.alphaNotice": false,\n  "editor.confirm": "yes"\n}' });
    expect(settings).toEqual({ ...defaults, alphaNotice: false });
    expect(settingsProblems()).toEqual([{ code: "badValue", key: "editor.confirm", line: 3 }]);
    settings.confirm = false;
    expect(settingsProblems()).toEqual([]);
  });

  test.each([
    ["appearance.theme", ""],
    ["appearance.theme", 5],
    ["appearance.codeTheme", ""],
    ["appearance.codeTheme", "no-such-theme"],
    ["appearance.uiScale", "120"],
    ["appearance.uiScale", 110],
    ["game.folder", ""],
    ["game.folder", 5],
    ["game.graphicsMode", "ultra"],
    ["terrain.textureQuality", "ultra"],
    ["terrain.cameraControls", "pen"],
    ["terrain.worldEditorCircle", "yes"],
    ["terrain.fpsCounter", 1],
    ["editor.confirm", 1],
    ["editor.alphaNotice", null],
    ["editor.reopenLastMap", "true"],
    ["editor.checkForUpdates", 0],
  ])("%s of %j cannot be used", (key, value) => {
    useFolder({ settings: JSON.stringify({ [key]: value }) });
    expect(settings).toEqual(defaults);
    expect(settingsProblems()).toEqual([{ code: "badValue", key, line: 1 }]);
  });

  test("a file that cannot be read says only that", () => {
    useFolder({ settings: "{\n  oops" });
    expect(settings).toEqual(defaults);
    expect(settingsProblems()).toEqual([{ code: "notJson", line: 2 }]);
  });
});

describe("setting one", () => {
  test("edits it into the file under its key, and keeps the comments", () => {
    useFolder({ settings: '{\n  // mine\n  "editor.confirm": false\n}' });
    settings.scale = 120;
    expect(settings.scale).toBe(120);
    expect(written()).toEqual([
      '{\n  // mine\n  "editor.confirm": false,\n  "appearance.uiScale": 120\n}',
    ]);
  });

  test("back to its default takes it out of the file", () => {
    useFolder({
      settings: '{\n  // mine\n  "appearance.uiScale": 120,\n  "game.folder": "D:/War3"\n}',
    });
    settings.scale = 100;
    settings.gameFolder = null;
    expect(written().at(-1)).toBe("{\n  // mine\n}");
    expect(settings).toEqual(defaults);
  });

  test("keeps the keys the page does not know", () => {
    useFolder({ settings: '{\n\t"future.feature": [1, {"a": 2}] // soon\n}' });
    settings.scale = 120;
    expect(written()).toEqual([
      '{\n\t"future.feature": [1, {"a": 2}], // soon\n\t"appearance.uiScale": 120\n}',
    ]);
  });
});

describe("the schema", () => {
  test("says of each key what the page on the settings says first", () => {
    const rows = readFileSync("docs/settings.md", "utf8").matchAll(
      /^\| `([a-z]+\.\w+)` +\| (.*?) +\|/gm,
    );
    const said = new Map([...rows].map(([, key = "", text = ""]) => [key, text]));
    const { $schema: _, ...keys } = schema.properties;
    expect([...said.keys()].sort()).toEqual(Object.keys(keys).sort());
    for (const [key, { description }] of Object.entries(keys)) {
      const text = said.get(key)?.replaceAll("`", "").replace(/\.$/, "") ?? "";
      expect(description.startsWith(text), `${key}: ${description}`).toBe(true);
    }
  });

  const properties: Record<string, { default?: unknown; enum?: unknown[]; description?: string }> =
    schema.properties;

  test("has every key of the page, with its default", () => {
    for (const [key, value] of Object.entries(settingsDefaults)) {
      expect(properties[key]?.default, key).toEqual(value);
    }
  });

  test("offers the values the page takes", () => {
    expect(properties["appearance.uiScale"]?.enum).toEqual(settingsRules.scales);
    expect(properties["game.graphicsMode"]?.enum).toEqual(graphicsModes.map(({ of }) => of));
    expect(properties["terrain.textureQuality"]?.enum).toEqual(
      textureQualities.map(({ of }) => of),
    );
    expect(properties["terrain.cameraControls"]?.enum).toEqual(cameraControls.map(({ of }) => of));
  });

  test("says what every key is, and allows no other", () => {
    for (const [key, property] of Object.entries(properties)) {
      expect(property.description, key).toBeTruthy();
    }
    expect(schema.additionalProperties).toBe(false);
  });
});
