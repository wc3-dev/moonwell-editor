// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { afterEach, describe, expect, it } from "vitest";
import type { GivenValue, Kind, ParameterChoices } from "../bridge/index.ts";
import { answered, refused } from "../bridge/testing.ts";
import { sendTyped } from "../controls/index.ts";
import { entryOf as objectOf } from "../lists/testing.ts";
import type { Answers } from "../scripts/testing.ts";
import { useFolder } from "../settings/testing.ts";
import {
  aMoment,
  callOf,
  cardOf,
  choicesOf,
  functionOf,
  holdBack,
  parameterOf,
  press,
  rowOf,
  showPanels,
  showStart,
  typeOn,
} from "./testing.ts";

showPanels();
afterEach(cleanup);

const nothing = parameterOf("0/p0");
const number = parameterOf("0/p0", {
  name: "Number",
  text: "2.00",
  kind: "value",
  value: "2",
  typed: "2",
});
const units = {
  variables: [
    { value: "Hero", text: "Hero" },
    { value: "gg_unit_hfoo_0001", text: "Footman 0001 <gen>" },
  ],
  functions: [
    callOf("GetTriggerUnit", "Event Response - Triggering Unit", "Triggering unit"),
    callOf("GetSoldUnit", "Event Response - Sold Unit", "Sold unit", true),
    callOf("UnitOf", "Unit - Unit of Type", "Unit of [Type]"),
  ],
};

/** The box of the value that is open; null for none. */
const box = () => screen.queryByRole<HTMLInputElement>("combobox");
const list = () => within(screen.getByRole("listbox"));
const listed = () =>
  list()
    .queryAllByRole("option")
    .map((each) => each.textContent?.trim().replace(/\s+/g, " "));
const lit = () => list().getByRole("option", { selected: true }).textContent?.trim();
const word = (name: string) => screen.getByRole("button", { name });
const key = (key: string, more = {}) => fireEvent.keyDown(box() as Element, { key, ...more });
const type = (value: string) => fireEvent.input(box() as Element, { target: { value } });
const click = (name: string | RegExp) => fireEvent.click(list().getByRole("option", { name }));

/** A trigger whose only action has some values, one of them open, or none for "". The core keeps what it is given. */
async function showValues(
  parameters = [nothing],
  given: Partial<ParameterChoices> = units,
  open = parameters[0]?.text ?? "",
  answers: Answers = {},
) {
  let shown = parameters;
  // The core keeps a function's id through edits.
  const card = () =>
    cardOf(2, "Start", {
      actions: [functionOf("0", "Kill", { id: 900, parameters: shown })],
    });
  const page = await showStart({
    cards: () => answered([card(), cardOf(3, "Other")]),
    choices: () => answered(choicesOf(given)),
    ...answers,
  });
  if (open) {
    await fireEvent.click(word(open));
    await waitFor(() => expect(box()).not.toBeNull());
    await aMoment();
  }
  const becomes = (...next: typeof parameters) => {
    shown = next;
  };
  const sent = () => page.map.asked("setParameter").map((each) => each as Record<string, unknown>);
  return { ...page, becomes, sent };
}

