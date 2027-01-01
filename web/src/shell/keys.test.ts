// @vitest-environment jsdom
import { describe, expect, it } from "vitest";
import { hasTextToCopy, inPopup, isOwn, keyOf, keysOfPress, shownKey, typingIn } from "./keys.ts";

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

  it("of a digit is another on the number pad", () => {
    expect(keyOf({ ...press("5"), code: "Digit5" })).toBe("5");
    expect(keyOf({ ...press("5"), code: "Numpad5" })).toBe("Numpad5");
    expect(shownKey("Ctrl+Numpad5")).toBe("Ctrl Num 5");
    // Without Num Lock it is what else the key does.
    expect(keyOf({ ...press("Home"), code: "Numpad7" })).toBe("Home");
  });

  it("of a digit or a bracket can go by its place too", () => {
    expect(keysOfPress({ ...press("å"), code: "BracketLeft" })).toEqual(["Å", "["]);
    expect(keysOfPress({ ...press("Dead", { shift: true }), code: "BracketRight" })).toEqual([
      "Shift+]",
    ]);
    expect(keysOfPress({ ...press("&"), code: "Digit1" })).toEqual(["&", "1"]);
    expect(keysOfPress({ ...press("1", { ctrl: true }), code: "Digit1" })).toEqual(["Ctrl+1"]);
    expect(keysOfPress({ ...press("5"), code: "Numpad5" })).toEqual(["Numpad5"]);
    expect(keysOfPress(press("g"))).toEqual(["G"]);
  });

  it("of a letter goes by its place where the keyboard has no Latin letters, and only there", () => {
    expect(keysOfPress({ ...press("ы", { ctrl: true }), code: "KeyS" })).toEqual([
      "Ctrl+Ы",
      "Ctrl+S",
    ]);
    expect(keysOfPress({ ...press("σ"), code: "KeyS" })).toEqual(["Σ", "S"]);
    // As French and Swedish keyboards have them.
    expect(keysOfPress({ ...press("a"), code: "KeyQ" })).toEqual(["A"]);
    expect(keysOfPress({ ...press("ö"), code: "Semicolon" })).toEqual(["Ö"]);
    expect(keysOfPress({ ...press("Enter"), code: "Enter" })).toEqual(["Enter"]);
  });

  it("of a comma, a point or a backquote goes by its place where a Russian keyboard has a letter there", () => {
    const placed = (key: string, code: string) =>
      keysOfPress({ ...press(key, { ctrl: true }), code });
    expect(placed("б", "Comma")).toContain("Ctrl+,");
    expect(placed("ю", "Period")).toContain("Ctrl+.");
    expect(placed("ё", "Backquote")).toContain("Ctrl+`");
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

  it("shows when it is the + itself, which also joins the parts of a key", () => {
    expect(shownKey("+")).toBe("+");
    expect(shownKey("Ctrl++")).toBe("Ctrl +");
    expect(shownKey("Ctrl+Shift++")).toBe("Ctrl Shift +");
  });
});

const made = (tag: string, type?: string) =>
  Object.assign(document.createElement(tag), type ? { type } : {});

describe("typing", () => {
  it("is what the user does in a box for text, and not in a check box or a button", () => {
    expect(typingIn(made("input"))).toBe(true);
    expect(typingIn(made("textarea"))).toBe(true);
    expect(typingIn(made("input", "checkbox"))).toBe(false);
    expect(typingIn(made("input", "range"))).toBe(false);
    expect(typingIn(made("button"))).toBe(false);
    expect(typingIn(null)).toBe(false);
  });
});

describe("a key that is for what has the focus", () => {
  const popup = () => {
    const panel = made("div");
    panel.setAttribute("data-popup", "");
    return panel.appendChild(made("input", "checkbox"));
  };

  it("is Enter or Space on a button, a link or a choice, and on what is in one", () => {
    const button = made("button");
    const icon = button.appendChild(made("span"));
    const option = made("div");
    option.setAttribute("role", "option");
    for (const target of [button, icon, option]) {
      expect([isOwn(target, "Enter"), isOwn(target, "Space")]).toEqual([true, true]);
    }
    expect(isOwn(button, "Delete")).toBe(false);
    expect(isOwn(document.body, "Enter")).toBe(false);
  });

  it("is Space on a check box, which it ticks", () => {
    expect(isOwn(made("input", "checkbox"), "Space")).toBe(true);
    expect(isOwn(made("input", "checkbox"), "Enter")).toBe(false);
  });

  it("is each that moves a slider, and no other", () => {
    const slider = made("input", "range");
    for (const key of ["ArrowLeft", "PageUp", "Home", "End"])
      expect(isOwn(slider, key), key).toBe(true);
    for (const key of ["T", "Delete", "Ctrl+PageUp"]) expect(isOwn(slider, key), key).toBe(false);
  });

  it("is each that goes to an end of a list or a tree, or a page on in it", () => {
    for (const role of ["tree", "listbox"]) {
      const list = made("div");
      list.setAttribute("role", role);
      const row = list.appendChild(made("div"));
      for (const key of ["Home", "End", "PageUp", "Shift+PageDown"])
        expect([isOwn(list, key), isOwn(row, key)], key).toEqual([true, true]);
      for (const key of ["Ctrl+Home", "Delete", "T"]) expect(isOwn(list, key), key).toBe(false);
    }
  });

  it("is each that writes or edits in a box, and in a popup those too", () => {
    for (const target of [made("input"), made("textarea"), popup()]) {
      for (const key of ["G", "Shift+G", "Delete", "PageUp", "Shift+PageUp", "Enter"])
        expect(isOwn(target, key), key).toBe(true);
      for (const key of ["Ctrl+S", "Ctrl+Shift+P", "Alt+ArrowLeft", "F2", "Shift+F3", "F10"])
        expect(isOwn(target, key), key).toBe(false);
    }
    expect(isOwn(document.body, "G")).toBe(false);
    expect(isOwn(null, "G")).toBe(false);
  });

  it("knows a popup by what is around it", () => {
    expect([inPopup(popup()), inPopup(made("input")), inPopup(null)]).toEqual([true, false, false]);
  });
});

describe("text to copy", () => {
  const select = (text: string, anchorNode: Node, anchorOffset: number) =>
    ({ toString: () => text, anchorNode, anchorOffset }) as unknown as Selection;

  it("is what is selected on the page, but for what a box kept when the user left it", () => {
    const page = document.body.appendChild(made("div"));
    page.append("Footman");
    const box = page.appendChild(made("input"));
    expect(hasTextToCopy(null)).toBe(false);
    expect(hasTextToCopy(select("", page, 0))).toBe(false);
    expect(hasTextToCopy(select("Foot", page.firstChild as Node, 0))).toBe(true);
    expect(hasTextToCopy(select("420", page, 1))).toBe(false);
    box.focus();
    expect(hasTextToCopy(select("420", page, 1))).toBe(true);
    page.remove();
  });
});
