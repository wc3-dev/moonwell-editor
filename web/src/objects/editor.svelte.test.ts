// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/svelte";
import { tick } from "svelte";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import {
  connect,
  type Kind,
  type NewValue,
  type ObjectView,
  objectRules,
  type TreeEntry,
} from "../bridge/index.ts";
import { answered, FakeCore, idOf, mapAt, refused } from "../bridge/testing.ts";
import type { MenuItem, OpenMap, Place, Shell } from "../controls/index.ts";
import { fieldOf, unitOf } from "../fields/testing.ts";
import { ObjectLists } from "../lists/index.ts";
import { entryOf } from "../lists/testing.ts";
import { settings } from "../settings/index.ts";
import { useFolder } from "../settings/testing.ts";
import { ObjectEditor } from "./editor.svelte.ts";
import ObjectsContents from "./ObjectsContents.svelte";
import ObjectsInspector from "./ObjectsInspector.svelte";
import ObjectsStage from "./ObjectsStage.svelte";

/** A core with a few objects, which it makes, changes and deletes as the real one does. */
class Objects {
  readonly all = new Map<string, ObjectView>();
  readonly core: FakeCore;
  version = 1;
  /** Refuses the next message that changes something. */
  refuses: ReturnType<typeof refused> | null = null;

  constructor() {
    for (const [id, name, baseId] of [
      ["hfoo", "Footman", null],
      ["hkni", "Knight", null],
      ["h001", "Captain", "hfoo"],
    ] as const) {
      this.add("unit", id, name, baseId);
    }
    this.add("item", "ratc", "Claws", null);
    this.core = new FakeCore(({ command, args }) => this.#answer(command, args));
  }

  add(kind: Kind, id: string, name: string, baseId: string | null): void {
    const fields = [
      fieldOf({ id: "unam", type: "string", value: name, changed: baseId !== null }),
      fieldOf({ id: "uhpm", value: "420" }),
    ];
    this.all.set(`${kind}:${id}`, unitOf(fields, { kind, id, name, baseId }));
  }

  #answer(command: string, args: unknown) {
    const { kind, id, ...more } = args as {
      kind: Kind;
      id: string;
      baseId?: string;
      from?: string;
      values?: NewValue[];
    };
    const object = this.all.get(`${kind}:${id}`);
    switch (command) {
      case "objects.tree":
        return answered(
          [...this.all.values()]
            .filter((each) => each.kind === kind)
            .map(({ id, name, baseId, fields }): TreeEntry => {
              const changed = fields.some((field) => field.changed);
              return entryOf(id, name, { baseId, changed });
            }),
        );
      case "objects.object":
        return object ? answered(object) : refused("noObject", `No ${id}.`);
      case "objects.nextId":
        return answered("h002");
      case "objects.usedBy":
        return answered([]);
      case "gameData.choices":
        return answered({});
      case "settings.write":
        return answered();
    }
    if (this.refuses) {
      const answer = this.refuses;
      this.refuses = null;
      return answer;
    }
    return this.#change(command, kind, id, object, more);
  }

  #change(
    command: string,
    kind: Kind,
    id: string | null,
    object: ObjectView | undefined,
    { baseId, from, values = [] }: { baseId?: string; from?: string; values?: NewValue[] },
  ) {
    const made = id ?? "h002";
    let count = 0;
    if (command === "objects.reset" && object) {
      const changed = object.fields.filter((field) => field.changed);
      count = new Set(changed.map(({ id }) => id)).size;
      const fields = object.fields.map((field) => ({
        ...field,
        value: field.base,
        changed: false,
      }));
      this.all.set(`${kind}:${id}`, { ...object, fields });
    } else if (command === "objects.set" && object) {
      const fields = object.fields.map((field) => {
        const given = values.find((each) => each.field === field.id);
        return given
          ? { ...field, value: given.value ?? field.base, changed: given.value !== null }
          : field;
      });
      const name = fields.find((field) => field.id === "unam")?.value ?? "";
      this.all.set(`${kind}:${id}`, { ...object, name, fields });
    } else if (command === "objects.create") this.add(kind, made, "Footman", baseId ?? "");
    else if (command === "objects.copy") {
      const copied = this.all.get(`${kind}:${from}`);
      this.add(kind, made, copied?.name ?? "", copied?.baseId ?? from ?? "");
    } else if (command === "objects.delete") this.all.delete(`${kind}:${id}`);
    this.changed();
    return answered(command === "objects.reset" ? count : made);
  }

  /** Says that the map is another one, as after an undo. */
  changed(): void {
    this.version++;
    map = openMap(map?.info.path ?? "A", this.version, map?.info);
  }
}

