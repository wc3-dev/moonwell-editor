import { beforeEach, describe, expect, test } from "vitest";
import { connect } from "../bridge/index.ts";
import { answered, FakeCore, refused } from "../bridge/testing.ts";
import {
  currentTheme,
  hotkeysFile,
  remember,
  remembered,
  rememberInList,
  settings,
  settingsProblems,
  startSettings,
  themeFiles,
  themeWith,
} from "./index.ts";
import { themeFileText, useFolder } from "./testing.ts";

const files = {
  folder: "C:\\Users\\name\\.moonwell",
  settings: '{"appearance.theme": "mine"}',
  hotkeys: '{"save": ["F5"]}',
  state: '{"lastTheme": {"id": "nord"}}',
  themes: [{ file: "themes/mine.json", text: themeFileText("Mine") }],
  unreadable: ["themes/held.json"],
};

let core: FakeCore;
let answer: () => ReturnType<typeof answered>;

beforeEach(() => {
  answer = () => answered(files);
  core = new FakeCore(({ command }) => (command === "settings.files" ? answer() : answered()));
  connect(core);
  useFolder();
});

const changed = (file: string, text: string | null, unreadable = false) =>
  core.tell({ event: "settings.changed", payload: { file, text, unreadable } });

describe("the start", () => {
  test("reads the settings, the hotkeys, the themes and what the editor remembers", async () => {
    await startSettings();
    expect(currentTheme().name).toBe("Mine");
    expect(hotkeysFile.values).toEqual({ save: ["F5"] });
    expect(remembered("lastTheme")).toEqual({ id: "nord" });
    expect(themeFiles().map(({ id, refused }) => [id, refused])).toEqual([
      ["held", true],
      ["mine", false],
    ]);
  });

  test("keeps what changed on disk while the files were on their way", async () => {
    answer = () => {
      changed("settings.json", '{"appearance.uiScale": 80}');
      changed("themes/mine.json", null);
      return answered(files);
    };
    await startSettings();
    expect(settings.scale).toBe(80);
    expect(themeWith("mine")).toBeUndefined();
    expect(hotkeysFile.values).toEqual({ save: ["F5"] });
  });

  test("writes the schemas, and nothing else", async () => {
    await startSettings();
    expect(core.asked.slice(1).map(({ args }) => (args as { file: string }).file)).toEqual([
      "schemas/hotkeys.schema.json",
      "schemas/settings.schema.json",
      "schemas/theme.schema.json",
    ]);
  });

  test("writes to no file the core could not read", async () => {
    answer = () => answered({ ...files, settings: null, unreadable: ["settings.json"] });
    await startSettings();
    expect(settingsProblems()).toEqual([{ code: "unreadable" }]);
    settings.scale = 120;
    expect(
      core.asked.filter(({ args }) => (args as { file?: string }).file === "settings.json"),
    ).toEqual([]);
  });

  test("without the files is in the defaults, and writes nothing", async () => {
    answer = () => refused("failed", "Broken.");
    await startSettings();
    expect(currentTheme().id).toBe("kanagawa-dragon");
    settings.scale = 120;
    remember("panel", 300);
    expect([settings.scale, remembered("panel")]).toEqual([120, 300]);
    expect(core.names).toEqual(["settings.files"]);
  });
});

describe("a file that changes on disk", () => {
  beforeEach(startSettings);

  test("and is held by another program keeps what it had, and is not written to until it is let go", () => {
    changed("settings.json", null, true);
    expect([settings.theme, settingsProblems()]).toEqual(["mine", [{ code: "unreadable" }]]);
    settings.scale = 120;
    const written = () =>
      core.asked.filter(({ args }) => (args as { file?: string }).file === "settings.json");
    expect(written()).toEqual([]);
    changed("settings.json", '{"editor.confirm": false}');
    expect([settings.confirm, settings.scale, settingsProblems()]).toEqual([false, 120, []]);
    expect(written().map(({ args }) => (args as { text: string }).text)).toEqual([
      '{"editor.confirm": false, "appearance.uiScale": 120}',
    ]);
  });

  test("changes the settings, the hotkeys and the themes at once", () => {
    changed("settings.json", '{"appearance.uiScale": 80, "appearance.theme": "mine"}');
    changed("hotkeys.json", null);
    changed("themes/mine.json", themeFileText("Mine", "#303030"));
    expect(settings.scale).toBe(80);
    expect(hotkeysFile.values).toEqual({});
    expect(currentTheme().colors["background.base"]).toBe("#303030");
    changed("themes/mine.json", null);
    expect(themeWith("mine")).toBeUndefined();
  });

  test("is what the next change of the page builds on", () => {
    changed("settings.json", '{\n  // from Rider\n  "appearance.uiScale": 80\n}');
    settings.confirm = false;
    expect(core.asked.at(-1)?.args).toEqual({
      file: "settings.json",
      text: '{\n  // from Rider\n  "appearance.uiScale": 80,\n  "editor.confirm": false\n}',
      from: { text: '{\n  // from Rider\n  "appearance.uiScale": 80\n}' },
    });
  });
});

describe("what the editor remembers", () => {
  test("is kept at once, beside what else there is", async () => {
    await startSettings();
    remember("panel", 300);
    expect(remembered("panel")).toBe(300);
    expect(remembered("lastTheme")).toEqual({ id: "nord" });
    expect(core.asked.at(-1)).toEqual({
      command: "settings.keep",
      args: { key: "panel", value: 300 },
    });
  });

  test("goes to no state.json that the core could not read, until its text comes", async () => {
    answer = () => answered({ ...files, state: null, unreadable: ["state.json"] });
    await startSettings();
    const kept = () => core.asked.filter(({ command }) => command.startsWith("settings.keep"));
    rememberInList(["favourites", "unit"], { add: "ugol" });
    remember("panel", 300);
    expect(remembered("favourites")).toEqual({ unit: ["ugol"] });
    expect(kept()).toEqual([]);

    changed("state.json", '{"favourites": {"unit": ["uhpm"], "item": ["igol"]}, "panel": 200}');
    expect(remembered("favourites")).toEqual({ unit: ["uhpm", "ugol"], item: ["igol"] });
    expect(remembered("panel")).toBe(300);
    expect(kept().map(({ args }) => args)).toEqual([
      { key: "favourites", within: ["unit"], add: "ugol" },
      { key: "panel", value: 300 },
    ]);
  });

  test("is nothing when the file cannot be read", () => {
    for (const state of [null, "{nope", "[300]"]) {
      useFolder({ state });
      expect(remembered("panel")).toBeUndefined();
    }
    useFolder({ state: '\uFEFF{\n  // by hand\n  "panel": 300,\n}' });
    expect(remembered("panel")).toBe(300);
  });
});
