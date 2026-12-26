// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/svelte";
import { tick } from "svelte";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { FieldView, ObjectView } from "../bridge/index.ts";
import { sendTyped } from "../controls/index.ts";
import { entryOf } from "../lists/testing.ts";
import { settings } from "../settings/index.ts";
import { useFolder } from "../settings/testing.ts";
import Fields from "./Fields.svelte";
import { choicesOf, FakePage, fieldOf, importOf, unitOf } from "./testing.ts";

beforeEach(() => useFolder());
afterEach(cleanup);

const life = fieldOf({ id: "uhpm", label: "Hit Points", value: "420" });
const name = fieldOf({ id: "unam", label: "Name", type: "string", value: "Footman" });

async function show(
  fields: FieldView[],
  data: ConstructorParameters<typeof FakePage>[1] & Partial<ObjectView> = {},
): Promise<FakePage> {
  const page = new FakePage(unitOf(fields, data), data);
  render(Fields, { panel: page.panel });
  // The choices are there a moment later.
  for (let turn = 0; turn < 3; turn++) await new Promise((resolve) => setTimeout(resolve));
  return page;
}
/** Has the page's edits wait for `answer`. */
function wait(page: FakePage) {
  const answers: ((refused: string | null) => void)[] = [];
  page.reply = () => new Promise((resolve) => answers.push(resolve));
  return async (refused: string | null = null) => {
    answers.shift()?.(refused);
    await new Promise((resolve) => setTimeout(resolve));
  };
}
/** The values sent, each edit's as `uhpm 500`. */
const sent = (page: FakePage) =>
  page.sent.map((values) =>
    values
      .map(({ field, level, value }) => `${field}${level ? `:${level}` : ""} ${value}`)
      .join(", "),
  );

const box = (name = "Hit Points") => screen.getByRole<HTMLInputElement>("textbox", { name });
const type = (value: string, name?: string) => fireEvent.input(box(name), { target: { value } });
const press = (key: string, more: KeyboardEventInit = {}, name?: string) =>
  fireEvent.keyDown(box(name), { key, ...more });
const row = (name: string) => screen.getByRole("group", { name });
const button = (name: string | RegExp) => screen.getByRole("button", { name });
/** What a field's value is edited with, beside the button of its name. */
const editor = (id: string) => document.querySelector(`[data-field="${id}:0"]`) as HTMLElement;

