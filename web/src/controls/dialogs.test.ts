// @vitest-environment jsdom
import { fireEvent } from "@testing-library/svelte";
import { afterEach, describe, expect, it } from "vitest";
import { dialogOpens } from "./dialogs.ts";

afterEach(() => document.body.replaceChildren());

function put(tag: string): HTMLElement {
  const element = document.createElement(tag);
  document.body.append(element);
  return element;
}

/** Presses a key on an element, or goes on holding it. True when the browser and the element have it. */
async function press(element: HTMLElement, key: string, repeat = false): Promise<boolean> {
  let heard = false;
  const hear = () => (heard = true);
  element.addEventListener("keydown", hear);
  const left = await fireEvent.keyDown(element, { key, repeat });
  element.removeEventListener("keydown", hear);
  expect(left).toBe(heard);
  return heard;
}
const enter = (element: HTMLElement, repeat?: boolean) => press(element, "Enter", repeat);

describe("a key that is held", () => {
  it("is one press while a dialog is open, when it is Enter and not in a text", async () => {
    const closes = dialogOpens();
    const [button, text] = [put("button"), put("textarea")];
    expect([await enter(button), await enter(button, true)]).toEqual([true, false]);
    expect([await enter(text), await enter(text, true)]).toEqual([true, true]);
    expect([await press(text, "a"), await press(text, "a", true)]).toEqual([true, true]);
    closes();
  });

  it("does nothing more once it has opened or closed one, until it is pressed again", async () => {
    const text = put("textarea");
    const again = async (key: string) => [
      await press(text, key, true),
      await press(text, key),
      await press(text, key, true),
    ];
    const closes = dialogOpens();
    expect(await again("Enter")).toEqual([false, true, true]);
    closes();
    expect(await again("Escape")).toEqual([false, true, true]);
  });
});
