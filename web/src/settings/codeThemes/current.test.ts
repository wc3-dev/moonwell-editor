// @vitest-environment jsdom
import { beforeEach, describe, expect, it, vi } from "vitest";
import { settings, settingsProblems } from "../settings.svelte.ts";
import { useFolder } from "../testing.ts";
import { type CodeTheme, codeThemeWith } from "./codeThemes.ts";
import { currentCodeTheme, putOnCode } from "./current.ts";

const color = (token: string) =>
  document.documentElement.style.getPropertyValue(`--code-${token}`).toLowerCase();

beforeEach(() => {
  document.documentElement.removeAttribute("style");
  useFolder();
});

describe("the theme scripts are drawn in", () => {
  it("is Dark Plus, or Light Plus under a light editor theme, until one is chosen", () => {
    expect(currentCodeTheme().id).toBe("dark-plus");
    useFolder({ settings: '{"appearance.theme": "github-light"}' });
    expect(currentCodeTheme().id).toBe("light-plus");
  });

  it("is the one chosen, whatever the editor theme", () => {
    useFolder({
      settings: '{"appearance.theme": "github-light", "appearance.codeTheme": "monokai"}',
    });
    expect(currentCodeTheme().id).toBe("monokai");
  });

  it("is the usual one for an id no theme has, which the settings say", () => {
    useFolder({ settings: '{\n  "appearance.codeTheme": "no-such-theme"\n}' });
    expect(currentCodeTheme().id).toBe("dark-plus");
    expect(settingsProblems()).toEqual([
      { code: "badValue", key: "appearance.codeTheme", line: 2 },
    ]);
  });

  it("is the later version of a palette from before", () => {
    useFolder({ settings: '{"appearance.codeTheme": "one-dark"}' });
    expect(settings.codeTheme).toBe("one-dark-pro");
    expect(settingsProblems()).toEqual([]);
  });
});

describe("a code theme on the page", () => {
  const theme = (id: string) => codeThemeWith(id) as CodeTheme;

  it("is a variable for each kind of word, and nothing else", async () => {
    putOnCode(theme("dracula"));
    await vi.waitFor(() => expect(color("keyword")).toBe("#ff79c6"));
    const names = [...document.documentElement.style];
    expect(names.every((name) => name.startsWith("--code-"))).toBe(true);
  });

  it("is not put on once another was chosen, however long it took to load", async () => {
    putOnCode(theme("monokai"))();
    putOnCode(theme("dracula"));
    await vi.waitFor(() => expect(color("bg")).toBe("#282a36"));
    await new Promise((resolve) => setTimeout(resolve, 50));
    expect(color("bg")).toBe("#282a36");
  });
});
