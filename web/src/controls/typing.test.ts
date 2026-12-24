import { describe, expect, it } from "vitest";
import { sendTyped, typedText, typing } from "./typing.ts";

it("sends what every box holds that was typed and not sent, until the box lets go", () => {
  const sent: string[] = [];
  const stop = typing(() => sent.push("life"));
  typing(() => sent.push("speed"))();

  sendTyped();
  stop();
  sendTyped();

  expect(sent).toEqual(["life"]);
});

describe("the text of a box", () => {
  function aBox(value: string) {
    const sent: string[] = [];
    const box = { value };
    const typed = typedText(
      () => box.value,
      (text) => sent.push(text),
    );
    const type = (text: string) => {
      box.value = text;
      typed.changed();
    };
    return { sent, type, ...typed };
  }

  it("is sent once, as it is then, and not when nobody typed", () => {
    const { sent, type, send, holds } = aBox("as it was");
    send();
    sendTyped();
    expect(sent).toEqual([]);
    type("typ");
    type("typed");
    expect(holds()).toBe(true);
    send();
    expect(holds()).toBe(false);
    send();
    sendTyped();
    expect(sent).toEqual(["typed"]);
  });

  it("is sent when a save asks, with no blur", () => {
    const { sent, type, send } = aBox("");
    type("typed");
    sendTyped();
    send();
    expect(sent).toEqual(["typed"]);
    type("more");
    send();
    expect(sent).toEqual(["typed", "more"]);
  });
});