describe("a field's box", () => {
  it("sends what was typed with Enter, and shows the field's value from then on", async () => {
    const page = await show([life]);
    const answer = wait(page);
    await type("0500");
    await press("Enter");
    expect(sent(page)).toEqual(["uhpm 0500"]);

    page.change([{ field: "uhpm", level: 0, value: "500" }]);
    await tick();
    expect(box().value).toBe("0500");
    await answer();

    expect(box().value).toBe("500");
  });

  it("sends when it is left, and nothing that is as it was", async () => {
    const page = await show([life]);
    await fireEvent.blur(box());
    await type("420");
    await fireEvent.blur(box());
    expect(page.sent).toEqual([]);

    await type("500");
    await fireEvent.blur(box());
    expect(sent(page)).toEqual(["uhpm 500"]);
  });

  it("sends what is typed before a save, and only while it is", async () => {
    const page = await show([life]);
    const answer = wait(page);
    await type("500");
    sendTyped();
    sendTyped();
    expect(sent(page)).toEqual(["uhpm 500"]);
    await answer();
    sendTyped();
    await type("600");
    page.object = unitOf([life], { id: "hkni" });
    await tick();
    sendTyped();

    expect(sent(page)).toEqual(["uhpm 500"]);
    expect(box().value).toBe("420");
  });

  it("keeps a refused value with the reason, and does not send it again by itself", async () => {
    const page = await show([life]);
    page.reply = async () => "A whole number, please.";
    await type("lots");
    await press("Enter");

    expect((await screen.findByRole("alert")).textContent).toBe("A whole number, please.");
    expect(box().value).toBe("lots");
    expect(box().getAttribute("aria-invalid")).toBe("true");
    await fireEvent.blur(box());
    expect(page.sent).toHaveLength(1);

    await type("lots");
    await press("Enter");
    expect(sent(page)).toEqual(["uhpm lots", "uhpm lots"]);
  });

  it("puts the value back with Esc, which then goes no further", async () => {
    const page = await show([life]);
    page.reply = async () => "No.";
    const beyond: string[] = [];
    const listen = (event: KeyboardEvent) => beyond.push(event.key);
    document.addEventListener("keydown", listen);

    await type("500");
    await fireEvent.blur(box());
    await screen.findByRole("alert");
    await press("Escape");
    expect(box().value).toBe("420");
    expect(screen.queryByRole("alert")).toBeNull();
    expect(beyond).toEqual([]);
    await press("Escape");
    expect(beyond).toEqual(["Escape"]);
    document.removeEventListener("keydown", listen);
  });

  it("gives way to a value from elsewhere, such as an undo's, but not to another field's edit", async () => {
    const page = await show([life, name]);
    await type("500");
    page.change([{ field: "unam", level: 0, value: "Guard" }]);
    await tick();
    expect(box().value).toBe("500");
    page.change([{ field: "uhpm", level: 0, value: "999" }]);
    await tick();
    expect(box().value).toBe("999");
  });

  it("keeps what is typed while the value before is on its way", async () => {
    const page = await show([life]);
    const answer = wait(page);
    await type("50");
    await press("Enter");
    await type("500");
    page.change([{ field: "uhpm", level: 0, value: "50" }]);
    await answer();

    expect(box().value).toBe("500");
    await press("Enter");
    expect(sent(page)).toEqual(["uhpm 50", "uhpm 500"]);
  });

  it("leaves the Enter that ends an input method's composing alone", async () => {
    const page = await show([name]);
    await type("か", "Name");
    await press("Enter", { isComposing: true }, "Name");
    expect(page.sent).toEqual([]);
  });

  it("has several lines for a value with line ends, which Shift Enter adds", async () => {
    const page = await show([{ ...name, value: "one\ntwo" }]);
    expect(box("Name").tagName).toBe("TEXTAREA");
    expect(box("Name").value).toBe("one\ntwo");
    await type("one\ntwo\nthree", "Name");
    await press("Enter", { shiftKey: true }, "Name");
    expect(page.sent).toEqual([]);
    await press("Enter", {}, "Name");
    expect(page.sent[0]?.[0]?.value).toBe("one\ntwo\nthree");
  });

  it("shows a file by World Editor's names, and by its path while it has the cursor", async () => {
    const model = { ...fieldOf({ id: "umdl", label: "Model", type: "string" }), value: "A.mdl" };
    await show([{ ...model, fileNames: "Footman, Captain" }]);
    expect(box("Model").value).toBe("Footman, Captain");
    await fireEvent.focus(box("Model"));
    expect(box("Model").value).toBe("A.mdl");
    await fireEvent.blur(box("Model"));
    expect(box("Model").value).toBe("Footman, Captain");
  });
});

describe("a number's box", () => {
  const speed = fieldOf({ id: "ua1c", label: "Cooldown", type: "float", value: "1.5" });

  it("works out what is typed, in the field's precision", async () => {
    const page = await show([life, speed]);
    await type("*2");
    await press("Enter");
    await type("10/4");
    await press("Enter");
    await type("1/3", "Cooldown");
    await press("Enter", {}, "Cooldown");
    expect(sent(page)).toEqual(["uhpm 840", "uhpm 3", "ua1c 0.333333"]);
  });

  it("shows a real number with three decimals, which typed again is no change", async () => {
    const page = await show([speed]);
    expect(box("Cooldown").value).toBe("1.500");
    await type("1.50", "Cooldown");
    await press("Enter", {}, "Cooldown");
    expect(page.sent).toEqual([]);
    expect(box("Cooldown").value).toBe("1.500");
  });

  it("goes one up or down with the arrows, and sends once they stop", async () => {
    vi.useFakeTimers({ toFake: ["setTimeout", "clearTimeout"] });
    const showing = show([life]);
    await vi.runAllTimersAsync();
    const page = await showing;
    await press("ArrowUp");
    await press("ArrowUp");
    await fireEvent.click(button("One less"));
    expect([box().value, page.sent.length]).toEqual(["421", 0]);
    await vi.advanceTimersByTimeAsync(400);
    expect(sent(page)).toEqual(["uhpm 421"]);
    vi.useRealTimers();
  });
});

