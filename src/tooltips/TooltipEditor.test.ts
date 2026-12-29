// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen, waitFor, within } from "@testing-library/svelte";
import { tick } from "svelte";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { connect, type FieldView, type NewValue, type ObjectView } from "../bridge/index.ts";
import { answered, FakeCore } from "../bridge/testing.ts";
import { fieldOf, unitOf } from "../fields/testing.ts";
import { useFolder } from "../settings/testing.ts";
import TooltipEditor from "./TooltipEditor.svelte";
import { layOutText, paste, selectAll } from "./testing.ts";

const set = vi.fn<(values: NewValue[]) => Promise<string | null>>();
const onclose = vi.fn();

const text = (id: string, label: string, value: string, more: Partial<FieldView> = {}) =>
  fieldOf({ id, label, type: "string", value, ...more });
const footman = (...more: FieldView[]) =>
  unitOf([
    text("utip", "Tooltip", "Train Footman"),
    text("utub", "Extended Tooltip", "Lives <hfoo,realhp>."),
    text("uhot", "Hotkey", "F"),
    fieldOf({ id: "uhpm", value: "420" }),
    ...more,
  ]);

function show(
  object: ObjectView,
  abilityOf: (id: string) => ObjectView | null = () => null,
  level = 1,
) {
  return render(TooltipEditor, { object, level, abilityOf, set, onclose });
}
const box = (name: string) => screen.getByRole("textbox", { name });
const button = (name: RegExp) => screen.getByRole("button", { name });
const close = () => fireEvent.click(button(/^Close/));
async function write(name: string, markup: string): Promise<void> {
  await selectAll(box(name));
  await paste(box(name), markup);
}

beforeEach(() => {
  layOutText();
  useFolder();
  connect(new FakeCore(() => answered()));
  set.mockReset();
  set.mockResolvedValue(null);
  onclose.mockClear();
});
afterEach(cleanup);

describe("the tooltip editor", () => {
  it("shows the texts as the game does, with the key it is edited in its field", () => {
    show(footman());
    expect(box("Tooltip").textContent).toBe("Train Footman");
    expect(box("Extended Tooltip").textContent).toBe("Lives Hit Points = 420.");
    expect(screen.getByRole("dialog").textContent).toMatch(/\(\s*F\s*\)/);
    expect([box("Tooltip"), box("Extended Tooltip")].map((each) => each.ariaMultiLine)).toEqual([
      "false",
      "true",
    ]);
  });

  it("sends what is typed when it closes, and has no other buttons for that", async () => {
    show(footman());
    await write("Tooltip", "Hire |cffffcc00F|rootman");
    expect(screen.queryByRole("button", { name: /Save|Cancel/ })).toBeNull();
    await close();
    await waitFor(() => expect(onclose).toHaveBeenCalledOnce());
    expect(set.mock.calls).toEqual([
      [[{ field: "utip", level: 0, value: "Hire |cffffcc00F|rootman" }]],
    ]);
  });

  it("says why a text was refused, and stays open once", async () => {
    set.mockResolvedValue("Too long");
    show(footman());
    await write("Tooltip", "New");
    await close();
    expect((await screen.findByRole("alert")).textContent).toBe("Too long");
    expect(onclose).not.toHaveBeenCalled();
    expect(box("Tooltip").textContent).toBe("New");
    await close();
    await waitFor(() => expect(onclose).toHaveBeenCalledOnce());
  });

  it("names the field of the text under the mouse, or of the one with the cursor, and its length", async () => {
    show(footman(text("ides", "Description", "")));
    const named = (id: string) => screen.queryByText(id)?.parentElement?.textContent;
    await fireEvent.focusIn(box("Tooltip"));
    expect(named("utip")).toMatch(/Tooltip · utip/);
    await fireEvent.mouseEnter(box("Extended Tooltip").closest("[role=group]") as Element);
    expect([named("utip"), named("utub") !== undefined]).toEqual([undefined, true]);
    cleanup();
    show(unitOf([text("utip", "Tooltip", "12345", { maxLength: 5 })]));
    await fireEvent.focusIn(box("Tooltip"));
    expect(named("utip")).toContain("5 / 5");
  });

  it("colours what is selected in the text the cursor was in last", async () => {
    show(footman());
    await selectAll(box("Tooltip"));
    await fireEvent.click(button(/^Gold/));
    await close();
    await waitFor(() => expect(set).toHaveBeenCalled());
    expect(set.mock.lastCall?.[0]).toEqual([
      { field: "utip", level: 0, value: "|cffffcc00Train Footman|r" },
    ]);
  });
});

