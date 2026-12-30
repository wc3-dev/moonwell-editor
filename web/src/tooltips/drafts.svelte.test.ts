// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { NewValue } from "../bridge/index.ts";
import { sendTyped } from "../controls/index.ts";
import { fieldOf } from "../fields/testing.ts";
import { Drafts } from "./drafts.svelte.ts";

const title = fieldOf({ id: "utip", value: "Old" });
const text = fieldOf({ id: "utub", value: "Long" });

let sent: NewValue[][];
let answers: ((problem: string | null) => void)[];
let drafts: Drafts;
let gone: () => void;

beforeEach(() => {
  vi.useFakeTimers();
  sent = [];
  answers = [];
  gone = $effect.root(() => {
    drafts = new Drafts((values) => {
      sent.push(values);
      return new Promise((resolve) => answers.push(resolve));
    });
  });
});
afterEach(() => {
  gone();
  vi.useRealTimers();
});

const answer = async (problem: string | null) => {
  await vi.advanceTimersByTimeAsync(0);
  answers.shift()?.(problem);
  await vi.advanceTimersByTimeAsync(0);
};
/** Closes, and gives how that went once it is known. */
function close(): { closed: boolean | null } {
  const result: { closed: boolean | null } = { closed: null };
  void drafts.close().then((closed) => {
    result.closed = closed;
  });
  return result;
}

describe("texts typed", () => {
  it("are sent together a moment after the last key", async () => {
    drafts.type(title, "N");
    await vi.advanceTimersByTimeAsync(300);
    drafts.type(title, "New");
    drafts.type(text, "Longer");
    await vi.advanceTimersByTimeAsync(300);
    expect(sent).toEqual([]);
    expect([drafts.textOf(title), drafts.textOf(text)]).toEqual(["New", "Longer"]);
    await vi.advanceTimersByTimeAsync(100);
    expect(sent).toEqual([
      [
        { field: "utip", level: 0, value: "New" },
        { field: "utub", level: 0, value: "Longer" },
      ],
    ]);
  });

  it("are not sent again, nor when they are as they were", async () => {
    drafts.type(title, "New");
    await vi.advanceTimersByTimeAsync(400);
    await answer(null);
    drafts.type(text, "Longer");
    drafts.type(text, "Long");
    await vi.advanceTimersByTimeAsync(400);
    expect(sent).toHaveLength(1);
    drafts.type(title, "Old");
    await vi.advanceTimersByTimeAsync(400);
    expect(sent[1]).toEqual([{ field: "utip", level: 0, value: "Old" }]);
  });

  it("go before a save of the map", () => {
    drafts.type(title, "New");
    sendTyped();
    expect(sent).toHaveLength(1);
    sendTyped();
    expect(sent).toHaveLength(1);
  });

  it("are gone with the editor", async () => {
    drafts.type(title, "New");
    gone();
    await vi.advanceTimersByTimeAsync(400);
    sendTyped();
    expect(sent).toEqual([]);
  });
});

describe("a text typed while the one before is on its way", () => {
  /** What was sent of the title. */
  const titles = () => sent.map(([value]) => value?.value);
  const type = async (value: string) => {
    drafts.type(title, value);
    await vi.advanceTimersByTimeAsync(400);
  };
  beforeEach(async () => {
    await type("B");
    await type("C");
    expect(titles()).toEqual(["B", "C"]);
  });

  it("goes again as the one before did, when both were refused", async () => {
    await answer("No");
    await answer("No");
    await type("B");
    expect(titles()).toEqual(["B", "C", "B"]);
    await answer("No");
    // What the object has still is nothing to send.
    await type("Old");
    expect(titles()).toHaveLength(3);
  });

  it("is what the object has when only the one before was refused", async () => {
    await answer("No");
    await answer(null);
    await type("C");
    expect(titles()).toHaveLength(2);
    await type("Old");
    expect(titles()).toEqual(["B", "C", "Old"]);
  });

  it("leaves the object with the one before when it is refused itself", async () => {
    await answer(null);
    await answer("No");
    await type("B");
    expect(titles()).toHaveLength(2);
  });
});

describe("closing", () => {
  it("sends what waits, and waits for the answer", async () => {
    drafts.type(title, "New");
    const result = close();
    await vi.advanceTimersByTimeAsync(0);
    expect([sent.length, result.closed]).toEqual([1, null]);
    await answer(null);
    expect(result.closed).toBe(true);
    await vi.advanceTimersByTimeAsync(400);
    expect(sent).toHaveLength(1);
  });

  it("is not done when a text is refused, until it is asked for again", async () => {
    drafts.type(title, "New");
    const first = close();
    await answer("Too long");
    expect([first.closed, drafts.problem]).toEqual([false, "Too long"]);
    expect(drafts.textOf(title)).toBe("New");
    const second = close();
    await answer("Too long");
    expect(second.closed).toBe(true);
  });

  it("waits for a text on its way too, and stays open when that is refused", async () => {
    drafts.type(title, "New");
    await vi.advanceTimersByTimeAsync(400);
    const result = close();
    await vi.advanceTimersByTimeAsync(0);
    expect(result.closed).toBeNull();
    await answer("The object is read-only");
    expect([result.closed, sent.length]).toEqual([false, 1]);
  });
});