describe("a field's other editors", () => {
  it("turn True or False with a click on the word, or a double click beside it", async () => {
    const page = await show([fieldOf({ id: "uhos", label: "Hostile", type: "bool", value: "0" })]);
    await fireEvent.click(editor("uhos"));
    await waitFor(() => expect(editor("uhos").getAttribute("aria-pressed")).toBe("true"));
    await fireEvent.dblClick(row("Hostile"));
    await fireEvent.dblClick(editor("uhos"));
    expect(sent(page)).toEqual(["uhos 1", "uhos 0"]);
  });

  it("send one of a list of choices", async () => {
    const choices = { attackType: choicesOf({ normal: "Normal", hero: "Hero" }) };
    const attack = fieldOf({ id: "ua1t", label: "Attack", type: "choice", choice: "attackType" });
    const page = await show([{ ...attack, value: "Normal" }], { choices });
    expect(editor("ua1t").textContent?.trim()).toBe("Normal");
    await fireEvent.keyDown(editor("ua1t"), { key: "Enter" });
    await fireEvent.pointerUp(await screen.findByRole("option", { name: "Hero" }));
    expect(sent(page)).toEqual(["ua1t hero"]);
  });

  it("send each flag as it is ticked, the second on top of the first", async () => {
    const choices = { targets: choicesOf({ air: "Air", ground: "Ground" }, { flags: true }) };
    const field = fieldOf({ id: "ua1g", label: "Targets", type: "choice", choice: "targets" });
    const page = await show([{ ...field, value: "own" }], { choices });
    const answer = wait(page);
    await fireEvent.click(editor("ua1g"));
    const flag = (name: RegExp) => screen.getByRole("checkbox", { name });
    await fireEvent.click(flag(/^Ground/));
    await fireEvent.click(flag(/^Air/));
    await fireEvent.click(flag(/^own/));
    expect(sent(page)).toEqual(["ua1g ground,own", "ua1g air,ground,own", "ua1g air,ground"]);
    await answer();
    await answer();
    await answer("No.");
    expect(editor("ua1g").textContent?.trim()).toMatch(/^own/);
  });

  it("open, take out and add objects, each change one of the last", async () => {
    const objects = { ability: [entryOf("AHhb", "Holy Light"), entryOf("AHds", "Divine Shield")] };
    const field = fieldOf({ id: "uabi", label: "Abilities", type: "objectList" });
    const value = "AHhb,AHds,Ainv";
    const page = await show([{ ...field, listOf: "ability", value }], { objects });
    wait(page);
    await fireEvent.click(button("Divine Shield"));
    expect(page.opened).toEqual(["ability AHds"]);
    await fireEvent.click(button("Take Holy Light out"));
    await fireEvent.click(button("Take Divine Shield out"));
    expect(sent(page)).toEqual(["uabi AHds,Ainv", "uabi Ainv"]);
    page.panel.showIds = true;
    await tick();
    expect(screen.queryByRole("button", { name: /^Divine Shield/ })).toBeNull();
  });

  it("set a button's place as one edit", async () => {
    const label = "Button Position - Normal";
    const page = await show([
      fieldOf({ id: "ubpx", label: `${label} (X)`, value: "1" }),
      fieldOf({ id: "ubpy", label: `${label} (Y)`, value: "0" }),
    ]);
    const [card] = screen.getAllByRole("button", { name: `Pick ${label} on the command card` });
    await fireEvent.click(card as Element);
    expect(button("1,0").getAttribute("aria-pressed")).toBe("true");
    await fireEvent.click(button("3,2"));
    expect(sent(page)).toEqual(["ubpx 3, ubpy 2"]);
    expect(screen.queryByRole("dialog")).toBeNull();
  });
});