describe("a value that is open", () => {
  it("is a box in place of its word, over a list of what it can be, with what the event does not give last", async () => {
    const { map } = await showValues();
    expect(map.asked("choices")).toEqual([{ trigger: 2, path: "0/p0" }]);
    expect(document.activeElement).toBe(box());
    expect(box()?.value).toBe("");
    expect(box()?.placeholder).toBe("Unit");
    expect(listed()).toEqual([
      "Footman 0001 <gen>",
      "Hero",
      "Triggering unit Event Response",
      "Unit of [Type] Unit",
      "Sold unit Event Response",
    ]);
    list().getByText("On the map");
    list().getByText("Not given by this trigger's events");
  });

  it("has what it is now first, which Enter leaves as it is", async () => {
    const held = { kind: "variable", value: "Hero", text: "Hero" } as const;
    const { sent } = await showValues([parameterOf("0/p0", held)]);
    expect(lit()).toBe("Hero");
    await key("Enter");
    await waitFor(() => expect(box()).toBeNull());
    expect(sent()).toEqual([]);
    word("Hero");
    expect(document.activeElement).toBe(screen.getByRole("group", { name: "Lines" }));
  });

  it("is found by a few letters, and set with Enter", async () => {
    const { sent, becomes } = await showValues();
    await type("trig");
    expect(listed()).toEqual(["Triggering unit Event Response"]);
    const more = { kind: "function", value: "GetTriggerUnit" } as const;
    becomes(parameterOf("0/p0", { ...more, text: "(Triggering unit)" }));
    await key("Enter");
    await waitFor(() => expect(box()).toBeNull());
    expect(sent()).toEqual([{ trigger: 2, path: "0/p0", holder: 900, ...more, inside: null }]);
    word("Triggering unit");
  });

  it("goes along its list with the arrow keys, and says so when nothing is found", async () => {
    const { sent } = await showValues();
    for (const each of ["ArrowUp", "ArrowDown", "ArrowDown", "ArrowUp"]) await key(each);
    expect(lit()).toBe("Hero");
    await type("nobody");
    list().getByText("Nothing matches.");
    await key("Enter");
    await aMoment();
    expect(sent()).toEqual([]);
    await type("");
    await click("Hero");
    await waitFor(() => expect(sent()).toMatchObject([{ kind: "variable", value: "Hero" }]));
  });

  it("stays as it was after Esc, whatever was typed", async () => {
    const { sent } = await showValues([number], { value: true });
    await type("7");
    await key("Escape");
    await waitFor(() => expect(box()).toBeNull());
    expect(sent()).toEqual([]);
    word("2.00");
    expect(document.activeElement).toBe(screen.getByRole("group", { name: "Lines" }));
  });

  it("goes to the next with Tab, back with Shift Tab, and to a new line after the last", async () => {
    const point = parameterOf("0/p1", { name: "Point", text: "Spot" });
    const { sent } = await showValues([nothing, point]);
    await key("Tab");
    expect(box()?.getAttribute("aria-label")).toBe("Point");
    await key("Tab", { shiftKey: true });
    expect(box()?.getAttribute("aria-label")).toBe("Unit");
    await type("hero");
    await key("Tab");
    await waitFor(() => expect(sent()).toMatchObject([{ path: "0/p0", value: "Hero" }]));
    await waitFor(() => expect(box()?.getAttribute("aria-label")).toBe("Point"));
    await key("Tab");
    await waitFor(() => expect(box()?.getAttribute("aria-label")).toBe("New Action"));
  });

  it("starts with its text, which counts once the box is left, once, or before a save", async () => {
    const { sent } = await showValues([number], { value: true });
    expect(box()?.value).toBe("2");
    await type("2");
    sendTyped();
    expect(sent()).toEqual([]);
    await type("3");
    sendTyped();
    sendTyped();
    await waitFor(() => expect(sent()).toMatchObject([{ kind: "value", value: "3" }]));
  });

  it("takes a number or a sum, within what the game says it is", async () => {
    const whole = { whole: true, angle: false, least: 1, most: null };
    const { sent } = await showValues([number], { value: true, number: whole });
    await type("many");
    await key("Enter");
    await type("2 * 6");
    expect(listed()).toEqual(["12"]);
    await key("Enter");
    await waitFor(() => expect(sent()).toMatchObject([{ value: "12" }]));
  });

  it("says why the core refused one, and stays open", async () => {
    const no = () => refused("badTriggerValue", "Not a number.");
    await showValues([number], { value: true }, "2.00", { setParameter: no });
    await type("soon");
    await key("Enter");
    await screen.findByText("Not a number.");
    expect(box()?.value).toBe("soon");
    await type("3");
    expect(screen.queryByText("Not a number.")).toBeNull();
  });

  it("goes on saying why after a click elsewhere, as it stays open", async () => {
    const no = () => refused("badTriggerValue", "Not a number.");
    await showValues([number], { value: true }, "2.00", { setParameter: no });
    await type("soon");
    await press();
    await screen.findByText("Not a number.");
    await aMoment();
    screen.getByText("Not a number.");
    expect(box()?.value).toBe("soon");
  });

  it("has the status bar say why, once another value or another item was pressed", async () => {
    const no = () => refused("badTriggerValue", "Not a number.");
    const speed = { ...number, path: "0/p1", name: "Speed", text: "300.00", typed: "300" };
    const { map } = await showValues([number, speed], { value: true }, "2.00", {
      setParameter: no,
    });
    const said = { text: "Not a number.", warn: true };
    await type("soon");
    await fireEvent.click(word("300.00"));
    await waitFor(() => expect(map.said).toEqual([said]));
    expect(box()?.getAttribute("aria-label")).toBe("Speed");
    await type("late");
    await fireEvent.click(await rowOf("Note"));
    await waitFor(() => expect(map.said).toEqual([said, said]));
    expect(box()).toBeNull();
    expect(map.asked("setParameter")).toMatchObject([
      { path: "0/p0", value: "soon" },
      { path: "0/p1", value: "late" },
    ]);
  });

  it("leaves the one open that was opened before the core had answered", async () => {
    const speed = { ...number, path: "0/p1", name: "Speed", text: "300.00", typed: "300" };
    let answer = answered();
    const { map } = await showValues([number, speed], { value: true }, "2.00", {
      setParameter: () => answer,
    });
    await type("5");
    key("Enter");
    await fireEvent.click(word("300.00"));
    await aMoment();
    expect(box()?.getAttribute("aria-label")).toBe("Speed");
    answer = refused("badTriggerValue", "Not that.");
    await type("6");
    key("Enter");
    await fireEvent.click(word("2.00"));
    await waitFor(() => expect(map.said).toEqual([{ text: "Not that.", warn: true }]));
    expect(box()?.getAttribute("aria-label")).toBe("Number");
  });

  it("leaves the cursor in what was pressed beside it, also when the value was one of several to fill in", async () => {
    const { sent } = await showValues(
      [number, parameterOf("0/p1", { name: "Other", text: "Other" })],
      {
        value: true,
      },
    );
    await key("Tab");
    await key("Tab", { shiftKey: true });
    await waitFor(() => expect(box()?.getAttribute("aria-label")).toBe("Number"));
    await aMoment();
    await type("5");
    const comment = screen.getByRole("textbox", { name: "Comment" });
    await press(comment);
    await waitFor(() => expect(sent()).toHaveLength(1));
    await waitFor(() => expect(box()).toBeNull());
    await aMoment();
    expect(document.activeElement).toBe(comment);
  });

  it("opens another that is pressed in an ordinary way, and does not go before that click", async () => {
    const speed = { ...number, path: "0/p1", name: "Speed", text: "300.00", typed: "300" };
    const { sent } = await showValues([number, speed], { value: true });
    await type("5");
    const other = word("300.00");
    await fireEvent.pointerDown(other, { clientX: 700, clientY: 500 });
    for (let held = 0; held < 5; held++) await aMoment();
    // It is under the mouse still, as nothing beside it has another width.
    expect(box()?.ariaLabel).toBe("Number");
    await fireEvent.pointerUp(other);
    await fireEvent.click(other);
    await aMoment();
    expect(box()?.ariaLabel).toBe("Speed");
    expect(sent()).toMatchObject([{ path: "0/p0", value: "5" }]);
  });

  it("goes on being typed over a save, with the cursor where it is", async () => {
    const hi = parameterOf("0/p0", { text: "Hi", kind: "value", value: "Hi", typed: "Hi" });
    const { becomes, sent } = await showValues([hi], { value: true, lines: true });
    const now = (text: string) => becomes({ ...hi, text, value: text, typed: text });
    const element = box() as HTMLInputElement;
    await typeOn(element, "Hello wor");
    now("Hello wor");
    sendTyped();
    await aMoment();
    expect(element.value).toBe("Hello wor");
    await typeOn(element, "l");
    // The same while the core has yet to answer.
    now("Hello worl");
    sendTyped();
    await typeOn(element, "d");
    await aMoment();
    expect(element.value).toBe("Hello world");
    now("Hello world");
    await key("Enter");
    await waitFor(() => expect(box()).toBeNull());
    expect(sent().map(({ value }) => value)).toEqual(["Hello wor", "Hello worl", "Hello world"]);
  });

  it("is not sent once more by Enter after a save, and says there why the core refused it", async () => {
    let answer = answered();
    const { map, sent } = await showValues([number], { value: true }, "2.00", {
      setParameter: () => answer,
    });
    answer = refused("badTriggerValue", "Not a number.");
    await type("soon");
    sendTyped();
    await screen.findByText("Not a number.");
    expect(box()?.value).toBe("soon");
    expect(map.said).toEqual([]);
    answer = answered();
    await type("5");
    sendTyped();
    await key("Enter");
    await waitFor(() => expect(box()).toBeNull());
    expect(sent().map(({ value }) => value)).toEqual(["soon", "5"]);
  });

  it("has what is typed right after Tab go to the next one", async () => {
    const speed = { ...number, path: "0/p1", name: "Speed", text: "300.00", typed: "300" };
    const { map, sent, becomes } = await showValues([number, speed], { value: true });
    await type("5");
    becomes({ ...number, text: "5.00", value: "5", typed: "5" }, speed);
    const release = holdBack(map);
    await key("Tab");
    expect(box()?.value).toBe("5");
    await typeOn(box() as HTMLInputElement, "4");
    await typeOn(box() as HTMLInputElement, "0");
    await release();
    await waitFor(() => expect(box()?.ariaLabel).toBe("Speed"));
    expect(box()?.value).toBe("40");
    await key("Enter");
    await waitFor(() => expect(sent()).toHaveLength(2));
    expect(sent()).toMatchObject([
      { path: "0/p0", value: "5" },
      { path: "0/p1", value: "40" },
    ]);
  });

  it("stands in its box again when the core refuses it, whatever was typed since", async () => {
    const { map } = await showValues([number], { value: true }, "2.00", {
      setParameter: () => refused("badTriggerValue", "Not a number."),
    });
    await type("soon");
    const release = holdBack(map);
    await key("Enter");
    await typeOn(box() as HTMLInputElement, "4");
    await release();
    await screen.findByText("Not a number.");
    expect(box()?.value).toBe("soon");
    expect(box()?.selectionStart).toBe(4);
  });

  describe("and typed before the core has said what it can be", () => {
    const speed = { ...number, path: "0/p1", name: "Speed", text: "300.00", typed: "300" };

    async function opensLate() {
      const page = await showValues([number, speed], { value: true }, "");
      const release = holdBack(page.map);
      await fireEvent.click(word("2.00"));
      await typeOn(box() as HTMLInputElement, "500");
      return { ...page, release };
    }

    it("is taken by Enter once it has", async () => {
      const { sent, release } = await opensLate();
      await key("Enter");
      await release();
      await waitFor(() => expect(sent()).toMatchObject([{ path: "0/p0", value: "500" }]));
      await waitFor(() => expect(box()).toBeNull());
    });

    it("goes before a save, a click elsewhere and another value", async () => {
      for (const leaves of [
        async () => sendTyped(),
        () => press(),
        () => fireEvent.click(word("300.00")),
      ]) {
        const { sent, release } = await opensLate();
        await leaves();
        await release();
        await waitFor(() => expect(sent()).toMatchObject([{ path: "0/p0", value: "500" }]));
        await aMoment();
        expect(sent()).toHaveLength(1);
        cleanup();
      }
    });
  });

  it("is a text of only spaces, which shows in quotes", async () => {
    const hi = parameterOf("0/p0", { text: "Hi", kind: "value", value: "Hi", typed: "Hi" });
    for (const held of [hi, nothing]) {
      const { sent } = await showValues([held], { ...units, value: true, lines: true });
      await type(" ");
      expect(lit()).toBe("“ ”");
      await key("Enter");
      await waitFor(() => expect(sent()).toMatchObject([{ kind: "value", value: " " }]));
      cleanup();
    }
  });

  it("is done once the name of an order is typed, though the core makes a function of it", async () => {
    const order = parameterOf("0/p0", { name: "Order", text: "Order" });
    const other = parameterOf("0/p1", { name: "Other", text: "Other" });
    const { becomes } = await showValues([order, other], { value: true });
    await type("attack");
    const inside = parameterOf("0/p0/p0", { name: "String", text: "attack", kind: "value" });
    const made = functionOf("0/p0", "Order", { kind: "call", parameters: [inside] });
    const held = { kind: "function", value: "String2OrderIdBJ", function: made } as const;
    becomes(parameterOf("0/p0", { name: "Order", text: "Order(attack)", ...held }), other);
    await key("Tab");
    await waitFor(() => expect(box()?.ariaLabel).toBe("Other"));
  });

  it("gives the lines the keys when an undo takes its function away", async () => {
    const page = await showValues();
    page.map.answers.cards = () => answered([cardOf(2, "Start"), cardOf(3, "Other")]);
    page.map.change();
    await waitFor(() => expect(box()).toBeNull());
    const lines = screen.getByRole("group", { name: "Lines" });
    await waitFor(() => expect(document.activeElement).toBe(lines));
  });

  it("is a text with the parentheses it has itself", async () => {
    const text = "(Hint) Press ESC (skip)";
    await showValues(
      [parameterOf("0/p0", { text, kind: "value", value: text, typed: text })],
      units,
      "",
    );
    expect(word(text)).toBeDefined();
  });

  it("can be an empty text, which is the first for one that holds nothing yet", async () => {
    const given = { ...units, value: true, lines: true };
    const { sent } = await showValues([nothing], given);
    expect(listed()[0]).toBe("<Empty String>");
    // Going on leaves it as it is.
    await press();
    await waitFor(() => expect(box()).toBeNull());
    expect(sent()).toEqual([]);
    await fireEvent.click(word("Unit"));
    await waitFor(() => expect(lit()).toBe("<Empty String>"));
    await key("Enter");
    await waitFor(() => expect(sent()).toMatchObject([{ kind: "value", value: "" }]));
  });

  it("is made an empty text once its box is emptied, and stays one", async () => {
    const hello = parameterOf("0/p0", {
      text: "Hello",
      kind: "value",
      value: "Hello",
      typed: "Hello",
    });
    const given = { value: true, lines: true };
    const page = await showValues([hello], given);
    expect(listed()).toEqual(["Hello", "<Empty String>"]);
    await type("");
    expect(lit()).toBe("<Empty String>");
    page.becomes({ ...hello, text: "<Empty String>", value: "", typed: "" });
    await key("Enter");
    await waitFor(() => expect(page.sent()).toMatchObject([{ kind: "value", value: "" }]));
    await waitFor(() => expect(box()).toBeNull());
    await fireEvent.click(word("<Empty String>"));
    await waitFor(() => expect(listed()).toEqual(["<Empty String>"]));
    await key("Enter");
    await waitFor(() => expect(box()).toBeNull());
    expect(page.sent()).toHaveLength(1);
  });

  it("keeps the lines of a text, and has Shift Enter for another", async () => {
    const lines = { kind: "value", value: "TRIGSTR_017", typed: "Line one\ntwo" } as const;
    const text = parameterOf("0/p0", { text: "Line one two", ...lines });
    const { sent } = await showValues([text], { value: true, lines: true });
    expect(box()?.value).toBe("Line one\ntwo");
    await type("Line one\ntwo\nthree");
    await key("Enter", { shiftKey: true });
    await aMoment();
    expect(sent()).toEqual([]);
    await key("Enter");
    await waitFor(() => expect(sent()).toMatchObject([{ value: "Line one\ntwo\nthree" }]));
  });

  it("is an object by its name, which the box does not have as an id", async () => {
    useFolder();
    const { sent } = await showValues(
      [parameterOf("0/p0", { text: "Peasant", kind: "value", value: "hpea", typed: "hpea" })],
      { value: true, object: "unit" },
      "Peasant",
      {
        "objects.tree": ({ kind }: { kind: Kind }) =>
          answered(
            kind === "unit" ? [objectOf("hfoo", "Footman"), objectOf("hpea", "Peasant")] : [],
          ),
      },
    );
    expect(box()?.value).toBe("");
    await type("foot");
    await fireEvent.click(await list().findByRole("option", { name: /Footman/ }));
    await waitFor(() => expect(sent()).toMatchObject([{ kind: "value", value: "hfoo" }]));
  });

  it("has a file of the map, by its path", async () => {
    const files = ["war3mapImported\\Rush.ai", "war3mapImported\\Slow.ai"];
    const { sent } = await showValues([nothing], { value: true, files });
    await click(/Slow/);
    await waitFor(() => expect(sent()).toMatchObject([{ kind: "value", value: files[1] }]));
  });

  it("has what the core made ready first, and what is seldom meant only for who types it", async () => {
    const value: GivenValue = { kind: "function", value: "GetOwningPlayer", inside: [] };
    const ready: ParameterChoices["ready"] = [
      { value, text: "Owner of (Triggering unit)", from: "event", rare: false },
      { value, text: "Color of it", from: "event", rare: true },
    ];
    await showValues([nothing], { ...units, ready });
    expect(listed()[0]).toBe("Owner of (Triggering unit)");
    expect(listed()).not.toContain("Color of it");
    await type("color");
    expect(listed()).toEqual(["Color of it"]);
  });

  it("closes when another item is selected, and stays with its function when others come before it", async () => {
    let actions = [functionOf("0", "Kill", { parameters: [parameterOf("0/p0")] })];
    const { map } = await showStart({
      cards: () => answered([cardOf(2, "Start", { actions }), cardOf(3, "Other")]),
      choices: () => answered(choicesOf(units)),
    });
    await fireEvent.click(word("Unit"));
    await waitFor(() => expect(box()).not.toBeNull());
    const { id } = actions[0] as { id: number };
    actions = [
      functionOf("0", "Create"),
      functionOf("1", "Kill", { id, parameters: [parameterOf("1/p0")] }),
    ];
    map.change();
    await waitFor(() => expect(map.asked("choices").at(-1)).toEqual({ trigger: 2, path: "1/p0" }));
    expect(box()).not.toBeNull();
    await fireEvent.click(await rowOf("Note"));
    await waitFor(() => expect(box()).toBeNull());
  });
});

