// @vitest-environment jsdom
import { cleanup, fireEvent, screen, waitFor } from "@testing-library/svelte";
import { afterEach, describe, expect, it } from "vitest";
import type { GivenValue, ParameterChoices } from "../bridge/index.ts";
import { answered } from "../bridge/testing.ts";
import type { MapBeside, Pointed } from "../controls/index.ts";
import type { Answers } from "../scripts/testing.ts";
import {
  aMoment,
  cardOf,
  choicesOf,
  functionOf,
  parameterOf,
  rowOf,
  showCards,
  showPanels,
} from "./testing.ts";

showPanels();
afterEach(cleanup);

const footman: Pointed = {
  what: "unit",
  script: "gg_unit_hfoo_0001",
  name: "Footman 0001",
  typeId: "hfoo",
  x: 10,
  y: 20,
};
const ground: Pointed = { what: "point", script: "", name: "", typeId: "", x: 64, y: -32 };
const variable: GivenValue = { kind: "variable", value: "", inside: null };
const owner: GivenValue = { kind: "function", value: "GetOwningPlayer", inside: [variable] };

const map = () => screen.queryByRole("region", { name: "Map" });
const box = () => screen.queryByRole<HTMLInputElement>("combobox");

/** The first trigger opened, with an action that has a value; that value is open once `ask` is called. */
async function showOpened(clicks: ParameterChoices["clicks"] = [], answers: Answers = {}) {
  const held = parameterOf("0/p0", {
    kind: "variable",
    value: "gg_unit_hkni_0002",
    text: "Knight",
  });
  const kill = functionOf("0", "Kill", { parameters: [held] });
  const page = await showCards({
    cards: () => answered([cardOf(2, "Start", { actions: [kill] })]),
    choices: () => answered(choicesOf({ clicks })),
    meanings: () => answered([]),
    ...answers,
  });
  await fireEvent.dblClick(await rowOf("Start"));
  await screen.findByRole("heading", { name: "Start" });
  const ask = async () => {
    await fireEvent.click(screen.getByRole("button", { name: "Knight" }));
    await waitFor(() => expect(box()).not.toBeNull());
    await aMoment();
  };
  const beside = () => page.map.beside as MapBeside;
  return { ...page, ask, beside, kill };
}

describe("the map beside a trigger", () => {
  it("is there only while the open value can be pointed at", async () => {
    const { ask } = await showOpened([{ what: "unit", value: variable, text: "{name}" }]);
    expect(map()).toBeNull();
    await ask();
    expect(map()).not.toBeNull();
    await fireEvent.keyDown(box() as Element, { key: "Escape" });
    await waitFor(() => expect(map()).toBeNull());
  });

  it("does not come for a value that it has nothing for", async () => {
    const { ask } = await showOpened();
    await ask();
    expect(map()).toBeNull();
  });

  it("stays once the user says so, and shows what the line in hand names", async () => {
    const { command, beside } = await showOpened();
    command("triggersMap").run();
    await waitFor(() => expect(map()).not.toBeNull());
    expect(beside().names).toEqual([]);
    await fireEvent.keyDown(screen.getByRole("group", { name: "Lines" }), { key: "ArrowDown" });
    expect(beside().names).toEqual(["gg_unit_hkni_0002"]);
    command("triggersMap").run();
    await waitFor(() => expect(map()).toBeNull());
  });

  it("gives the open value what is clicked, made into what it takes", async () => {
    const clicks = [{ what: "unit", value: owner, text: "Owner of {name}" }] as const;
    const page = await showOpened([...clicks]);
    await page.ask();
    const beside = page.beside();
    expect([beside.takes, beside.asks]).toEqual([["unit"], true]);
    expect(beside.saysOf(footman)).toBe("Owner of Footman 0001");
    beside.over(footman);
    await waitFor(() => expect(box()?.placeholder).toBe("Owner of Footman 0001"));
    beside.pick(footman);
    const inside = [{ ...variable, value: "gg_unit_hfoo_0001" }];
    const set = { trigger: 2, path: "0/p0", holder: page.kill.id, ...owner, inside };
    await waitFor(() => expect(page.map.asked("setParameter")).toEqual([set]));
    await waitFor(() => expect(box()).toBeNull());
  });

  it("gives it the type of what is clicked, or a point of the ground", async () => {
    const page = await showOpened([
      { what: "unit", value: { ...variable, kind: "value" }, text: "{name}" },
      { what: "point", value: null, text: "" },
    ]);
    await page.ask();
    page.beside().pick(footman);
    await waitFor(() =>
      expect(page.map.asked("setParameter")).toMatchObject([{ kind: "value", value: "hfoo" }]),
    );
    await waitFor(() => expect(box()).toBeNull());
    await page.ask();
    expect(page.beside().saysOf(ground)).toBe("Point (64, -32)");
    page.beside().pick(ground);
    const point = { trigger: 2, path: "0/p0", holder: page.kill.id, x: 64, y: -32 };
    await waitFor(() => expect(page.map.asked("setPoint")).toEqual([point]));
  });

  it("gives it to the function that it was opened in, though an undo moved that meanwhile", async () => {
    const held = { kind: "variable", value: "gg_unit_hkni_0002", text: "Knight" } as const;
    // The core names a function by its number.
    const kill = functionOf("#90", "Kill", { id: 90, parameters: [parameterOf("#90/p0", held)] });
    const other = { ...held, text: "Rifleman" };
    const hide = functionOf("#91", "Hide", { id: 91, parameters: [parameterOf("#91/p0", other)] });
    let actions = [kill, hide];
    const page = await showOpened([{ what: "unit", value: variable, text: "{name}" }], {
      cards: () => answered([cardOf(2, "Start", { actions })]),
    });
    await page.ask();
    actions = [hide, kill];
    page.map.change();
    await aMoment();
    page.beside().pick(footman);
    const set = { path: "#90/p0", holder: 90, value: footman.script };
    await waitFor(() => expect(page.map.asked("setParameter")).toMatchObject([set]));
  });

  it("begins an action with what is clicked while nothing is open, and puts more names in it", async () => {
    const { map, beside } = await showOpened();
    expect(beside().saysOf(footman)).toBe("New action with Footman 0001");
    beside().pick(footman);
    await waitFor(() => expect(box()?.value).toBe("Footman 0001 "));
    beside().pick(ground);
    await waitFor(() => expect(box()?.value).toBe("Footman 0001 64, -32 "));
    const pointed = [{ value: "gg_unit_hfoo_0001", text: "Footman 0001" }];
    await waitFor(() => expect(map.asked("meanings").at(-1)).toMatchObject({ pointed }));
  });
});
