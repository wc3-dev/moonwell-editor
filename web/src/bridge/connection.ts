/**
 * The way to the core: texts there and back, and the address of its files. The page does not look for one, it is handed one
 * (`main.ts`).
 */
import { SharedFiles, type Use, type When } from "./sharedFiles.ts";

export type Connection = {
  /** What the address of every file of the core starts with (`https://game.moonwelleditor`). */
  readonly files: string;
  /** What `use` makes of the bytes of the core's file at an address without that start; null for no such file. */
  read<T>(address: string, use: Use<T>, when?: When): Promise<T | null>;
  send(text: string): void;
  /** Passes on every text the core sends, and says when the connection is gone. */
  listen(receive: (text: string) => void, lost: () => void): void;
};

type WebView = NonNullable<NonNullable<Window["chrome"]>["webview"]>;

/** The way to the app whose window shows the page. The app serves the files at this address (its `PageOrigins`). */
export function toApp(webview: WebView): Connection {
  const shared = new SharedFiles(webview);
  return {
    files: "https://game.moonwelleditor",
    read: (address, use, when) => shared.read(address, use, when),
    send: (text) => webview.postMessage(text),
    listen: (receive) => {
      webview.addEventListener("message", (event) => receive(event.data as string));
    },
  };
}

/** How many files a browser is asked for at once: it refuses more after some thousands that wait, as a map can have. */
const most = 64;

/**
 * Has no more than `most` of what it is given run at once; of what waits, what is for first comes first, and what is for later once
 * nothing else does.
 */
function inTurns(): <T>(run: () => Promise<T>, turn: When["turn"]) => Promise<T> {
  const waiting: Record<"first" | "next" | "later", (() => void)[]> = {
    first: [],
    next: [],
    later: [],
  };
  let running = 0;
  return async (run, turn = undefined) => {
    if (running < most) running++;
    // It takes the place of the one that is done.
    else await new Promise<void>((go) => waiting[turn ?? "next"].push(go));
    try {
      return await run();
    } finally {
      const next = waiting.first.shift() ?? waiting.next.shift() ?? waiting.later.shift();
      if (next) next();
      else running--;
    }
  };
}

/** The way from a browser to the core's development host, which listens at `host` (`localhost:5174`). */
export function toDevelopmentHost(host: string): Connection {
  const socket = new WebSocket(`ws://${host}/bridge`);
  const early: string[] = [];
  socket.addEventListener("open", () => {
    for (const text of early.splice(0)) socket.send(text);
  });
  const files = `http://${host}`;
  const inTurn = inTurns();
  return {
    files,
    read: (address, use, { signal, turn } = {}) =>
      inTurn(async () => {
        const priority = turn === "later" ? "low" : "auto";
        const response = await fetch(files + address, { signal: signal ?? null, priority });
        return response.ok ? use(new Uint8Array(await response.arrayBuffer())) : null;
      }, turn),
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
