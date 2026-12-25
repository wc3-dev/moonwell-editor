// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { afterEach, describe, expect, it } from "vitest";
import type { Kind, ParameterChoices } from "../bridge/index.ts";
import { answered, refused } from "../bridge/testing.ts";
import { entryOf as objectOf } from "../lists/testing.ts";
import { useFolder } from "../settings/testing.ts";
import {
  aMoment,
  cardOf,
  catalogOf,
  entryOf,
  functionOf,
  parameterOf,
  pickFromMenu,
  showCards,
} from "./testing.ts";

afterEach(cleanup);

const dialog = async () => within(await screen.findByRole("dialog"));
const noDialog = () => waitFor(() => expect(screen.queryByRole("dialog")).toBeNull());
const option = (name: string | RegExp) => screen.findByRole("option", { name });
const chosen = () => screen.getByRole("option", { selected: true }).textContent?.trim();
const click = async (role: string, name: string | RegExp) =>
  fireEvent.click(await screen.findByRole(role, { name }));

describe("the dialog for a function", () => {
  const catalog = catalogOf(
    entryOf("KillUnit", {
      title: "Unit - Kill",
      sentence: [
        { text: "Kill ", argument: null },
        { text: "Unit", argument: 0 },
      ],
      hint: "It dies.",
    }),
    entryOf("CreateUnits", { title: "Unit - Create Units" }),
    entryOf("DoNothing", { title: "Do Nothing", category: "TC_NOTHING" }),
    entryOf("MapStart", { title: "Map - Start", kind: "event" }),
  );
  const answers = { catalog: () => answered(catalog) };
  const listed = () =>
    screen
      .getAllByRole("option")
      .filter((each) => each.closest('[role="listbox"]')?.closest('[role="dialog"]'))
      .map((each) => each.textContent?.trim());
  const add = () =>
    fireEvent.click(screen.getAllByRole("button", { name: "New Action" })[0] as Element);

  it("lists those of the kind by their titles, with the first chosen", async () => {
    await showCards(answers);
    await add();
    await dialog();
    expect(listed()).toEqual(["Do Nothing", "Unit - Create Units", "Unit - Kill"]);
    expect(chosen()).toBe("Do Nothing");
  });

  it("finds by the words typed, and says the sentence and the hint of the one chosen", async () => {
    await showCards(answers);
    await add();
    const text = (await dialog()).getByRole("textbox", { name: "Filter functions" });
    expect(document.activeElement).toBe(text);
    await fireEvent.input(text, { target: { value: "kill uni" } });
    expect(listed()).toEqual(["Unit - Kill"]);
    screen.getByText("Kill [Unit]");
    screen.getByText("It dies.");
    await fireEvent.input(text, { target: { value: "nobody" } });
    screen.getByText("No function matches.");
    await fireEvent.keyDown(text, { key: "Enter" });
    await dialog();
  });

  it("adds the one chosen last in the list, by the arrow keys and Enter", async () => {
    const { map } = await showCards(answers);
    await add();
    const text = (await dialog()).getByRole("textbox", { name: "Filter functions" });
    for (const key of ["ArrowUp", "ArrowDown", "ArrowDown", "ArrowDown"]) {
      await fireEvent.keyDown(text, { key });
    }
    expect(chosen()).toBe("Unit - Kill");
    await fireEvent.keyDown(text, { key: "Enter" });
    await noDialog();
    await waitFor(() =>
      expect(map.asked("addFunction")).toEqual([
        { trigger: 2, kind: "action", place: {}, name: "KillUnit" },
      ]),
    );
  });

  it("adds one for an Enter that is held", async () => {
    const { map } = await showCards(answers);
    await add();
    const text = (await dialog()).getByRole("textbox", { name: "Filter functions" });
    await fireEvent.keyDown(text, { key: "Enter", repeat: true });
    await dialog();
    await fireEvent.keyDown(text, { key: "Enter" });
    await noDialog();
    // The focus is on the button again, which the key would press: jsdom does not.
    const plus = screen.getAllByRole("button", { name: "New Action" })[0] as Element;
    expect(await fireEvent.keyDown(plus, { key: "Enter", repeat: true })).toBe(false);
    expect(await fireEvent.keyDown(plus, { key: "Enter" })).toBe(true);
    expect(map.asked("addFunction")).toHaveLength(1);
  });

  it("leaves the cursor in the box when one is clicked, whose keys go on from it", async () => {
    await showCards(answers);
    await add();
    await dialog();
    // The browser moves the focus after the press, unless that is prevented.
    expect(await fireEvent.pointerDown(await option("Unit - Kill"))).toBe(false);
  });

  it("adds one with the button, or with a double click, and none when it is cancelled", async () => {
    const { map } = await showCards(answers);
    await add();
    await fireEvent.click(await option("Unit - Create Units"));
    await click("button", "Add");
    await noDialog();
    await add();
    await fireEvent.dblClick(await option("Do Nothing"));
    await noDialog();
    await add();
    await click("button", "Cancel");
    await noDialog();
    const names = map.asked("addFunction").map((args) => (args as { name: string }).name);
    expect(names).toEqual(["CreateUnits", "DoNothing"]);
  });

  it("starts on the one that is changed", async () => {
    const card = cardOf(2, "Start", { actions: [functionOf("0", "Kill", { name: "KillUnit" })] });
    const { map } = await showCards({ ...answers, cards: () => answered([card]) });
    await fireEvent.contextMenu(screen.getByRole("group", { name: "Kill" }));
    await pickFromMenu("Change function…");
    await dialog();
    expect(chosen()).toBe("Unit - Kill");
    await fireEvent.click(await option("Unit - Create Units"));
    await click("button", "Change");
    await waitFor(() =>
      expect(map.asked("changeFunction")).toEqual([{ trigger: 2, path: "0", name: "CreateUnits" }]),
    );
  });

  it("is of the open map: another has none", async () => {
    const { map } = await showCards(answers);
    await add();
    await dialog();
    map.open("B");
    await noDialog();
  });
});

