// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/svelte";
import { afterEach, describe, expect, it } from "vitest";
import type { FieldView } from "../bridge/index.ts";
import { sendTyped } from "../controls/index.ts";
import FieldBox from "./FieldBox.svelte";
import { fieldOf } from "./testing.ts";

afterEach(cleanup);

const life = fieldOf({ id: "uhpm", label: "Hit Points", value: "420", base: "420" });

/** A box, what it sent, and a way to answer each. */
function show(field: FieldView = life, editable = true) {
  const sent: string[] = [];
  const answers: ((refused: string | null) => void)[] = [];
  const onset = (value: string) => {
    sent.push(value);
    return new Promise<string | null>((resolve) => answers.push(resolve));
  };
  const props = { field, showId: false, editable, onset };
  const { rerender, unmount } = render(FieldBox, props);
  return {
    sent,
    unmount,
    change: (field: FieldView) => rerender({ ...props, field }),
    answer: async (refused: string | null) => {
      answers.shift()?.(refused);
      await new Promise((resolve) => setTimeout(resolve));
    },
  };
}

const box = () => screen.getByRole("textbox", { name: "Hit Points" }) as HTMLInputElement;
const type = (value: string) => fireEvent.input(box(), { target: { value } });
const press = (key: string, more: KeyboardEventInit = {}) =>
  fireEvent.keyDown(box(), { key, ...more });

describe("a field's box", () => {
  it("sends what was typed with Enter, and shows the field's value from then on", async () => {
    const { sent, change, answer } = show();
    await type("0500");
    await press("Enter");
    expect(sent).toEqual(["0500"]);

    await change({ ...life, value: "500", changed: true });
    expect(box().value).toBe("0500");
    await answer(null);

    expect(box().value).toBe("500");
  });

  it("sends when it is left, and nothing that is as it was", async () => {
    const { sent } = show();
    await fireEvent.blur(box());
    await type("420");
    await fireEvent.blur(box());
    expect(sent).toEqual([]);

    await type("500");
    await fireEvent.blur(box());
    expect(sent).toEqual(["500"]);
  });

  it("sends what is typed before a save, and only while it is", async () => {
    const { sent, answer, unmount } = show();
    await type("500");
    sendTyped();
    sendTyped();
    expect(sent).toEqual(["500"]);
    await answer(null);
    sendTyped();
    await type("600");
    unmount();
    sendTyped();

    expect(sent).toEqual(["500"]);
  });

  it("keeps a refused value with the reason, and does not send it again by itself", async () => {
    const { sent, answer } = show();
    await type("lots");
    await press("Enter");
    await answer("A whole number, please.");

    expect(box().value).toBe("lots");
    expect(box().getAttribute("aria-invalid")).toBe("true");
    const reason = screen.getByRole("alert");
    expect(reason.textContent?.trim()).toBe("A whole number, please.");
    expect(box().getAttribute("aria-describedby")).toBe(reason.id);
    await fireEvent.blur(box());
    expect(sent).toEqual(["lots"]);

    await type("lots");
    await press("Enter");
    expect(sent).toEqual(["lots", "lots"]);
  });

  it("puts the value back with Esc, which then goes no further", async () => {
    show();
    const beyond: string[] = [];
    const listen = (event: KeyboardEvent) => beyond.push(event.key);
    document.addEventListener("keydown", listen);

    await type("500");
    await press("Escape");
    expect(box().value).toBe("420");
    expect(beyond).toEqual([]);
    await press("Escape");
    expect(beyond).toEqual(["Escape"]);
    document.removeEventListener("keydown", listen);
  });

  it("gives way to a value from elsewhere, such as an undo's, but not to another field's edit", async () => {
    const { change } = show();
    await type("500");
    await change({ ...life });
    expect(box().value).toBe("500");
    await change({ ...life, value: "999" });
    expect(box().value).toBe("999");
  });

  it("keeps what is typed while the value before is on its way", async () => {
    const { sent, change, answer } = show();
    await type("50");
    await press("Enter");
    await type("500");
    await change({ ...life, value: "50" });
    await answer(null);

    expect(box().value).toBe("500");
    await press("Enter");
    expect(sent).toEqual(["50", "500"]);
  });

  it("leaves the Enter that ends an input method's composing alone", async () => {
    const { sent } = show();
    await type("か");
    await press("Enter", { isComposing: true });
    expect(sent).toEqual([]);
  });

  it("has several lines for a value with line ends, which Shift Enter adds", async () => {
    const { sent } = show({ ...life, value: "one\ntwo" });
    expect(box().tagName).toBe("TEXTAREA");
    expect(box().value).toBe("one\ntwo");
    await type("one\ntwo\nthree");
    await press("Enter", { shiftKey: true });
    expect(sent).toEqual([]);
    await press("Enter");
    expect(sent).toEqual(["one\ntwo\nthree"]);
  });

  it("shows what is wrong with the map's value by World Editor's limits", () => {
    show({ ...life, warning: "Above World Editor's limit of 500000." });
    expect(screen.getByText("Above World Editor's limit of 500000.")).toBeTruthy();
    expect(screen.queryByRole("alert")).toBeNull();
    expect(box().getAttribute("aria-invalid")).toBe("false");
  });

  it("cannot be typed in when the object cannot be edited", () => {
    show(life, false);
    expect(box().readOnly).toBe(true);
  });
});