describe("an ability", () => {
  const each = (id: string, label: string, ...values: string[]) =>
    values.map((value, at) => text(id, label, value, { level: at + 1 }));
  const holyLight = unitOf(
    [
      ...each("atp1", "Tooltip", "Level 1", "Level 2"),
      ...each("aub1", "Extended Tooltip", "Heals.", "Heals more."),
      ...each("acdn", "Cooldown", "5.5", "4"),
      text("aher", "Hero Ability", "1"),
      text("aret", "Tooltip - Learn", "Learn it"),
      text("arut", "Extended Tooltip - Learn", "It heals."),
    ],
    { kind: "ability", id: "AHhb", levels: 2 },
  );

  it("shows the numbers of the one it is made from where its text names that", async () => {
    const heals = (id: string, value: string, more: Partial<ObjectView> = {}) =>
      unitOf(
        [
          text("aub1", "Extended Tooltip", "Heals <AHhb,DataA1>, <A000,DataA1>.", { level: 1 }),
          fieldOf({ id: "Hhb1", label: "Healed", data: 1, level: 1, value }),
        ],
        { kind: "ability", id, name: "Holy Light", levels: 1, ...more },
      );
    const custom = heals("A000", "999", { baseId: "AHhb" });
    show(custom, (id) => (id === "AHhb" ? heals("AHhb", "200") : null));
    expect(box("Extended Tooltip").textContent).toBe(
      "Heals Holy Light: Healed 1 = 200, Healed 1 = 999.",
    );
  });

  it("is edited a level at a time, with its text for learning it", async () => {
    show(holyLight);
    expect(screen.getByText("Learn")).toBeTruthy();
    expect(box("Tooltip - Learn").textContent).toBe("Learn it");
    await write("Tooltip", "One");
    await fireEvent.click(button(/^Next level/));
    expect(box("Tooltip").textContent).toBe("Level 2");
    await write("Tooltip", "Two");
    await fireEvent.click(button(/^Previous level/));
    expect(box("Tooltip").textContent).toBe("One");
    await close();
    await waitFor(() => expect(onclose).toHaveBeenCalled());
    expect(set.mock.calls.flat(2)).toEqual([
      { field: "atp1", level: 1, value: "One" },
      { field: "atp1", level: 2, value: "Two" },
    ]);
  });

  it("opens at the level that shows beside the fields, or at its last", async () => {
    show(holyLight, undefined, 2);
    expect(box("Tooltip").textContent).toBe("Level 2");
    cleanup();
    show(holyLight, undefined, 7);
    expect(box("Tooltip").textContent).toBe("Level 2");
    await fireEvent.click(button(/^Previous level/));
    expect(box("Tooltip").textContent).toBe("Level 1");
  });

  it("keeps the texts it has when it is turned off while they are empty", async () => {
    const autocast = (off: string) =>
      unitOf([text("atp1", "Tooltip", "Heal"), text("aut1", "Tooltip - Turn Off", off)], {
        kind: "ability",
        id: "Ahea",
      });
    const { rerender } = show(autocast("Stop"));
    // The core has the empty text before the next one is typed.
    await rerender({ object: autocast("") });
    expect(box("Tooltip - Turn Off").textContent).toBe("");
    cleanup();
    show(autocast(""));
    expect(screen.queryByRole("textbox", { name: "Tooltip - Turn Off" })).toBeNull();
  });

  it("has its values to put in, at the level that shows and as the game rounds them", async () => {
    show(holyLight);
    await selectAll(box("Extended Tooltip"));
    await fireEvent.click(button(/^Insert value/));
    const panel = within(await screen.findByRole("dialog", { name: "Insert value" }));
    const cooldown = () => panel.getByRole("button", { name: /^Cooldown/, hidden: true });
    expect(cooldown().textContent).toMatch(/<AHhb,Cool1,\.>\s*5\.5/);
    const asItIs = panel.getByRole("radio", { name: "As it is", hidden: true });
    asItIs.focus();
    await fireEvent.keyDown(asItIs, { key: "ArrowLeft" });
    await waitFor(() => expect(cooldown().textContent).toMatch(/<AHhb,Cool1,%>\s*550/));
    await fireEvent.click(cooldown());
    await waitFor(() => expect(set).toHaveBeenCalled());
    expect(set.mock.lastCall?.[0]).toEqual([{ field: "aub1", level: 1, value: "<AHhb,Cool1,%>" }]);
  });

  it("has them put in the long text before the cursor was in any, and at the level gone to", async () => {
    show(holyLight);
    const insert = async () => {
      await fireEvent.click(button(/^Insert value/));
      const panel = within(await screen.findByRole("dialog", { name: "Insert value" }));
      await fireEvent.click(panel.getByRole("button", { name: /^Cooldown/, hidden: true }));
    };
    const chips = (name: string) =>
      [...box(name).querySelectorAll<HTMLElement>("[data-code]")].map(
        ({ dataset }) => dataset.code,
      );
    await insert();
    expect(chips("Extended Tooltip").at(-1)).toMatch(/^<AHhb,Cool1/);
    await fireEvent.focus(box("Tooltip"));
    await fireEvent.click(button(/^Next level/));
    await insert();
    expect(chips("Tooltip")).toEqual([expect.stringMatching(/^<AHhb,Cool2/)]);
  });
});

