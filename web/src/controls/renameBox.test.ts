// @vitest-environment jsdom
import { fireEvent } from "@testing-library/dom";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { renameBox } from "./renameBox.ts";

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
    await fireEvent.keyDown(box, { key: "Escape" });
    renameBox(leave)(box);
    list.focus();
    expect(leave.mock.calls).toEqual([[null], ["Start"]]);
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
});
