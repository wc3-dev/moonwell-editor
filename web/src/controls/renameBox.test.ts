// @vitest-environment jsdom
import { fireEvent } from "@testing-library/dom";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { renameBox } from "./renameBox.ts";
import { sendTyped } from "./typing.ts";

let box: HTMLInputElement;
let list: HTMLButtonElement;

beforeEach(() => {
  box = document.createElement("input");
  box.value = "Start";
  list = document.createElement("button");
  document.body.replaceChildren(box, list);
});

describe("the box of a new name", () => {
  it("has the cursor, with the name selected", () => {
    renameBox(() => {})(box);
    expect(document.activeElement).toBe(box);
    expect([box.selectionStart, box.selectionEnd]).toEqual([0, 5]);
  });

  it("gives what was typed after Enter, once, and then the focus goes on", async () => {
    const leave = vi.fn();
    renameBox(leave, () => list)(box);
    box.value = "Begin";
    await fireEvent.keyDown(box, { key: "Enter" });
    await fireEvent.blur(box);
    expect(leave.mock.calls).toEqual([["Begin"]]);
    expect(document.activeElement).toBe(list);
  });

  it("gives null after Esc, and the name after a click elsewhere", async () => {
    const leave = vi.fn();
    renameBox(leave)(box);
    box.value = "Begin";
    await fireEvent.keyDown(box, { key: "Escape" });
    renameBox(leave)(box);
    box.value = "End";
    list.focus();
    expect(leave.mock.calls).toEqual([[null], ["End"]]);
  });

  it("gives null when the name is as it was, however it is left", async () => {
    const leave = vi.fn();
    renameBox(leave)(box);
    await fireEvent.keyDown(box, { key: "Enter" });
    renameBox(leave)(box);
    list.focus();
    expect(leave.mock.calls).toEqual([[null], [null]]);
  });

  it("keeps its keys, and leaves an Enter that picks a character to the keyboard", async () => {
    const [leave, page] = [vi.fn(), vi.fn()];
    document.body.addEventListener("keydown", page);
    renameBox(leave)(box);
    await fireEvent.keyDown(box, { key: "Enter", isComposing: true });
    await fireEvent.keyDown(box, { key: "Delete" });
    expect([leave.mock.calls, page.mock.calls]).toEqual([[], []]);
    document.body.removeEventListener("keydown", page);
  });

  it("leaves the keys with Ctrl or Alt and F1 to F12 to the window, as any box does", async () => {
    const page = vi.fn((event: KeyboardEvent) => event.key);
    document.body.addEventListener("keydown", page);
    renameBox(vi.fn())(box);
    await fireEvent.keyDown(box, { key: "s", ctrlKey: true });
    await fireEvent.keyDown(box, { key: "F10" });
    await fireEvent.keyDown(box, { key: "ArrowLeft" });
    await fireEvent.keyDown(box, { key: "ArrowLeft", altKey: true });
    document.body.removeEventListener("keydown", page);
    expect(page.mock.results.map(({ value }) => value)).toEqual(["s", "F10", "ArrowLeft"]);
    expect(page.mock.calls.at(-1)?.[0].altKey).toBe(true);
  });

  it("gives what was typed when a save asks for it, once, and nothing when nobody typed", async () => {
    const leave = vi.fn();
    renameBox(leave, () => list)(box);
    sendTyped();
    expect([leave.mock.calls, document.activeElement]).toEqual([[], box]);
    await fireEvent.input(box, { target: { value: "Begin" } });
    sendTyped();
    sendTyped();
    expect([leave.mock.calls, document.activeElement]).toEqual([[["Begin"]], list]);
  });

  it("holds nothing for a save once it was given up or is gone", async () => {
    const leave = vi.fn();
    renameBox(leave)(box);
    await fireEvent.input(box, { target: { value: "Begin" } });
    await fireEvent.keyDown(box, { key: "Escape" });
    const goes = renameBox(leave)(box);
    await fireEvent.input(box, { target: { value: "End" } });
    goes();
    sendTyped();
    expect(leave.mock.calls).toEqual([[null]]);
  });
});
