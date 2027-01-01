import { beforeEach, describe, expect, it, vi } from "vitest";
import { connect, type Kind, mapRead, type TreeEntry } from "../bridge/index.ts";
import { answered, FakeCore, mapAt } from "../bridge/testing.ts";
import { settings } from "../settings/index.ts";
import { useFolder } from "../settings/testing.ts";
import { iconAddress, ObjectLists } from "./lists.svelte.ts";
import { entryOf } from "./testing.ts";

const trees: Partial<Record<Kind, TreeEntry[]>> = {
  unit: [
    entryOf("hfoo", "Footman"),
    entryOf("zshv", "Unit", { hidden: true }),
    entryOf("Ofar", "Far Seer", { icon: "BTNOld.blp", iconModes: { de: "BTNNew.blp" } }),
  ],
  upgrade: [entryOf("Rhme", "Iron Forged Swords")],
};

let core: FakeCore;
let lists: ObjectLists;

beforeEach(async () => {
  useFolder();
  core = new FakeCore(({ command, args }) =>
    command === "objects.tree" ? answered(trees[(args as { kind: Kind }).kind] ?? []) : answered(),
  );
  connect(core);
  const state = { dirty: false, canUndo: false, canRedo: false, title: null, options: null };
  const parts = { objects: { version: 1, changes: 0 } };
  lists = new ObjectLists({ map: { id: 1, info: mapAt("A"), state: { ...state, parts } } });
});

const ids = (entries: TreeEntry[] | null) => entries?.map(({ id }) => id);

describe("the lists of objects", () => {
  it("are asked for when first needed, once each", async () => {
    expect(lists.of("unit")).toBeNull();
    expect(lists.find("unit", "hfoo")).toBeUndefined();
    await vi.waitFor(() => expect(lists.find("unit", "hfoo")?.name).toBe("Footman"));
    expect(core.names).toEqual(["objects.tree"]);
  });

  it("find what a field's list holds among all of its kinds", async () => {
    await vi.waitFor(() => expect(lists.findIn("object", "Rhme")?.kind).toBe("upgrade"));
    expect(lists.findIn("object", "hfoo")?.kind).toBe("unit");
    expect(lists.findIn("ability", "hfoo")).toBeUndefined();
    expect(lists.findIn(null, "hfoo")).toBeUndefined();
  });

  it("offer what World Editor does not show only when the settings say so", async () => {
    await lists.caughtUp("unit");
    expect(ids(lists.shown("unit"))).toEqual(["hfoo", "Ofar"]);
    expect(lists.search(["unit"], "unit", 9)).toEqual([]);
    // It has its name wherever something names it.
    expect(lists.find("unit", "zshv")?.name).toBe("Unit");
    settings.showHidden = true;
    expect(ids(lists.shown("unit"))).toEqual(["hfoo", "zshv", "Ofar"]);
  });
});

describe("a picture's address", () => {
  it("is another once a map is read again, or the page would show the picture that it has", () => {
    const before = iconAddress("Mine.blp");
    expect(before).toContain("path=Mine.blp");
    expect(iconAddress("Mine.blp")).toBe(before);
    mapRead(1);
    expect(iconAddress("Mine.blp")).not.toBe(before);
    expect(iconAddress("")).toBe("");
  });
});
