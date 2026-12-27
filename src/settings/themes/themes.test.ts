// @vitest-environment jsdom
import { beforeEach, describe, expect, it } from "vitest";
import { connect, settingsRules } from "../../bridge/index.ts";
import { answered, FakeCore, refused } from "../../bridge/testing.ts";
import { folderProblem } from "../folder.ts";
import { settings } from "../settings.svelte.ts";
import { themeFileText, useFolder } from "../testing.ts";
import { colorKeys, parseTheme, type Theme } from "./format.ts";
import { cssName, putOn, themeVariables } from "./page.ts";
import { shippedThemes } from "./shipped.ts";
import {
  allThemes,
  copyTheme,
  currentTheme,
  replacesShipped,
  takeTheme,
  themeFiles,
  themeWith,
} from "./themes.svelte.ts";

let core: FakeCore;
let refuses: string[];

beforeEach(() => {
  refuses = [];
  core = new FakeCore(({ command }) =>
    refuses.includes(command) ? refused("settingsFile", `No ${command}`) : answered(),
  );
  connect(core);
  useFolder();
});

const shipped = (id: string) => shippedThemes.find((theme) => theme.id === id) as Theme;
const dragon = shipped("kanagawa-dragon");

describe("the theme the page is in", () => {
  it("is Kanagawa Dragon when none is chosen, or none has the id", () => {
    expect(currentTheme()).toBe(dragon);
    settings.theme = "nope";
    expect(currentTheme()).toBe(dragon);
  });

  it("is the one chosen", () => {
    settings.theme = "github-light";
    expect(currentTheme()).toBe(shipped("github-light"));
  });

  it("is still the one an id from before the theme files stood for", () => {
    expect(themeWith("gruvbox-dark")).toBe(shipped("gruvbox-dark-medium"));
    expect(themeWith("one-dark")).toBe(shipped("one-dark-pro"));
  });

  it("comes back with its file", () => {
    useFolder({
      settings: '{"appearance.theme": "mine"}',
      themes: { mine: themeFileText("Mine") },
    });
    expect(currentTheme().name).toBe("Mine");
    takeTheme("themes/mine.json", null);
    expect(currentTheme()).toBe(dragon);
    expect(settings.theme).toBe("mine");
    takeTheme("themes/mine.json", themeFileText("Mine again"));
    expect(currentTheme().name).toBe("Mine again");
  });
});

describe("a theme on the page", () => {
  it("is a CSS variable for each colour, but for the terminal's", () => {
    const wave = shipped("kanagawa-wave");
    putOn(wave);
    const { style, dataset } = document.documentElement;
    const terminal = colorKeys.filter((key) => key.startsWith("terminal."));
    const others = colorKeys.filter((key) => !key.startsWith("terminal."));
    expect(style.getPropertyValue("--state-warning-background")).toBe(
      wave.colors["state.warningBackground"],
    );
    for (const key of others)
      expect(style.getPropertyValue(cssName(key)), key).toBe(wave.colors[key]);
    for (const key of terminal) expect(style.getPropertyValue(cssName(key)), key).toBe("");
    expect(dataset.scheme).toBe("dark");
    putOn(shipped("github-light"));
    expect(dataset.scheme).toBe("light");
  });

  it("has the colours the window starts in when there is no last theme", () => {
    const variables = themeVariables(dragon);
    const { gutterVariable, borderVariable, defaultColors } = settingsRules;
    expect(defaultColors).toEqual({
      gutter: variables[gutterVariable],
      border: variables[borderVariable],
    });
  });
});

