// @vitest-environment jsdom
import { describe, expect, test } from "vitest";
import type { Action } from "./keymap.ts";
import type { Page } from "./pages.svelte.ts";
import {
  answerKey,
  hasTextToCopy,
  inMonaco,
  inPopup,
  inTerminal,
  type KeyPlace,
  typingIn,
} from "./windowKeys.ts";

const details: KeyPlace = {
  page: "details",
  dialogOpen: false,
  mapOpen: true,
  typing: false,
  inPopup: false,
  textSelected: false,
};

const on = (page: Page, more: Partial<KeyPlace> = {}): KeyPlace => ({ ...details, page, ...more });

const objectKeys: Action[] = ["rename", "fieldIds", "newObject", "copyObject", "back", "forward"];

describe("a dialog", () => {
  test.each<Action>(["save", "undo", "settings", "deleteObject"])("keeps %s", (action) => {
    expect(answerKey(action, false, on("details", { dialogOpen: true }))).toEqual({});
  });

  test("keeps Esc", () => {
    expect(answerKey(undefined, true, on("details", { dialogOpen: true }))).toEqual({});
  });
});

describe("on the details page", () => {
  test.each<Action>([
    "save",
    "newObject",
    "rename",
    "filterFields",
    "copyObject",
    "fieldIds",
    "back",
    "forward",
    "settings",
    "undo",
    "redo",
    "deleteObject",
  ])("%s runs and takes the key", (action) => {
    expect(answerKey(action, false, details)).toEqual({ command: action, prevent: true });
  });

  test.each<Action>(["undo", "redo", "deleteObject"])("%s is a box's own", (action) => {
    expect(answerKey(action, false, on("details", { typing: true }))).toEqual({});
  });

  test.each<Action>(["save", "newObject", "rename", "filterFields"])(
    "%s still runs in a box",
    (action) => {
      expect(answerKey(action, false, on("details", { typing: true })).command).toBe(action);
    },
  );

  test("Delete is a popup's own", () => {
    expect(answerKey("deleteObject", false, on("details", { inPopup: true }))).toEqual({});
  });

  test("copy and paste run", () => {
    expect(answerKey("copy", false, details)).toEqual({ command: "copy", prevent: true });
    expect(answerKey("paste", false, details)).toEqual({ command: "paste", prevent: true });
  });

  test.each<Partial<KeyPlace>>([{ typing: true }, { inPopup: true }, { mapOpen: false }])(
    "copy and paste leave %o alone",
    (place) => {
      expect(answerKey("copy", false, on("details", place))).toEqual({});
      expect(answerKey("paste", false, on("details", place))).toEqual({});
    },
  );

  test("text selected keeps copy, not paste", () => {
    expect(answerKey("copy", false, on("details", { textSelected: true }))).toEqual({});
    expect(answerKey("paste", false, on("details", { textSelected: true })).command).toBe("paste");
  });

  test("Esc dismisses", () => {
    expect(answerKey(undefined, true, details)).toEqual({ command: "dismiss" });
  });

  test("a key with no action does nothing", () => {
    expect(answerKey(undefined, false, details)).toEqual({});
  });
});

describe("on the table page", () => {
  const table = on("table");

  test("the filter key goes to the table's filter", () => {
    expect(answerKey("filterFields", false, table)).toEqual({
      command: "focusTableFilter",
      prevent: true,
    });
  });

  test.each(objectKeys)("%s does nothing, but takes the key", (action) => {
    expect(answerKey(action, false, table)).toEqual({ prevent: true });
  });

  test("Delete does nothing and leaves the key", () => {
    expect(answerKey("deleteObject", false, table)).toEqual({});
    expect(answerKey("deleteObject", false, on("table", { typing: true }))).toEqual({});
  });

  test.each<Action>(["save", "undo", "redo", "settings"])("%s still runs", (action) => {
    expect(answerKey(action, false, table)).toEqual({ command: action, prevent: true });
  });

  test("copy and paste are the grid's", () => {
    expect(answerKey("copy", false, table)).toEqual({});
  });

  test("Esc dismisses", () => {
    expect(answerKey(undefined, true, table)).toEqual({ command: "dismiss" });
  });
});

