// @vitest-environment jsdom
import { beforeEach, describe, expect, it, type Mock, vi } from "vitest";
import type { FieldView } from "../bridge/index.ts";
import type { MenuItem } from "../controls/index.ts";
import { entryOf } from "../lists/testing.ts";
import { useFolder } from "../settings/testing.ts";
import { totalsOf } from "./dice.ts";
import type { Item } from "./rows.ts";
import { FakePage, fieldOf, unitOf } from "./testing.ts";

const name = fieldOf({ id: "unam", label: "Name", type: "string", value: "Footman" });
const suffix = fieldOf({ id: "unsf", label: "Suffix", type: "string", value: "" });
const life = fieldOf({ id: "uhpm", label: "Hit Points", value: "420" });
const speed = fieldOf({ id: "umvs", label: "Speed", category: "move", value: "270" });
const attack = (which: string, values: string[]) =>
  ["b", "d", "s"].map((end, at) =>
    fieldOf({
      id: which + end,
      label: `${which} ${["Base", "Dice", "Sides"][at]}`,
      category: "combat",
      value: values[at] ?? "0",
    }),
  );
const footman = [
  { ...name, changed: true, base: "Guard" },
  suffix,
  life,
  speed,
  ...attack("ua1", ["11", "1", "2"]),
  ...attack("ua2", ["1", "1", "1"]),
];

let page: FakePage;
let written: Mock<(text: string) => Promise<void>>;
/** One of the fields, or a total by its base. */
const item = (id: string): Item => {
  const fields = page.object?.fields ?? [];
  const found = totalsOf(fields).find(({ base }) => base.id === id);
  return found ?? (fields.find((field) => field.id === id) as FieldView);
};
const said = () => page.said.at(-1);
const categories = () =>
  page.panel.categories.map(({ key, rows }) => `${key}: ${rows.map(({ id }) => id).join(" ")}`);

beforeEach(() => {
  useFolder();
  page = new FakePage(unitOf(footman));
  written = vi.fn(async () => {});
  Object.assign(navigator, { clipboard: { writeText: written } });
});

describe("a field's value", () => {
  it("is copied, also as a text for other programs", () => {
    page.panel.copy(item("uhpm"));
    page.panel.copy({ ...life, level: 2 });
    page.panel.copy(item("ua1b"));
    expect(written.mock.calls).toEqual([["420"], ["420"], ["12 - 13"]]);
    expect(page.said.map(({ text }) => text.split(" · ")[0])).toEqual([
      "Copied Hit Points",
      "Copied Hit Points (level 2)",
      "Copied ua1",
    ]);
    expect(said()?.text).toMatch(/ · Ctrl V pastes it into a field that takes it$/);
  });

  it("is pasted into a field that takes it", async () => {
    await page.panel.paste(item("uhpm"));
    expect(said()?.text).toMatch(/^No field is copied/);
    page.panel.copy(item("umvs"));
    await page.panel.paste(item("uhpm"));
    expect(page.sent).toEqual([[{ field: "uhpm", level: 0, value: "270" }]]);
    expect(said()).toEqual({ text: "Pasted Speed's value into Hit Points", warn: false });
  });

  it("is not pasted where it does not go, where it is refused, or in what is read only", async () => {
    page.panel.copy(item("unam"));
    await page.panel.paste(item("umvs"));
    await page.panel.paste(item("ua1b"));
    expect(said()).toEqual({ text: "Name's value does not go in ua1.", warn: true });
    page.reply = async () => "Too long.";
    await page.panel.paste(item("unsf"));
    expect(said()).toEqual({ text: "Too long.", warn: true });
    expect(page.sent).toHaveLength(1);
    page.object = unitOf(footman, { readOnly: "damaged" });
    await page.panel.paste(item("unsf"));
    expect(said()).toEqual({ text: "Read only: damaged", warn: true });
    expect(page.sent).toHaveLength(1);
  });

  it("is a range for a total, which goes into another as one edit", async () => {
    page.panel.copy(item("ua1b"));
    await page.panel.paste(item("ua2b"));
    expect(page.sent).toEqual([
      [
        { field: "ua2b", level: 0, value: "11" },
        { field: "ua2s", level: 0, value: "2" },
      ],
    ]);
    // It rolls that already, which is no edit.
    await page.panel.paste(item("ua2b"));
    expect(page.sent).toHaveLength(1);
    expect(said()?.warn).toBe(false);
  });

  it("is a whole range for a total that gets another one still", () => {
    // The core does not answer.
    page.reply = () => new Promise(() => {});
    void page.panel.set([{ field: item("ua2s") as FieldView, value: "9" }]);
    page.panel.copy(item("ua1b"));
    void page.panel.paste(item("ua2b"));
    expect(page.sent.at(-1)?.map(({ value }) => value)).toEqual(["11", "1", "2"]);
  });

  it("goes back to the standard, a total's changed parts as one edit", async () => {
    page.change([
      { field: "ua1b", level: 0, value: "5" },
      { field: "ua1s", level: 0, value: "9" },
    ]);
    await page.panel.reset(item("ua1b"));
    expect(page.sent).toEqual([
      [
        { field: "ua1b", level: 0, value: null },
        { field: "ua1s", level: 0, value: null },
      ],
    ]);
  });
});

