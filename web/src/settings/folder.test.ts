import { beforeEach, describe, expect, test } from "vitest";
import { connect } from "../bridge/index.ts";
import { answered, FakeCore, refused } from "../bridge/testing.ts";
import {
  folderProblem,
  forgetProblems,
  keepValue,
  showFolder,
  writeFile,
  writeSchemas,
} from "./folder.ts";
import hotkeysSchema from "./schemas/hotkeys.schema.json?raw";
import settingsSchema from "./schemas/settings.schema.json?raw";
import themeSchema from "./schemas/theme.schema.json?raw";

let core: FakeCore;
/** The files another program holds. */
let held: Set<string>;

beforeEach(() => {
  held = new Set();
  core = new FakeCore(({ args }) => {
    const { file, place, key } = args as { file?: string; place?: string | null; key?: string };
    const name = file ?? (key && "state.json") ?? place ?? "the folder";
    return held.has(name) ? refused("settingsFile", `${name} is held`) : answered();
  });
  connect(core);
  forgetProblems();
});

test("a file, a value of the state and a place to open go to the core", async () => {
  expect(await writeFile("settings.json", "{}")).toBe(true);
  expect(await keepValue(["lastTheme"], { id: "nord" })).toBe(true);
  expect(await showFolder("themes")).toBe(true);
  expect(await showFolder()).toBe(true);
  expect(core.asked).toEqual([
    { command: "settings.write", args: { file: "settings.json", text: "{}" } },
    { command: "settings.keep", args: { key: "lastTheme", value: { id: "nord" } } },
    { command: "settings.show", args: { place: "themes" } },
    { command: "settings.show", args: { place: null } },
  ]);
  expect(folderProblem()).toBe("");
});

describe("what fails", () => {
  test("is a notice, and no error", async () => {
    held.add("settings.json");
    expect(await writeFile("settings.json", "{}")).toBe(false);
    expect(folderProblem()).toBe(
      "Could not save to the .moonwell folder, so the change lasts until the editor closes: settings.json is held",
    );
  });

  test("says what could not be opened", async () => {
    held.add("themes/mine.json").add("the folder");
    await showFolder("themes/mine.json");
    expect(folderProblem()).toBe(
      "Could not open .moonwell/themes/mine.json: themes/mine.json is held",
    );
    await showFolder();
    expect(folderProblem()).toBe("Could not open .moonwell: the folder is held");
  });

  test("shows until it works, the latest first", async () => {
    held.add("settings.json").add("hotkeys.json").add("state.json");
    await writeFile("settings.json", "{}");
    await writeFile("hotkeys.json", "{}");
    await keepValue(["lastTheme"], null);
    expect(folderProblem()).toContain("state.json is held");
    await writeFile("themes/mine.json", "{}");
    expect(folderProblem()).toContain("state.json is held");

    held.clear();
    await keepValue(["another"], null);
    expect(folderProblem()).toContain("hotkeys.json is held");
    await writeFile("hotkeys.json", "{}");
    expect(folderProblem()).toContain("settings.json is held");
    await writeFile("settings.json", "{}");
    expect(folderProblem()).toBe("");
  });
});

test("the schemas are written as they are in this version", () => {
  writeSchemas();
  expect(core.asked.map(({ args }) => args)).toEqual([
    { file: "schemas/hotkeys.schema.json", text: hotkeysSchema },
    { file: "schemas/settings.schema.json", text: settingsSchema },
    { file: "schemas/theme.schema.json", text: themeSchema },
  ]);
});
