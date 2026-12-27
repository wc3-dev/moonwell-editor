// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { afterEach, describe, expect, it, vi } from "vitest";
import type { Kind, ParameterChoices } from "../bridge/index.ts";
import { answered, refused } from "../bridge/testing.ts";
import { sendTyped } from "../controls/index.ts";
import { entryOf as objectOf } from "../lists/testing.ts";
import { useFolder } from "../settings/testing.ts";
import { aMoment, cardOf, functionOf, parameterOf, rowOf, showCards } from "./testing.ts";

afterEach(cleanup);

const inspector = () => within(screen.getByRole("complementary", { name: "Values" }));
const option = (name: string | RegExp) => inspector().findByRole("option", { name });
const chosen = () => inspector().getByRole("option", { selected: true }).textContent?.trim();
const click = async (role: string, name: string | RegExp) =>
  fireEvent.click(await inspector().findByRole(role, { name }));
/** What it says is open: the function on the card, and each parameter inside the one before it. */
const heading = () =>
  inspector()
    .queryByRole("heading")
    ?.textContent?.replaceAll(/\s*›\s*/g, " › ")
    .trim() ?? "";
const open = (names: string) => waitFor(() => expect(heading()).toContain(names));

describe("a parameter", () => {
  const choices: ParameterChoices = {
    type: "Unit",
    presets: [],
    variables: [{ value: "gg_unit_hfoo_0001", text: "Footman 0001 <gen>" }],
    functions: [
      { value: "GetTriggerUnit", text: "Event Response - Triggering Unit" },
      { value: "UnitOf", text: "Unit - Unit of Type" },
    ],
    value: false,
    lines: false,
    object: null,
    files: [],
    pick: "unit",
  };
  const nothing = parameterOf("0/p0");
  // The core keeps a function's id through edits.
  const kill = (parameter = nothing) =>
    cardOf(2, "Start", {
      actions: [functionOf("0", "Kill", { id: 900, parameters: [parameter] })],
    });

  /** A parameter in the sentence on the card. */
  const word = (text: string) =>
    within(screen.getByRole("group", { name: "Kill" })).getByRole("button", { name: text });

  async function showParameter(
    parameter = nothing,
    given: Partial<ParameterChoices> = {},
    more = {},
  ) {
    let card = kill(parameter);
    const page = await showCards({
      cards: () => answered([card]),
      choices: () => answered({ ...choices, ...given }),
      ...more,
    });
    const becomes = (next = nothing) => {
      card = kill(next);
    };
    await fireEvent.click(word(parameter.text));
    const shown = inspector();
    await waitFor(() => expect(page.map.asked("choices")).toHaveLength(1));
    await aMoment();
    return { ...page, shown, becomes };
  }

  it("offers the files of the map that a value can be the path of", async () => {
    const files = ["war3mapImported\\Rush.ai", "war3mapImported\\Slow.ai"];
    const given = { functions: [], variables: [], value: true, files, pick: null };
    const { shown, map } = await showParameter(nothing, given);
    await fireEvent.click(shown.getByRole("button", { name: files[1] ?? "" }));
    expect(map.asked("setParameter")).toEqual([
      { trigger: 2, path: "0/p0", kind: "value", value: files[1] },
    ]);
  });

  it("has the ways there are to fill it, and starts on the first", async () => {
    const { shown, map } = await showParameter();
    expect(map.asked("choices")).toEqual([{ trigger: 2, path: "0/p0" }]);
    const ways = within(shown.getByRole("group", { name: "Unit" })).getAllByRole("button");
    expect(ways.map((each) => each.textContent?.trim())).toEqual(["Variable", "Function"]);
    expect(ways[0]?.getAttribute("aria-pressed")).toBe("true");
    expect(heading()).toBe("Kill › Unit");
    await option("Footman 0001 <gen>");
    expect(word("Unit").getAttribute("aria-pressed")).toBe("true");
    expect(document.activeElement).toBe(shown.getByRole("textbox", { name: "Filter" }));
  });

  it("starts there too with a thing that none of them lists", async () => {
    const held = { kind: "variable", value: "gg_dest_LTg1_0061", text: "Gate 0061 <gen>" } as const;
    const { shown } = await showParameter(parameterOf("0/p0", held), { variables: [] });
    const first = shown.getByRole("button", { name: "Function" });
    expect(first.getAttribute("aria-pressed")).toBe("true");
    await option("Unit - Unit of Type");
  });

  it("sends each choice at once, and shows what it holds then", async () => {
    const { map, shown, becomes } = await showParameter();
    await click("button", "Function");
    const filter = shown.getByRole("textbox", { name: "Filter" });
    await fireEvent.input(filter, { target: { value: "trigger" } });
    expect(screen.queryByRole("option", { name: "Unit - Unit of Type" })).toBeNull();
    const more = { kind: "function", value: "GetTriggerUnit" } as const;
    const held = functionOf("0/p0", "Triggering unit", { kind: "call" });
    becomes(parameterOf("0/p0", { ...more, text: "Triggering unit", function: held }));
    await fireEvent.click(await option("Event Response - Triggering Unit"));
    await waitFor(() =>
      expect(map.asked("setParameter")).toEqual([{ trigger: 2, path: "0/p0", ...more }]),
    );
    await waitFor(() => expect(chosen()).toBe("Event Response - Triggering Unit"));
  });

  it("sends a typed value when the box is left, once, and says why one is refused", async () => {
    const number = parameterOf("0/p0", { text: "2.00", kind: "value", value: "2", typed: "2" });
    const { map, shown } = await showParameter(
      number,
      { value: true, pick: null },
      {
        setParameter: ({ value }: { value: string }) =>
          value === "soon" ? refused("badTriggerValue", "Not a number.") : answered(),
      },
    );
    const box = shown.getByRole<HTMLInputElement>("textbox", { name: "Value" });
    expect(box.value).toBe("2");
    await fireEvent.blur(box);
    await fireEvent.input(box, { target: { value: "soon" } });
    await fireEvent.blur(box);
    await screen.findByText("Not a number.");
    await fireEvent.input(box, { target: { value: "3" } });
    await fireEvent.blur(box);
    await waitFor(() => expect(map.asked("setParameter")).toHaveLength(2));
    await waitFor(() => expect(screen.queryByRole("alert")).toBeNull());
  });

  it("says nothing of a refused value once the one it holds is typed again", async () => {
    const number = parameterOf("0/p0", { text: "2.00", kind: "value", value: "2", typed: "2" });
    const { map, shown } = await showParameter(
      number,
      { value: true, pick: null },
      { setParameter: () => refused("badTriggerValue", "Not a number.") },
    );
    const box = shown.getByRole<HTMLInputElement>("textbox", { name: "Value" });
    await fireEvent.input(box, { target: { value: "soon" } });
    await fireEvent.blur(box);
    await screen.findByText("Not a number.");
    await fireEvent.input(box, { target: { value: "2" } });
    await fireEvent.blur(box);
    await waitFor(() => expect(screen.queryByRole("alert")).toBeNull());
    expect(map.asked("setParameter")).toHaveLength(1);
  });

  it("keeps the lines of a text, and has Shift Enter for another", async () => {
    const lines = { kind: "value", value: "TRIGSTR_017", typed: "Line one\r\ntwo" } as const;
    const text = parameterOf("0/p0", { text: "Line one two", ...lines });
    const { map, shown } = await showParameter(text, { value: true, lines: true, pick: null });
    const box = shown.getByRole<HTMLTextAreaElement>("textbox", { name: "Value" });
    expect(box.value).toBe("Line one\ntwo");
    // A box left as it opened changes nothing, also when it has other line ends.
    await fireEvent.input(box, { target: { value: "Line one\ntwo" } });
    await fireEvent.blur(box);
    await fireEvent.input(box, { target: { value: "Line one\ntwo\nthree" } });
    await fireEvent.keyDown(box, { key: "Enter", shiftKey: true });
    await aMoment();
    expect(map.asked("setParameter")).toEqual([]);
    await fireEvent.keyDown(box, { key: "Enter" });
    const set = { trigger: 2, path: "0/p0", kind: "value", value: "Line one\ntwo\nthree" };
    await waitFor(() => expect(map.asked("setParameter")).toEqual([set]));
  });

  it("sends what is typed in its box before a save", async () => {
    const number = parameterOf("0/p0", { text: "2.00", kind: "value", value: "2", typed: "2" });
    const { map, shown } = await showParameter(number, { value: true, pick: null });
    const box = shown.getByRole("textbox", { name: "Value" });
    await fireEvent.input(box, { target: { value: "3" } });
    sendTyped();
    await waitFor(() => expect(map.asked("setParameter")).toMatchObject([{ value: "3" }]));
  });

  it("goes to the function that a typed name became", async () => {
    const { shown, becomes } = await showParameter(nothing, { value: true, pick: null });
    await click("button", "Value");
    const order = functionOf("0/p0", "Order(smart)", { kind: "call" });
    const more = { kind: "function", value: "String2OrderIdBJ" } as const;
    becomes(parameterOf("0/p0", { ...more, text: "Order(smart)", function: order }));
    const box = shown.getByRole("textbox", { name: "Value" });
    await fireEvent.input(box, { target: { value: "smart" } });
    await fireEvent.blur(box);
    await waitFor(() => expect(shown.queryByRole("textbox", { name: "Value" })).toBeNull());
    const way = shown.getByRole("button", { name: "Function" });
    expect(way.getAttribute("aria-pressed")).toBe("true");
  });

  it("finds an object by its name for a parameter that holds its id", async () => {
    useFolder();
    const { map, shown } = await showParameter(
      parameterOf("0/p0", { text: "Peasant", kind: "value", value: "hpea", typed: "hpea" }),
      { value: true, object: "unit", pick: null },
      {
        "objects.tree": ({ kind }: { kind: Kind }) =>
          answered(
            kind === "unit" ? [objectOf("hfoo", "Footman"), objectOf("hpea", "Peasant")] : [],
          ),
      },
    );
    const search = shown.getByRole<HTMLInputElement>("textbox", { name: "Search objects" });
    expect(search.value).toBe("");
    await fireEvent.input(search, { target: { value: "foot" } });
    await fireEvent.click(await option(/Footman/));
    const set = { trigger: 2, path: "0/p0", kind: "value", value: "hfoo" };
    await waitFor(() => expect(map.asked("setParameter")).toEqual([set]));
  });

  it("opens the parameters of the function it holds, and Esc goes back, at last to the card", async () => {
    const inside = parameterOf("0/p0/p0", {
      name: "Player",
      text: "Player 1 (Red)",
      kind: "preset",
    });
    const held = functionOf("0/p0", "Hero of", { kind: "call", parameters: [inside] });
    const outer = parameterOf("0/p0", {
      text: "Hero of (Player 1)",
      kind: "function",
      function: held,
    });
    const { map, shown } = await showParameter(outer);
    await fireEvent.click(shown.getByRole("button", { name: "Player 1 (Red)" }));
    await open("Kill › Unit › Player");
    expect(map.asked("choices").at(-1)).toEqual({ trigger: 2, path: "0/p0/p0" });
    // On the card it is the word that has it inside.
    expect(word("Hero of (Player 1)").getAttribute("aria-pressed")).toBe("true");
    const filter = await shown.findByRole("textbox", { name: "Filter" });
    await fireEvent.input(filter, { target: { value: "foot" } });
    await fireEvent.keyDown(filter, { key: "Escape" });
    expect(heading()).toContain("Player");
    await fireEvent.keyDown(filter, { key: "Escape" });
    await waitFor(() => expect(heading()).toMatch(/^Kill › Unit$/));
    await fireEvent.keyDown(await shown.findByRole("textbox", { name: "Filter" }), {
      key: "Escape",
    });
    await waitFor(() => expect(heading()).toBe(""));
    expect(document.activeElement).toBe(word("Hero of (Player 1)"));
  });

  it("says no more why a value was refused once another way is picked, whose Esc is not the filter's", async () => {
    const both = { variables: [{ value: "Hero", text: "Hero" }], value: true };
    const { shown } = await showParameter(
      parameterOf("0/p0", { kind: "value", value: "1" }),
      both,
      {
        setParameter: () => refused("badTriggerValue", "That is no number."),
      },
    );
    const way = (name: string) => fireEvent.click(shown.getByRole("button", { name }));
    const value = () => shown.getByRole("textbox", { name: "Value" });
    await fireEvent.input(value(), { target: { value: "abc" } });
    await fireEvent.blur(value());
    await shown.findByText("That is no number.");
    await way("Variable");
    expect(shown.queryByText("That is no number.")).toBeNull();
    await fireEvent.input(shown.getByRole("textbox", { name: "Filter" }), {
      target: { value: "he" },
    });
    await way("Value");
    await fireEvent.keyDown(value(), { key: "Escape" });
    await waitFor(() => expect(heading()).toBe(""));
  });

  it("has the others of its sentence a click away, and those around it", async () => {
    const [unit, at] = [parameterOf("0/p0"), parameterOf("0/p1", { name: "Point", text: "Spot" })];
    const card = cardOf(2, "Start", {
      actions: [functionOf("0", "Kill", { parameters: [unit, at] })],
    });
    await showCards({ cards: () => answered([card]), choices: () => answered(choices) });
    await fireEvent.click(word("Unit"));
    await open("Kill › Unit");
    await click("button", "Spot");
    await open("Kill › Point");
  });

  it("closes when another card is selected, and stays with its function when others come before it", async () => {
    let actions = [functionOf("0", "Kill", { parameters: [parameterOf("0/p0")] })];
    const { map } = await showCards({
      cards: () => answered([cardOf(2, "Start", { actions }), cardOf(3, "Other")]),
      choices: () => answered(choices),
    });
    await fireEvent.click(word("Unit"));
    await open("Kill › Unit");
    const { id } = actions[0] as { id: number };
    actions = [
      functionOf("0", "Create"),
      functionOf("1", "Kill", { id, parameters: [parameterOf("1/p0")] }),
    ];
    map.change();
    await waitFor(() => expect(map.asked("choices").at(-1)).toEqual({ trigger: 2, path: "1/p0" }));
    expect(heading()).toBe("Kill › Unit");
    await fireEvent.pointerDown(screen.getByRole("group", { name: "Other" }));
    await waitFor(() => expect(heading()).toBe(""));
  });

  it("goes along its list with the arrow keys from the box, and Enter sets it", async () => {
    const { map, shown } = await showParameter(nothing, { variables: [] });
    const filter = await shown.findByRole("textbox", { name: "Filter" });
    await fireEvent.keyDown(filter, { key: "ArrowDown" });
    expect(map.asked("setParameter")).toEqual([]);
    await fireEvent.keyDown(filter, { key: "Enter" });
    const set = { trigger: 2, path: "0/p0", kind: "function", value: "UnitOf" };
    await waitFor(() => expect(map.asked("setParameter")).toEqual([set]));
  });

  it("goes back to the one around it when an undo takes the function away", async () => {
    const inside = parameterOf("0/p0/p0", {
      name: "Player",
      text: "Player 1 (Red)",
      kind: "preset",
    });
    const held = functionOf("0/p0", "Hero of", { kind: "call", parameters: [inside] });
    const outer = parameterOf("0/p0", {
      text: "Hero of (Player 1)",
      kind: "function",
      function: held,
    });
    const { map, shown, becomes } = await showParameter(outer);
    await fireEvent.click(shown.getByRole("button", { name: "Player 1 (Red)" }));
    await open("Kill › Unit › Player");
    becomes();
    map.change();
    await waitFor(() => expect(heading()).toBe("Kill › Unit"));
  });

  it("has an array's index as a link", async () => {
    const index = parameterOf("0/p0/i", { name: "", text: "3", kind: "value", typed: "3" });
    const more = { text: "Heroes[3]", kind: "variable", value: "Heroes", index } as const;
    const { shown } = await showParameter(parameterOf("0/p0", more), { value: true });
    await fireEvent.click(shown.getByRole("button", { name: "3" }));
    await open("Kill › Unit › Index");
    const box = await inspector().findByRole<HTMLInputElement>("textbox", { name: "Value" });
    expect(box.value).toBe("3");
  });

  describe("with a click on the map", () => {
    it("is not offered while no page can ask for one", async () => {
      const { shown } = await showParameter();
      expect(shown.queryByRole("button", { name: "Pick on the map" })).toBeNull();
    });

    async function picks(answer: Awaited<ReturnType<NonNullable<typeof map.pick>>>, given = {}) {
      const asked: unknown[] = [];
      const page = await showCards({
        cards: () => answered([kill()]),
        choices: () => answered({ ...choices, ...given }),
      });
      const { map } = page;
      map.pick = async (what) => {
        asked.push(what);
        return answer;
      };
      await fireEvent.click(word("Unit"));
      await click("button", "Pick on the map");
      await aMoment();
      return { ...page, asked };
    }
    const map = undefined as unknown as Awaited<ReturnType<typeof showCards>>["map"];

    it("holds the thing that was clicked", async () => {
      const { map, asked } = await picks({ script: "gg_unit_hfoo_0001" });
      expect(asked).toEqual(["unit"]);
      const set = { trigger: 2, path: "0/p0", kind: "variable", value: "gg_unit_hfoo_0001" };
      expect(map.asked("setParameter")).toEqual([set]);
      expect(heading()).toBe("Kill › Unit");
    });

    it("holds the point that was clicked, as one edit", async () => {
      const { map, asked } = await picks({ x: 512, y: -64.5 }, { type: "Point", pick: "point" });
      expect(asked).toEqual(["point"]);
      expect(map.asked("setPoint")).toEqual([{ trigger: 2, path: "0/p0", x: 512, y: -64.5 }]);
    });

    it("holds what it did when the user gave up", async () => {
      const { map } = await picks(null);
      expect([...map.asked("setParameter"), ...map.asked("setPoint")]).toEqual([]);
    });
  });
});

