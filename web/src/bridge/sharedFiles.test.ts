import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { SharedFiles, type SharingView } from "./sharedFiles.ts";

/** The app at the other end: what it was asked for, in order, and a way to give files, several in one buffer. */
class App implements SharingView {
  readonly asked: [number: number, address: string][] = [];
  readonly messages: number[] = [];
  readonly released: ArrayBuffer[] = [];
  #listener: Parameters<SharingView["addEventListener"]>[1] = () => {};

  postMessage({ files }: { files: [number, string][] }): void {
    this.asked.push(...files);
    this.messages.push(files.length);
  }
  addEventListener(_: string, listener: Parameters<SharingView["addEventListener"]>[1]): void {
    this.#listener = listener;
  }
  releaseBuffer(buffer: ArrayBuffer): void {
    this.released.push(buffer);
  }

  get addresses(): string[] {
    return this.asked.map(([, address]) => address);
  }

  /** Gives the files at some addresses, each its bytes or null for none. */
  give(files: Record<string, number[] | null>): void {
    const buffer = new ArrayBuffer(16 * Object.keys(files).length);
    const additionalData = Object.entries(files).map(([address, bytes], at) => {
      new Uint8Array(buffer).set(bytes ?? [], at * 16);
      const number = this.asked.findLast(([, asked]) => asked === address)?.[0];
      return [number, at * 16, bytes?.length ?? -1];
    });
    this.#listener({ getBuffer: () => buffer, additionalData });
  }
}

let app: App;
let files: SharedFiles;
const soon = () => vi.advanceTimersByTimeAsync(0);
const list = (bytes: Uint8Array) => [...bytes];

beforeEach(() => {
  vi.useFakeTimers();
  app = new App();
  files = new SharedFiles(app);
});
afterEach(() => {
  vi.useRealTimers();
});

describe("the files in shared memory", () => {
  it("are asked for together, and each goes to who asked for it", async () => {
    const one = files.read("/one", list);
    const two = files.read("/two", list);
    const none = files.read("/none", list);
    await soon();
    expect([app.addresses, app.messages]).toEqual([["/one", "/two", "/none"], [3]]);

    app.give({ "/two": [4, 5], "/none": null });
    app.give({ "/one": [1, 2, 3] });

    expect(await Promise.all([one, two, none])).toEqual([[1, 2, 3], [4, 5], null]);
    expect(app.released).toHaveLength(2);
  });

  it("fail alone where their bytes cannot be used", async () => {
    const bad = files.read("/bad", () => {
      throw new Error("No picture.");
    });
    const good = files.read("/good", list);
    await soon();
    app.give({ "/bad": [1], "/good": [2] });
    await expect(bad).rejects.toThrow("No picture.");
    expect(await good).toEqual([2]);
  });

  it("are asked for a number at a time, those to come first before those that wait", async () => {
    for (let i = 0; i < 200; i++) void files.read(`/${i}`, list);
    await soon();
    expect(app.asked).toHaveLength(96);
    void files.read("/first", list, { turn: "first" });
    await soon();
    expect(app.asked).toHaveLength(96);

    app.give({ "/0": [1], "/1": [1] });

    expect(app.addresses.slice(96)).toEqual(["/first", "/96"]);
  });

  it("for later are asked for once no other has been waited for for a while, a few at a time", async () => {
    for (let i = 0; i < 20; i++) void files.read(`/later/${i}`, list, { turn: "later" });
    void files.read("/now", list);
    await soon();
    expect(app.addresses).toEqual(["/now"]);
    app.give({ "/now": [1] });
    await vi.advanceTimersByTimeAsync(200);
    expect(app.asked).toHaveLength(1);
    await vi.advanceTimersByTimeAsync(100);
    expect(app.addresses.slice(1)).toEqual(Array.from({ length: 12 }, (_, i) => `/later/${i}`));

    // One of them makes room for the next, and another that is needed now does not wait for them.
    app.give({ "/later/0": [1] });
    expect(app.addresses.at(-1)).toBe("/later/12");
    void files.read("/again", list);
    await soon();
    expect(app.addresses.at(-1)).toBe("/again");
    app.give({ "/later/1": [1] });
    expect(app.addresses.at(-1)).toBe("/again");
  });

  it("that nobody needs any more are not asked for, or come to nothing", async () => {
    const gone = new AbortController();
    const { signal } = gone;
    const use = vi.fn();
    const asked = expect(files.read("/asked", use, { signal })).rejects.toThrow();
    await soon();
    const waiting = expect(files.read("/waiting", use, { signal })).rejects.toThrow();
    gone.abort();
    await soon();
    app.give({ "/asked": [1] });

    await Promise.all([asked, waiting]);
    expect(app.addresses).toEqual(["/asked"]);
    expect(use).not.toHaveBeenCalled();
    // Its place is free again.
    const next = files.read("/next", list);
    await soon();
    app.give({ "/next": [2] });
    expect(await next).toEqual([2]);
  });

  it("of the page before, when the page was loaded again, come to nothing", async () => {
    void files.read("/file", list);
    await soon();
    const [[before]] = app.asked as [[number, string]];
    const again = new App();
    void new SharedFiles(again).read("/file", list);
    await soon();
    expect(again.asked[0]?.[0]).not.toBe(before);
  });
});
