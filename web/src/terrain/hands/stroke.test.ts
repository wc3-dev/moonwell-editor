import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { sendTyped } from "../../controls/index.ts";
import type { Press } from "./hand.ts";
import { Queue } from "./queue.ts";
import { Stroke } from "./stroke.ts";

let sent: [number, number][][];
/** For each step of a stroke, whether nothing comes after it. */
let ends: boolean[];
/** Answers the step that is on its way. */
let answer: (to: unknown) => void;

const send = (points: { x: number; y: number }[], last: boolean) => {
  sent.push(points.map(({ x, y }) => [x, y]));
  ends.push(last);
  return new Promise((resolve) => {
    answer = resolve;
  });
};
const at = (x: number, y = 0) => ({ surface: [x, y] }) as unknown as Press;
const off = { surface: null } as Press;
const answered = async (to: unknown) => {
  answer(to);
  await vi.advanceTimersByTimeAsync(0);
};
const taken = () => answered(null);
const refused = () => answered(undefined);

beforeEach(() => {
  vi.useFakeTimers();
  sent = [];
  ends = [];
});
afterEach(() => vi.useRealTimers());

describe("a stroke", () => {
  it("sends one step at a time, with the points gathered meanwhile together", async () => {
    const stroke = new Stroke([0, 0], send);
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
    const ended = vi.fn();
    void stroke.end().then(ended);
    await taken();
    expect([sent.slice(2), ends]).toEqual([[[]], [false, false, true]]);
    expect(ended).not.toHaveBeenCalled();
    await taken();
    expect(ended).toHaveBeenCalled();
  });

  it("ends with the points that are left, if there are any", async () => {
    const stroke = new Stroke([0, 0], send);
    stroke.move(at(40));
    void stroke.end();
    await taken();
    expect([sent, ends]).toEqual([
      [[[0, 0]], [[40, 0]]],
      [false, true],
    ]);
  });

  it("goes on when the mouse comes back to the map", async () => {
    const stroke = new Stroke([0, 0], send);
    stroke.move(off);
    await taken();
    stroke.move(at(500));
    expect(ends).toEqual([false, false]);
  });

  it("goes over the ground between two places of a quick mouse", () => {
    const stroke = new Stroke([0, 0], send);
    stroke.move(at(60, 80));
    void stroke.end();
    sendTyped();
    expect(sent.flat()).toEqual([
      [0, 0],
      [20, expect.closeTo(80 / 3)],
      [40, expect.closeTo(160 / 3)],
      [60, 80],
    ]);
  });

  it("does not cross the map from where the mouse left it to where it comes back", () => {
    const stroke = new Stroke([0, 0], send);
    stroke.move(off);
    stroke.move(at(10));
    stroke.move(off);
    stroke.move(at(500));
    stroke.move(at(564));
    void stroke.end();
    sendTyped();
    expect(sent.flat().map(([x]) => x)).toEqual([0, 10, 500, 532, 564]);
  });

  it("goes to where the button is let go", () => {
    const stroke = new Stroke([0, 0], send);
    for (const x of [30, 60, 90]) stroke.move(at(x));
    void stroke.end();
    sendTyped();
    expect(sent.flat().map(([x]) => x)).toEqual([0, 60, 90]);
  });

  it("goes on to the map's edge when the mouse leaves it, and no further", () => {
    const stroke = new Stroke([0, 0], send, ([x, y]) => [x + 50, y]);
    stroke.move(at(10));
    stroke.move(off);
    stroke.move(off);
    void stroke.end();
    sendTyped();
    expect(sent.flat().map(([x]) => x)).toEqual([0, 60]);
  });

  it("does no more while the button is held still", async () => {
    const stroke = new Stroke([5, 5], send);
    await taken();
    await vi.advanceTimersByTimeAsync(2000);
    void stroke.end();
    expect(sent).toEqual([[[5, 5]], []]);
  });

  it("ends when the core refuses a step", async () => {
    const stroke = new Stroke([0, 0], send);
    stroke.move(at(64));
    await refused();
    await vi.advanceTimersByTimeAsync(500);
    await stroke.end();
    expect(sent).toHaveLength(1);
  });

  it("has what it gathered go before a save that is asked for meanwhile", async () => {
    const stroke = new Stroke([0, 0], send);
    stroke.move(at(64));
    void stroke.end();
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

describe("a queue", () => {
  /** The answers to the steps, in the order they were sent. */
  let answers: ((to: unknown) => void)[];
  const queue = (refused = () => {}) =>
    new Queue<number>((items) => {
      sent.push(items.map((item) => [item, 0]));
      return new Promise((resolve) => answers.push(resolve));
    }, refused);
  const settle = () => vi.advanceTimersByTimeAsync(0);
  beforeEach(() => {
    answers = [];
  });

  it("is done only once all is answered that a save had go early", async () => {
    const one = queue();
    const done = vi.fn();
    one.add(1);
    one.add(2);
    sendTyped();
    void one.done().then(done);
    one.add(3);
    expect(sent.map((items) => items.map(([item]) => item))).toEqual([[1], [2]]);
    answers[0]?.(null);
    await settle();
    // The third waits for the second, as each does.
    expect([sent.length, done.mock.calls.length]).toEqual([2, 0]);
    answers[1]?.(null);
    await settle();
    expect([sent.length, done.mock.calls.length]).toEqual([3, 0]);
    answers[2]?.(null);
    await settle();
    expect(done).toHaveBeenCalledOnce();
  });

  it("sends nothing more once a step was refused, and says so once", async () => {
    const refused = vi.fn();
    const one = queue(refused);
    one.add(1);
    one.add(2);
    sendTyped();
    one.add(3);
    answers[0]?.(undefined);
    answers[1]?.(undefined);
    await settle();
    one.add(4);
    await one.done();
    expect([sent.length, refused.mock.calls.length]).toEqual([2, 1]);
  });
});
