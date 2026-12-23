// @vitest-environment jsdom
import { describe, expect, it } from "vitest";
import { keyOf, shownKey, typingIn } from "./keys.ts";

const press = (key: string, mods: { ctrl?: boolean; shift?: boolean; alt?: boolean } = {}) => ({
  key,
  ctrlKey: mods.ctrl ?? false,
  shiftKey: mods.shift ?? false,
  altKey: mods.alt ?? false,
});

describe("a key", () => {
  it("is the press's modifiers and key", () => {
    expect(keyOf(press("n", { ctrl: true, shift: true }))).toBe("Ctrl+Shift+N");
    expect(keyOf(press("ArrowLeft", { alt: true }))).toBe("Alt+ArrowLeft");
    expect(keyOf(press("F2"))).toBe("F2");
    expect(keyOf(press(" "))).toBe("Space");
  });

  it("is the character AltGr makes, with the modifiers Windows sends for it", () => {
    expect(keyOf(press("{", { ctrl: true, alt: true }))).toBe("Ctrl+Alt+{");
  });

  it("is none for a modifier, a dead key, an input method's or Caps Lock alone", () => {
    for (const key of ["Shift", "AltGraph", "Dead", "Process", "Unidentified", "CapsLock"]) {
      expect(keyOf(press(key, { ctrl: true, alt: true }))).toBeNull();
    }
  });

  it("shows with spaces, and arrows as arrows", () => {
    expect(shownKey("Ctrl+Shift+Z")).toBe("Ctrl Shift Z");
    expect(shownKey("Alt+ArrowRight")).toBe("Alt →");
  });
});

describe("typing", () => {
  it("is what the user does in a box for text, and not in a check box or a button", () => {
    const made = (tag: string, type?: string) =>
      Object.assign(document.createElement(tag), type ? { type } : {});

    expect(typingIn(made("input"))).toBe(true);
    expect(typingIn(made("textarea"))).toBe(true);
    expect(typingIn(made("input", "checkbox"))).toBe(false);
    expect(typingIn(made("button"))).toBe(false);
    expect(typingIn(null)).toBe(false);
  });
});
