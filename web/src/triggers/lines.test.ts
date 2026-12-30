import { describe, expect, it } from "vitest";
import { triggerOf } from "../scripts/testing.ts";
import { isLetter, linesOf } from "./lines.ts";
import { blockOf, functionOf } from "./testing.ts";

describe("the lines of a trigger", () => {
  const branches = functionOf("1", "If", {
    blocks: [
      blockOf(0, "Then", [functionOf("1/c0", "Kill")]),
      blockOf(1, "Else", [functionOf("1/c1", "Wait")]),
    ],
  });
  const trigger = triggerOf(2, {
    events: [functionOf("e", "Start")],
    conditions: [functionOf("c", "Is Hero")],
    actions: [branches, functionOf("2", "Remove")],
  });
  const titles = (closed: number[] = []) =>
    linesOf(trigger, (_, { branch }) => closed.includes(branch)).map(({ title }) => title);

  it("are those that show, from top to bottom", () => {
    expect(titles()).toEqual(["Start", "Is Hero", "If", "Kill", "Wait", "Remove"]);
    expect(titles([0])).toEqual(["Start", "Is Hero", "If", "Wait", "Remove"]);
  });
});

describe("a key that types", () => {
  const key = (key: string, more = {}) =>
    isLetter({ key, ctrlKey: false, metaKey: false, altKey: false, ...more } as KeyboardEvent);

  it("is one of a letter alone", () => {
    expect([key("a"), key("5"), key("-")]).toEqual([true, true, true]);
    expect([key(" "), key("Enter"), key("a", { ctrlKey: true })]).toEqual([false, false, false]);
  });
});
