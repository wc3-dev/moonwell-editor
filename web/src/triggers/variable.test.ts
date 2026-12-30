// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { afterEach, describe, expect, it, vi } from "vitest";
import { answered, refused } from "../bridge/testing.ts";
import { entryOf as objectOf } from "../lists/testing.ts";
import { itemOf } from "../scripts/testing.ts";
import { useFolder } from "../settings/testing.ts";
import {
  aMoment,
  cardOf,
  catalogOf,
  holdBack,
  items,
  onStage,
  rowOf,
  showPanels,
  showStart,
} from "./testing.ts";

showPanels();
afterEach(cleanup);

/** The variable's values on the stage. */
const panel = () => within(screen.getByRole("region", { name: "Variable" }));

/** What it asks before a change; null while it asks nothing. */
const question = () => document.querySelector<HTMLElement>("[role=dialog]:not([data-popup])");

describe("a variable", () => {
  const noCard = { trigger: null, count: 0 };
  const count = {
    id: 5,
    name: "Count",
    type: "integer",
    typeTitle: "Integer",
    isArray: false,
    size: 1,
    initial: "3",
    typed: "3",
  };

  /** Selects it in the tree, and waits until its values show. */
  async function selects() {
    await fireEvent.click(await rowOf("Variable_001"));
    await screen.findByRole("textbox", { name: "Name" });
  }

  /** Selects it. The core keeps what it is given. */
  async function showVariable(variable = count, more = {}) {
    let kept = variable;
    const card = { ...noCard, id: 5, kind: "variable", name: variable.name };
    const page = await showStart({
      cards: () => answered([cardOf(2, "Start"), { ...card, variable: kept }]),
      setVariable: (given: { variable: Partial<typeof count> }) => {
        const { initial = "" } = given.variable;
        kept = { ...kept, ...given.variable, typed: initial === "RealPi" ? "" : initial };
        return answered();
      },
      ...more,
    });
    await selects();
    const sent = () =>
      page.map.asked("setVariable").map((each) => (each as { variable: unknown }).variable);
    return { ...page, shown: panel(), sent };
  }
  const box = (name: string) => panel().getByRole<HTMLInputElement>("textbox", { name });
  const type = async (name: string, value: string) => {
    await fireEvent.input(box(name), { target: { value } });
    await fireEvent.blur(box(name));
  };
  const pickOption = async (list: string, name: string) => {
    await fireEvent.keyDown(panel().getByRole("combobox", { name: list }), { key: "Enter" });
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

  it("has its values on the stage, and leaves the keys to the tree", async () => {
    await showVariable();
    expect(document.activeElement).toBe(screen.getByRole("tree"));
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

  it("keeps the name typed in its heading, whatever else is changed before the map has it", async () => {
    const { map, command, shown, sent } = await showVariable();
    const release = holdBack(map);
    await fireEvent.pointerDown(await onStage("Variable_001"));
    command("rename").run();
    const heading = await waitFor(() => {
      const box = document.querySelector<HTMLInputElement>("header input");
      expect(box).not.toBeNull();
      return box as HTMLInputElement;
    });
    heading.value = " Score ";
    await fireEvent.keyDown(heading, { key: "Enter" });
    await fireEvent.click(shown.getByRole("checkbox", { name: "Array" }));
    await release();
    await waitFor(() =>
      expect(sent().at(-1)).toEqual({ ...integer, name: "Score", isArray: true }),
    );
    expect(map.asked("rename")).toEqual([]);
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

  it("says no more why a name was refused once the old one is back", async () => {
    const { map } = await showVariable(count, {
      setVariable: () => refused("nameTaken", "Score is taken."),
    });
    await type("Name", "Score");
    await screen.findByText("Score is taken.");
    await fireEvent.keyDown(box("Name"), { key: "Escape" });
    expect(box("Name").value).toBe("Count");
    expect(screen.queryByRole("alert")).toBeNull();
    // Nor in the status bar.
    await fireEvent.click(await rowOf("Start"));
    await aMoment();
    expect(map.said).toEqual([]);
  });

  it("has the status bar say why once its boxes are gone, and says it no more when it is back", async () => {
    const { map } = await showVariable(count, {
      setVariable: () => refused("nameTaken", "Score is taken."),
    });
    const said = { text: "Score is taken.", warn: true };
    await type("Name", "Score");
    await screen.findByText("Score is taken.");
    await fireEvent.click(await rowOf("Start"));
    await waitFor(() => expect(map.said).toEqual([said]));
    await selects();
    await waitFor(() => expect(box("Name").value).toBe("Count"));
    expect(screen.queryByRole("alert")).toBeNull();
    // The answer can come after they have gone.
    await fireEvent.input(box("Name"), { target: { value: "Score" } });
    await fireEvent.click(await rowOf("Start"));
    await waitFor(() => expect(map.said).toEqual([said, said]));
  });

  it("gets what is typed for it, also when another one is selected", async () => {
    const cardWith = (id: number, name: string) => {
      const variable = { ...count, id, name };
      return { ...noCard, id, kind: "variable", name, variable };
    };
    const { map } = await showStart(
      {
        cards: () =>
          answered([cardOf(2, "Start"), cardWith(5, "Variable_001"), cardWith(8, "Beta")]),
      },
      { items: [...items, itemOf(8, 1, "variable", "Beta")] },
    );
    await selects();
    const name = box("Name");
    expect(name.value).toBe("Variable_001");
    await fireEvent.input(name, { target: { value: "Gamma" } });
    await fireEvent.click(await rowOf("Beta"));
    // Chromium does this as the box is taken out of the page; jsdom does not.
    await fireEvent.blur(name);
    expect(map.asked("setVariable")).toMatchObject([{ id: 5, variable: { name: "Gamma" } }]);
    await waitFor(() => expect(box("Name").value).toBe("Beta"));
  });

  it("cannot be changed while the triggers cannot be", async () => {
    const card = { ...noCard, id: 5, kind: "variable", name: "Count", variable: count };
    await showStart(
      { cards: () => answered([cardOf(2, "Start"), card]) },
      { problem: "They are damaged." },
    );
    await selects();
    expect(box("Name").closest("fieldset")?.disabled).toBe(true);
  });

  it("shows the text that it starts with, and not its key in the strings file", async () => {
    const text = { type: "string", typeTitle: "String", initial: "TRIGSTR_001" };
    const { sent } = await showVariable({ ...count, ...text, typed: "Player 1" });
    expect(box("Initial value").value).toBe("Player 1");
    // Another change leaves the key as it is.
    await type("Name", "Greeting");
    await waitFor(() => expect(sent()).toMatchObject([{ initial: "TRIGSTR_001" }]));
    await type("Initial value", "Player 2");
    await waitFor(() => expect(sent().at(-1)).toMatchObject({ initial: "Player 2" }));
  });

  it("starts with a named value or a typed one, for a type that has both", async () => {
    const presets = [{ value: "RealPi", text: "Pi" }];
    const kind = { value: true, lines: false, object: null };
    const catalog = catalogOf();
    catalog.variableTypes.push({ key: "real", title: "Real", presets, ...kind });
    const real = { type: "real", typeTitle: "Real", initial: "RealPi" };
    const { sent } = await showVariable(
      { ...count, ...real, typed: "" },
      { catalog: () => answered(catalog) },
    );
    const initial = box("Initial value");
    expect([initial.value, initial.placeholder]).toEqual(["", "Pi"]);
    const preset = () => panel().getByRole("combobox", { name: "Preset" }).textContent?.trim();
    expect(preset()).toBe("Pi");
    await type("Initial value", "2.5");
    await waitFor(() => expect(sent()).toMatchObject([{ initial: "2.5" }]));
    expect([box("Initial value").value, preset()]).toEqual(["2.5", ""]);
    await pickOption("Preset", "Pi");
    await waitFor(() => expect([box("Initial value").value, preset()]).toEqual(["", "Pi"]));
    await waitFor(() => expect(sent().at(-1)).toMatchObject({ initial: "RealPi" }));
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
    await waitFor(() => expect(panel().queryByText("Initial value")).toBeNull());
    await waitFor(() => expect(second.sent()).toHaveLength(1));
  });

  it("starts with a text of several lines", async () => {
    const text = { type: "string", typeTitle: "String", initial: "Line one\r\ntwo" };
    const typed = text.initial;
    const { sent } = await showVariable({ ...count, ...text, typed });
    expect(box("Initial value").value).toBe("Line one\ntwo");
    await type("Initial value", "One\ntwo");
    await waitFor(() => expect(sent()).toMatchObject([{ initial: "One\ntwo" }]));
  });

  describe("that triggers use", () => {
    const emptied = { emptiedBySetVariable: () => answered(["Start", "Old"]) };
    const dialog = async () => {
      await waitFor(() => expect(question()).not.toBeNull());
      return within(question() as HTMLElement);
    };
    const type = () => panel().getByRole("combobox", { name: "Type" }).textContent?.trim();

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
      await waitFor(() => expect(question()).toBeNull());
      expect([type(), sent()]).toEqual(["Integer", []]);
    });

    it("asks also right after a change that is refused", async () => {
      type Given = { variable: { name: string } };
      const taken = ({ variable }: Given) => variable.name === "Score";
      const no = () => refused("nameTaken", "Score is taken.");
      const { sent } = await showVariable(count, {
        setVariable: (given: Given) => (taken(given) ? no() : answered()),
        emptiedBySetVariable: (given: Given) => (taken(given) ? no() : answered(["Start"])),
      });
      await fireEvent.input(box("Name"), { target: { value: "Score" } });
      fireEvent.blur(box("Name"));
      fireEvent.click(panel().getByRole("checkbox", { name: "Array" }));
      await dialog();
      expect(sent()).toHaveLength(1);
    });

    it("has the other type once the user says so", async () => {
      const { sent } = await showVariable(count, emptied);
      await pickOption("Type", "Player");
      await fireEvent.click((await dialog()).getByRole("button", { name: "Change" }));
      await waitFor(() => expect(sent()).toEqual([{ ...integer, type: "player", initial: "" }]));
      expect(question()).toBeNull();
      await waitFor(() => expect(type()).toBe("Player"));
    });

    it("asks before it becomes an array, and lets go of the tick when the user cancels", async () => {
      const { sent } = await showVariable(count, emptied);
      const array = panel().getByRole<HTMLInputElement>("checkbox", { name: "Array" });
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
      expect(question()).toBeNull();
      expect(sent()).toEqual([integer]);

      await fireEvent.click(shown.getByRole("checkbox", { name: "Array" }));
      await fireEvent.click(await rowOf("Start"));
      await answer();
      expect(question()).toBeNull();
      expect(sent()).toHaveLength(1);
    });

    it("has nothing to do with the variable of another map", async () => {
      const { answer, map, shown } = await showSlow(["Start"]);
      await fireEvent.click(shown.getByRole("checkbox", { name: "Array" }));
      map.open("B");
      await aMoment();
      await fireEvent.click(await rowOf("Start"));
      await onStage("Start");
      await selects();
      await answer();
      expect(question()).toBeNull();
      const array = panel().getByRole<HTMLInputElement>("checkbox", { name: "Array" });
      expect(array.checked).toBe(false);
    });
  });

  it("starts with an object that is found by its name", async () => {
    useFolder();
    const kind = {
      type: "unitcode",
      typeTitle: "Unit-Type",
      initial: "hpea",
      typed: "hpea",
    };
    const { sent } = await showVariable(
      { ...count, ...kind },
      {
        "objects.tree": () => answered([objectOf("hfoo", "Footman"), objectOf("hpea", "Peasant")]),
      },
    );
    await panel().findByText("Peasant");
    await fireEvent.click(panel().getByRole("button", { name: "Initial value" }));
    const search = await screen.findByPlaceholderText(/units/i);
    await fireEvent.input(search, { target: { value: "foot" } });
    await fireEvent.click(await screen.findByRole("option", { name: /Footman/ }));
    await waitFor(() => expect(sent()).toMatchObject([{ initial: "hfoo" }]));
  });
});
