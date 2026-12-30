/**
 * The page's side of the bridge. A message is `{id, command, args}`, its command named by its subject (`objects.tree`); the
 * reply is `{id, ok, result}` or `{id, ok, error}`. What the core tells on its own is `{event, payload}`. The types are the
 * core's own, from its bridge package.
 */
import type { Bridge, ErrorCode } from "@wc3-dev/moonwell-editor-bridge";
import { t } from "../controls/index.ts";
import type { Connection } from "./connection.ts";
import { faultText, safeText } from "./faults.ts";
import type { Use, When } from "./sharedFiles.ts";

type SubjectName = keyof Bridge;

type Message<M> = M extends { args: infer Args; answer: infer Answer }
  ? // biome-ignore lint/complexity/noBannedTypes: `{}` asks whether every argument can be left out.
    {} extends Args
    ? (args?: Args) => Promise<Answer>
    : (args: Args) => Promise<Answer>
  : never;

/** A subject's messages: each a function from its arguments to the core's answer. */
export type Part<S extends SubjectName> = {
  readonly [M in keyof Bridge[S]["commands"]]: Message<Bridge[S]["commands"][M]>;
};

/** The core refused a message: `code` says why, the message says it in words to show. */
export class Refusal extends Error {
  constructor(
    readonly code: ErrorCode,
    message: string,
  ) {
    super(message);
    this.name = "Refusal";
  }
}

/** Whether an error is the core's refusal for this reason. */
export function isRefusal(error: unknown, code: ErrorCode): error is Refusal {
  return error instanceof Refusal && error.code === code;
}

/**
 * What an error says, to show. The core refuses with a `Refusal`, so any other is a fault of the page's own, which the log gets with
 * where in the code it came from.
 */
export function errorText(error: unknown): string {
  if (!(error instanceof Refusal)) logFault("shown", error);
  return error instanceof Error ? error.message : safeText(error);
}

type Reply =
  | { id: number | null; ok: true; result: unknown }
  | { id: number | null; ok: false; error: { code: ErrorCode; message: string } };
type Told = { event: string; payload: unknown };
type Waiting = { resolve: (answer: unknown) => void; reject: (error: Error) => void };

/** Everything that goes over one connection: the messages that wait for their reply, and who listens to what. */
class Line {
  readonly connection: Connection;
  readonly #waiting = new Map<number, Waiting>();
  readonly #listeners = new Map<string, Set<(payload: unknown) => void>>();
  // When the window loads the page again, the core's answers to the page before may still come here: their ids are others.
  #lastId = Math.trunc(Math.random() * 2 ** 40);
  #lost = false;

  constructor(connection: Connection) {
    this.connection = connection;
    connection.listen(
      (text) => this.#receive(JSON.parse(text)),
      () => this.#lose(),
    );
  }

  ask(command: string, args: unknown): Promise<unknown> {
    return new Promise((resolve, reject) => {
      if (this.#lost) {
        reject(new Error(t("error.lost")));
        return;
      }
      const id = ++this.#lastId;
      // First, so that nobody who hears that the page waits can keep it from the core.
      this.connection.send(JSON.stringify({ id, command, args }));
      this.#waiting.set(id, { resolve, reject });
      this.#tellWaiting();
    });
  }

  get lastId(): number {
    return this.#lastId;
  }