function openMap(path: string, version = 1, info = mapAt(path)): OpenMap {
  const parts = { objects: { version, changes: 0 } };
  return {
    id: idOf(path),
    info,
    state: { dirty: false, canUndo: false, canRedo: false, title: null, options: null, parts },
  };
}

let core: Objects;
let map = $state.raw<OpenMap | null>(null);
let shell: Shell;
let lists: ObjectLists;
let editor: ObjectEditor;
let visited: Place[];
let said: string[];

const asked = (command: string) =>
  core.core.asked.filter((each) => each.command === command).map(({ args }) => args);
const shows = (text: string) =>
  vi.waitFor(() => expect(`${editor.object?.name} ${editor.object?.id}`).toBe(text));
const life = (value: string): NewValue[] => [{ field: "uhpm", level: 0, value }];

beforeEach(() => {
  useFolder();
  core = new Objects();
  connect(core.core);
  map = openMap("A");
  visited = [];
  said = [];
  shell = {
    get map() {
      return map;
    },
    opening: false,
    problems: [],
    warnings: [],
    facts: [],
    beforeSave: async () => {},
    openMap: async () => {},
    say: (text) => said.push(text),
    keyOf: (command) => ({ paste: "Ctrl V", undo: "Ctrl Z" })[command] ?? "",
    hasKey: () => false,
    visit: (place) => visited.push(place),
    show: () => {},
    showSettings: () => {},
    shows: () => true,
    unfold: () => {},
    showObject: null,
    showSound: null,
    usedBy: null,
    mapBeside: null,
    importer: null,
  };
  lists = new ObjectLists(shell);
  editor = new ObjectEditor(shell, lists);
});
afterEach(cleanup);

describe("the object editor", () => {
  it("shows the object picked, and the one before until the next is there", async () => {
    expect(editor.object).toBeNull();
    editor.open("unit", "hfoo");
    await shows("Footman hfoo");
    editor.open("unit", "hkni");
    expect(editor.object?.id).toBe("hfoo");
    await shows("Knight hkni");
  });

  it("says why an object cannot be shown", async () => {
    editor.open("unit", "hfoo");
    await shows("Footman hfoo");
    editor.open("unit", "gone");
    await vi.waitFor(() => expect(editor.problem).toBe("No gone."));
    expect(editor.object).toBeNull();
  });

  it("starts with none in another map, and keeps its object when the map is read again", async () => {
    editor.open("unit", "hfoo");
    await shows("Footman hfoo");
    map = openMap("A", 9);
    expect(editor.id).toBe("hfoo");
    map = openMap("B");
    expect([editor.id, editor.object]).toEqual([null, null]);
  });

  it("shows the object last picked of a kind when the user comes back to the kind", async () => {
    editor.open("unit", "hfoo");
    editor.openKind("item");
    expect(editor.id).toBeNull();
    editor.open("item", "ratc");
    editor.openKind("unit");
    expect([editor.kind, editor.id]).toEqual(["unit", "hfoo"]);
    expect(visited.map(({ key }) => key)).toEqual(["unit:hfoo", "item", "item:ratc", "unit:hfoo"]);
  });

  it("has a kind without an object picked as a place too, from which back goes to the object left", async () => {
    editor.open("unit", "hfoo");
    editor.openKind("item");
    expect(visited.map((place) => place.name())).toEqual(["hfoo", "Items"]);
    visited[0]?.show();
    expect([editor.kind, editor.id]).toEqual(["unit", "hfoo"]);
    editor.open("item", "ratc");
    visited[1]?.show();
    expect([editor.kind, editor.id]).toEqual(["item", null]);
  });

  it("has the new value once an edit is done, or says why it was refused", async () => {
    editor.open("unit", "hfoo");
    await shows("Footman hfoo");
    const footman = { kind: "unit", id: "hfoo" } as const;
    expect(await editor.setOf(footman, life("500"))).toBeNull();
    expect(editor.object?.fields[1]?.value).toBe("500");
    core.refuses = refused("notNumber", "No number.");
    expect(await editor.setOf(footman, life("lots"))).toBe("No number.");
  });
});