describe("a field's menu", () => {
  const entry = (name: string) =>
    page.panel.menu?.items.find((each) => each !== "line" && each.name === name) as
      | Exclude<MenuItem, "line">
      | undefined;
  const open = (id: string) => page.panel.showMenu(item(id), { x: 0, y: 0 });

  it("offers what is copied where it fits, and the standard value of what is changed", () => {
    page.panel.copy(item("umvs"));
    open("uhpm");
    expect([entry("Paste Speed")?.off, entry("Reset to default")?.off]).toEqual([false, true]);
    expect(page.panel.selected).toBe(item("uhpm"));
    open("unam");
    expect([entry("Paste Speed")?.off, entry("Reset to default")?.off]).toEqual([true, false]);
    page.object = unitOf(footman, { readOnly: "damaged" });
    open("unam");
    expect(entry("Reset to default")?.off).toBe(true);
  });

  it("pastes nothing into another object that came while it was open", () => {
    page.panel.copy(item("umvs"));
    open("uhpm");
    page.object = unitOf(footman, { id: "hkni" });
    expect([entry("Paste Speed")?.off, entry("Reset to default")?.off]).toEqual([true, true]);
  });

  it("is not needed to put the field selected back, for which there is a key", async () => {
    expect(page.panel.canReset).toBe(false);
    page.panel.select(item("uhpm"));
    expect(page.panel.canReset).toBe(false);
    page.panel.select(item("unam"));
    expect(page.panel.canReset).toBe(true);
    await page.panel.resetSelected();
    expect(page.sent).toEqual([[{ field: "unam", level: 0, value: null }]]);
  });

  it("makes a total a favourite by its base, and takes it out again", () => {
    open("ua1b");
    entry("Add to favourites")?.run();
    expect(categories()[0]).toBe("favourites: ua1b");
    open("ua1b");
    entry("Remove from favourites")?.run();
    expect(categories()[0]).toBe("stats: unam unsf uhpm");
  });

  it("makes the total of a die a favourite", () => {
    const sides = page.object?.fields.find(({ id }) => id === "ua1s") as FieldView;
    page.panel.showMenu(sides, { x: 0, y: 0 });
    entry("Add to favourites")?.run();
    expect(categories()[0]).toBe("favourites: ua1b");
    page.panel.showMenu(sides, { x: 0, y: 0 });
    expect(entry("Remove from favourites")).toBeTruthy();
  });

  it("shows the next favourite when the last one went while they were hidden", () => {
    open("uhpm");
    entry("Add to favourites")?.run();
    page.panel.switchHidden("favourites");
    open("uhpm");
    entry("Remove from favourites")?.run();
    expect([page.panel.hiddenCount, page.panel.narrowed]).toEqual([0, false]);
    open("umvs");
    entry("Add to favourites")?.run();
    expect(categories()[0]).toBe("favourites: umvs");
  });

  it("copies the name", async () => {
    open("ua1b");
    await entry("Copy name")?.run();
    expect(written).toHaveBeenCalledWith("ua1");
    written.mockRejectedValue(new Error("not allowed"));
    await entry("Copy name")?.run();
    expect(said()).toEqual({ text: "The clipboard could not be written to.", warn: true });
  });
});

