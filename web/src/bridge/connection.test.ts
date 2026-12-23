import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";
import { toApp, toDevelopmentHost } from "./connection.ts";

describe("the way to the app", () => {
  it("posts and receives through WebView2", () => {
    const posted: string[] = [];
    let post: (event: { data: unknown }) => void = () => {};
    const connection = toApp({
      postMessage: (text) => posted.push(text),
      addEventListener: (_, listener) => {
        post = listener;
      },
    });
    const received: string[] = [];
    connection.listen(
      (text) => received.push(text),
      () => {},
    );

    connection.send("there");
    post({ data: "back" });

    expect([posted, received]).toEqual([["there"], ["back"]]);
    expect(connection.files).toBe("https://game.moonwelleditor");
  });
});

describe("the way to the development host", () => {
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