describe("an object that an undo takes away", () => {
  const undo = (id: string) => {
    core.all.delete(`unit:${id}`);
    core.changed();
  };

  it("gives its place to its base, which back does not go away from", async () => {
    editor.open("unit", "h001");
    await shows("Captain h001");
    undo("h001");
    await vi.waitFor(() => expect([editor.object?.id, editor.problem]).toEqual(["hfoo", ""]));
    expect(visited).toHaveLength(1);
  });

  it("leaves nothing picked when the game does not have its base", async () => {
    core.add("unit", "h009", "Lost", "zzzz");
    editor.open("unit", "h009");
    await shows("Lost h009");
    undo("h009");
    await vi.waitFor(() => expect([editor.id, editor.problem]).toEqual([null, ""]));
  });

  it("is not there to paste any more, also when another one gets its id", async () => {
    editor.open("unit", "h001");
    await vi.waitFor(() => expect(editor.lists.find("unit", "h001")).toBeDefined());
    editor.copy();
    undo("h001");
    await vi.waitFor(() => expect(editor.actions.copied).toBeNull());
    core.add("unit", "h001", "Somebody else", "hkni");
    core.changed();
    await vi.waitFor(() => expect(editor.lists.find("unit", "h001")).toBeDefined());
    await editor.actions.paste();
    expect(said.at(-1)).toMatch(/^No object is copied/);
  });
});

describe("what the user opened, closed and scrolled", () => {
  /** The fields of the Footman, scrolled down. */
  async function scrolledDown() {
    editor.open("unit", "hfoo");
    await shows("Footman hfoo");
    const page = render(ObjectsStage, { editor });
    const list = editor.panel.list as HTMLElement;
    list.scrollTop = 120;
    await fireEvent.scroll(list);
    return page;
  }

  it("stays in the inspector after a look at a kind with nothing picked", async () => {
    editor.open("unit", "hfoo");
    await shows("Footman hfoo");
    render(ObjectsInspector, { editor, shell });
    const uses = () => screen.getByRole("button", { name: /^Uses/ });
    await fireEvent.click(uses());
    expect(uses().ariaExpanded).toBe("true");
    editor.openKind("item");
    await tick();
    expect(screen.queryByRole("button", { name: /^Uses/ })).toBeNull();
    editor.openKind("unit");
    await tick();
    expect(uses().ariaExpanded).toBe("true");
  });

  it("stays in the tree after a look at another page", async () => {
    const standard = () => screen.findByRole("button", { name: /^Standard/ });
    const page = render(ObjectsContents, { editor });
    await fireEvent.click(await standard());
    expect((await standard()).ariaExpanded).toBe("false");
    page.unmount();
    render(ObjectsContents, { editor });
    expect((await standard()).ariaExpanded).toBe("false");
  });

  it("stays among the fields after a look at another page, but not for another object", async () => {
    const page = await scrolledDown();
    page.unmount();
    const again = render(ObjectsStage, { editor });
    expect(editor.panel.list?.scrollTop).toBe(120);
    again.unmount();
    editor.open("unit", "hkni");
    await shows("Knight hkni");
    render(ObjectsStage, { editor });
    expect(editor.panel.list?.scrollTop).toBe(0);
  });

  it("stays for the way back from an object that was opened on another page", async () => {
    const page = await scrolledDown();
    page.unmount();
    visited[0]?.leave?.();
    editor.open("unit", "hkni");
    await shows("Knight hkni");
    render(ObjectsStage, { editor });
    await visited[0]?.show();
    expect([editor.object?.id, editor.panel.list?.scrollTop]).toEqual(["hfoo", 120]);
  });
});