describe("the user's themes", () => {
  it("leave the list when they are deleted, also one that could never be read", () => {
    takeTheme("themes/held.json", null, true);
    expect(themeFiles()).toHaveLength(1);
    takeTheme("themes/held.json", null);
    expect(themeFiles()).toEqual([]);
  });

  it("are the files of the themes folder, each by its name, after the editor's own", () => {
    useFolder({ themes: { mine: themeFileText("Mine"), "My Theme": themeFileText("Spaced") } });
    takeTheme("themes/Loud.JSON", themeFileText("Loud"));
    expect(allThemes().slice(0, shippedThemes.length)).toEqual(shippedThemes);
    expect(
      allThemes()
        .slice(shippedThemes.length)
        .map(({ id, name, source }) => [id, name, source]),
    ).toEqual([
      ["Loud", "Loud", "user"],
      ["mine", "Mine", "user"],
      ["My Theme", "Spaced", "user"],
    ]);
  });

  it("take the place of the editor's own with the same id", () => {
    useFolder({ themes: { nord: themeFileText("My Nord") } });
    expect(allThemes()).toHaveLength(shippedThemes.length);
    expect(allThemes().findIndex(({ name }) => name === "My Nord")).toBe(
      shippedThemes.findIndex(({ id }) => id === "nord"),
    );
    expect(themeFiles().map(replacesShipped)).toEqual([true]);

    takeTheme("themes/nord.json", null);
    expect(themeWith("nord")).toBe(shipped("nord"));
    takeTheme("themes/nord.json", "{ oo");
    expect(themeWith("nord")).toBe(shipped("nord"));
    expect(themeFiles().map(replacesShipped)).toEqual([false]);
  });

  it("with a warning are used, and keep the warning", () => {
    useFolder({ themes: { mine: themeFileText("Mine", "#101010", { colours: {} }) } });
    expect(themeWith("mine")).toBeDefined();
    expect(themeFiles()).toMatchObject([
      { id: "mine", refused: false, problems: [{ code: "unknownKey", key: "colours" }] },
    ]);
  });

  it("that cannot be read are no themes, and say why", () => {
    useFolder({ themes: { bare: '{"name": "Bare", "type": "dark"}', half: "{ oo" } });
    takeTheme("themes/held.json", null, true);
    expect(allThemes()).toEqual(shippedThemes);
    expect(
      themeFiles().map(({ id, refused, problems }) => [id, refused, problems[0]?.code]),
    ).toEqual([
      ["bare", true, "missing"],
      ["half", true, "notJson"],
      ["held", true, "unreadable"],
    ]);
    takeTheme("themes/held.json", themeFileText("Held"));
    expect(themeWith("held")?.name).toBe("Held");
  });

  it("keep the last version that could be read when a save is half written", () => {
    useFolder({ themes: { mine: themeFileText("Mine", "#101010") } });
    const before = themeWith("mine");
    takeTheme("themes/mine.json", "{ oo");
    expect(themeWith("mine")).toBe(before);
    expect(themeFiles()).toMatchObject([
      { refused: true, problems: [{ code: "notJson", line: 1 }] },
    ]);
    takeTheme("themes/mine.json", themeFileText("Mine", "#303030"));
    expect(themeWith("mine")?.colors["background.base"]).toBe("#303030");
    expect(themeFiles()).toMatchObject([{ refused: false, problems: [] }]);
  });

  it("are found whatever the case of their file's name, as Windows finds the file", () => {
    const text = themeFileText("Mine");
    useFolder({ settings: '{"appearance.theme": "mine"}', themes: { mine: text } });
    // The core tells of both names of one that is renamed, and Windows reads the same file by either.
    takeTheme("themes/mine.json", text);
    takeTheme("themes/Mine.json", text);
    expect(themeFiles().map(({ id }) => id)).toEqual(["Mine"]);
    expect(currentTheme().name).toBe("Mine");
    takeTheme("themes/Mine.json", themeFileText("Mine", "#111111"));
    expect(currentTheme().colors["background.base"]).toBe("#111111");

    useFolder({ settings: '{"appearance.theme": "nord"}', themes: { Nord: themeFileText("My") } });
    expect(currentTheme().name).toBe("My");
    expect(allThemes()).toHaveLength(shippedThemes.length);
    expect(themeFiles().map(replacesShipped)).toEqual([true]);
  });

  it("are not read again from the same text", () => {
    useFolder({ themes: { mine: themeFileText("Mine") } });
    const before = themeWith("mine");
    takeTheme("themes/mine.json", themeFileText("Mine"));
    expect(themeWith("mine")).toBe(before);
  });

  it("are the files right in the themes folder, and no others", () => {
    for (const file of ["settings.json", "themes/inner/deep.json", "themes/notes.txt"]) {
      takeTheme(file, themeFileText("Not one"));
    }
    expect(themeFiles()).toEqual([]);
  });
});

describe("a copy of a theme", () => {
  const texts = () =>
    core.asked
      .filter(({ command, args }) => command === "settings.write" && file(args) !== "settings.json")
      .map(({ args }) => [file(args), (args as { text: string }).text] as const);
  const file = (args: unknown) => (args as { file: string }).file;

  it("is a file with every colour, which is chosen and opened", async () => {
    await copyTheme(dragon);

    const [[place, text]] = texts() as [readonly [string, string]];
    expect(place).toBe("themes/kanagawa-dragon-copy.json");
    const { theme, problems } = parseTheme("kanagawa-dragon-copy", text, "user");
    expect(problems).toEqual([]);
    expect(theme).toMatchObject({
      name: "Kanagawa Dragon (copy)",
      type: "dark",
      colors: dragon.colors,
    });
    expect(currentTheme()).toEqual(theme);
    expect(core.asked.at(-1)).toEqual({ command: "settings.show", args: { place } });
  });

  it("has a name and a file of its own, also when asked for twice at once", async () => {
    await Promise.all([copyTheme(dragon), copyTheme(dragon)]);
    await copyTheme(dragon);
    expect(texts().map(([place]) => place)).toEqual([
      "themes/kanagawa-dragon-copy.json",
      "themes/kanagawa-dragon-copy-2.json",
      "themes/kanagawa-dragon-copy-3.json",
    ]);
    expect(currentTheme().name).toBe("Kanagawa Dragon (copy 3)");
  });

  it("takes no file's name, in whatever case it is, nor that of one that could not be read", async () => {
    useFolder({ themes: { "Kanagawa-Dragon-Copy": "{ oo", "kanagawa-dragon-copy-2": "{ oo" } });
    await copyTheme(dragon);
    expect(texts().map(([place]) => place)).toEqual(["themes/kanagawa-dragon-copy-3.json"]);
  });

  it("has a name the core writes", async () => {
    const writable = new RegExp(settingsRules.writable);
    for (const id of ["My Theme", "Thème", ".hidden", "日本"]) {
      await copyTheme({ ...dragon, id });
    }
    const places = texts().map(([place]) => place);
    expect(places).toEqual([
      "themes/My Theme-copy.json",
      "themes/Th-me-copy.json",
      "themes/hidden-copy.json",
      "themes/theme-copy.json",
    ]);
    for (const place of places) expect(place).toMatch(writable);
  });

  it("that could not be written is not chosen", async () => {
    refuses = ["settings.write"];
    await copyTheme(dragon);
    expect(currentTheme()).toBe(dragon);
    expect(themeFiles()).toEqual([]);
    expect(core.names).not.toContain("settings.show");
    expect(folderProblem()).toContain("No settings.write");
  });

  it("whose file could not be opened is there all the same", async () => {
    refuses = ["settings.show"];
    await copyTheme(dragon);
    expect(currentTheme().id).toBe("kanagawa-dragon-copy");
    expect(folderProblem()).toBe(
      "Could not open .moonwell/themes/kanagawa-dragon-copy.json: No settings.show",
    );
  });
});