describe("a variable", () => {
  const count = {
    id: 5,
    name: "Count",
    type: "integer",
    typeTitle: "Integer",
    isArray: false,
    size: 1,
    initial: "3",
    initialText: "3",
  };

  /** Shows its card and selects it. The core keeps what it is given. */
  async function showVariable(variable = count, more = {}) {
    let kept = variable;
    const place = { x: 0, y: 0, folded: false };
    const card = { id: 5, kind: "variable", name: variable.name, place, trigger: null, count: 0 };
    const page = await showCards({
      cards: () => answered([cardOf(2, "Start"), { ...card, variable: kept }]),
      setVariable: (given: { variable: Partial<typeof count> }) => {
        kept = { ...kept, ...given.variable };
        return answered();
      },
      ...more,
    });
    await fireEvent.click(
      screen.getByRole("button", { name: new RegExp(`^${variable.typeTitle}`) }),
    );
    await inspector().findByRole("textbox", { name: "Name" });
    const sent = () =>
      page.map.asked("setVariable").map((each) => (each as { variable: unknown }).variable);
    return { ...page, shown: inspector(), sent };
  }
  const box = (name: string) => inspector().getByRole<HTMLInputElement>("textbox", { name });
  const type = async (name: string, value: string) => {
    await fireEvent.input(box(name), { target: { value } });
    await fireEvent.blur(box(name));
  };
  const pickOption = async (list: string, name: string) => {
    await fireEvent.keyDown(inspector().getByRole("combobox", { name: list }), { key: "Enter" });
    // The shelf has options of its own.
    const option = await waitFor(() => {
      const all = [...document.querySelectorAll("[data-popup] [role=option]")];
      const found = all.find((each) => each.textContent?.trim() === name);
      expect(found).toBeDefined();
      return found as Element;
    });
    await fireEvent.pointerUp(option);
  };
  const { name, isArray, size, initial } = count;
  const integer = { name, type: "integer", isArray, size, initial };

  it("has its values, with the cursor in its name once the user asks for them on its card", async () => {
    await showVariable();
    await waitFor(() => expect(document.activeElement).toBe(box("Name")));
    expect(box("Name").value).toBe("Count");
    expect(box("Initial value").value).toBe("3");
  });

  it("sends each change at once, with those before it that the map does not have yet", async () => {
    const { sent, shown } = await showVariable();
    await fireEvent.input(box("Name"), { target: { value: "Score " } });
    fireEvent.blur(box("Name"));
    await fireEvent.click(shown.getByRole("checkbox", { name: "Array" }));
    await waitFor(() => expect(sent()).toHaveLength(2));
    expect(sent()).toEqual([
      { ...integer, name: "Score" },
      { ...integer, name: "Score", isArray: true },
    ]);
    await type("Size", "12");
    await waitFor(() => expect(sent().at(-1)).toMatchObject({ isArray: true, size: 12 }));
    await fireEvent.click(shown.getByRole("checkbox", { name: "Array" }));
    await waitFor(() => expect(sent().at(-1)).toMatchObject({ isArray: false, size: 1 }));
  });

  it("takes no size that an array cannot have", async () => {
    const { sent } = await showVariable({ ...count, isArray: true, size: 3 });
    await type("Size", "many");
    await aMoment();
    expect(sent()).toEqual([]);
    for (const [typed, size] of [
      ["2.4", 2],
      ["-5", 1],
      ["99999999999", 32767],
    ] as const) {
      await type("Size", typed);
      await waitFor(() => expect(sent().at(-1)).toMatchObject({ size }));
    }
  });

  it("keeps what was typed when the core refuses it, and says why", async () => {
    await showVariable(count, { setVariable: () => refused("nameTaken", "Score is taken.") });
    await type("Name", "Score");
    await screen.findByText("Score is taken.");
    expect(box("Name").value).toBe("Score");
  });

  it("starts with a value by its name for a type that has names, and with none for another type", async () => {
    const { sent } = await showVariable();
    await pickOption("Type", "Player");
    await waitFor(() => expect(sent()).toEqual([{ ...integer, type: "player", initial: "" }]));
    await pickOption("Initial value", "Player 2 (Blue)");
    await waitFor(() => expect(sent().at(-1)).toMatchObject({ initial: "Player01" }));
    cleanup();
    const second = await showVariable();
    await pickOption("Type", "Unit");
    await waitFor(() => expect(inspector().queryByText("Initial value")).toBeNull());
    await waitFor(() => expect(second.sent()).toHaveLength(1));
  });

  it("starts with a text of several lines", async () => {
    const text = { type: "string", typeTitle: "String", initial: "Line one\r\ntwo" };
    const { sent } = await showVariable({ ...count, ...text });
    expect(box("Initial value").value).toBe("Line one\ntwo");
    await type("Initial value", "One\ntwo");
    await waitFor(() => expect(sent()).toMatchObject([{ initial: "One\ntwo" }]));
  });

  describe("that triggers use", () => {
    const emptied = { emptiedBySetVariable: () => answered(["Start", "Old"]) };
    const dialog = async () => within(await screen.findByRole("dialog"));
    const type = () => inspector().getByRole("combobox", { name: "Type" }).textContent?.trim();

    it("asks before another type, names them, and stays as it was when the user cancels", async () => {
      const { sent, map } = await showVariable(count, emptied);
      await pickOption("Type", "Player");
      const asks = await dialog();
      asks.getByText("Change the type of Count?");
      expect(asks.getAllByRole("listitem").map((each) => each.textContent)).toEqual([
        "Start",
        "Old",
      ]);
      const variable = { ...integer, type: "player", initial: "" };
      expect(map.asked("emptiedBySetVariable")).toEqual([{ id: 5, variable }]);
      await fireEvent.click(asks.getByRole("button", { name: "Cancel" }));
      await waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
      expect([type(), sent()]).toEqual(["Integer", []]);
    });

    it("has the other type once the user says so", async () => {
      const { sent } = await showVariable(count, emptied);
      await pickOption("Type", "Player");
      await fireEvent.click((await dialog()).getByRole("button", { name: "Change" }));
      await waitFor(() => expect(sent()).toEqual([{ ...integer, type: "player", initial: "" }]));
      expect(screen.queryByRole("dialog")).toBeNull();
      await waitFor(() => expect(type()).toBe("Player"));
    });

    it("asks before it becomes an array, and lets go of the tick when the user cancels", async () => {
      const { sent } = await showVariable(count, emptied);
      const array = inspector().getByRole<HTMLInputElement>("checkbox", { name: "Array" });
      await fireEvent.click(array);
      const asks = await dialog();
      asks.getByText("Make Count an array?");
      expect(array.checked).toBe(true);
      await fireEvent.click(asks.getByRole("button", { name: "Cancel" }));
      await waitFor(() => expect(array.checked).toBe(false));
      expect(sent()).toEqual([]);
    });

    it("does not ask for its name, its size or what it starts with", async () => {
      const { sent, map } = await showVariable(count, emptied);
      await fireEvent.input(box("Name"), { target: { value: "Score" } });
      await fireEvent.blur(box("Name"));
      await fireEvent.input(box("Initial value"), { target: { value: "4" } });
      await fireEvent.blur(box("Initial value"));
      await waitFor(() => expect(sent()).toHaveLength(2));
      expect(map.asked("emptiedBySetVariable")).toEqual([]);
    });
  });

  it("keeps a change that was sent with one before it that the core refused", async () => {
    const { sent, shown } = await showVariable(
      { ...count, isArray: true, size: 3 },
      {
        setVariable: ({ variable }: { variable: { name: string } }) =>
          variable.name === "123" ? refused("badName", "Not that name.") : answered(),
      },
    );
    await fireEvent.input(box("Name"), { target: { value: "123" } });
    fireEvent.blur(box("Name"));
    fireEvent.input(box("Size"), { target: { value: "12" } });
    fireEvent.blur(box("Size"));
    const array = { ...integer, isArray: true };
    await waitFor(() =>
      expect(sent()).toEqual([
        { ...array, size: 3, name: "123" },
        { ...array, size: 12, name: "123" },
        { ...array, size: 12 },
      ]),
    );
    await shown.findByText("Not that name.");
  });

  describe("whose change waits for what triggers it would empty", () => {
    /** The core says which those are once the test has it answer. */
    async function showSlow(emptied: string[] = []) {
      const slow = answered(emptied);
      const page = await showVariable(count, { emptiedBySetVariable: () => slow });
      const { core } = page.map;
      const reply = core.reply.bind(core);
      const held: (() => void)[] = [];
      vi.spyOn(core, "reply").mockImplementation((id, answer) => {
        if (answer === slow) held.push(() => reply(id, answer));
        else reply(id, answer);
      });
      const answer = async () => {
        await waitFor(() => expect(held).not.toEqual([]));
        for (const each of held.splice(0)) each();
        await aMoment();
      };
      return { ...page, answer };
    }

    it("has the changes picked meanwhile go with it", async () => {
      const { sent, answer } = await showSlow();
      await pickOption("Type", "String");
      await type("Initial value", "3.5");
      expect(sent()).toEqual([]);
      await answer();
      await waitFor(() => expect(sent()).toEqual([{ ...integer, type: "string", initial: "3.5" }]));
    });

    it("has none once it is taken back, or another item is selected", async () => {
      const { sent, shown, answer } = await showSlow(["Start"]);
      await fireEvent.click(shown.getByRole("checkbox", { name: "Array" }));
      await fireEvent.click(shown.getByRole("checkbox", { name: "Array" }));
      await answer();
      expect(screen.queryByRole("dialog")).toBeNull();
      expect(sent()).toEqual([integer]);

      await fireEvent.click(shown.getByRole("checkbox", { name: "Array" }));
      await fireEvent.click(await rowOf("Start"));
      await answer();
      expect(screen.queryByRole("dialog")).toBeNull();
      expect(sent()).toHaveLength(1);
    });

    it("has nothing to do with the variable of another map", async () => {
      const { answer, map, shown } = await showSlow(["Start"]);
      await fireEvent.click(shown.getByRole("checkbox", { name: "Array" }));
      map.open("B");
      await aMoment();
      await fireEvent.click(await rowOf("Start"));
      await screen.findByRole("group", { name: "Start" });
      await fireEvent.click(screen.getByRole("button", { name: /^Integer/ }));
      await answer();
      expect(screen.queryByRole("dialog")).toBeNull();
      const array = inspector().getByRole<HTMLInputElement>("checkbox", { name: "Array" });
      expect(array.checked).toBe(false);
    });
  });

  it("starts with an object that is found by its name", async () => {
    useFolder();
    const kind = {
      type: "unitcode",
      typeTitle: "Unit-Type",
      initial: "hpea",
      initialText: "Peasant",
    };
    const { sent } = await showVariable(
      { ...count, ...kind },
      {
        "objects.tree": () => answered([objectOf("hfoo", "Footman"), objectOf("hpea", "Peasant")]),
      },
    );
    await inspector().findByText("Peasant");
    await click("button", "Initial value");
    const search = await screen.findByPlaceholderText(/units/i);
    await fireEvent.input(search, { target: { value: "foot" } });
    await fireEvent.click(await screen.findByRole("option", { name: /Footman/ }));
    await waitFor(() => expect(sent()).toMatchObject([{ initial: "hfoo" }]));
  });
});
