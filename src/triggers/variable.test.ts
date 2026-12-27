// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor, within } from "@testing-library/svelte";
import { afterEach, describe, expect, it, vi } from "vitest";
import { answered, refused } from "../bridge/testing.ts";
import { entryOf as objectOf } from "../lists/testing.ts";
import { useFolder } from "../settings/testing.ts";
import { aMoment, cardOf, rowOf, showCards, showPanels } from "./testing.ts";

showPanels();
afterEach(cleanup);

/** The panel with the values, under the card's button. */
const panel = () => within(screen.getByRole("dialog", { name: "Values" }));

/** What it asks before a change; null while it asks nothing. */
const question = () => document.querySelector<HTMLElement>("[role=dialog]:not([data-popup])");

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
    await within(await screen.findByRole("dialog", { name: "Values" })).findByRole("textbox", {
      name: "Name",
    });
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
    await waitFor(() => expect(panel().queryByText("Initial value")).toBeNull());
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
      await screen.findByRole("group", { name: "Start" });
      await fireEvent.click(screen.getByRole("button", { name: /^Integer/ }));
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
      initialText: "Peasant",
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
