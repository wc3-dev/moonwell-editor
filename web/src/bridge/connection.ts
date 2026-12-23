/**
 * The way to the core: texts there and back, and the address of its files. The page does not look for one, it is handed one
 * (`main.ts`).
 */
export type Connection = {
  /** What the address of every file of the core starts with (`https://game.moonwelleditor`). */
  readonly files: string;
  send(text: string): void;
  /** Passes on every text the core sends, and says when the connection is gone. */
  listen(receive: (text: string) => void, lost: () => void): void;
};

type WebView = NonNullable<NonNullable<Window["chrome"]>["webview"]>;

/** The way to the app whose window shows the page. The app serves the files at this address (its `PageOrigins`). */
export function toApp(webview: WebView): Connection {
  return {
    files: "https://game.moonwelleditor",
    send: (text) => webview.postMessage(text),
    listen: (receive) => {
      webview.addEventListener("message", (event) => receive(event.data as string));
    },
  };
}

/** The way from a browser to the core's development host, which listens at `host` (`localhost:5174`). */
export function toDevelopmentHost(host: string): Connection {
  const socket = new WebSocket(`ws://${host}/bridge`);
  const early: string[] = [];
  socket.addEventListener("open", () => {
    for (const text of early.splice(0)) socket.send(text);
  });
  return {
    files: `http://${host}`,
    send: (text) => {
      if (socket.readyState === WebSocket.CONNECTING) early.push(text);
      else socket.send(text);
    },
    listen: (receive, lost) => {
      socket.addEventListener("message", (event) => receive(event.data as string));
      socket.addEventListener("close", lost);
    },
  };
}
