// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/svelte";
import { tick } from "svelte";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { type FieldView, keepSame, type ObjectView } from "../bridge/index.ts";
import { sendTyped } from "../controls/index.ts";
import { entryOf } from "../lists/testing.ts";
import { settings } from "../settings/index.ts";
import { useFolder } from "../settings/testing.ts";
import Fields from "./Fields.svelte";
import type { HasFields } from "./panel.svelte.ts";
import { choicesOf, constantsOf, FakePage, fieldOf, importOf, unitOf } from "./testing.ts";

beforeEach(() => useFolder());
afterEach(cleanup);

const life = fieldOf({ id: "uhpm", label: "Hit Points", value: "420" });
const name = fieldOf({ id: "unam", label: "Name", type: "string", value: "Footman" });

async function show(
  fields: FieldView[],
  data: ConstructorParameters<typeof FakePage>[1] & Partial<ObjectView> = {},
  object: HasFields = unitOf(fields, data),
): Promise<FakePage> {
  const page = new FakePage(object, data);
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

/** What a browser fires for a double click, whose second half can be on something else than the first. */
async function doubleClick(first: Element, second: () => Element = () => first): Promise<void> {
  await fireEvent.mouseDown(first, { detail: 1 });
  await fireEvent.click(first, { detail: 1 });
  await new Promise((resolve) => setTimeout(resolve));
  await fireEvent.mouseDown(second(), { detail: 2 });
  await fireEvent.click(second(), { detail: 2 });
  await fireEvent.dblClick(second(), { detail: 2 });
}
/** Waits until what opened or closed has moved the focus. */
const settled = () => new Promise((resolve) => setTimeout(resolve, 20));
const said = (page: FakePage) => page.said.map(({ text }) => text);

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

  it("keeps what is typed for a level when one more level is added", async () => {
    const upgrade = (levels: number) =>
      unitOf(
        [
          fieldOf({ id: "glvl", label: "Levels", value: `${levels}` }),
          ...["Icon", "Name", "Tooltip"].flatMap((label) =>
            Array.from({ length: levels }, (_, at) =>
              fieldOf({ id: label, label, type: "string", level: at + 1, value: `${label} ${at}` }),
            ),
          ),
        ],
        { kind: "upgrade", id: "Rhme" },
      );
    const page = new FakePage(upgrade(3));
    render(Fields, { panel: page.panel });
    const third = () => screen.getAllByRole<HTMLInputElement>("textbox", { name: "Name" })[2];
    await fireEvent.input(third() as Element, { target: { value: "Runed Swords" } });
    // The core's answer as the page takes it: what a new level moves is not the same object as before.
    page.object = keepSame(page.object, upgrade(4)) as ObjectView;
    await tick();
    expect(third()?.value).toBe("Runed Swords");
  });

  it("sends what is typed to its own object, also as it goes for the next one", async () => {
    const page = await show([
      life,
      ...["Base", "Dice", "Sides"].map((part) =>
        fieldOf({ id: `ua1${part[0]?.toLowerCase()}`, label: `Damage ${part}`, value: "2" }),
      ),
    ]);
    const boxes = [box(), box("Damage")];
    await type("500");
    await type("20 - 30", "Damage");
    page.object = unitOf([life], { id: "hkni", name: "Knight" });
    await tick();
    // The browser tells a box with the cursor so when it is taken away.
    for (const gone of boxes) gone.dispatchEvent(new FocusEvent("blur"));
    expect(sent(page)).toEqual(["uhpm 500", "ua1b 18, ua1s 6"]);
    expect(page.edited).toEqual(["hfoo", "hfoo"]);
  });

  it("has the status bar say why a value was refused once the user has gone on", async () => {
    const page = await show([life]);
    const answer = wait(page);
    await type("1,500");
    // As the page does when another object is picked.
    sendTyped();
    page.object = unitOf([life], { id: "hkni", name: "Knight" });
    await tick();
    await answer("Hit Points takes a whole number.");
    expect(sent(page)).toEqual(["uhpm 1,500"]);
    expect(page.said).toEqual([{ text: "Footman: Hit Points takes a whole number.", warn: true }]);
  });

  it("has the status bar say it too when its row goes with the refused value", async () => {
    const page = await show([life]);
    page.reply = async () => "No.";
    await type("1,500");
    await press("Enter");
    await screen.findByRole("alert");
    expect(said(page)).toEqual([]);
    await fireEvent.click(button(/^Stats/));
    expect(said(page)).toEqual(["Footman: No."]);
  });

  it("says nothing as it goes when the value was put back", async () => {
    const page = await show([life]);
    page.reply = async () => "No.";
    await type("1,500");
    await press("Enter");
    await screen.findByRole("alert");
    await press("Escape");
    await fireEvent.click(button(/^Stats/));
    expect(said(page)).toEqual([]);
  });

  it("keeps the cursor when the field before it is no longer changed, and only those show", async () => {
    const page = await show([
      { ...life, base: "400", changed: true },
      fieldOf({ id: "udef", label: "Defense", value: "7", base: "2", changed: true }),
    ]);
    page.panel.changedOnly = true;
    await tick();
    box("Defense").focus();
    await type("8", "Defense");
    page.change([{ field: "uhpm", level: 0, value: null }]);
    await tick();
    expect(screen.queryByRole("textbox", { name: "Hit Points" })).toBeNull();
    expect(box("Defense").value).toBe("8");
    expect(document.activeElement).toBe(box("Defense"));
  });

  it("keeps the cursor in a text of several lines that has one from then on", async () => {
    await show([{ ...name, value: "Foot\nman" }]);
    box("Name").focus();
    await type("Footman", "Name");
    await press("Enter", {}, "Name");
    await settled();
    expect(document.activeElement).toBe(box("Name"));
    box("Name").blur();
    await tick();
    expect(box("Name").tagName).toBe("INPUT");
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

  it("has the whole path of a file selected once Tab has gone to it", async () => {
    const model = { ...fieldOf({ id: "umdl", label: "Model", type: "string" }), value: "A.mdl" };
    await show([{ ...model, fileNames: "Me" }]);
    box("Model").select();
    box("Model").focus();
    await settled();
    const { value, selectionStart, selectionEnd } = box("Model");
    expect([value, selectionStart, selectionEnd]).toEqual(["A.mdl", 0, 5]);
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
    await doubleClick(row("Hostile"));
    expect(sent(page)).toEqual(["uhos 1", "uhos 0"]);
  });

  it("turn True or False back while the first turn is on its way", async () => {
    const bool = { type: "bool", value: "0" } as const;
    const page = await show([
      fieldOf({ id: "uhos", label: "Hostile", ...bool }),
      fieldOf({ id: "Hhb1", label: "Heals", level: 1, ...bool }),
    ]);
    wait(page);
    await doubleClick(row("Hostile"));
    await doubleClick(row("Hostile"));
    await fireEvent.click(editor("uhos"));
    await doubleClick(screen.getByRole("cell", { name: /./ }));
    await doubleClick(screen.getByRole("cell", { name: /./ }));
    expect(sent(page)).toEqual(["uhos 1", "uhos 0", "uhos 1", "Hhb1:1 1", "Hhb1:1 0"]);
  });

  it("turn True or False once by a double click on the word", async () => {
    const page = await show([fieldOf({ id: "uhos", label: "Hostile", type: "bool", value: "0" })]);
    await doubleClick(editor("uhos"));
    expect(sent(page)).toEqual(["uhos 1"]);
  });

  it("put True or False back once by a double click on ↺, which is gone by its second half", async () => {
    const hero = { type: "bool", value: "0", base: "1", changed: true } as const;
    const page = await show([
      fieldOf({ id: "aher", label: "Hero", ...hero }),
      fieldOf({ id: "Hhb1", label: "Heals", level: 1, ...hero }),
    ]);
    await doubleClick(button("Reset Hero"), () => row("Hero"));
    await doubleClick(button("Reset Heals (level 1)"), () =>
      screen.getByRole("cell", { name: /./ }),
    );
    expect(sent(page)).toEqual(["aher null", "Hhb1:1 null"]);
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
    const [card] = screen.getAllByRole("button", { name: `Pick ${label}` });
    await fireEvent.click(card as Element);
    expect(button("1,0").getAttribute("aria-pressed")).toBe("true");
    await fireEvent.click(button("3,2"));
    expect(sent(page)).toEqual(["ubpx 3, ubpy 2"]);
    expect(screen.queryByRole("dialog")).toBeNull();
    await settled();
    expect(document.activeElement).toBe(card);
  });

  it("take the focus into what they open", async () => {
    const choices = { targets: choicesOf({ air: "Air", ground: "Ground" }, { flags: true }) };
    const label = "Button Position - Normal";
    await show(
      [
        fieldOf({ id: "ua1g", label: "Targets", type: "choice", choice: "targets", value: "air" }),
        fieldOf({ id: "ubpx", label: `${label} (X)`, value: "1" }),
        fieldOf({ id: "ubpy", label: `${label} (Y)`, value: "2" }),
      ],
      { choices },
    );
    await fireEvent.click(editor("ua1g"));
    await settled();
    expect(document.activeElement?.closest("label")?.textContent).toMatch(/^\s*Air/);
    await fireEvent.click(editor("ua1g"));
    await fireEvent.click(screen.getAllByRole("button", { name: `Pick ${label}` })[0] as Element);
    await settled();
    expect(document.activeElement?.textContent?.trim()).toBe("1,2");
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
    await settled();
    expect(document.activeElement).toBe(button("Pick the Art"));
  });

  it("are picked by the name of all their variations for a kind with more than one", async () => {
    const trees = ["Oak0.mdl", "Oak1.mdl", "Ash0.mdl", "Ash1.mdl", "Rock.mdl"];
    const count = fieldOf({ id: "bvar", label: "Variations", value: "2" });
    const page = await show([model("bfil", "Oak"), count], { files: () => trees });
    await fireEvent.click(button("Pick the Art"));
    expect((await option("Oak")).ariaSelected).toBe("true");
    expect(trees.slice(0, 4).map(optionNow)).toEqual(Array(4).fill(undefined));
    await option("Rock.mdl");
    await fireEvent.click(await option("Ash"));
    expect(sent(page)).toEqual(["bfil Ash"]);
    page.change([{ field: "bvar", level: 0, value: "1" }]);
    await tick();
    await fireEvent.click(button("Pick the Art"));
    await option("Ash0.mdl");
  });

  it("have the value's own marked where its path has no extension", async () => {
    const path = "units\\human\\Footman\\Footman";
    const knight = "units\\human\\Knight\\Knight.mdl";
    await show([model("umdl", path)], { files: () => [`${path}.mdl`, knight] });
    await fireEvent.click(button("Pick the Art"));
    expect((await option(`${path}.mdl`)).getAttribute("aria-selected")).toBe("true");
    expect((await option(knight)).getAttribute("aria-selected")).toBe("false");
  });

  it("leave the cursor in the path's box while their button is pressed, which would move without", async () => {
    await show([model("umdl", "A.mdl")], { files: () => models });
    // It gives false where what the browser does by itself is held back.
    expect(await fireEvent.mouseDown(button("Pick the Art"))).toBe(false);
    await fireEvent.click(button("Pick the Art"));
    expect(await fireEvent.mouseDown(button("Pick the Art"))).toBe(true);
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

  it("can be put back while another range is on its way", async () => {
    const page = await show(damage);
    const answer = wait(page);
    await type("20 - 30", total);
    await press("Enter", {}, total);
    await type("12 - 13", total);
    await press("Enter", {}, total);
    expect(sent(page)).toEqual(["ua1b 19, ua1s 11", "ua1b 11, ua1d 1, ua1s 2"]);
    await answer();
    await answer();
    await type("12 - 13", total);
    await press("Enter", {}, total);
    expect(page.sent).toHaveLength(2);
  });

  it("says when what is typed is none, and keeps it", async () => {
    const page = await show(damage);
    await type("many", total);
    await press("Enter", {}, total);
    expect((await screen.findByRole("alert")).textContent).toContain("“many” is not one.");
    expect([box(total).value, page.sent.length]).toEqual(["many", 0]);
  });

  it("has the status bar say so once the user has gone on", async () => {
    const page = await show(damage);
    await type("13 - 12", total);
    sendTyped();
    page.object = unitOf(damage, { id: "hkni", name: "Knight" });
    await tick();
    await settled();
    expect(said(page)).toEqual([
      "Footman: Attack 1 - Damage takes a range, such as 12 - 13, or one number; “13 - 12” is not one.",
    ]);
  });

  it("says what World Editor warns of in its dice while they do not show", async () => {
    const warning = "Above World Editor's limit of 100.";
    const [base, dice, sides] = damage as [FieldView, FieldView, FieldView];
    await show([base, dice, { ...sides, value: "491", warning }]);
    expect(within(row(total)).getByText(`Sides per Die: ${warning}`)).toBeTruthy();
    expect(box(total).className).toContain("border-warning");
    await fireEvent.click(button(/^Show dice/));
    expect(within(row(total)).queryByText(/limit/)).toBeNull();
    expect(within(row("Sides per Die")).getByText(warning)).toBeTruthy();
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
    await fireEvent.click(button(/^Show dice/));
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
    expect([drawn()[0], ...drawn().slice(-2)]).toEqual(["1", "14", "1000"]);
    expect(screen.getAllByRole("columnheader").at(-1)?.textContent).toBe("1000");
    expect(screen.getByRole("table").getAttribute("aria-colcount")).toBe("1001");

    await scroll(72 * 500 + 40);
    expect(drawn().slice(0, 2)).toEqual(["1", "497"]);
    expect(drawn().slice(-2)).toEqual(["515", "1000"]);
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

  it("go on with the first level of the next row by a Tab from the last one, and back", async () => {
    const mana = healed.map((field) => ({ ...field, id: "amcs", label: "Mana" }));
    const page = await show([life, ...healed, ...mana]);
    // The browser's Tab goes to the box that comes next on the page.
    const around = () => {
      const boxes = [...document.querySelectorAll<HTMLElement>("[data-field]")];
      const at = boxes.indexOf(document.activeElement as HTMLElement);
      return [boxes[at - 1], boxes[at + 1]].map((box) => box?.dataset.field);
    };
    await scroll(72 * 1000);
    await page.panel.focus(healed[999] as FieldView);
    expect(around()).toEqual(["Hhb1:999", "amcs:1"]);
    await page.panel.focus(life);
    expect(around()[1]).toBe("Hhb1:1");
    await scroll(0);
    await page.panel.focus(mana[0] as FieldView);
    expect(around()).toEqual(["Hhb1:1000", "amcs:2"]);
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

  it("have none for a reason, which is said", async () => {
    const page = await show([
      { ...life, changed: true },
      { ...name, category: "text" },
    ]);
    const says = () => document.querySelector("p")?.textContent?.trim();
    page.panel.changedOnly = true;
    page.panel.switchHidden("stats");
    await tick();
    expect(says()).toBe("No field matches.");
    page.object = unitOf([life], { id: "hkni" });
    await tick();
    expect(says()).toBe("The map changes no fields of this object.");
    page.object = unitOf([], { id: "h000" });
    page.panel.clearFilters();
    await tick();
    expect(says()).toMatch(/^The game's data do not have what this object is based on/);
  });

  it("have a menu for what is in the box by the time an entry is picked", async () => {
    const mana = fieldOf({ id: "umpm", label: "Mana", value: "5" });
    const page = await show([life, mana]);
    box().focus();
    await type("500");
    await fireEvent.contextMenu(box());
    // The menu has the focus, and what was typed is sent.
    await waitFor(() => expect(page.object?.fields[0]?.value).toBe("500"));
    const reset = (await screen.findByText("Reset to default")).closest("[role=menuitem]");
    await waitFor(() => expect(reset?.hasAttribute("data-disabled")).toBe(false));
    await fireEvent.click(await screen.findByText("Copy"));
    await page.panel.paste(page.object?.fields[1] as FieldView);
    expect(sent(page)).toEqual(["uhpm 500", "umpm 500"]);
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

describe("the fields of the map's settings", () => {
  const constants = (
    fields: FieldView[],
    data: ConstructorParameters<typeof FakePage>[1] = {},
  ): Promise<FakePage> => show(fields, data, constantsOf(fields));
  const table = fieldOf({
    id: "Misc.DamageBonusNormal",
    label: "Normal",
    type: "string",
    choice: "defenseTypes",
    meta: "defenseTable",
    value: "1.00,1.50",
  });
  const types = choicesOf({ "0": "Light", "1": "Medium", "2": "Large" });

  it("have a number for each type in a table of damage, and send all of them", async () => {
    const page = await constants([table], { choices: { defenseTypes: types } });
    const numbers = within(screen.getByRole("group", { name: "Normal" }))
      .getAllByRole<HTMLInputElement>("textbox")
      .map(({ value }) => value);
    expect(numbers).toEqual(["1.00", "1.50", "0"]);
    await type("2.5", "Normal: Medium");
    sendTyped();
    await waitFor(() => expect(sent(page)).toEqual(["Misc.DamageBonusNormal 1.00,2.5,0"]));
  });

  it("keep a number of a table that was typed right before another", async () => {
    const page = await constants([table], { choices: { defenseTypes: types } });
    await type("2.5", "Normal: Medium");
    sendTyped();
    await type("3", "Normal: Large");
    sendTyped();
    await waitFor(() =>
      expect(sent(page)).toEqual([
        "Misc.DamageBonusNormal 1.00,2.5,0",
        "Misc.DamageBonusNormal 1.00,2.5,3",
      ]),
    );
  });

  it("mark the number of a table that was refused, and no other", async () => {
    const page = await constants([table], { choices: { defenseTypes: types } });
    page.reply = async () => "Not a number.";
    await type("x", "Normal: Medium");
    sendTyped();
    await waitFor(() => expect(box("Normal: Medium").getAttribute("aria-invalid")).toBe("true"));
    expect(box("Normal: Light").getAttribute("aria-invalid")).not.toBe("true");
  });

  it("have a colour from a picker", async () => {
    const color = fieldOf({
      id: "Misc.FogColor",
      label: "Colour",
      type: "string",
      meta: "color",
      value: "#ff0000",
    });
    const page = await constants([color]);
    await fireEvent.click(editor("Misc.FogColor"));
    await fireEvent.input(await screen.findByDisplayValue("#ff0000"), {
      target: { value: "#00ff00" },
    });
    await fireEvent.click(button("Set"));
    await waitFor(() => expect(sent(page)).toEqual(["Misc.FogColor #00ff00"]));
    expect(screen.queryByRole("dialog")).toBeNull();
  });

  it("pick music of the game's and the map's, and take any other as text", async () => {
    const music = fieldOf({
      id: "CustomSkin.DefeatMusic",
      label: "Defeat",
      type: "string",
      choice: "musicFiles",
      meta: "musicFile",
      value: "",
    });
    const page = await constants([music], {
      choices: { musicFiles: choicesOf({ "Sound\\Orc1.mp3": "Orc1" }) },
      imports: [importOf("war3mapImported\\Mine.mp3", { kind: "sound" })],
    });
    await fireEvent.click(button("Pick the Defeat"));
    const files = await screen.findAllByRole("option", { hidden: true });
    expect(files.map((file) => file.textContent?.trim())).toEqual([
      expect.stringContaining("Mine"),
      expect.stringContaining("Orc1"),
    ]);
    await fireEvent.click(files[0] as HTMLElement);
    await waitFor(() =>
      expect(sent(page)).toEqual(["CustomSkin.DefeatMusic war3mapImported\\Mine.mp3"]),
    );
  });

  it("make the rows of a long list once they come near, but those with a change at once", async () => {
    const watched: { element: Element; near: () => void }[] = [];
    vi.stubGlobal(
      "IntersectionObserver",
      class {
        readonly #seen: (entries: object[]) => void;
        constructor(seen: (entries: object[]) => void) {
          this.#seen = seen;
        }
        observe(element: Element) {
          watched.push({ element, near: () => this.#seen([{ isIntersecting: true }]) });
        }
        disconnect() {}
      },
    );
    try {
      await constants(
        Array.from({ length: 160 }, (_, at) =>
          fieldOf({ id: `f${at}`, label: `Field ${at}`, changed: at === 90 }),
        ),
      );
      const made = () => screen.getAllByRole("textbox").length;
      expect(made()).toBe(80);
      expect(watched.map(({ element }) => (element as HTMLElement).style.height)).toEqual([
        "960px",
        "960px",
      ]);
      expect(box("Field 90")).toBeDefined();
      watched[0]?.near();
      await tick();
      expect(made()).toBe(120);
      expect(box("Field 79")).toBeDefined();
    } finally {
      vi.unstubAllGlobals();
    }
  });
});
