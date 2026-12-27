import { readFileSync } from "node:fs";
import { describe, expect, it } from "vitest";
import { contrast } from "../themes/color.ts";
import {
  type CodeTheme,
  codeColors,
  codeThemes,
  codeThemeWith,
  codeTokens,
  loadCodeTheme,
  loadCodeThemes,
} from "./codeThemes.ts";

const named = (id: string) => codeThemeWith(id) as CodeTheme;

describe("the code themes", () => {
  it("are VS Code's own, dark and light", () => {
    const names = codeThemes.map((each) => each.name);
    for (const name of ["Dracula Theme", "Dark Plus", "Monokai", "GitHub Dark", "Light Plus"]) {
      expect(names).toContain(name);
    }
  });

  it("leave Aurora X out, for its GPL", () => {
    expect(codeThemeWith("aurora-x")).toBeUndefined();
  });

  it("put the dark ones first", () => {
    const types = codeThemes.map((each) => each.type);
    expect(types.lastIndexOf("dark")).toBeLessThan(types.indexOf("light"));
  });

  it("are those the schema of settings.json has", () => {
    const schema = JSON.parse(
      readFileSync(new URL("../schemas/settings.schema.json", import.meta.url), "utf8"),
    );
    const { enum: ids } = schema.properties["appearance.codeTheme"];
    expect(ids.filter(Boolean).sort()).toEqual(codeThemes.map(({ id }) => id).sort());
  });

  it("keep a choice of a palette from before", () => {
    expect(named("one-dark")).toBe(named("one-dark-pro"));
    expect(named("gruvbox-dark").id).toBe("gruvbox-dark-medium");
  });
});

describe("a code theme's colours", () => {
  it("come from its file, which loads when it is asked for, once", async () => {
    expect(named("dracula")).not.toHaveProperty("colors");
    const loading = loadCodeTheme(named("dracula"));
    expect(loadCodeTheme(named("dracula"))).toBe(loading);
    expect((await loading).colors["editor.background"]?.toLowerCase()).toBe("#282a36");
  });

  it("are there for every kind of word, in each theme", async () => {
    const all = await loadCodeThemes();
    expect(
      all.map(({ id, name, type, highContrast }) => ({ id, name, type, highContrast })),
    ).toEqual(codeThemes);
    for (const each of all) {
      const colors = codeColors(each);
      for (const token of codeTokens.filter((token) => token !== "selected")) {
        expect(colors[token], `${each.id} ${token}`).toMatch(/^#([0-9a-f]{3,4}){1,2}$/i);
      }
    }
  });

  it("show names where they are selected", async () => {
    const all = (await loadCodeThemes()).map((theme) => ({ id: theme.id, ...codeColors(theme) }));
    expect(all.filter(({ selected }) => selected !== "currentcolor").map(({ id }) => id)).toEqual([
      "github-dark-high-contrast",
      "github-light-high-contrast",
    ]);
    // One that can be seen through is tuned to the text on it.
    for (const { id, fg, selection, selected } of all.filter(
      (each) => each.selection.length <= 7,
    )) {
      const shown = selected === "currentcolor" ? fg : selected;
      expect(contrast(shown, selection), id).toBeGreaterThan(1.5);
    }
  });

  it("are those VS Code gives the text", async () => {
    const colors = codeColors(await loadCodeTheme(named("dracula")));
    const lower = Object.fromEntries(
      Object.entries(colors).map(([token, color]) => [token, color.toLowerCase()]),
    );
    expect(lower).toMatchObject({
      bg: "#282a36",
      keyword: "#ff79c6",
      function: "#50fa7b",
      string: "#f1fa8c",
      number: "#bd93f9",
      comment: "#6272a4",
    });
  });
});