describe("on the map page", () => {
  const map = on("map");

  test.each<Action>(["save", "settings", "undo", "redo"])("%s runs", (action) => {
    expect(answerKey(action, false, map)).toEqual({ command: action, prevent: true });
  });

  test.each<Action>(["rename", "back", "newObject"])("%s is the view's", (action) => {
    expect(answerKey(action, false, map)).toEqual({});
  });

  test("Esc is the view's", () => {
    expect(answerKey(undefined, true, map)).toEqual({});
  });
});

describe("in the trigger editor", () => {
  const triggers = on("triggers");

  test("rename and delete are the editor's", () => {
    expect(answerKey("rename", false, triggers)).toEqual({
      command: "renameTrigger",
      prevent: true,
    });
    expect(answerKey("deleteObject", false, triggers)).toEqual({
      command: "deleteTrigger",
      prevent: true,
    });
  });

  test("in a box F2 is only taken, and Delete is the box's", () => {
    expect(answerKey("rename", false, on("triggers", { typing: true }))).toEqual({ prevent: true });
    expect(answerKey("deleteObject", false, on("triggers", { typing: true }))).toEqual({});
  });

  test("in a popup the same", () => {
    expect(answerKey("rename", false, on("triggers", { inPopup: true }))).toEqual({
      prevent: true,
    });
    expect(answerKey("deleteObject", false, on("triggers", { inPopup: true }))).toEqual({});
  });

  test("Esc dismisses", () => {
    expect(answerKey(undefined, true, triggers)).toEqual({ command: "dismiss" });
  });
});

describe.each<Page>(["triggers", "scripts"])("on %s", (page) => {
  test.each<Action>(["save", "settings", "undo", "redo"])("%s runs", (action) => {
    expect(answerKey(action, false, on(page))).toEqual({ command: action, prevent: true });
  });

  test.each<Action>(["newObject", "copyObject", "fieldIds", "filterFields", "back", "copy"])(
    "%s does nothing",
    (action) => {
      expect(answerKey(action, false, on(page))).toEqual({});
    },
  );
});

test("on the scripts page F2 and Delete are the editor's own", () => {
  expect(answerKey("rename", false, on("scripts"))).toEqual({});
  expect(answerKey("deleteObject", false, on("scripts"))).toEqual({});
});

const everyPage: Page[] = ["details", "table", "map", "triggers", "scripts"];

describe("the command palette's key", () => {
  test.each(everyPage)("opens it on %s", (page) => {
    expect(answerKey("commandPalette", false, on(page))).toEqual({
      command: "commandPalette",
      prevent: true,
    });
  });

  test("opens it from a box", () => {
    expect(answerKey("commandPalette", false, on("details", { typing: true })).command).toBe(
      "commandPalette",
    );
  });

  test("leaves a popup alone", () => {
    expect(answerKey("commandPalette", false, on("details", { inPopup: true }))).toEqual({});
  });

  test("leaves a dialog alone", () => {
    expect(answerKey("commandPalette", false, on("details", { dialogOpen: true }))).toEqual({});
  });
});

describe("the terminal's key", () => {
  test.each(everyPage)("shows or hides it on %s", (page) => {
    expect(answerKey("terminal", false, on(page)).command).toBe("terminal");
  });

  test("works from a box", () => {
    expect(answerKey("terminal", false, on("details", { typing: true })).command).toBe("terminal");
  });
});

describe("a key set for a command of the window", () => {
  test.each(everyPage)("runs on %s", (page) => {
    expect(answerKey("showTriggers", false, on(page)).command).toBe("showTriggers");
    expect(answerKey("kindAbility", false, on(page)).command).toBe("kindAbility");
    expect(answerKey("about", false, on(page)).command).toBe("about");
  });
});

describe.each<Action>(["changedOnly", "collapseAll", "expandAll"])("%s", (action) => {
  test("runs on the details page", () => {
    expect(answerKey(action, false, details).command).toBe(action);
  });

  test("does nothing in the table, but takes the key", () => {
    expect(answerKey(action, false, on("table"))).toEqual({ prevent: true });
  });

  test.each<Page>(["map", "triggers", "scripts"])("is left to %s", (page) => {
    expect(answerKey(action, false, on(page))).toEqual({});
  });
});