describe("a value of an ability the unit has", () => {
  const abilities = fieldOf({
    id: "uabi",
    label: "Abilities",
    type: "objectList",
    listOf: "ability",
    value: "AHbz",
  });
  const blizzard = unitOf([fieldOf({ id: "acdn", level: 1, value: "6" })], {
    kind: "ability",
    id: "AHbz",
    name: "Blizzard",
    levels: 1,
  });
  const object = footman(abilities);
  const casts = {
    ...object,
    fields: object.fields.map((field) =>
      field.id === "utub" ? { ...field, value: "Casts <AHbz,Cool1>" } : field,
    ),
  };

  it("says whose it is once the ability is there, in the same text", async () => {
    const { rerender } = show(casts);
    const typedIn = box("Extended Tooltip");
    typedIn.focus();
    expect(typedIn.textContent).toBe("Casts AHbz: Cool 1");
    await rerender({ abilityOf: () => blizzard });
    expect(typedIn.textContent).toBe("Casts Blizzard: Cooldown 1 = 6");
    expect([box("Extended Tooltip"), document.activeElement]).toEqual([typedIn, typedIn]);
  });

  it("is in the list of a /, after the unit's own", async () => {
    show(casts, () => blizzard);
    await write("Tooltip", "/");
    await waitFor(() =>
      expect(screen.getAllByRole("option").map(({ title }) => title)).toEqual([
        "Hit Points",
        "Blizzard: Cooldown",
      ]),
    );
    expect(screen.getAllByRole("option")[1]?.textContent).toContain("Blizzard: Cooldown");
  });
});

describe("a buff", () => {
  const curse = (value: string, baseId: string | null) =>
    unitOf(
      [
        text("ftip", "Tooltip", "Curse"),
        text("fube", "Extended Tooltip", value, { base: "Slow, and weak" }),
      ],
      { kind: "buff", id: "B000", baseId },
    );
  const warned = () => screen.queryByText(/only up to its first comma/) !== null;

  it("says when the game cuts its text at a comma, and swaps the commas for a sign that shows as one", async () => {
    show(curse("Slow, weak, old", "Bcrs"));
    expect([warned(), screen.queryByRole("button", { name: "Insert value" })]).toEqual([
      true,
      null,
    ]);
    await fireEvent.click(button(/^Use ‚ instead/));
    await tick();
    expect([warned(), box("Extended Tooltip").textContent]).toEqual([false, "Slow‚ weak‚ old"]);
    await close();
    await waitFor(() => expect(set).toHaveBeenCalled());
    expect(set.mock.lastCall?.[0]).toEqual([{ field: "fube", level: 0, value: "Slow‚ weak‚ old" }]);
  });

  it("says nothing of the game's own text, which it shows whole", () => {
    show(curse("Slow, and weak", null));
    expect(warned()).toBe(false);
  });
});