describe("the game's files", () => {
  const model = (id: string, value: string, meta = "model") =>
    fieldOf({ id, label: "Art", type: "string", asset: "model", meta, value });
  const optionNow = (path: string) =>
    screen.queryAllByTitle(path).find((each) => each.getAttribute("role") === "option");
  const option = (path: string) =>
    waitFor(() => optionNow(path) ?? expect.unreachable(`${path} is not offered.`));
  const models = ["A.mdl", "B.mdl", "C.mdl"];

  it("are picked from, and the value's own are marked", async () => {
    const page = await show([model("umdl", "a.mdl")], { files: () => models });
    await fireEvent.click(button("Pick the Art"));
    expect((await option("A.mdl")).getAttribute("aria-selected")).toBe("true");
    await fireEvent.click(await option("B.mdl"));
    expect(sent(page)).toEqual(["umdl B.mdl"]);
  });

  it("replace the first of a list of models, and leave the others", async () => {
    const page = await show([model("atat", "A.mdl,B.mdl", "modelList")], { files: () => models });
    await fireEvent.click(button("Pick the Art"));
    const marked = await Promise.all(models.map(option));
    expect(marked.map((each) => each.getAttribute("aria-selected"))).toEqual([
      "true",
      "true",
      "false",
    ]);
    await fireEvent.click(await option("C.mdl"));
    expect(sent(page)).toEqual(["atat C.mdl,B.mdl"]);
  });

  it("come after the map's own, which take the place of the game's", async () => {
    const page = await show([model("umdl", "war3mapImported/ship.mdl")], {
      files: () => models,
      imports: [importOf("war3mapImported\\Ship.mdx"), importOf("a.mdx"), importOf("Hull.blp")],
    });
    await fireEvent.click(button("Pick the Art"));
    await option("B.mdl");
    // To jsdom an open popover is hidden, and what is hidden has no name.
    const offered = (group: string) =>
      [...document.querySelectorAll(`[role=group][aria-label="${group}"] [role=option]`)].map(
        (each) => each.getAttribute("title"),
      );
    expect(offered("In this map")).toEqual(["war3mapImported\\Ship.mdx", "a.mdx"]);
    expect(offered("In the game")).toEqual(["B.mdl", "C.mdl"]);
    const ship = await option("war3mapImported\\Ship.mdx");
    expect(ship.getAttribute("aria-selected")).toBe("true");
    await fireEvent.click(await option("a.mdx"));
    expect(sent(page)).toEqual(["umdl a.mdx"]);
  });

  it("are those of the graphics mode", async () => {
    const icon = fieldOf({ id: "uico", label: "Icon", type: "string", asset: "icon", value: "" });
    await show([icon], { files: ({ kind, mode }) => [`${kind}-${mode}.blp`] });
    await fireEvent.click(button("Pick the Icon"));
    await option("icon-de.blp");
    settings.graphicsMode = "sd";
    await option("icon-sd.blp");
    expect(optionNow("icon-de.blp")).toBeUndefined();
  });
});

