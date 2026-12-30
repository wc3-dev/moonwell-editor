// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/svelte";
import { afterEach, beforeEach, expect, it, vi } from "vitest";
import ColorPicker from "./ColorPicker.svelte";

const onpick = vi.fn();
/** Whether the browser holds the pointer for the element. */
let held = false;

beforeEach(() => {
  onpick.mockClear();
  held = false;
  Object.assign(Element.prototype, {
    setPointerCapture: () => {
      held = true;
    },
    hasPointerCapture: () => held,
    getBoundingClientRect: () => new DOMRect(0, 0, 100, 100),
  });
  render(ColorPicker, { color: "#ff0000", action: "Add", onpick });
});
afterEach(cleanup);

const slider = (name: RegExp) => screen.getByRole("slider", { name });
const code = () => screen.getByRole<HTMLInputElement>("textbox");

it("a drag in the square picks the colour under the mouse, until the browser lets go of it", async () => {
  const square = slider(/^Saturation/);
  await fireEvent.pointerDown(square, { clientX: 100, clientY: 50, pointerId: 1 });
  expect(code().value).toBe("#800000");
  await fireEvent.pointerMove(square, { clientX: 0, clientY: 500, pointerId: 1 });
  expect(square.getAttribute("aria-valuetext")).toBe("#000000");
  held = false;
  await fireEvent.pointerMove(square, { clientX: 100, clientY: 0, pointerId: 1 });
  expect(code().value).toBe("#000000");
});

it("the arrows step the square and the hue, further with Shift", async () => {
  await fireEvent.keyDown(slider(/^Hue/), { key: "ArrowRight", shiftKey: true });
  await fireEvent.keyDown(slider(/^Hue/), { key: "ArrowUp", shiftKey: true });
  expect(code().value).toBe("#ffff00");
  await fireEvent.keyDown(slider(/^Saturation/), { key: "ArrowDown", shiftKey: true });
  expect(code().value).toBe("#cccc00");
});

it("a code can be typed, and only a colour is taken", async () => {
  await fireEvent.input(code(), { target: { value: "gold" } });
  expect(code().value).toBe("gold");
  await fireEvent.input(code(), { target: { value: "FFCC00" } });
  await fireEvent.keyDown(code(), { key: "Enter" });
  await fireEvent.click(screen.getByRole("button", { name: "Add" }));
  expect(onpick.mock.calls).toEqual([["#ffcc00"], ["#ffcc00"]]);
});

it("a code that is no colour picks none", async () => {
  await fireEvent.input(code(), { target: { value: "#12" } });
  await fireEvent.keyDown(code(), { key: "Enter" });
  const add = screen.getByRole<HTMLButtonElement>("button", { name: "Add" });
  expect(add.disabled).toBe(true);
  await fireEvent.click(add);
  expect(onpick).not.toHaveBeenCalled();
});

it("leaves the arrows with Alt or Ctrl to the page, as those of back and forward", async () => {
  for (const held of [{ altKey: true }, { ctrlKey: true }]) {
    expect(await fireEvent.keyDown(slider(/^Hue/), { key: "ArrowLeft", ...held })).toBe(true);
    expect(await fireEvent.keyDown(slider(/^Saturation/), { key: "ArrowLeft", ...held })).toBe(
      true,
    );
  }
  expect(code().value).toBe("#ff0000");
});
