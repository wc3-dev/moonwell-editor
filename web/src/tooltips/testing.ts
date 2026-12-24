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

/** Pastes a text where the cursor is; "" is a clipboard without text. */
export async function paste(box: HTMLElement, text: string): Promise<void> {
  const event = new Event("paste", { bubbles: true, cancelable: true });
  const types = text ? ["text/plain"] : ["Files"];
  const getData = (type: string) => (type === "text/plain" ? text : "");
  Object.defineProperty(event, "clipboardData", { value: { types, getData } });
  await fireEvent(box, event);
}