describe("a value made of others", () => {
  const player = parameterOf("0/p0/p0", {
    name: "Player",
    text: "Player 1 (Red)",
    kind: "preset",
    value: "Player00",
  });
  const hero = functionOf("0/p0", "Hero of", { kind: "call", parameters: [player] });
  const outer = parameterOf("0/p0", {
    text: "(Hero of Player 1 (Red))",
    kind: "function",
    value: "HeroOf",
    function: hero,
  });

  it("opens as a whole by its own words, and what is in it by itself", async () => {
    const { map } = await showValues([outer], units, "Player 1 (Red)");
    expect(map.asked("choices").at(-1)).toEqual({ trigger: 2, path: "0/p0/p0" });
    const panel = within(document.querySelector("[data-popup]") as HTMLElement);
    await fireEvent.click(panel.getByRole("button", { name: "Unit" }));
    await waitFor(() => expect(box()?.getAttribute("aria-label")).toBe("Unit"));
    await key("Escape");
    await fireEvent.click(word("Hero of Player 1 (Red)"));
    expect(box()?.getAttribute("aria-label")).toBe("Unit");
  });

  it("is gone to from inside it with Backspace in an empty box", async () => {
    await showValues([outer], units, "Player 1 (Red)");
    await type("a");
    await type("");
    await key("Backspace");
    await waitFor(() => expect(box()?.getAttribute("aria-label")).toBe("Unit"));
  });

  describe("and gone through", () => {
    const killer = parameterOf("0/p0/p0", { name: "Unit", text: "Killing unit" });
    const owner = parameterOf("0/p0", {
      name: "Player",
      text: "(Owner of Killing unit)",
      kind: "function",
      value: "GetOwningPlayer",
      function: functionOf("0/p0", "Owner of", { kind: "call", parameters: [killer] }),
    });
    const index = parameterOf("0/p1/i", { name: "", text: "3", kind: "value", typed: "3" });
    const heroes = { text: "Heroes[3]", kind: "variable", value: "Heroes", index } as const;
    const hero = parameterOf("0/p1", { name: "Hero", ...heroes });
    const point = parameterOf("0/p2", { name: "Point", text: "Spot" });
    const opens = (name: string) => waitFor(() => expect(box()?.ariaLabel).toBe(name));

    it("has Tab open it, then what is in it, then the next one, and Shift Tab go back the same way", async () => {
      const { sent } = await showValues([owner, hero, point], units, "Owner of Killing unit");
      expect(box()?.ariaLabel).toBe("Player");
      for (const name of ["Unit", "Hero", "Index", "Point"]) {
        await key("Tab");
        await opens(name);
      }
      for (const name of ["Index", "Hero", "Unit", "Player"]) {
        await key("Tab", { shiftKey: true });
        await opens(name);
      }
      // There is none before the first.
      await key("Tab", { shiftKey: true });
      await opens("Player");
      expect(sent()).toEqual([]);
    });

    it("has Tab go into one that was ready as a whole, and Enter pass what is in it", async () => {
      const unit: GivenValue = { kind: "function", value: "GetKillingUnitBJ", inside: null };
      const value: GivenValue = { kind: "function", value: "GetOwningPlayer", inside: [unit] };
      const ready = [
        { value, text: "Owner of (Killing unit)", from: "event", rare: false },
      ] as const;
      const empty = parameterOf("0/p0", { name: "Player", text: "Player" });
      for (const [pressed, next] of [
        ["Tab", "Unit"],
        ["Enter", "Point"],
      ] as const) {
        const page = await showValues([empty, { ...point, path: "0/p1" }], { ready: [...ready] });
        // There and back, so that the values are filled in one after the other.
        await key("Tab");
        await opens("Point");
        await key("Tab", { shiftKey: true });
        await opens("Player");
        await waitFor(() => expect(lit()).toBe("Owner of (Killing unit)"));
        page.becomes(owner, { ...point, path: "0/p1" });
        await type("owner");
        await key(pressed);
        await opens(next);
        expect(page.sent()).toMatchObject([{ path: "0/p0", value: "GetOwningPlayer" }]);
        cleanup();
      }
    });
  });

  it("asks for what is in it once it is set, and then ends", async () => {
    const { sent, becomes } = await showValues();
    await type("unit of");
    const type_ = parameterOf("0/p0/p0", { name: "Type", text: "Type" });
    const made = functionOf("0/p0", "Unit of", { kind: "call", parameters: [type_] });
    const more = { kind: "function", value: "UnitOf", text: "(Unit of Type)" } as const;
    becomes(parameterOf("0/p0", { ...more, function: made }));
    await key("Enter");
    await waitFor(() => expect(box()?.getAttribute("aria-label")).toBe("Type"));
    await waitFor(() => expect(listed()).toContain("Hero"));
    await type("hero");
    await key("Enter");
    await waitFor(() => expect(sent()).toHaveLength(2));
    expect(sent()[1]).toMatchObject({ path: "0/p0/p0", value: "Hero" });
    await waitFor(() => expect(box()).toBeNull());
  });

  it("asks for what is in it also where an undo took away the one that was open", async () => {
    const page = await showValues([outer], units, "Player 1 (Red)");
    page.becomes(nothing);
    page.map.change();
    await waitFor(() => expect(box()?.getAttribute("aria-label")).toBe("Unit"));
    await waitFor(() => expect(listed()).toContain("Hero"));
    await type("unit of");
    const type_ = parameterOf("0/p0/p0", { name: "Type", text: "Type" });
    const level = parameterOf("0/p0/p1", { name: "Level", text: "Level" });
    const made = functionOf("0/p0", "Unit of", { kind: "call", parameters: [type_, level] });
    const more = { kind: "function", value: "UnitOf", text: "(Unit of Type)" } as const;
    page.becomes(parameterOf("0/p0", { ...more, function: made }));
    await key("Enter");
    await waitFor(() => expect(page.sent()).toMatchObject([{ path: "0/p0", value: "UnitOf" }]));
    await waitFor(() => expect(box()?.getAttribute("aria-label")).toBe("Type"));
    await aMoment();
    expect(box()?.getAttribute("aria-label")).toBe("Type");
  });

  it("has what is typed go to the function that was there, whatever took its place", async () => {
    const page = await showValues([outer], { value: true }, "Player 1 (Red)");
    await type("7");
    sendTyped();
    await waitFor(() =>
      expect(page.sent()).toMatchObject([{ path: "0/p0/p0", holder: hero.id, value: "7" }]),
    );
    // Another function has a box of its own.
    await type("8");
    const other = functionOf("0/p0", "Pet of", { kind: "call", parameters: [player] });
    page.becomes({ ...outer, value: "PetOf", function: other });
    page.map.change();
    await waitFor(() => expect(box()?.value).toBe(""));
    sendTyped();
    expect(page.sent()).toHaveLength(1);
  });

  it("has an array's index as one", async () => {
    const index = parameterOf("0/p0/i", { name: "", text: "3", kind: "value", typed: "3" });
    const more = { text: "Heroes[3]", kind: "variable", value: "Heroes", index } as const;
    await showValues([parameterOf("0/p0", more)], { value: true }, "3");
    expect(box()?.getAttribute("aria-label")).toBe("Index");
    expect(box()?.value).toBe("3");
  });
});