describe("an object as a place to go back to", () => {
  const list = document.createElement("div");

  it("is called what the tree calls it, and by its id until that is there", async () => {
    editor.open("unit", "hfoo");
    const [place] = visited;
    expect([place?.key, place?.name(), place?.note]).toEqual(["unit:hfoo", "hfoo", "hfoo"]);
    await vi.waitFor(() => expect(place?.name()).toBe("Footman"));
  });

  it("is there for as long as the map has it, also once an undo brings it back", async () => {
    editor.open("unit", "h001");
    const [place] = visited;
    // The list is yet to come.
    expect(place?.there?.()).toBe(true);
    await vi.waitFor(() => expect(editor.lists.find("unit", "h001")).toBeDefined());
    expect(place?.there?.()).toBe(true);
    const captain = core.all.get("unit:h001") as ObjectView;
    await editor.actions.delete({ kind: "unit", id: "h001", name: "Captain" });
    await vi.waitFor(() => expect(place?.there?.()).toBe(false));
    core.all.set("unit:h001", captain);
    core.changed();
    await vi.waitFor(() => expect(place?.there?.()).toBe(true));
  });

  it("shows again scrolled as it was left, whatever its kind, without being visited anew", async () => {
    editor.panel.list = list;
    editor.open("unit", "hfoo");
    await shows("Footman hfoo");
    const [place] = visited;
    list.scrollTop = 120;
    place?.leave?.();
    editor.open("item", "ratc");
    await shows("Claws ratc");
    list.scrollTop = 0;

    await place?.show();

    expect([editor.kind, editor.id, list.scrollTop, visited.length]).toEqual([
      "unit",
      "hfoo",
      120,
      2,
    ]);
  });

  it("leaves the scroll alone when the user has gone on already", async () => {
    editor.panel.list = list;
    editor.open("unit", "hfoo");
    list.scrollTop = 120;
    visited[0]?.leave?.();
    editor.open("unit", "hkni");
    list.scrollTop = 40;
    const back = visited[0]?.show();
    editor.open("unit", "hkni");
    await back;
    expect(list.scrollTop).toBe(40);
  });
});

describe("another object with the id of one that is gone", () => {
  const knight = { kind: "unit", id: "hkni", name: "Knight" } as const;
  const make = (id: string) =>
    editor.actions.make({ from: knight, copies: false, id, problem: "" }, id);
  /** The lists show, as they do beside the object. */
  beforeEach(async () => {
    render(ObjectsContents, { editor });
    editor.open("unit", "h001");
    await shows("Captain h001");
    await vi.waitFor(() => expect(editor.lists.find("unit", "h001")).toBeDefined());
  });
  const settled = () => new Promise((resolve) => setTimeout(resolve, 30));

  it("is shown once it is made", async () => {
    await editor.actions.delete({ kind: "unit", id: "h001", name: "Captain" });
    await shows("Footman hfoo");
    await make("h001");
    await settled();
    expect([editor.id, editor.object?.baseId]).toEqual(["h001", "hkni"]);
  });

  it("is shown also when an undo took the first one", async () => {
    await editor.actions.copyNow();
    await shows("Captain h002");
    core.all.delete("unit:h002");
    core.changed();
    await shows("Footman hfoo");
    editor.open("unit", "h001");
    await shows("Captain h001");
    await editor.actions.copyNow();
    await settled();
    expect(editor.object?.id).toBe("h002");
  });
});

describe("copy and paste", () => {
  beforeEach(async () => {
    Object.assign(navigator, { clipboard: { writeText: vi.fn(async () => {}) } });
    editor.open("unit", "hfoo");
    await shows("Footman hfoo");
    await vi.waitFor(() => expect(editor.lists.find("unit", "hfoo")).toBeDefined());
  });

  it("are of the field selected when the user is among the fields, and else of the object", async () => {
    const [, field] = editor.object?.fields ?? [];
    editor.panel.select(field as never);
    editor.copy();
    expect(said.at(-1)).toBe("Copied Footman (hfoo) · Ctrl V pastes it as a new object");
    editor.zone = "fields";
    editor.copy();
    expect(said.at(-1)).toMatch(/^Copied uhpm/);
    editor.zone = "tree";
    editor.paste();
    await vi.waitFor(() => expect(editor.actions.dialog.making?.copies).toBe(true));
  });

  it("make a new object with an id the user gives, and keep the copied one", async () => {
    editor.copy();
    await editor.actions.paste();
    const { making } = editor.actions.dialog;
    expect(making).toEqual({
      from: { kind: "unit", id: "hfoo", name: "Footman", map: idOf("A") },
      copies: true,
      id: "h002",
      problem: "",
    });
    if (!making) return;
    expect(await editor.actions.make(making, " h00B ")).toBeNull();
    await shows("Footman h00B");
    expect(asked("objects.copy")).toEqual([{ kind: "unit", from: "hfoo", id: "h00B" }]);
    expect([said.at(-1), editor.actions.dialog]).toEqual(["Pasted Footman (hfoo) as h00B", {}]);
    expect(editor.actions.copied?.id).toBe("hfoo");
  });

  it("do not go to another map, where the id is another object's", async () => {
    editor.copy();
    map = openMap("B");
    await editor.actions.paste();
    expect(editor.actions.dialog).toEqual({});
    expect(said.at(-1)).toMatch(/^No object is copied/);
  });
});

