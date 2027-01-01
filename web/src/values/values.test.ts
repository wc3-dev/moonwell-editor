// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/svelte";
import { createRawSnippet } from "svelte";
import { afterEach, describe, expect, it, vi } from "vitest";
import type { ObjectLists } from "../lists/index.ts";
import { Folding, NumberValue, ObjectsBox, SwitchValue, sharedBy, ValueSection } from "./index.ts";

afterEach(cleanup);

const word = () => screen.getByRole("button", { name: "Looping" });
const row = () => screen.getByRole("group", { name: "Looping" });

it("shares what all things have, and nothing when they differ or there are none", () => {
  const things = [
    { name: "a", on: false },
    { name: "b", on: false },
  ];
  expect(sharedBy(things, ({ on }) => on)).toBe(false);
  expect(sharedBy(things, ({ name }) => name)).toBeNull();
  expect(sharedBy([], () => "a")).toBeNull();
});

it("turns what is true or false by its word, and by a double click anywhere on its row", async () => {
  const onset = vi.fn();
  render(SwitchValue, { label: "Looping", on: true, onset });
  expect(word().getAttribute("aria-pressed")).toBe("true");
  expect(word().lastElementChild?.textContent).toBe("True");
  await fireEvent.click(word());
  await fireEvent.mouseDown(row(), { detail: 1 });
  await fireEvent.dblClick(row(), { detail: 2 });
  expect(onset.mock.calls).toEqual([[false], [false]]);
});

it("says that some have it on and others not, and then turns it on for all", async () => {
  const onset = vi.fn();
  render(SwitchValue, { label: "Looping", on: null, mixed: "Differ", onset });
  expect(word().getAttribute("aria-pressed")).toBe("mixed");
  expect(word().lastElementChild?.textContent).toBe("Differ");
  await fireEvent.click(word());
  expect(onset).toHaveBeenCalledExactlyOnceWith(true);
});

it("turns back while the page has yet to have it turned", async () => {
  const onset = vi.fn((_: boolean) => new Promise<void>(() => {}));
  render(SwitchValue, { label: "Looping", on: true, onset });
  await fireEvent.click(word());
  await fireEvent.click(word());
  await fireEvent.mouseDown(row(), { detail: 1 });
  await fireEvent.dblClick(row(), { detail: 2 });
  expect(onset.mock.calls).toEqual([[false], [true], [false]]);
});

it("turns nothing in a list that cannot be changed", async () => {
  const onset = vi.fn();
  const target = document.body.appendChild(document.createElement("fieldset"));
  target.disabled = true;
  render(SwitchValue, { target, props: { label: "Looping", on: true, onset } });
  await fireEvent.mouseDown(row(), { detail: 1 });
  await fireEvent.dblClick(row(), { detail: 2 });
  expect(onset).not.toHaveBeenCalled();
  target.remove();
});

it("says under a value why it was refused", () => {
  const more = { problem: "Too many.", onset: () => {} };
  render(NumberValue, { label: "Count", value: 3, ...more });
  expect(screen.getByRole("alert").textContent).toBe("Too many.");
});

it("leaves a section as the user left it for the next one with its key", async () => {
  const folding = new Folding(["uses"]);
  const children = createRawSnippet(() => ({ render: () => "<p>What is in it</p>" }));
  const show = (title: string, key: string) =>
    render(ValueSection, { title, key, folding, children });
  const first = show("Region", "regions");
  await fireEvent.click(screen.getByRole("button", { name: "Region" }));
  expect(screen.queryByText("What is in it")).toBeNull();
  first.unmount();
  show("2 regions", "regions");
  show("Uses", "uses");
  expect(screen.queryByText("What is in it")).toBeNull();
  folding.openAll();
  await vi.waitFor(() => expect(screen.getAllByText("What is in it")).toHaveLength(2));
});

describe("the objects of a value", () => {
  const entry = { id: "Ahea", name: "Heal", suffix: "" };
  const lists = { find: () => entry } as unknown as ObjectLists;
  const ids = ["Adef", "Ahea", "Ainv"];
  const given = { lists, label: "Abilities", kinds: ["ability" as const], ids };

  it("have one taken out by a double click on its cross, and not the next, which is under the mouse by then", async () => {
    const onset = vi.fn(() => new Promise<void>(() => {}));
    const onopen = vi.fn();
    render(ObjectsBox, { ...given, onset, onopen });
    const first = (name: RegExp) => screen.getAllByRole("button", { name })[0] as HTMLElement;
    await fireEvent.click(first(/^Take /), { detail: 1 });
    await fireEvent.click(first(/^Take /), { detail: 2 });
    await fireEvent.click(first(/^Heal/), { detail: 2 });
    expect(onset.mock.calls).toEqual([[["Ahea", "Ainv"]]]);
    expect(onopen).not.toHaveBeenCalled();
    await fireEvent.click(first(/^Heal/), { detail: 1 });
    expect(onopen).toHaveBeenCalledWith("ability", "Ahea");
  });
});
