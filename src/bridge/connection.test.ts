import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { toApp, toDevelopmentHost } from "./connection.ts";

describe("the way to the app", () => {
  it("posts and receives through WebView2", () => {
    const posted: unknown[] = [];
    const listeners = new Map<string, (event: never) => void>();
    const connection = toApp({
      postMessage: (message) => posted.push(message),
      addEventListener: (event: string, listener: (event: never) => void) => {
        listeners.set(event, listener);
      },
      releaseBuffer: () => {},
    });
    const received: string[] = [];
    connection.listen(
      (text) => received.push(text),
      () => {},
    );

    connection.send("there");
    listeners.get("message")?.({ data: "back" } as never);

    expect([posted, received]).toEqual([["there"], ["back"]]);
    expect(connection.files).toBe("https://game.moonwelleditor");
  });
});

describe("the way to the development host", () => {
  it("reads its files from there", async () => {
    const asked: [string, RequestInit][] = [];
    vi.stubGlobal("fetch", async (address: string, how: RequestInit) => {
      asked.push([address, how]);
      return new Response(new Uint8Array([1, 2]), { status: address.includes("none") ? 404 : 200 });
    });
    const connection = toDevelopmentHost("localhost:5174");
    const { signal } = new AbortController();

    expect(await connection.read("/assets/file?path=a", (bytes) => [...bytes])).toEqual([1, 2]);
    expect(await connection.read("/assets/none", () => 1, { signal, turn: "later" })).toBeNull();

    expect(asked).toEqual([
      ["http://localhost:5174/assets/file?path=a", { signal: null, priority: "auto" }],
      ["http://localhost:5174/assets/none", { signal, priority: "low" }],
    ]);
  });

  it("asks for so many files at once as a browser takes, those for first before the rest, and goes on after one that fails", async () => {
    const asked: string[] = [];
    const answers: ((failed: boolean) => void)[] = [];
    vi.stubGlobal("fetch", (address: string) => {
      asked.push(address.replace("http://localhost:5174/", ""));
      return new Promise((resolve, reject) => {
        answers.push((failed) => (failed ? reject(new Error("no")) : resolve(new Response())));
      });
    });
    const connection = toDevelopmentHost("localhost:5174");
    const all = Array.from({ length: 3000 }, (_, at) => connection.read(`/${at}`, () => at));
    const last = (["later", undefined, "first"] as const).map((turn) =>
      connection.read(`/${turn}`, () => 1, { turn }),
    );
    expect(asked.length).toBeLessThan(200);

    const settled = Promise.allSettled([...all, ...last]);
    answers.shift()?.(true);
    await vi.waitFor(() => expect(asked.at(-1)).toBe("first"));
    while (answers.length > 0) {
      for (const answer of answers.splice(0)) answer(false);
      await new Promise((resolve) => setTimeout(resolve));
    }

    const given = await settled;
    expect(given.filter(({ status }) => status === "rejected")).toHaveLength(1);
    expect([asked.length, asked.at(-1)]).toEqual([3003, "later"]);
  });

  let socket: FakeSocket;

  class FakeSocket extends EventTarget {
    static readonly CONNECTING = 0;
    readyState = 0;
    readonly sent: string[] = [];

    constructor(readonly url: string) {
      super();
      socket = this;
    }

    send(text: string): void {
      this.sent.push(text);
    }

    open(): void {
      this.readyState = 1;
      this.dispatchEvent(new Event("open"));
    }
  }

  beforeEach(() => {
    vi.stubGlobal("WebSocket", FakeSocket);
  });
  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it("holds what is sent before it is open, and keeps the order", () => {
    const connection = toDevelopmentHost("localhost:5174");
    expect([socket.url, connection.files]).toEqual([
      "ws://localhost:5174/bridge",
      "http://localhost:5174",
    ]);

    connection.send("one");
    connection.send("two");
    expect(socket.sent).toEqual([]);
    socket.open();
    connection.send("three");

    expect(socket.sent).toEqual(["one", "two", "three"]);
  });

  it("passes on what comes, and says when it is gone", () => {
    const connection = toDevelopmentHost("localhost:5174");
    const received: string[] = [];
    connection.listen(
      (text) => received.push(text),
      () => received.push("gone"),
    );

    socket.dispatchEvent(new MessageEvent("message", { data: "back" }));
    socket.dispatchEvent(new Event("close"));

    expect(received).toEqual(["back", "gone"]);
  });
});