describe("a new object", () => {
  it("is based on the one that shows, or on its base when that is the map's own", async () => {
    editor.open("unit", "h001");
    await shows("Captain h001");
    await vi.waitFor(() => expect(editor.lists.find("unit", "h001")).toBeDefined());
    await editor.actions.startNew();
    const { making } = editor.actions.dialog;
    expect(making?.from).toEqual({ kind: "unit", id: "hfoo", name: "Footman" });
    if (!making) return;
    await editor.actions.make(making, "");
    expect(asked("objects.create")).toEqual([{ kind: "unit", baseId: "hfoo", id: null }]);
    await shows("Footman h002");
    expect(said).toEqual(["Made h002, based on Footman"]);
  });

  it("is asked for again when the core refuses its id", async () => {
    editor.open("unit", "hfoo");
    await shows("Footman hfoo");
    await editor.actions.startNew();
    core.refuses = refused("idTaken", "Taken.");
    const { making } = editor.actions.dialog;
    expect(making && (await editor.actions.make(making, "hhes"))).toBe("Taken.");
    expect(editor.actions.dialog.making).toBe(making);
  });

  it("needs an object to be based on, and one that can be edited", async () => {
    await editor.actions.startNew();
    expect(said).toEqual(["Pick an object to base the new one on."]);
    core.all.set("unit:hbad", unitOf([], { id: "hbad", readOnly: "damaged" }));
    editor.open("unit", "hbad");
    await shows("Footman hbad");
    await editor.actions.startNew();
    expect([said.at(-1), editor.actions.dialog]).toEqual(["Read only: damaged", {}]);
  });

  it("has an id of four plain characters that no other has, or none for the next free one", async () => {
    editor.lists.of("unit");
    await vi.waitFor(() => expect(editor.lists.find("unit", "hfoo")).toBeDefined());
    const problem = (id: string) => editor.actions.idProblem("unit", id);
    expect(["  ", "h00z", "h!~_"].map(problem)).toEqual(["", "", ""]);
    for (const id of ["h01", "h0 1", "h0,1", "h0ö1"]) expect(problem(id)).toMatch(/^An id is four/);
    expect(problem("hfoo")).toBe("hfoo is taken by Footman.");
  });

  it("has an id that no doodad has when it is a destructable, as a map has both in one list", async () => {
    core.add("doodad", "D001", "Lilypad", "ZPlp");
    core.add("item", "I001", "Claws", "ratc");
    for (const kind of ["doodad", "destructable", "item"] as const) editor.lists.of(kind);
    await vi.waitFor(() => expect(editor.lists.find("doodad", "D001")).toBeDefined());
    await vi.waitFor(() => expect(editor.lists.of("destructable")).toBeDefined());
    const problem = (id: string) => editor.actions.idProblem("destructable", id);
    expect(["D001", "I001"].map(problem)).toEqual(["D001 is taken by Lilypad.", ""]);
  });
});

