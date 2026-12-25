import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { sendTyped } from "../../controls/index.ts";
import type { Press } from "./hand.ts";
import { Stroke } from "./stroke.ts";

let sent: [number, number][][];
/** Answers the step that is on its way. */
let answer: (to: unknown) => void;

const send = (points: { x: number; y: number }[]) => {
  sent.push(points.map(({ x, y }) => [x, y]));
  return new Promise((resolve) => {
    answer = resolve;
  });
};
const at = (x: number, y = 0) => ({ ground: [x, y] }) as unknown as Press;
const off = { ground: null } as Press;
const answered = async (to: unknown) => {
  answer(to);
  await vi.advanceTimersByTimeAsync(0);
};
const taken = () => answered(null);
const refused = () => answered(undefined);

beforeEach(() => {
  vi.useFakeTimers();
  sent = [];
});
afterEach(() => vi.useRealTimers());

describe("a stroke", () => {
  it("sends one step at a time, with the points gathered meanwhile together", async () => {
    const stroke = new Stroke([0, 0], { apart: 32, repeats: false }, send);
    stroke.move(at(40));
    stroke.move(at(50));
    stroke.move(at(80));
    expect(sent).toEqual([[[0, 0]]]);
    await taken();
    expect(sent.slice(1)).toEqual([
      [
        [40, 0],
        [80, 0],
      ],
    ]);
    stroke.end();
    await taken();
    expect(sent).toHaveLength(2);
  });

  it("goes over the ground between two places of a quick mouse", () => {
    const stroke = new Stroke([0, 0], { apart: 32, repeats: false }, send);
    stroke.move(at(60, 80));
    stroke.end();
    sendTyped();
    expect(sent.flat()).toEqual([
      [0, 0],
      [20, expect.closeTo(80 / 3)],
      [40, expect.closeTo(160 / 3)],
      [60, 80],
    ]);
  });

  it("does not cross the map from where the mouse left it to where it comes back", () => {
    const stroke = new Stroke([0, 0], { apart: 32, repeats: false }, send);
    stroke.move(off);
    stroke.move(at(10));
    stroke.move(off);
    stroke.move(at(500));
    stroke.move(at(564));
    stroke.end();
    sendTyped();
    expect(sent.flat().map(([x]) => x)).toEqual([0, 500, 532, 564]);
  });

  it("goes on while the button is held still, for a tool that repeats, until it is let go", async () => {
    const stroke = new Stroke([5, 5], { apart: 32, repeats: true }, send);
    await taken();
    await vi.advanceTimersByTimeAsync(100);
    await taken();
    expect(sent).toEqual([[[5, 5]], [[5, 5]]]);
    stroke.end();
    await vi.advanceTimersByTimeAsync(500);
    expect(sent).toHaveLength(2);
  });

  it("ends when the core refuses a step", async () => {
    const stroke = new Stroke([0, 0], { apart: 32, repeats: true }, send);
    stroke.move(at(64));
    await refused();
    await vi.advanceTimersByTimeAsync(500);
    expect(sent).toHaveLength(1);
  });

  it("has what it gathered go before a save that is asked for meanwhile", async () => {
    const stroke = new Stroke([0, 0], { apart: 32, repeats: false }, send);
    stroke.move(at(64));
    stroke.end();
    sendTyped();
    expect(sent).toEqual([
      [[0, 0]],
      [
        [32, 0],
        [64, 0],
      ],
    ]);
    await taken();
    sendTyped();
    expect(sent).toHaveLength(2);
  });
});