describe("where a key goes", () => {
  const element = (html: string) => {
    document.body.innerHTML = html;
    return document.body.querySelector("#it");
  };

  test("boxes", () => {
    expect(typingIn(element(`<textarea id="it"></textarea>`))).toBe(true);
    expect(typingIn(element(`<input id="it" type="text" />`))).toBe(true);
    expect(typingIn(element(`<input id="it" />`))).toBe(true);
  });

  test("not boxes", () => {
    expect(typingIn(element(`<input id="it" type="checkbox" />`))).toBeFalsy();
    expect(typingIn(element(`<button id="it"></button>`))).toBeFalsy();
    expect(typingIn(window)).toBeFalsy();
  });

  test("Monaco counts as a box", () => {
    const inside = element(`<div class="monaco-editor"><span id="it"></span></div>`);
    expect(typingIn(inside)).toBe(true);
    expect(inMonaco(inside)).toBe(true);
    expect(inMonaco(element(`<span id="it"></span>`))).toBe(false);
  });

  test("the terminal", () => {
    expect(inTerminal(element(`<div class="xterm"><textarea id="it"></textarea></div>`))).toBe(
      true,
    );
    expect(inTerminal(element(`<textarea id="it"></textarea>`))).toBe(false);
  });

  test("popups", () => {
    expect(inPopup(element(`<div role="dialog"><span id="it"></span></div>`))).toBe(true);
    expect(inPopup(element(`<div data-popup><span id="it"></span></div>`))).toBe(true);
    expect(inPopup(element(`<span id="it"></span>`))).toBe(false);
  });
});

// Chromium gives a box's selection as an offset in the box's parent, at the box, and keeps it after the focus leaves:
// a word selected in a field and a click on a row in the tree left Ctrl C copying nothing (Sven, 2026-10-29).
describe("text to copy", () => {
  const around = (node: Node | null, offset: number, text: string): Selection =>
    ({ anchorNode: node, anchorOffset: offset, toString: () => text }) as unknown as Selection;
  const byId = (id: string): HTMLElement => {
    const found = document.getElementById(id);
    if (!found) throw new Error(`No #${id}`);
    return found;
  };

  test("a word left in a box the focus has left is not text to copy", () => {
    document.body.innerHTML = `<div id="panel"><input value="Footman"><button id="row">Row</button></div>`;
    byId("row").focus();
    expect(hasTextToCopy(around(byId("panel"), 0, "Footman"))).toBe(false);
  });

  test("a word in the box with the focus is", () => {
    document.body.innerHTML = `<div id="panel"><input id="box" value="Footman"></div>`;
    byId("box").focus();
    expect(hasTextToCopy(around(byId("panel"), 0, "Footman"))).toBe(true);
  });

  test("text selected on the page is, and nothing selected is not", () => {
    document.body.innerHTML = `<p id="text">Some words</p>`;
    expect(hasTextToCopy(around(byId("text").firstChild, 0, "Some"))).toBe(true);
    expect(hasTextToCopy(around(document.body, 0, ""))).toBe(false);
    expect(hasTextToCopy(null)).toBe(false);
  });
});

describe("the Terrain Editor's keys", () => {
  const keys: Action[] = [
    "turnThing",
    "selectAll",
    "thingProperties",
    "nextGrid",
    "copy",
    "deleteObject",
  ];

  test.each(keys)("%s acts on the map", (action) => {
    expect(answerKey(action, false, on("map"))).toEqual({ command: action, prevent: true });
  });

  test.each(keys)("%s is left to a box or a list over the map", (action) => {
    expect(answerKey(action, false, on("map", { typing: true }))).toEqual({});
    expect(answerKey(action, false, on("map", { inPopup: true }))).toEqual({});
  });

  test("text selected is what a copy takes", () => {
    expect(answerKey("copy", false, on("map", { textSelected: true }))).toEqual({});
  });

  // R turned a thing, so no box of the Object Editor took an r.
  test.each<Page>(["details", "table", "triggers", "scripts"])(
    "a letter is only a letter on %s",
    (page) => {
      expect(answerKey("turnThing", false, on(page, { typing: true }))).toEqual({});
      expect(answerKey("turnThing", false, on(page))).toEqual({});
    },
  );
});