describe("the map's own object", () => {
  beforeEach(async () => {
    editor.open("unit", "h001");
    await shows("Captain h001");
    await vi.waitFor(() => expect(editor.lists.find("unit", "h001")).toBeDefined());
  });

  it("is copied at once with its key", async () => {
    await editor.actions.copyNow();
    await shows("Captain h002");
    expect(said).toEqual(["Duplicated Captain (h001) as h002"]);
  });

  it("is deleted once the user says so, and its base shows", async () => {
    await editor.actions.askDelete();
    expect(asked("objects.delete")).toEqual([]);
    const { deleting } = editor.actions.dialog;
    expect(deleting).toEqual({ kind: "unit", id: "h001", name: "Captain" });
    if (deleting) await editor.actions.delete(deleting);
    await shows("Footman hfoo");
    expect(asked("objects.delete")).toEqual([{ kind: "unit", id: "h001" }]);
    expect([said.at(-1), editor.actions.dialog]).toEqual([
      "Deleted Captain (h001) · Ctrl Z brings it back",
      {},
    ]);
  });

  it("does not take the user away from another one that was picked before it was gone", async () => {
    const deleting = editor.actions.delete({ kind: "unit", id: "h001", name: "Captain" });
    editor.open("unit", "hkni");
    await deleting;
    expect(editor.id).toBe("hkni");
  });

  it("is no longer what a paste copies once it is deleted, though another one gets its id", async () => {
    editor.copy();
    await editor.actions.delete({ kind: "unit", id: "h001", name: "Captain" });
    const from = { kind: "unit", id: "hkni", name: "Knight" } as const;
    await editor.actions.make({ from, copies: false, id: "h001", problem: "" }, "h001");
    await editor.actions.paste();
    expect(editor.actions.dialog).toEqual({});
    expect(said.at(-1)).toMatch(/^No object is copied/);
  });

  it("leaves nothing picked once it is deleted when the game does not have its base", async () => {
    core.add("unit", "h009", "Lost", "zzzz");
    editor.open("unit", "h009");
    await shows("Lost h009");
    await editor.actions.delete({ kind: "unit", id: "h009", name: "Lost" });
    await vi.waitFor(() => expect([editor.id, editor.problem]).toEqual([null, ""]));
  });

  it("is not asked about in another map, where the id is another object's", async () => {
    await editor.actions.askDelete();
    map = openMap("B");
    expect(editor.actions.dialog).toEqual({});
  });

  it("is deleted without a question when the settings ask none", async () => {
    settings.confirm = false;
    await editor.actions.askDelete();
    expect(asked("objects.delete")).toHaveLength(1);
  });

  it("is the only kind that can be deleted or copied at once", async () => {
    editor.open("unit", "hkni");
    await shows("Knight hkni");
    await editor.actions.askDelete();
    await editor.actions.copyNow();
    expect(said).toEqual([
      "Only custom objects can be deleted.",
      "Only custom objects can be copied at once.",
    ]);
  });

  it("gets the name typed in the tree, unless it is as it was or given up", async () => {
    await editor.actions.renamed("unit", "h001", null);
    await editor.actions.renamed("unit", "h001", "Captain");
    expect(asked("objects.set")).toEqual([]);
    await editor.actions.renamed("unit", "h001", "Major");
    await shows("Major h001");
    core.refuses = refused("badText", "Not that.");
    await editor.actions.renamed("unit", "h001", "\u0000");
    expect(said).toEqual(["Not that."]);
  });

  it("gets it in the field its name is in, of the two a buff can have it in", async () => {
    const fields = [
      fieldOf({ id: "fnam", type: "string", value: "Blizzard (Effect)" }),
      fieldOf({ id: "ftip", type: "string", value: "" }),
    ];
    const effect = { kind: "buff", id: "XHbz", name: "Blizzard (Effect)", baseId: null } as const;
    core.all.set("buff:XHbz", unitOf(fields, effect));
    await editor.actions.renamed("buff", "XHbz", "Blizzard (Effect)");
    expect(asked("objects.set")).toEqual([]);
    await editor.actions.renamed("buff", "XHbz", "Hail");
    expect(asked("objects.set")).toEqual([
      { kind: "buff", id: "XHbz", values: [{ field: "fnam", level: 0, value: "Hail" }] },
    ]);
  });

  it("gets it in the one the core calls it by when both have a text", async () => {
    const fields = [
      fieldOf({ id: "fnam", type: "string", value: "My Blizzard", base: "", changed: true }),
      fieldOf({ id: "ftip", type: "string", value: "Blizzard" }),
    ];
    const buff = { kind: "buff", id: "BHbd", name: "My Blizzard", baseId: null } as const;
    core.all.set("buff:BHbd", unitOf(fields, buff));
    await editor.actions.renamed("buff", "BHbd", "Hail");
    expect(asked("objects.set")).toEqual([
      { kind: "buff", id: "BHbd", values: [{ field: "fnam", level: 0, value: "Hail" }] },
    ]);
  });

  it("gets a name that is sent at once, ahead of the save that asks for what is typed", () => {
    void editor.actions.renamed("unit", "h001", "Major");
    expect(asked("objects.set")).toHaveLength(1);
  });
});

