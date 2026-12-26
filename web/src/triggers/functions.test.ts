import { describe, expect, it } from "vitest";
import { triggerOf } from "../scripts/testing.ts";
import { functionWith, spotOf } from "./functions.ts";
import { blockOf, functionOf } from "./testing.ts";

const kill = functionOf("1/c0", "Kill");
const move = functionOf("1/c1", "Move");
const loop = functionOf("1", "Loop", { blocks: [blockOf(0, "Loop - Actions", [kill, move])] });
const trigger = triggerOf(1, {
  events: [functionOf("0", "Start", { kind: "event" })],
  actions: [loop, functionOf("2", "Set")],
});

describe("a function's spot", () => {
  it("is its place in the trigger's own list of its kind", () => {
    expect(spotOf(trigger, "2")).toMatchObject({ parent: null, branch: 0, index: 1 });
    expect(spotOf(trigger, "0")?.list).toBe(trigger.events);
  });

  it("is its place in the block it is in", () => {
    expect(spotOf(trigger, "1/c1")).toEqual({
      parent: "1",
      branch: 0,
      list: [kill, move],
      index: 1,
    });
  });

  it("is nowhere for a path that has no function", () => {
    expect(spotOf(trigger, "7")).toBeNull();
  });
});

describe("a function with an id", () => {
  it("is found wherever it is, also in a block", () => {
    expect(functionWith(trigger, loop.id)).toBe(loop);
    expect(functionWith(trigger, move.id)).toBe(move);
    expect(functionWith(trigger, -1)).toBeNull();
  });
});