describe("the quick way to a value", () => {
  it("is the players' colours", async () => {
    const presets = [
      { value: "Player00", text: "Player 1 (Red)" },
      { value: "Player01", text: "Player 2 (Blue)" },
    ];
    const { sent } = await showValues([nothing], { presets });
    const colours = within(document.querySelector("[data-popup]") as HTMLElement);
    await fireEvent.click(colours.getAllByRole("radio")[1] as Element);
    await waitFor(() => expect(sent()).toMatchObject([{ kind: "preset", value: "Player01" }]));
  });

  it("is a step of a number, no further than its limits, or one of the usual ones", async () => {
    const part = { whole: false, angle: false, least: 0, most: 3 };
    const { sent } = await showValues([number], { value: true, number: part });
    const more = screen.getByRole("button", { name: "More" });
    await fireEvent.click(more);
    await fireEvent.click(more);
    expect(box()?.value).toBe("3");
    expect(sent()).toEqual([]);
    await fireEvent.click(screen.getByRole("button", { name: "0" }));
    await waitFor(() => expect(sent()).toMatchObject([{ value: "0" }]));
  });

  it("is a direction to turn to", async () => {
    const angle = { whole: false, angle: true, least: 0, most: 360 };
    await showValues([number], { value: true, number: angle });
    await fireEvent.click(screen.getByRole("button", { name: "North" }));
    await waitFor(() => expect(box()?.value).toBe("90"));
    const back = { key: "ArrowLeft", altKey: true };
    // True when nothing took the key.
    const dial = screen.getByRole("slider");
    expect(await fireEvent.keyDown(dial, back)).toBe(true);
    // The dial keeps its keys, press after press.
    dial.focus();
    for (const angle of ["95", "100"]) {
      await fireEvent.keyDown(dial, { key: "ArrowUp" });
      await aMoment();
      expect(document.activeElement).toBe(dial);
      expect(box()?.value).toBe(angle);
    }
  });
});