  tell(command: string, args: unknown): void {
    if (!this.#lost) this.connection.send(JSON.stringify({ command, args }));
  }

  on(event: string, listener: (payload: unknown) => void): () => void {
    const listeners = this.#listeners.get(event) ?? new Set();
    this.#listeners.set(event, listeners.add(listener));
    return () => {
      listeners.delete(listener);
    };
  }

  #receive(message: Reply | Told): void {
    if ("event" in message) {
      for (const listener of this.#listeners.get(message.event) ?? []) listener(message.payload);
      return;
    }
    if (message.id === null) {
      // The core could not read a message, so it cannot say which one.
      if (!message.ok) this.#refuseAll(new Refusal(message.error.code, message.error.message));
      return;
    }
    const waiting = this.#waiting.get(message.id);
    this.#waiting.delete(message.id);
    this.#tellWaiting();
    if (message.ok) waiting?.resolve(message.result);
    else waiting?.reject(new Refusal(message.error.code, message.error.message));
  }

  #lose(): void {
    this.#lost = true;
    this.#refuseAll(new Error(t("error.lost")));
    for (const listener of this.#listeners.get(lost) ?? []) listener(null);
  }

  #refuseAll(error: Error): void {
    const all = [...this.#waiting.values()];
    this.#waiting.clear();
    this.#tellWaiting();
    for (const waiting of all) waiting.reject(error);
  }

  #tellWaiting(): void {
    for (const listener of this.#listeners.get(waits) ?? []) listener(this.#waiting.size > 0);
  }
}

// No event of the core has these names: those have their subject's name first.
const lost = "lost";
const waits = "waits";

// The page has one line, whatever the number of modules that use it.
let line: Line | undefined;

function theLine(): Line {
  if (!line) throw new Error("The page has no connection yet: main.ts connects it first.");
  return line;
}

/**
 * The number of the message sent last. The core does them in that order, so its answer to a later one knows of what an earlier one
 * did.
 */
export const lastSent = (): number => line?.lastId ?? 0;

/** Takes the connection the page is handed, before anything else is asked of the bridge. */
export function connect(connection: Connection): void {
  line = new Line(connection);
}

/**
 * A subject's messages (`part("objects").tree({ kind: "unit" })`). The core runs those that touch the map in the order they
 * were sent, so nothing has to wait for another to be answered. A refused one throws a `Refusal`.
 */
export function part<S extends SubjectName>(subject: S): Part<S> {
  return new Proxy({} as Part<S>, {
    get:
      (_, name) =>
      (args: unknown = {}) =>
        theLine().ask(`${subject}.${String(name)}`, args),
  });
}

/**
 * Tells a subject something that comes too often to be answered, such as what is typed in a terminal. The core hears it in its
 * turn among the subject's messages.
 */
export function tell<S extends SubjectName, M extends keyof Bridge[S]["tells"] & string>(
  subject: S,
  message: M,
  args: Bridge[S]["tells"][M],
): void {
  theLine().tell(`${subject}.${message}`, args);
}

/**
 * Writes down something that went wrong in the page's own code, in the core's log of errors. Nothing can come of it: the page may have
 * no core yet, or any more.
 * @param where How it came out.
 */
export function logFault(where: string, error: unknown): void {
  line?.tell("window.fault", { where, text: faultText(error) });
}

/** Listens to what a subject tells. Returns the function that stops it. */
export function on<S extends SubjectName, E extends keyof Bridge[S]["events"] & string>(
  subject: S,
  event: E,
  listener: (payload: Bridge[S]["events"][E]) => void,
): () => void {
  return theLine().on(`${subject}.${event}`, (payload) =>
    listener(payload as Bridge[S]["events"][E]),
  );
}

/** Listens to the connection being lost, after which every message is refused. */
export function onLost(listener: () => void): () => void {
  return theLine().on(lost, listener);
}

/** Listens to whether a message waits for the core's answer. */
export function onWaiting(listener: (waiting: boolean) => void): () => void {
  return theLine().on(waits, (waiting) => listener(waiting as boolean));
}

/** Where a file of a subject is among the core's. */
function pathOf(subject: string, file: string, args: unknown): string {
  const given = Object.entries(args as Record<string, unknown>).filter(
    ([, value]) => value != null,
  );
  const query = new URLSearchParams(given.map(([name, value]) => [name, String(value)]));
  const asked = query.size > 0 ? `?${query}` : "";
  return `/${subject}/${file}${asked}`;
}

/** The address of a file of a subject (`address("assets", "icon", { path })`), for an image's `src`. */
export function address<S extends SubjectName, F extends keyof Bridge[S]["files"] & string>(
  subject: S,
  file: F,
  args: Bridge[S]["files"][F],
): string {
  return theLine().connection.files + pathOf(subject, file, args);
}

/**
 * What `use` makes of the bytes of a file of a subject; null for no such file. The bytes are gone once it returns, as the app
 * has them in memory it shares with the page.
 */
export function read<S extends SubjectName, F extends keyof Bridge[S]["files"] & string, T>(
  subject: S,
  file: F,
  args: Bridge[S]["files"][F],
  use: Use<T>,
  when?: When,
): Promise<T | null> {
  return theLine().connection.read(pathOf(subject, file, args), use, when);
}

/** The bytes of a file of a subject. */
export async function bytes<S extends SubjectName, F extends keyof Bridge[S]["files"] & string>(
  subject: S,
  file: F,
  args: Bridge[S]["files"][F],
): Promise<ArrayBuffer> {
  const found = await read(subject, file, args, (bytes) => bytes.slice().buffer);
  if (!found) throw new Error(t("error.file", { file: `${subject}/${file}` }));
  return found;
}
