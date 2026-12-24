import { describe, expect, it } from "vitest";
import { triggerOf } from "../scripts/testing.ts";
import { parameterAt, spotOf } from "./functions.ts";
import { blockOf, functionOf, parameterOf } from "./testing.ts";

const inner = parameterOf("1/c1/p0/p0", { value: "udg_Hero" });
const outer = parameterOf("1/c1/p0", {
  value: "GetUnitLoc",
  function: functionOf("1/c1/p0", "Position", { kind: "call", parameters: [inner] }),
});
const index = parameterOf("2/p0/i", { value: "3" });
const kill = functionOf("1/c0", "Kill");
const move = functionOf("1/c1", "Move", { parameters: [outer] });
const loop = functionOf("1", "Loop", { blocks: [blockOf(0, "Loop - Actions", [kill, move])] });
const trigger = triggerOf(1, {
  events: [functionOf("0", "Start", { kind: "event" })],
  actions: [loop, functionOf("2", "Set", { parameters: [parameterOf("2/p0", { index })] })],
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

describe("a parameter", () => {
  it("is found in a block, in another's function, and as an index", () => {
    expect(parameterAt(trigger, "1/c1/p0")).toBe(outer);
    expect(parameterAt(trigger, "1/c1/p0/p0")).toBe(inner);
    expect(parameterAt(trigger, "2/p0/i")).toBe(index);
    expect(parameterAt(trigger, "9/p0")).toBeNull();
  });
});