describe("a total of dice", () => {
  const damage = [
    fieldOf({ id: "ua1b", label: "Attack 1 - Damage Base", value: "11" }),
    fieldOf({ id: "ua1d", label: "Number of Dice", value: "1" }),
    fieldOf({ id: "ua1s", label: "Sides per Die", value: "2" }),
  ];
  const total = "Attack 1 - Damage";

  it("takes a range, as one edit of what differs", async () => {
    const page = await show(damage);
    expect(box(total).value).toBe("12 - 13");
    await type("20 - 30", total);
    sendTyped();
    expect(sent(page)).toEqual(["ua1b 19, ua1s 11"]);
    await waitFor(() => expect(box(total).value).toBe("20 - 30"));
    await fireEvent.click(button(`Reset ${total}`));
    expect(sent(page)[1]).toEqual("ua1b null, ua1s null");
  });

  it("says when what is typed is none, and keeps it", async () => {
    const page = await show(damage);
    await type("many", total);
    await press("Enter", {}, total);
    expect((await screen.findByRole("alert")).textContent).toContain("“many” is not one.");
    expect([box(total).value, page.sent.length]).toEqual(["many", 0]);
  });

  it("keeps what is typed when the same values come again", async () => {
    const page = await show(damage);
    await type("20 - 30", total);
    page.change([]);
    await tick();
    expect(box(total).value).toBe("20 - 30");
  });

  it("shows its dice under it, which stay for the next object", async () => {
    const page = await show(damage);
    expect(screen.queryByRole("textbox", { name: "Sides per Die" })).toBeNull();
    await fireEvent.click(button(/^Show the base/));
    await type("4", "Sides per Die");
    await press("Enter", {}, "Sides per Die");
    await waitFor(() => expect(box(total).value).toBe("12 - 15"));
    page.object = unitOf(damage, { id: "hkni" });
    await tick();
    expect(box("Sides per Die").value).toBe("2");
  });
});

describe("the fields of each level", () => {
  const healed = [1, 2].map((level) =>
    fieldOf({ id: "Hhb1", label: "Healed", level, type: "float", value: `${level}00` }),
  );

  it("are a table, with a box and a reset in each cell", async () => {
    const page = await show(healed);
    const cells = screen.getAllByRole<HTMLInputElement>("textbox", { name: "Healed" });
    expect(cells.map(({ value }) => value)).toEqual(["100.000", "200.000"]);
    await fireEvent.input(cells[1] as Element, { target: { value: "250" } });
    await fireEvent.keyDown(cells[1] as Element, { key: "Enter" });
    await fireEvent.click(await screen.findByRole("button", { name: "Reset Healed (level 2)" }));
    expect(sent(page)).toEqual(["Hhb1:2 250", "Hhb1:2 null"]);
  });

  it("say why a value was refused in its cell", async () => {
    const page = await show(healed);
    page.reply = async () => "Too much.";
    const [first] = screen.getAllByRole("textbox", { name: "Healed" });
    await fireEvent.input(first as Element, { target: { value: "9" } });
    await fireEvent.keyDown(first as Element, { key: "Enter" });
    const cell = (await screen.findByRole("alert")).closest("td");
    expect(cell?.contains(first as Element)).toBe(true);
  });
});

describe("the fields of many levels", () => {
  const healed = Array.from({ length: 1000 }, (_, at) =>
    fieldOf({ id: "Hhb1", label: "Healed", level: at + 1, value: `${at + 1}` }),
  );
  // A column of short numbers is 72 pixels wide, so ten are in sight.
  beforeEach(() => {
    vi.spyOn(HTMLElement.prototype, "clientWidth", "get").mockReturnValue(720);
  });
  afterEach(() => vi.restoreAllMocks());

  const drawn = () =>
    screen.getAllByRole<HTMLInputElement>("textbox", { name: "Healed" }).map(({ value }) => value);
  async function scroll(left: number) {
    const scroller = screen.getByRole("table").parentElement as HTMLElement;
    scroller.scrollLeft = left;
    await fireEvent.scroll(scroller);
  }

  it("have boxes for those in sight, wherever the table is scrolled to", async () => {
    await show(healed);
    expect([drawn()[0], drawn().at(-1)]).toEqual(["1", "14"]);
    expect(screen.getAllByRole("columnheader").at(-1)?.textContent).toBe("14");
    expect(screen.getByRole("table").getAttribute("aria-colcount")).toBe("1001");

    await scroll(72 * 500 + 40);
    expect([drawn()[0], drawn().at(-1)]).toEqual(["497", "515"]);
  });

  it("keep the box with the cursor, and what is typed in it, when it is scrolled out of sight", async () => {
    const page = await show(healed);
    const [, second] = screen.getAllByRole<HTMLInputElement>("textbox", { name: "Healed" });
    second?.focus();
    await fireEvent.input(second as Element, { target: { value: "77" } });

    await scroll(72 * 500 + 40);
    expect(drawn().slice(0, 4)).toEqual(["1", "77", "3", "497"]);
    expect(document.activeElement).toBe(second);

    await fireEvent.keyDown(second as Element, { key: "Enter" });
    expect(sent(page)).toEqual(["Hhb1:2 77"]);
  });

  it("can get the cursor while they are out of sight", async () => {
    const page = await show(healed);
    await scroll(72 * 500 + 40);
    await page.panel.focus(healed[1] as FieldView);
    expect((document.activeElement as HTMLInputElement).value).toBe("2");
  });
});

