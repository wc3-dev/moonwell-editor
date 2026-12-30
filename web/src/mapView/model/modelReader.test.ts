import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import type { MapModel } from "./model.ts";
import type { ModelAsk } from "./modelWorker.ts";

/** Stands in for a browser's worker: the test answers for it. */
class FakeWorker extends EventTarget {
  static all: FakeWorker[] = [];
  readonly asked: ModelAsk[] = [];
  isStopped = false;
  constructor() {
    super();
    FakeWorker.all.push(this);
  }
  postMessage(ask: ModelAsk, transfer: ArrayBuffer[]): void {
    this.asked.push(ask);
    expect(transfer).toEqual([ask.bytes.buffer]);
  }
  answer(number: number, model: MapModel | null): void {
    this.dispatchEvent(new MessageEvent("message", { data: { number, model } }));
  }
  terminate(): void {
    this.isStopped = true;
  }
}

const model = (name: string) => ({ name }) as unknown as MapModel;
// It keeps its workers as long as the page is there, so each test has a new one.
const fresh = async () => {
  vi.resetModules();
  return await import("./modelReader.ts");
};

beforeEach(() => {
  FakeWorker.all = [];
});
afterEach(() => {
  vi.unstubAllGlobals();
});

describe("the reader of models", () => {
  it("gives a file to the worker with the least to do, and leaves its bytes as they are", async () => {
    vi.stubGlobal("Worker", FakeWorker);
    vi.stubGlobal("navigator", { hardwareConcurrency: 2 });
    const { readApart, startReaders } = await fresh();
    startReaders();
    expect(FakeWorker.all).toHaveLength(2);
    const file = new Uint8Array(100).fill(7);

    const large = readApart(file, [], "de");
    const small = readApart(file.subarray(0, 10), 1, "sd");
    const next = readApart(file.subarray(0, 20), [], "de");

    const [one, two] = FakeWorker.all as [FakeWorker, FakeWorker];
    expect([one.asked.length, two.asked.length]).toEqual([1, 2]);
    expect(two.asked[0]).toMatchObject({ pose: 1, mode: "sd", bytes: new Uint8Array(10).fill(7) });
    expect(file).toEqual(new Uint8Array(100).fill(7));

    // They may answer in any order.
    const [first, second] = two.asked.map(({ number }) => number) as [number, number];
    two.answer(second, model("next"));
    two.answer(first, model("small"));
    one.answer(one.asked[0]?.number ?? 0, null);
    expect(await Promise.all([large, small, next])).toEqual([null, model("small"), model("next")]);
  });

  it("is given none by a worker that does not start", async () => {
    vi.stubGlobal("Worker", FakeWorker);
    vi.stubGlobal("navigator", { hardwareConcurrency: 1 });
    const { readApart } = await fresh();
    const read = readApart(new Uint8Array(4), [], "de");
    FakeWorker.all[0]?.dispatchEvent(new Event("error"));
    expect(await read).toBeNull();
  });

  it("goes on with the other workers once one broke, and then without any", async () => {
    vi.stubGlobal("Worker", FakeWorker);
    vi.stubGlobal("navigator", { hardwareConcurrency: 2 });
    const { readApart } = await fresh();
    const file = new Uint8Array(100);
    const lost = [readApart(file, [], "de"), readApart(file, [], "de"), readApart(file, [], "de")];
    const [one, two] = FakeWorker.all as [FakeWorker, FakeWorker];
    expect([one.asked.length, two.asked.length]).toEqual([2, 1]);
    one.dispatchEvent(new Event("error"));
    expect(await Promise.all([lost[0], lost[2]])).toEqual([null, null]);
    expect(one.isStopped).toBe(true);

    // The one that is left gets the next, though it has more to do.
    const next = readApart(file, [], "de");
    expect([one.asked.length, two.asked.length]).toEqual([2, 2]);
    two.answer(two.asked[1]?.number ?? 0, model("next"));
    expect(await next).toEqual(model("next"));

    two.dispatchEvent(new Event("error"));
    expect(await lost[1]).toBeNull();
    // The page reads it itself, and it is no model.
    expect(await readApart(file, [], "de")).toBeNull();
    expect([one.asked.length, two.asked.length, FakeWorker.all.length]).toEqual([2, 2, 2]);
  });

  it("gets none for an answer that does not come over", async () => {
    vi.stubGlobal("Worker", FakeWorker);
    vi.stubGlobal("navigator", { hardwareConcurrency: 1 });
    const { readApart } = await fresh();
    const [first, second] = [new Uint8Array(4), new Uint8Array(4)].map((file) =>
      readApart(file, [], "de"),
    );
    const [worker] = FakeWorker.all as [FakeWorker];
    worker.dispatchEvent(new Event("messageerror"));
    expect(await first).toBeNull();
    worker.answer(worker.asked[1]?.number ?? 0, model("second"));
    expect(await second).toEqual(model("second"));
  });

  it("reads in the page where there are no workers", async () => {
    const { readApart } = await fresh();
    expect(await readApart(new Uint8Array([1, 2, 3, 4]), [], "de")).toBeNull();
  });
});