describe("the dialog for a parameter", () => {
  const choices: ParameterChoices = {
    type: "Unit",
    presets: [],
    variables: [{ value: "gg_unit_hfoo_0001", text: "Footman 0001 <gen>" }],
    functions: [
      { value: "GetTriggerUnit", text: "Event Response - Triggering Unit" },
      { value: "UnitOf", text: "Unit - Unit of Type" },
    ],
    value: false,
    object: null,
    pick: "unit",
  };
  const nothing = parameterOf("0/p0");
  const kill = (parameter = nothing) =>
    cardOf(2, "Start", { actions: [functionOf("0", "Kill", { parameters: [parameter] })] });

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
    await fireEvent.click(screen.getByRole("button", { name: parameter.text }));
    const shown = await dialog();
    await waitFor(() => expect(page.map.asked("choices")).toHaveLength(1));
    await aMoment();
    return { ...page, shown, becomes };
  }

  it("has the ways there are to fill it, and starts on the first", async () => {
    const { shown, map } = await showParameter();
    expect(map.asked("choices")).toEqual([{ trigger: 2, path: "0/p0" }]);
    const ways = within(shown.getByRole("group", { name: "Unit" })).getAllByRole("button");
    expect(ways.map((each) => each.textContent?.trim())).toEqual(["Variable", "Function"]);
    expect(ways[0]?.getAttribute("aria-pressed")).toBe("true");
    shown.getByText("No value");
    await option("Footman 0001 <gen>");
    // The dialog waits for what it can be set to, so the cursor is in its box.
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
    await dialog();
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
    await fireEvent.change(box);
    await fireEvent.input(box, { target: { value: "soon" } });
    await fireEvent.change(box);
    await screen.findByText("Not a number.");
    await fireEvent.input(box, { target: { value: "3" } });
    await fireEvent.change(box);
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
    await fireEvent.change(box);
    await screen.findByText("Not a number.");
    await fireEvent.input(box, { target: { value: "2" } });
    await fireEvent.change(box);
    await waitFor(() => expect(screen.queryByRole("alert")).toBeNull());
    expect(map.asked("setParameter")).toHaveLength(1);
  });

  it("goes to the function that a typed name became", async () => {
    const { shown, becomes } = await showParameter(nothing, { value: true, pick: null });
    await click("button", "Value");
    const order = functionOf("0/p0", "Order(smart)", { kind: "call" });
    const more = { kind: "function", value: "String2OrderIdBJ" } as const;
    becomes(parameterOf("0/p0", { ...more, text: "Order(smart)", function: order }));
    const box = shown.getByRole("textbox", { name: "Value" });
    await fireEvent.input(box, { target: { value: "smart" } });
    await fireEvent.change(box);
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

  it("opens the parameters of the function it holds on top, and Close goes back", async () => {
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
    await screen.findByRole("dialog", { name: /^Player/ });
    expect(map.asked("choices").at(-1)).toEqual({ trigger: 2, path: "0/p0/p0" });
    await click("button", "Close");
    await screen.findByRole("dialog", { name: /^Unit/ });
    await click("button", "Close");
    await noDialog();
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
    await screen.findByRole("dialog", { name: /^Player/ });
    becomes();
    map.change();
    await screen.findByRole("dialog", { name: /^Unit/ });
  });

  it("has an array's index as a link", async () => {
    const index = parameterOf("0/p0/i", { name: "", text: "3", kind: "value", typed: "3" });
    const more = { text: "Heroes[3]", kind: "variable", value: "Heroes", index } as const;
    const { shown } = await showParameter(parameterOf("0/p0", more), { value: true });
    await fireEvent.click(shown.getByRole("button", { name: "3" }));
    await screen.findByRole("dialog", { name: /^Index/ });
    expect(screen.getByRole<HTMLInputElement>("textbox", { name: "Value" }).value).toBe("3");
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
      await fireEvent.click(await screen.findByRole("button", { name: "Unit" }));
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
      await dialog();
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

describe("the dialog for a variable", () => {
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

  async function showVariable(variable = count, more = {}) {
    const place = { x: 0, y: 0, folded: false };
    const card = { id: 5, kind: "variable", name: variable.name, place, trigger: null, count: 0 };
    const page = await showCards({
      cards: () => answered([cardOf(2, "Start"), { ...card, variable }]),
      ...more,
    });
    await click("button", new RegExp(`^${variable.typeTitle}`));
    return { ...page, shown: await dialog() };
  }
  const save = () => click("button", "Save");
  const pickOption = async (list: string, name: string) => {
    await fireEvent.keyDown(screen.getByRole("combobox", { name: list }), { key: "Enter" });
    await fireEvent.pointerUp(await option(name));
  };

  it("sends its fields when they are saved, and then closes", async () => {
    const { map, shown } = await showVariable();
    await fireEvent.input(shown.getByRole("textbox", { name: "Name" }), {
      target: { value: "Score " },
    });
    await fireEvent.click(shown.getByRole("checkbox", { name: "Array" }));
    await fireEvent.input(shown.getByRole("spinbutton", { name: "Size" }), {
      target: { value: "12" },
    });
    await save();
    await noDialog();
    const variable = { name: "Score", type: "integer", isArray: true, size: 12, initial: "3" };
    expect(map.asked("setVariable")).toEqual([{ id: 5, variable }]);
  });

  it("is saved by Enter in any of its boxes", async () => {
    await showVariable();
    // The browser presses the button of the form. jsdom does not.
    const { type, form } = screen.getByRole<HTMLButtonElement>("button", { name: "Save" });
    expect(type).toBe("submit");
    expect(form?.contains(screen.getByRole("textbox", { name: "Name" }))).toBe(true);
  });

  it("takes no size that an array cannot have", async () => {
    const { map, shown } = await showVariable({ ...count, isArray: true, size: 3 });
    const size = shown.getByRole("spinbutton", { name: "Size" });
    for (const value of ["2.5", "-5", "32768", "99999999999", ""]) {
      await fireEvent.input(size, { target: { value } });
      await save();
      await aMoment();
      await dialog();
    }
    expect(map.asked("setVariable")).toEqual([]);
    await fireEvent.input(size, { target: { value: "32767" } });
    await save();
    await noDialog();
    expect(map.asked("setVariable")).toMatchObject([{ variable: { size: 32767 } }]);
  });

  it("sends no size that was typed for one that is no array any more", async () => {
    const { map, shown } = await showVariable({ ...count, isArray: true, size: 3 });
    await fireEvent.input(shown.getByRole("spinbutton", { name: "Size" }), {
      target: { value: "2.5" },
    });
    await fireEvent.click(shown.getByRole("checkbox", { name: "Array" }));
    await save();
    await noDialog();
    expect(map.asked("setVariable")).toMatchObject([{ variable: { isArray: false, size: 1 } }]);
  });

  it("stays with what was typed when the core refuses it, and says why", async () => {
    const { shown } = await showVariable(count, {
      setVariable: () => refused("nameTaken", "Score is taken."),
    });
    await fireEvent.input(shown.getByRole("textbox", { name: "Name" }), {
      target: { value: "Score" },
    });
    await save();
    await screen.findByText("Score is taken.");
    expect(shown.getByRole<HTMLInputElement>("textbox", { name: "Name" }).value).toBe("Score");
  });

  it("starts with a value by its name for a type that has names, and with none for another type", async () => {
    const { map } = await showVariable();
    await pickOption("Type", "Player");
    await pickOption("Initial value", "Player 2 (Blue)");
    await save();
    const variable = { ...{ name: "Count", isArray: false, size: 1 }, type: "player" };
    await waitFor(() =>
      expect(map.asked("setVariable")).toEqual([
        { id: 5, variable: { ...variable, initial: "Player01" } },
      ]),
    );
    cleanup();
    await showVariable();
    await pickOption("Type", "Unit");
    expect(screen.queryByText("Initial value")).toBeNull();
  });

  it("starts with an object that is found by its name", async () => {
    useFolder();
    const kind = {
      type: "unitcode",
      typeTitle: "Unit-Type",
      initial: "hpea",
      initialText: "Peasant",
    };
    const { map } = await showVariable(
      { ...count, ...kind },
      {
        "objects.tree": () => answered([objectOf("hfoo", "Footman"), objectOf("hpea", "Peasant")]),
      },
    );
    await screen.findByText("Peasant");
    await click("button", "Initial value");
    const search = await screen.findByPlaceholderText(/units/i);
    await fireEvent.input(search, { target: { value: "foot" } });
    await fireEvent.click(await option(/Footman/));
    await save();
    await waitFor(() => expect(map.asked("setVariable")).toHaveLength(1));
    expect(map.asked("setVariable")[0]).toMatchObject({ variable: { initial: "hfoo" } });
  });
});
