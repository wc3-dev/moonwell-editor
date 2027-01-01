/** What the tests of the texts need of a browser: jsdom lays nothing out, and types nothing. */
import { fireEvent } from "@testing-library/svelte";
import { vi } from "vitest";

/** Gives the text editor the measures it asks the page for. */
export function layOutText(): void {
  const none = () => [] as unknown as DOMRectList;
  Object.assign(Range.prototype, {
    getClientRects: none,
    getBoundingClientRect: () => new DOMRect(),
  });
  Object.assign(Element.prototype, { getClientRects: none, scrollIntoView: () => {} });
  document.elementFromPoint ??= vi.fn(() => null);
}

/** Puts the cursor in a text and selects all of it. */
export async function selectAll(box: HTMLElement): Promise<void> {
  box.focus();
  await fireEvent.keyDown(box, { key: "a", ctrlKey: true });
}

/** Selects some characters of the first text in a box, as the mouse does. */
export async function select(box: HTMLElement, from: number, to: number): Promise<void> {
  const text = document.createTreeWalker(box, NodeFilter.SHOW_TEXT).nextNode();
  await selectIn(box, text, from, to);
}

/** Puts the cursor at the start of a line of a box, by its number from 2. */
export async function toLine(box: HTMLElement, line: number): Promise<void> {
  const lineBreak = box.querySelectorAll("br")[line - 2];
  const inside = lineBreak?.parentNode ?? null;
  const at = lineBreak && inside ? [...inside.childNodes].indexOf(lineBreak) + 1 : 0;
  await selectIn(box, inside, at, at);
}

async function selectIn(box: HTMLElement, node: Node | null, from: number, to: number) {
  box.focus();
  if (node) getSelection()?.setBaseAndExtent(node, from, node, to);
  document.dispatchEvent(new Event("selectionchange"));
  await new Promise((resolve) => setTimeout(resolve, 30));
}

/** Drops a text at the start of another, or what a page or a program gives of another `type`. */
export async function drop(box: HTMLElement, text: string, type = "text/plain"): Promise<void> {
  document.elementFromPoint = () => box.firstElementChild;
  const at = { clientX: 0, clientY: 0 };
  const event = Object.assign(new Event("drop", { bubbles: true, cancelable: true }), at);
  const getData = (asked: string) => (asked === type ? text : "");
  const dataTransfer = { types: [type], files: [], getData };
  Object.defineProperty(event, "dataTransfer", { value: dataTransfer });
  await fireEvent(box, event);
}

/** Pastes a text where the cursor is; "" is a clipboard without text. */
export async function paste(box: HTMLElement, text: string): Promise<void> {
  const event = new Event("paste", { bubbles: true, cancelable: true });
  const types = text ? ["text/plain"] : ["Files"];
  const getData = (type: string) => (type === "text/plain" ? text : "");
  Object.defineProperty(event, "clipboardData", { value: { types, getData } });
  await fireEvent(box, event);
}