describe("an object that is picked and not there yet", () => {
  beforeEach(async () => {
    editor.open("unit", "hfoo");
    await shows("Footman hfoo");
    editor.open("unit", "h001");
    expect(editor.object?.id).toBe("hfoo");
  });

  it("is the one that is copied, and that a new one is made of", async () => {
    editor.copy();
    expect(editor.actions.copied?.id).toBe("h001");
    await editor.actions.copyNow();
    expect(asked("objects.copy")).toEqual([{ kind: "unit", from: "h001", id: null }]);
  });

  it("is the one that is deleted, whose base shows then", async () => {
    settings.confirm = false;
    await editor.actions.askDelete();
    expect(asked("objects.delete")).toEqual([{ kind: "unit", id: "h001" }]);
    await shows("Footman hfoo");
  });

  it("gets the cursor in its name once it shows", async () => {
    const focused = vi.spyOn(editor.panel, "focus").mockImplementation(async () => {
      expect(editor.object?.id).toBe("h001");
    });
    await editor.rename();
    expect(focused).toHaveBeenCalledOnce();
  });
});

describe("an object's menu", () => {
  const item = async (id: string, name: string) => {
    editor.open("unit", id);
    await vi.waitFor(() => expect(editor.object?.id).toBe(id));
    await vi.waitFor(() => expect(editor.lists.find("unit", id)).toBeDefined());
    const items = editor.actions.menuOf("unit", id);
    return items.find((each) => each !== "line" && each.name === name) as
      | Exclude<MenuItem, "line">
      | undefined;
  };

  it("resets and deletes only the map's own, or resets what the map changes", async () => {
    const off = async (id: string) => [
      (await item(id, "Reset to defaults"))?.off,
      (await item(id, "Delete…"))?.off,
    ];
    expect(await off("h001")).toEqual([false, false]);
    expect(await off("hkni")).toEqual([true, true]);
    await editor.setOf({ kind: "unit", id: "hkni" }, life("9"));
    await vi.waitFor(() => expect(editor.lists.find("unit", "hkni")?.changed).toBe(true));
    expect(await off("hkni")).toEqual([false, true]);
  });

  it("has the core put back all that the map changes, and says how many fields that were", async () => {
    editor.open("unit", "h001");
    await shows("Captain h001");
    await editor.setOf({ kind: "unit", id: "h001" }, life("9"));
    await (await item("h001", "Reset to defaults"))?.run();
    expect(asked("objects.reset")).toEqual([{ kind: "unit", id: "h001" }]);
    await (await item("h001", "Reset to defaults"))?.run();
    core.refuses = refused("readOnly", "Read only.");
    await (await item("h001", "Reset to defaults"))?.run();
    expect(said).toEqual([
      "Reset 2 fields of Captain",
      "Captain has no changed fields.",
      "Read only.",
    ]);
  });

  it("counts a field that is changed at three levels once", async () => {
    const cooldown = [1, 2, 3].map((level) => fieldOf({ id: "acdn", level, changed: true }));
    const bolt = { kind: "ability", id: "AHtb", name: "Storm Bolt" } as const;
    core.all.set("ability:AHtb", unitOf(cooldown, bolt));
    const items = editor.actions.menuOf("ability", "AHtb");
    const reset = items.find((each) => each !== "line" && each.name === "Reset to defaults");
    if (reset && reset !== "line") await reset.run();
    expect(said).toEqual(["Reset 1 field of Storm Bolt"]);
  });

  it("says what a new object is based on: this one, or the base of the map's own", async () => {
    expect(await item("hkni", "New from this…")).toBeDefined();
    expect(await item("h001", "New from base…")).toBeDefined();
    expect(await item("h001", "New from this…")).toBeUndefined();
  });

  it("pastes only an object of the same kind", async () => {
    expect((await item("hkni", "Paste"))?.off).toBe(true);
    editor.actions.copy("unit", "hfoo");
    expect((await item("hkni", "Paste Footman"))?.off).toBe(false);
  });

  it("opens the editor of its tooltip, unless the game shows none for its kind", async () => {
    await (await item("hkni", "Edit tooltip…"))?.run();
    expect(editor.actions.dialog.tooltip).toEqual({ kind: "unit", id: "hkni" });
    const kinds = objectRules.kinds.filter((kind) =>
      editor.actions
        .menuOf(kind, "none")
        .some((each) => each !== "line" && each.name === "Edit tooltip…" && !each.off),
    );
    expect(kinds).toEqual(["unit", "item", "ability", "buff", "upgrade"]);
  });

  it("starts a rename in the tree", async () => {
    await (await item("h001", "Rename"))?.run();
    expect(editor.actions.renaming).toBe("h001");
  });
});
