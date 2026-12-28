// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/svelte";
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import NumberBox from "./NumberBox.svelte";

const sent: string[] = [];
beforeEach(() => {
  vi.useFakeTimers();
  sent.length = 0;
  const set = async (typed: string) => sent.push(typed) > 0;
  render(NumberBox, { label: "Width", shown: "5", now: 5, set, class: "" });
});
afterEach(() => {
  cleanup();
  vi.useRealTimers();
});

/** Presses something with the mouse. */
async function press(what: Element): Promise<void> {
  await fireEvent.pointerDown(what);
  await fireEvent.click(what);
}
const up = () => press(screen.getByRole("button", { name: "One more" }));

it("a number typed with a comma is sent with a point, and goes up from there", async () => {
  const box = screen.getByRole("textbox", { name: "Width" });
  await fireEvent.input(box, { target: { value: "1,5" } });
  await fireEvent.keyDown(box, { key: "Enter" });
  expect(sent).toEqual(["1.5"]);
  await fireEvent.input(box, { target: { value: "2,5" } });
  await up();
  vi.advanceTimersByTime(400);
  expect(sent).toEqual(["1.5", "3.5"]);
});

describe("the arrows beside a number", () => {
  it("send where they stop", async () => {
    await up();
    await up();
    expect(sent).toEqual([]);
    vi.advanceTimersByTime(400);
    expect(sent).toEqual(["7"]);
  });

  it("send at once when anything else is pressed, and only then", async () => {
    await up();
    await press(document.body);
    expect(sent).toEqual(["6"]);
    vi.advanceTimersByTime(400);
    await press(document.body);
    expect(sent).toEqual(["6"]);
  });

  it("send nothing once the box is gone", async () => {
    await up();
    cleanup();
    await press(document.body);
    vi.advanceTimersByTime(400);
    expect(sent).toEqual([]);
  });
});

it("the arrows send nothing of a number that is typed right after them", async () => {
  await up();
  const box = screen.getByRole("textbox", { name: "Width" });
  await fireEvent.input(box, { target: { value: "1" } });
  vi.advanceTimersByTime(400);
  await press(document.body);
  expect(sent).toEqual([]);
  await fireEvent.input(box, { target: { value: "120" } });
  await fireEvent.keyDown(box, { key: "Enter" });
  expect(sent).toEqual(["120"]);
});