describe("what shows of the fields", () => {
  it("is what holds the text, and only what is changed when that is asked for", () => {
    page.panel.filter = "270";
    expect(categories()).toEqual(["move: umvs"]);
    page.panel.changedOnly = true;
    expect(categories()).toEqual([]);
    page.panel.filter = "";
    expect(categories()).toEqual(["stats: unam"]);
    expect(page.panel.narrowed).toBe(true);
    page.panel.clearFilters();
    expect([page.panel.narrowed, categories().length]).toEqual([false, 3]);
  });

  it("finds a total by the range it shows", () => {
    page.panel.filter = "12 - 13";
    expect(categories()).toEqual(["combat: ua1b"]);
  });

  it("finds a choice by its label, and an object by its name", async () => {
    const objects = { ability: [entryOf("AHhb", "Holy Light")] };
    const field = fieldOf({ id: "uabi", type: "objectList", listOf: "ability", value: "AHhb" });
    page = new FakePage(unitOf([life, field]), { objects });
    page.panel.filter = "holy";
    expect(categories()).toEqual(["stats: uabi"]);
  });

  it("is without the categories hidden, which each kind has its own of", () => {
    page.panel.switchHidden("combat");
    page.panel.switchHidden("move");
    expect([categories(), page.panel.hiddenCount]).toEqual([["stats: unam unsf uhpm"], 2]);
    expect(page.panel.everyCategory.map(({ key }) => key)).toEqual(["stats", "combat", "move"]);
    page.object = unitOf(footman, { kind: "item" });
    expect(page.panel.hiddenCount).toBe(0);
    page.object = unitOf(footman, { id: "hkni" });
    page.panel.switchHidden("move");
    expect(categories()).toEqual(["stats: unam unsf uhpm", "move: umvs"]);
  });

  it("counts no category as hidden that the object does not have", () => {
    page.panel.switchHidden("move");
    page.object = unitOf([life], { id: "hkni" });
    expect([page.panel.hiddenCount, page.panel.narrowed]).toEqual([0, false]);
    page.object = unitOf(footman);
    expect(page.panel.hiddenCount).toBe(1);
  });

  it("closes and opens all at once, and stays for the next object", () => {
    page.panel.closeAll();
    page.panel.folding.set("move", true);
    page.object = unitOf(footman, { id: "hkni" });
    const open = () => ["stats", "combat", "move"].map((key) => page.panel.folding.isOpen(key));
    expect(open()).toEqual([false, false, true]);
    page.panel.openAll();
    expect(open()).toEqual([true, true, true]);
  });
});

describe("the field selected", () => {
  it("has the values of its edits, and goes with its object", () => {
    page.panel.select(item("uhpm"));
    page.change([{ field: "uhpm", level: 0, value: "500" }]);
    expect(page.panel.selected).toMatchObject({ id: "uhpm", value: "500" });
    page.object = unitOf(footman, { id: "hkni" });
    expect(page.panel.selected).toBeNull();
  });

  it("can be a total, which is not its base", () => {
    page.panel.select(item("ua1b"));
    const [base] = attack("ua1", []);
    expect(page.panel.isSelected(item("ua1b"))).toBe(true);
    expect(page.panel.isSelected(base as FieldView)).toBe(false);
  });
});