describe("an object's fields", () => {
  it("show what World Editor warns of, which is not refused", async () => {
    await show([{ ...life, warning: "Above World Editor's limit of 500000." }]);
    expect(screen.getByText("Above World Editor's limit of 500000.")).toBeTruthy();
    expect(screen.queryByRole("alert")).toBeNull();
    expect(box().getAttribute("aria-invalid")).toBe("false");
  });

  it("have no editor when it is read only, but its objects open", async () => {
    const abilities = fieldOf({ id: "uabi", label: "Abilities", type: "objectList" });
    const page = await show([life, { ...abilities, listOf: "ability", value: "AHhb" }], {
      objects: { ability: [entryOf("AHhb", "Holy Light")] },
      readOnly: "World Editor's own",
    });
    expect(screen.queryAllByRole("textbox")).toEqual([]);
    expect(within(row("Hit Points")).getByText("420")).toBeTruthy();
    expect(screen.queryByRole("button", { name: /^(Take|Add)/ })).toBeNull();
    await fireEvent.click(button("Holy Light"));
    expect(page.opened).toEqual(["ability AHhb"]);
  });

  it("are edited among the favourites, and only shown where they usually are", async () => {
    useFolder({ state: '{"favourites": {"unit": ["uhpm"]}}' });
    const page = await show([life, name]);
    const [favourite, usual] = screen.getAllByRole("group", { name: "Hit Points" });
    expect(within(favourite as HTMLElement).queryByRole("textbox")).toBeTruthy();
    expect(within(usual as HTMLElement).queryByRole("textbox")).toBeNull();
    expect((usual as HTMLElement).title).toBe("A favourite: edit it under Favourites");
    // With the favourites hidden it is edited where it usually is.
    page.panel.switchHidden("favourites");
    await tick();
    expect(within(row("Hit Points")).queryByRole("textbox")).toBeTruthy();
  });

  it("close by category, which says whether one in it is changed", async () => {
    await show([{ ...life, changed: true }, name]);
    const heading = button(/^Stats/);
    expect(heading.textContent?.replace(/\s+/g, " ").trim()).toBe("Stats 2 fields · changed");
    await fireEvent.click(heading);
    expect(screen.queryByRole("textbox")).toBeNull();
    expect(heading.getAttribute("aria-expanded")).toBe("false");
  });

  it("have a menu each, which selects it", async () => {
    const page = await show([life, name]);
    await fireEvent.contextMenu(row("Name"), { clientX: 10, clientY: 20 });
    const items = await screen.findAllByRole("menuitem");
    expect(items.map((item) => item.textContent?.replace(/\s+/g, " ").trim())).toEqual([
      "Copy Ctrl C",
      "Copy name",
      "Paste Ctrl V",
      "Reset to default",
      "Add to favourites",
    ]);
    expect(page.panel.selected).toBe(page.object?.fields[1]);
  });
});
