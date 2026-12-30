import { beforeEach, describe, expect, it } from "vitest";
import { useFolder } from "../settings/testing.ts";
import { hasOwnKeys, hotkeyProblems, keysOf, resetKeys, setKeys } from "./hotkeys.ts";
import { aCore, askedOf, command } from "./testing.ts";

const save = command("save", "Ctrl+S");
const redo = command("redo", "Ctrl+Y", "Ctrl+Shift+Z");
const reload = command("reload");
const all = [save, redo, reload];

let core: ReturnType<typeof aCore>["core"];
const written = () =>
  askedOf(core, "settings.write").map((args) => (args as { text: string }).text);
const keys = () => all.map(keysOf);

beforeEach(() => {
  ({ core } = aCore());
  useFolder();
});

describe("a command's keys", () => {
  it("are those out of the box, or the file's", () => {
    expect(keys()).toEqual([["Ctrl+S"], ["Ctrl+Y", "Ctrl+Shift+Z"], []]);
    useFolder({ hotkeys: '{"save": ["F5", "F6"], "redo": [], "reload": ["Ctrl+1"]}' });
    expect(keys()).toEqual([["F5", "F6"], [], ["Ctrl+1"]]);
    expect(all.map(hasOwnKeys)).toEqual([true, true, true]);
  });

  it("are written when the user gives it others, and taken out when they are the usual again", () => {
    useFolder({ hotkeys: '{\n  // mine\n  "save": ["F5"]\n}' });
    setKeys(reload, ["Alt+1"]);
    setKeys(save, ["Ctrl+S"]);
    expect(written()).toEqual([
      '{\n  // mine\n  "save": ["F5"],\n  "reload": ["Alt+1"]\n}',
      '{\n  // mine\n  "reload": ["Alt+1"]\n}',
    ]);
    expect(keys()).toEqual([["Ctrl+S"], ["Ctrl+Y", "Ctrl+Shift+Z"], ["Alt+1"]]);
  });

  it("are all reset in one write, which leaves what is no command's", () => {
    useFolder({ hotkeys: '{\n  "future": [1],\n  "save": ["F5"],\n  "redo": []\n}' });
    resetKeys(all);
    expect(written()).toEqual(['{\n  "future": [1]\n}']);
    expect(all.some(hasOwnKeys)).toBe(false);
  });
});

describe("a mistake in hotkeys.json", () => {
  it("is an id that no command has, with its line", () => {
    useFolder({ hotkeys: '{\n  "$schema": "x",\n  "save": ["F5"],\n  "nope": ["F1"]\n}' });
    expect(hotkeyProblems(all)).toEqual([{ code: "unknownKey", key: "nope", line: 4 }]);
    expect(keysOf(save)).toEqual(["F5"]);
  });

  it("is not the id of a command that only another version has", () => {
    useFolder({ hotkeys: '{"showScripts": ["Ctrl+4"]}' });
    expect(hotkeyProblems(all)).toEqual([]);
  });

  it("is a value that is no list of keys, for which the usual ones are used", () => {
    useFolder({ hotkeys: '{\n  "save": "F5",\n  "redo": ["F6", 3],\n  "reload": null\n}' });
    expect(hotkeyProblems(all)).toEqual([
      { code: "badValue", key: "save", line: 2 },
      { code: "badValue", key: "redo", line: 3 },
      { code: "badValue", key: "reload", line: 4 },
    ]);
    expect(all.some(hasOwnKeys)).toBe(false);
  });

  it("is a file that cannot be read, and it is the only one", () => {
    useFolder({ hotkeys: '{\n  "nope": [\n' });
    expect(hotkeyProblems(all)).toEqual([{ code: "notJson", line: 3 }]);
  });
});
